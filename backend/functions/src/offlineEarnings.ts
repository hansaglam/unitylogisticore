import { createHash } from "node:crypto";
import { FieldValue, Firestore, Timestamp, Transaction } from "firebase-admin/firestore";
import { CommandError, executeCommand, unexpectedReadError } from "./commands";
import { readFoundation } from "./company";
import { clockTime, ServerClock, serverClock } from "./contractModel";
import { operationId, planEconomyMutation } from "./economy";
import { invalid } from "./economyModel";
import { isClaimed, materialize } from "./facilityModel";
import { assertSourceUnused, readFacility, ReadyFacility, writeStructures } from "./facility";
import { requireUid, validateIdentityRequest } from "./identity";
import { CompanyState } from "./logisticsContext";
import { digest } from "./logisticsModel";
import { assertRuntimeEnvironment } from "./runtimeEnvironment";
import {
  AccrualInput, claimNotReady, claimOfflinePayload, computeOfflineAccrual, OfflineRules, offlineRulesHash,
  rateAt, rebaseOffline, validateOfflineRules, validateOfflineState,
} from "./offlineEarningsModel";
import { firstHire } from "./staffModel";
import { readStaffRoster, StaffRead } from "./staffRoster";

/** STAFF reader (STAFF_CONTRACT §3/§5): v2StaffCatalog/{rules.staffCatalogVersion}, hash-pinned by the rules,
 * plus the company roster. A null staff pin means zero capacity (production 0). Tests may inject a reader.
 */
export async function readOfflineStaff(tx: Transaction, db: Firestore, state: CompanyState, rules: OfflineRules,
  facility: ReadyFacility): Promise<StaffRead> {
  return readStaffRoster(tx, db, state, rules, facility.catalog);
}

/** Offline state + rules + facility + staff, pinned. Missing pieces are NOT_READY; drift/corruption is FAILED_PRECONDITION. */
export type StaffReader = typeof readOfflineStaff;
export async function readOffline(tx: Transaction, db: Firestore, state: CompanyState, staffReader: StaffReader = readOfflineStaff,
  preloaded?: Awaited<ReturnType<typeof readFacility>>) {
  assertRuntimeEnvironment();
  if (!state.economy) return { ready: false as const };
  const facility = preloaded ?? await readFacility(tx, db, state);
  const ref = state.companyRef.collection("state").doc("offlineEarnings");
  const doc = await tx.get(ref);
  if (!facility.ready || !doc.exists) {
    if (facility.ready !== doc.exists) invalid();
    return { ready: false as const };
  }
  const data = doc.data()!;
  const rulesVersion = typeof data.rulesVersion === "string" ? data.rulesVersion : invalid();
  const rules = validateOfflineRules((await tx.get(db.collection("v2OfflineEarningsRules").doc(rulesVersion))).data(),
    rulesVersion, state.economy.config, facility.catalog);
  const offline = validateOfflineState(data, state.companyId, rules);
  const staff = await staffReader(tx, db, state, rules, facility);
  return { ready: true as const, ref, facility, rules, offline, staff };
}
export type ReadyOffline = Extract<Awaited<ReturnType<typeof readOffline>>, { ready: true }>;

/** OFFLINE_EARNINGS_CONTRACT §3: freezes [anchorAt, now] into pending with the current inputs and moves anchorAt to now.
 * Write phase only; no wallet or ledger write.
 */
export function writeOfflineRebase(tx: Transaction, loaded: ReadyOffline, nowMs: number) {
  const rebased = rebaseOffline(accrualInput(loaded, nowMs));
  tx.update(loaded.ref, { anchorAt: Timestamp.fromMillis(rebased.anchorMs), pendingMinor: rebased.pendingMinor,
    pendingCreditedMs: rebased.pendingCreditedMs, updatedAt: FieldValue.serverTimestamp() });
}

/** Only claimed structures feed the rate (FACILITY_CONTRACT §0.9). claimStructureCompletion rebases the window first, so a
 * claimed structure's finishAt is never after the anchor and it never earns for time before its claim.
 */
export function accrualInput(loaded: Pick<ReadyOffline, "rules" | "facility" | "staff" | "offline">, nowMs: number): AccrualInput {
  const { rules, facility, staff, offline } = loaded;
  return { rules, facilityCatalog: facility.catalog, staff: staff.capacity,
    structures: facility.facility.structures.filter(isClaimed).map(s => ({ type: s.type, finishAtMs: s.finishAt.toMillis() })),
    anchorMs: offline.anchorMs, nowMs, pendingMinor: offline.pendingMinor, pendingCreditedMs: offline.pendingCreditedMs };
}
export function offlineSourceId(companyId: string, claimSeq: number): string {
  return `offline_${createHash("sha256").update(`${companyId}:${claimSeq}`).digest("hex")}`;
}
function iso(ms: number): string { return new Date(ms).toISOString(); }

export function claimOfflineEarningsCommand(db: Firestore, auth: { uid: string } | undefined, data: unknown, clock: ServerClock = serverClock,
  staffReader: StaffReader = readOfflineStaff) {
  const attempts = new WeakMap<Transaction, { state: CompanyState; loaded: ReadyOffline }>();
  return executeCommand(db, auth, data, {
    name: "claimOfflineEarnings", validate: claimOfflinePayload,
    async resolveCompany(tx, uid) {
      const state = await readFoundation(tx, db, uid);
      const loaded = await readOffline(tx, db, state, staffReader);
      if (!loaded.ready) throw new CommandError("OFFLINE_EARNINGS_NOT_READY");
      attempts.set(tx, { state, loaded });
      return state.companyId;
    },
    async apply(tx, _uid, { claimSeq }) {
      const { state, loaded } = attempts.get(tx)!;
      if (claimSeq !== loaded.offline.claimSeq) throw new CommandError("OFFLINE_EARNINGS_STALE");
      const sourceId = offlineSourceId(state.companyId, claimSeq);
      const journalRef = state.companyRef.collection("offlineSettlements").doc(operationId(state.companyId, sourceId));
      if ((await tx.get(journalRef)).exists) invalid();
      await assertSourceUnused(tx, state, sourceId);
      const now = clockTime(clock), input = accrualInput(loaded, now), accrual = computeOfflineAccrual(input);
      if (claimNotReady(loaded.rules, accrual, now)) throw new CommandError("OFFLINE_EARNINGS_NOT_READY");
      const plan = planEconomyMutation(tx, state, state.economy!.config, sourceId, accrual.claimableMinor, 0, "offline_earnings");
      const timestamp = FieldValue.serverTimestamp(), nowTs = Timestamp.fromMillis(now);
      // Write phase: no further reads.
      tx.update(loaded.ref, { anchorAt: nowTs, lastSeenAt: nowTs, pendingMinor: 0, pendingCreditedMs: 0, claimSeq: claimSeq + 1, updatedAt: timestamp });
      materializeIfNeeded(tx, loaded.facility, now);
      const paid = plan.apply();
      tx.create(journalRef, { schemaVersion: 1, operationId: paid.operationId, claimSeq, windowStart: Timestamp.fromMillis(accrual.windowStartMs),
        windowEnd: Timestamp.fromMillis(accrual.windowEndMs), capMs: accrual.capMs, creditedMs: accrual.creditedMs, pendingMinor: accrual.pendingMinor,
        grossMinor: accrual.grossMinor, salaryMinor: accrual.salaryMinor, netMinor: accrual.claimableMinor, rulesVersion: loaded.rules.version,
        rulesHash: offlineRulesHash(loaded.rules), inputsHash: digest({ ...input, rules: offlineRulesHash(loaded.rules), facilityCatalog: loaded.facility.catalog.version }),
        committedAt: timestamp });
      return { claimSeq, status: "claimed", amount: String(accrual.claimableMinor), currency: paid.currency, scale: paid.scale,
        awayMs: Math.max(0, now - loaded.offline.lastSeenMs), creditedMs: accrual.creditedMs, capMs: accrual.capMs, capped: accrual.capped,
        balance: paid.balance, operationId: paid.operationId, adBoost: { status: "deferred" } };
    },
  });
}
function materializeIfNeeded(tx: Transaction, facility: ReadyFacility, nowMs: number) {
  const before = facility.facility.structures, after = materialize(before, nowMs);
  if (after.some((s, i) => s.status !== before[i]!.status)) {
    writeStructures(tx, facility, after, facility.facility.placementSeq);
  }
}

/** "While you were away" estimate. Read-only: no claim, rebase, materialize or receipt. Mutation recomputes. */
export async function readMyOfflineEarnings(db: Firestore, auth: { uid: string } | undefined, data: unknown, clock: ServerClock = serverClock,
  staffReader: StaffReader = readOfflineStaff) {
  assertRuntimeEnvironment();
  const uid = requireUid(auth); validateIdentityRequest(data);
  try {
    return await db.runTransaction(async tx => {
      const state = await readFoundation(tx, db, uid);
      const loaded = await readOffline(tx, db, state, staffReader);
      const now = clockTime(clock);
      if (!loaded.ready) return { protocolVersion: 1, serverTime: iso(now),
        result: { hasCompany: !!state.companyData, economyReady: !!state.economy, offlineReady: false } };
      const input = accrualInput(loaded, now), accrual = computeOfflineAccrual(input), rate = rateAt(input, now);
      const grossPerHour = rate.loadsPerHour * rate.feePerLoad;
      const { currency, scale } = state.economy!.config;
      return { protocolVersion: 1, serverTime: iso(now), result: {
        hasCompany: true, economyReady: true, offlineReady: true, claimSeq: loaded.offline.claimSeq,
        lastSeenAt: iso(loaded.offline.lastSeenMs), awayMs: Math.max(0, now - loaded.offline.lastSeenMs),
        capMs: accrual.capMs, creditedMs: accrual.creditedMs, capped: accrual.capped,
        estimate: { grossMinor: String(accrual.grossMinor), salaryMinor: String(accrual.salaryMinor), pendingMinor: String(accrual.pendingMinor),
          claimableMinor: String(accrual.claimableMinor) },
        rate: { loadsPerHour: rate.loadsPerHour, feePerLoad: String(rate.feePerLoad), grossPerHour: String(grossPerHour),
          salaryPerHour: String(rate.salaryPerHour), netPerHour: String(grossPerHour - rate.salaryPerHour) },
        claimable: !claimNotReady(loaded.rules, accrual, now), minClaimWindowMs: loaded.rules.minClaimWindowMs,
        staffReady: loaded.staff.ready, staffHire: loaded.staff.ready ? firstHire(loaded.staff.catalog) : null,
        adBoost: { status: "deferred", multiplierBps: null, remainingToday: null }, premiumCapBonus: "deferred", currency, scale } };
    }, { readOnly: true });
  } catch (error) {
    if (error instanceof CommandError) throw error;
    throw unexpectedReadError(error, "getMyOfflineEarnings");
  }
}
