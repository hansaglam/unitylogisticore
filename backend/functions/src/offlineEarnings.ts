import { createHash } from "node:crypto";
import { FieldValue, Firestore, Timestamp, Transaction } from "firebase-admin/firestore";
import { CommandError, executeCommand } from "./commands";
import { readFoundation } from "./company";
import { clockTime, ServerClock, serverClock } from "./contractModel";
import { operationId, planEconomyMutation } from "./economy";
import { invalid } from "./economyModel";
import { materialize } from "./facilityModel";
import { assertSourceUnused, readFacility, ReadyFacility, writeStructures } from "./facility";
import { requireUid, validateIdentityRequest } from "./identity";
import { CompanyState } from "./logisticsContext";
import { digest } from "./logisticsModel";
import { assertLocalEnvironment } from "./localEnvironment";
import {
  AccrualInput, claimNotReady, claimOfflinePayload, computeOfflineAccrual, NO_STAFF, NO_STAFF_RATES, OfflineRules, offlineRulesHash,
  rateAt, StaffHeadcount, StaffRates, validateOfflineRules, validateOfflineState,
} from "./offlineEarningsModel";

/** STAFF extension point (Day 5–6). Until a STAFF catalog is pinned by the rules, headcount and rates are 0,
 * so production is 0 by contract. A pinned staff catalog is rejected (fail closed) until STAFF implements
 * its validated reader here: read v2StaffCatalog/{rules.staffCatalogVersion} + the company staff summary,
 * check the hash pin, and return the role counts and per-role rates. Staff hire/fire must call rebaseOffline.
 */
export async function readOfflineStaff(_tx: Transaction, _db: Firestore, _state: CompanyState, rules: OfflineRules):
  Promise<{ staff: StaffHeadcount; rates: StaffRates }> {
  if (rules.staffCatalogVersion === null) return { staff: NO_STAFF, rates: NO_STAFF_RATES };
  invalid();
}

/** Offline state + rules + facility + staff, pinned. Missing pieces are NOT_READY; drift/corruption is FAILED_PRECONDITION. */
export type StaffReader = typeof readOfflineStaff;
export async function readOffline(tx: Transaction, db: Firestore, state: CompanyState, staffReader: StaffReader = readOfflineStaff) {
  assertLocalEnvironment(process.env, true);
  if (!state.economy) return { ready: false as const };
  const facility = await readFacility(tx, db, state);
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
  const { staff, rates } = await staffReader(tx, db, state, rules);
  return { ready: true as const, ref, facility, rules, offline, staff, rates };
}
type ReadyOffline = Extract<Awaited<ReturnType<typeof readOffline>>, { ready: true }>;

function accrualInput(loaded: ReadyOffline, nowMs: number): AccrualInput {
  const { rules, facility, staff, rates, offline } = loaded;
  return { rules, facilityCatalog: facility.catalog, staffRates: rates, staff,
    structures: facility.facility.structures.map(s => ({ type: s.type, finishAtMs: s.finishAt.toMillis() })),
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
  assertLocalEnvironment(process.env, true);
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
        staffReady: loaded.rules.staffCatalogVersion !== null,
        adBoost: { status: "deferred", multiplierBps: null, remainingToday: null }, premiumCapBonus: "deferred", currency, scale } };
    }, { readOnly: true });
  } catch (error) {
    if (error instanceof CommandError) throw error;
    throw new CommandError("INTERNAL");
  }
}
