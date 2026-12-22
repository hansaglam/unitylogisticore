import { DocumentData, FieldValue, Firestore, Timestamp, Transaction } from "firebase-admin/firestore";
import { CommandError, executeCommand, Json, unexpectedReadError } from "./commands";
import { readFoundation } from "./company";
import { prepareCompanyScore } from "./companyScore";
import { prepareDailyQuestProgress } from "./dailyQuests";
import { clockTime, ServerClock, serverClock } from "./contractModel";
import { operationId, planEconomyMutation } from "./economy";
import { exact, invalid, safe, versionId } from "./economyModel";
import {
  activeConstruction, cancelPayload, cancelRefund, checkPlacement, facilityCapacity, FacilityCatalog, facilityCatalogHash, FacilityState,
  isEffectivelyCompleted, materialize, MAX_TIME_MS, nextBuilds, placePayload, Structure, structureDef, structureIdFor, structureIdPayload,
  structureRecord, structureSlot, utcDay, validateFacilityCatalog, validateFacilityState,
} from "./facilityModel";
import { requireUid, validateIdentityRequest } from "./identity";
import { CompanyState } from "./logisticsContext";
import { assertLocalEnvironment } from "./localEnvironment";
import { readOffline, readOfflineStaff, writeOfflineRebase } from "./offlineEarnings";
import { offlineRulesHash, validateOfflineRules } from "./offlineEarningsModel";
import { NO_WAREHOUSE, WarehouseInputs } from "./warehouseBonus";
import { legacyCityId } from "./roadNetworkModel";
import { readCityState } from "./cities";

/** Emulator onboarding ids. Not a production publish; documents are seeded by local fixtures only. */
export const LOCAL_DEV_FACILITY_VERSION = "lc_dev_facility_v4";
/** Staff-pinned offline rules for facility v4 (FACILITY_CONTRACT §0 v3.1, STAFF_CONTRACT). Earlier v1–v4 rules pin
 * facility v1–v3 catalogs, which no longer validate; those companies must be re-provisioned (local emulator only).
 */
export const LOCAL_DEV_OFFLINE_RULES_VERSION = "lc_dev_offline_v5";
/** Test-only null-staff-pin rules id (zero staff, zero production). Never seeded. */
export const LOCAL_DEV_OFFLINE_RULES_NO_STAFF = "synthetic_offline_no_staff";
export const LOCAL_DEV_STAFF_VERSION = "lc_dev_staff_v3";
export const STARTER_FACILITY_MARKER = "starterFacility";

export function facilityCatalogReader(tx: Transaction, db: Firestore, state: CompanyState) {
  const cache = new Map<string, FacilityCatalog>();
  return async (version: unknown) => {
    if (!state.economy) invalid();
    const id = versionId(version);
    if (!cache.has(id)) cache.set(id, validateFacilityCatalog((await tx.get(db.collection("v2FacilityCatalog").doc(id))).data(), id, state.economy.config));
    return cache.get(id)!;
  };
}

/** Marker and state must agree; absence of both is "not provisioned", anything partial is corrupt. */
export async function readFacility(tx: Transaction, db: Firestore, state: CompanyState) {
  assertLocalEnvironment(process.env, true);
  const ref = state.companyRef.collection("facility").doc("state");
  const markerRef = state.companyRef.collection("provisioning").doc(STARTER_FACILITY_MARKER);
  const [doc, marker] = await tx.getAll(ref, markerRef);
  if (!doc!.exists || !marker!.exists) {
    if (doc!.exists || marker!.exists) invalid();
    return { ready: false as const, ref, markerRef };
  }
  if (!state.economy) invalid();
  const data = doc!.data();
  const catalog = await facilityCatalogReader(tx, db, state)(data?.catalogVersion);
  const facility = validateFacilityState(data, state.companyId, catalog);
  const m = marker!.data();
  exact(m, "schemaVersion,companyId,catalogVersion,catalogHash,rulesVersion,rulesHash,committedAt");
  if (m.schemaVersion !== 1 || m.companyId !== state.companyId || m.catalogVersion !== catalog.version ||
      m.catalogHash !== facilityCatalogHash(catalog) || !(m.committedAt instanceof Timestamp)) invalid();
  versionId(m.rulesVersion);
  return { ready: true as const, ref, markerRef, catalog, facility };
}
export type ReadyFacility = Extract<Awaited<ReturnType<typeof readFacility>>, { ready: true }>;

/** Warehouse bonus facts (SETTLEMENT_CONTRACT Gün 5): read-only, no materialize. Not provisioned = no facility, no bonus.
 * Ramps and the cold room count only once claimed (FACILITY_CONTRACT §0.9), so the result does not depend on the clock.
 * Ş5 (CITY_UNLOCK_CONTRACT §10a): with a headquarters the facility's city is the HQ; without one (every player before Ş3)
 * it stays the catalog's starterCityId (Ankara). A start-city HQ is pinned in its old id form ("ankara"), so an Ankara HQ
 * quotes byte for byte as today; road terms canonicalize the id anyway.
 */
export function warehouseInputs(facility: Awaited<ReturnType<typeof readFacility>>, headquartersCityId: string | null = null): WarehouseInputs {
  if (!facility.ready) return NO_WAREHOUSE;
  const capacity = facilityCapacity(facility.catalog, facility.facility.structures);
  const facilityCityId = headquartersCityId === null ? facility.facility.facilityCityId : legacyCityId(headquartersCityId);
  return { facilityCityId, loadingDocks: capacity.loadingDocks, coldRoom: capacity.coldRoom };
}

/** Reads claim+ledger uniqueness for a trusted source, then returns the write-only economy plan. */
export async function assertSourceUnused(tx: Transaction, state: CompanyState, source: string) {
  const refs = [state.companyRef.collection("claims").doc(source), state.companyRef.collection("ledger").doc(operationId(state.companyId, source))];
  if ((await tx.getAll(...refs)).some(doc => doc.exists)) invalid();
}
export async function prepareSourceMutation(tx: Transaction, state: CompanyState, source: string, delta: number, xpDelta: number, reason: string) {
  if (!state.economy) invalid();
  await assertSourceUnused(tx, state, source);
  // Computes balance/XP bounds now (overflow throws before any write).
  return planEconomyMutation(tx, state, state.economy.config, source, delta, xpDelta, reason);
}

function iso(ms: number): string { return new Date(ms).toISOString(); }
export function writeStructures(tx: Transaction, facility: ReadyFacility, structures: Structure[], placementSeq: number) {
  tx.update(facility.ref, { structures: structures.map(structureRecord), placementSeq, updatedAt: FieldValue.serverTimestamp() });
}

/** Narrow callable wrapper. Selectors are server-owned; client payload must be empty. */
export function provisionCompanyStarterFacilityCommand(db: Firestore, auth: { uid: string } | undefined, data: unknown, clock: ServerClock = serverClock) {
  return provisionStarterFacility(db, auth, data, LOCAL_DEV_FACILITY_VERSION, LOCAL_DEV_OFFLINE_RULES_VERSION, clock);
}
/** Creates facility state + offline earnings state + permanent marker atomically. A second package is impossible. */
export function provisionStarterFacility(db: Firestore, auth: { uid: string } | undefined, data: unknown,
  catalogVersion: string, rulesVersion: string, clock: ServerClock = serverClock) {
  const selector = { catalogVersion: versionId(catalogVersion), rulesVersion: versionId(rulesVersion) };
  const attempts = new WeakMap<Transaction, { state: CompanyState; facility: Awaited<ReturnType<typeof readFacility>> }>();
  return executeCommand(db, auth, data, {
    name: "provisionStarterFacility",
    validate(payload) { exact(payload as DocumentData, ""); return selector; },
    async resolveCompany(tx, uid) {
      const state = await readFoundation(tx, db, uid);
      if (!state.economy) invalid();
      attempts.set(tx, { state, facility: await readFacility(tx, db, state) });
      return state.companyId;
    },
    async apply(tx) {
      const { state, facility } = attempts.get(tx)!;
      if (facility.ready) invalid();
      const catalog = await facilityCatalogReader(tx, db, state)(selector.catalogVersion);
      const rules = validateOfflineRules((await tx.get(db.collection("v2OfflineEarningsRules").doc(selector.rulesVersion))).data(),
        selector.rulesVersion, state.economy!.config, catalog);
      const offlineRef = state.companyRef.collection("state").doc("offlineEarnings");
      if ((await tx.get(offlineRef)).exists) invalid();
      const now = Timestamp.fromMillis(clockTime(clock)), timestamp = FieldValue.serverTimestamp();
      const catalogHash = facilityCatalogHash(catalog), rulesHash = offlineRulesHash(rules);
      tx.create(facility.ref, { schemaVersion: 2, companyId: state.companyId, catalogVersion: catalog.version, catalogHash,
        layoutVersion: catalog.version, facilityCityId: catalog.starterCityId, placementSeq: 0, structures: [], createdAt: timestamp, updatedAt: timestamp });
      tx.create(offlineRef, { schemaVersion: 1, companyId: state.companyId, rulesVersion: rules.version, rulesHash,
        anchorAt: now, lastSeenAt: now, pendingMinor: 0, pendingCreditedMs: 0, claimSeq: 0, createdAt: timestamp, updatedAt: timestamp });
      tx.create(facility.markerRef, { schemaVersion: 1, companyId: state.companyId, catalogVersion: catalog.version, catalogHash,
        rulesVersion: rules.version, rulesHash, committedAt: timestamp });
      return { facilityReady: true, offlineReady: true, catalogVersion: catalog.version, rulesVersion: rules.version, facilityCityId: catalog.starterCityId };
    },
  });
}

function facilityCommand<P extends { [key: string]: string | number }>(db: Firestore, auth: { uid: string } | undefined, data: unknown,
  name: string, validate: (payload: unknown) => P,
  apply: (tx: Transaction, state: CompanyState, facility: ReadyFacility, payload: P) => Promise<Json>) {
  const attempts = new WeakMap<Transaction, { state: CompanyState; facility: ReadyFacility }>();
  return executeCommand(db, auth, data, {
    name, validate,
    async resolveCompany(tx, uid) {
      const state = await readFoundation(tx, db, uid);
      if (!state.economy) throw new CommandError("FACILITY_NOT_READY");
      const facility = await readFacility(tx, db, state);
      if (!facility.ready) throw new CommandError("FACILITY_NOT_READY");
      attempts.set(tx, { state, facility });
      return state.companyId;
    },
    async apply(tx, _uid, payload) {
      const { state, facility } = attempts.get(tx)!;
      return apply(tx, state, facility, payload);
    },
  });
}

export function placeStructureCommand(db: Firestore, auth: { uid: string } | undefined, data: unknown, clock: ServerClock = serverClock) {
  return facilityCommand(db, auth, data, "placeStructure", placePayload, async (tx, state, facility, intent) => {
    const economy = state.economy!, seq = facility.facility.placementSeq + 1;
    const structureId = structureIdFor(state.companyId, intent.structureType, intent.ordinal, seq);
    const sourceId = `facility_build_${structureId}`;
    // Uniqueness read must precede the trusted clock and every write.
    await assertSourceUnused(tx, state, sourceId);
    const now = clockTime(clock);
    const check = checkPlacement(facility.catalog, facility.facility, intent, economy.level, economy.balance, now);
    if (check.code !== null) throw new CommandError(check.code);
    const finishMs = now + check.tier.durationMs;
    if (finishMs > MAX_TIME_MS) invalid();
    const spending = planEconomyMutation(tx, state, economy.config, sourceId, -check.tier.price, 0, "facility_construction");
    const structure: Structure = { structureId, placementSeq: seq, type: intent.structureType, ordinal: intent.ordinal, status: "under_construction", price: check.tier.price, durationMs: check.tier.durationMs,
      placedAt: Timestamp.fromMillis(now), finishAt: Timestamp.fromMillis(finishMs), completedAt: null, xpClaimed: false, sourceId };
    writeStructures(tx, facility, [...materialize(facility.facility.structures, now), structure], seq);
    const paid = spending.apply();
    return { structureId, structureType: intent.structureType, ordinal: intent.ordinal, slot: check.slot, rect: check.rect, status: "under_construction",
      placedAt: iso(now), finishAt: iso(finishMs), price: String(check.tier.price), currency: paid.currency, scale: paid.scale,
      balance: paid.balance, operationId: paid.operationId };
  });
}

/** Rewarded-ad verification seam (days 7–8). prepare() runs in the read phase of the same transaction and must
 * only accept a single-use reward record written by the server from the ad network's server-side verification
 * callback; a client flag alone is never enough. The returned consume() runs in the write phase.
 */
export type AdRewardPlacement = "facility_cancel_refund";
export interface AdRewardVerifier {
  prepare(tx: Transaction, db: Firestore, request: { companyId: string; adRewardId: string; placement: AdRewardPlacement; subjectId: string; nowMs: number }):
    Promise<{ consume(): void }>;
}
/** Current verifier: SSV is not implemented, so every ad claim is rejected with a stable code. */
export const unavailableAdVerifier: AdRewardVerifier = {
  async prepare() { throw new CommandError("AD_VERIFICATION_UNAVAILABLE"); },
};
export function adCancelCounterRef(state: CompanyState) { return state.companyRef.collection("facility").doc("adCancelRefunds"); }
/** Strict daily counter; a different server UTC day counts as 0. */
export function adCancelUsedToday(data: DocumentData | undefined, companyId: string, nowMs: number): number {
  if (data === undefined) return 0;
  exact(data, "schemaVersion,companyId,day,count,updatedAt");
  if (data.schemaVersion !== 1 || data.companyId !== companyId || typeof data.day !== "string" || !/^\d{4}-\d{2}-\d{2}$/.test(data.day) ||
      !(data.updatedAt instanceof Timestamp)) invalid();
  const count = safe(data.count, 100);
  return data.day === utcDay(nowMs) ? count : 0;
}

export function cancelConstructionCommand(db: Firestore, auth: { uid: string } | undefined, data: unknown, clock: ServerClock = serverClock,
  adVerifier: AdRewardVerifier = unavailableAdVerifier) {
  return facilityCommand(db, auth, data, "cancelConstruction", cancelPayload, async (tx, state, facility, payload) => {
    const { structureId } = payload, adRewardId = payload.adRewardId;
    const target = facility.facility.structures.find(s => s.structureId === structureId);
    if (!target || target.status !== "under_construction") throw new CommandError("CONSTRUCTION_NOT_ACTIVE");
    const { catalog } = facility, ad = adRewardId !== undefined;
    const refundBps = ad ? catalog.adCancelRefund.refundBps : catalog.cancelRefundBps;
    const refund = cancelRefund(target.price, refundBps);
    const plan = await prepareSourceMutation(tx, state, `facility_cancel_${structureId}`, refund, 0,
      ad ? "facility_construction_refund_ad" : "facility_construction_refund");
    const counterRef = adCancelCounterRef(state);
    // Trusted clock after the uniqueness reads; the daily counter key depends on it.
    const now = clockTime(clock);
    if (isEffectivelyCompleted(target, now)) throw new CommandError("CONSTRUCTION_NOT_ACTIVE");
    let used = 0, consume: (() => void) | null = null;
    if (ad) {
      used = adCancelUsedToday((await tx.get(counterRef)).data(), state.companyId, now);
      if (used >= catalog.adCancelRefund.dailyLimit) throw new CommandError("AD_REFUND_LIMIT_REACHED");
      consume = (await adVerifier.prepare(tx, db, { companyId: state.companyId, adRewardId, placement: "facility_cancel_refund",
        subjectId: structureId, nowMs: now })).consume;
    }
    // Write phase: no further reads.
    const remaining = materialize(facility.facility.structures.filter(s => s.structureId !== structureId), now);
    writeStructures(tx, facility, remaining, facility.facility.placementSeq);
    if (consume) {
      consume();
      tx.set(counterRef, { schemaVersion: 1, companyId: state.companyId, day: utcDay(now), count: used + 1, updatedAt: FieldValue.serverTimestamp() });
    }
    const paid = plan.apply();
    return { structureId, status: "cancelled", refund: String(refund), refundBps, adRefund: ad,
      adRefundsRemainingToday: ad ? catalog.adCancelRefund.dailyLimit - used - 1 : null,
      currency: paid.currency, scale: paid.scale, balance: paid.balance, operationId: paid.operationId };
  });
}

export function claimStructureCompletionCommand(db: Firestore, auth: { uid: string } | undefined, data: unknown, clock: ServerClock = serverClock) {
  return facilityCommand(db, auth, data, "claimStructureCompletion", structureIdPayload, async (tx, state, facility, { structureId }) => {
    const target = facility.facility.structures.find(s => s.structureId === structureId);
    if (!target) invalid();
    const xp = structureDef(facility.catalog, target.type).tiers[target.ordinal - 1]!.xp;
    const source = `facility_complete_${structureId}`;
    const plan = await prepareSourceMutation(tx, state, source, 0, xp, "facility_completion");
    const score = await prepareCompanyScore(tx, state, source);
    // The claim starts the structure's effect (§0.9), so the offline window is frozen with the pre-claim structures first.
    const offline = await readOffline(tx, db, state, readOfflineStaff, facility);
    if (!offline.ready) invalid();
    const now = clockTime(clock);
    if (!isEffectivelyCompleted(target, now)) throw new CommandError("CONSTRUCTION_NOT_FINISHED");
    if (target.xpClaimed) invalid();
    // DAILY_QUESTS_CONTRACT §4: a claimed completion is build progress. Read before any write.
    const quests = await prepareDailyQuestProgress(tx, db, state, now);
    // Write phase: no further reads.
    writeOfflineRebase(tx, offline, now);
    const structures = materialize(facility.facility.structures, now).map(s => s.structureId === structureId ? { ...s, xpClaimed: true } : s);
    writeStructures(tx, facility, structures, facility.facility.placementSeq);
    const paid = plan.apply();
    // COMPANY_SCORE_CONTRACT §1.3: facility value = pinned LGC prices of every completed and claimed structure.
    const facilityValue = structures.filter(s => s.xpClaimed).reduce((sum, s) => sum + s.price, 0);
    const companyScore = score.apply({ reason: "facility", nowMs: now, level: paid.level, facilityValue });
    quests.apply({ kind: "build" });
    return { structureId, status: "completed", completedAt: target.finishAt.toDate().toISOString(), xp, level: paid.level,
      operationId: paid.operationId, companyScore };
  });
}

export function facilityDto(catalog: FacilityCatalog, facility: FacilityState, level: number, nowMs: number, adCancelUsed: number,
  adVerification: "available" | "unavailable" = "unavailable") {
  const active = activeConstruction(facility.structures, nowMs);
  const { refundBps, dailyLimit } = catalog.adCancelRefund;
  const structures = facility.structures.map(s => {
    const done = isEffectivelyCompleted(s, nowMs), { slot, rect } = structureSlot(catalog, s.type, s.ordinal);
    return { structureId: s.structureId, structureType: s.type, ordinal: s.ordinal, slot, ...rect,
      status: done ? "completed" : "under_construction", placedAt: s.placedAt.toDate().toISOString(), finishAt: s.finishAt.toDate().toISOString(),
      completedAt: done ? s.finishAt.toDate().toISOString() : null, xpClaimable: done && !s.xpClaimed };
  });
  const slotState = (slot: number | null) => structures.find(s => s.slot === slot)?.status ?? "empty";
  return {
    catalogVersion: catalog.version, plotId: catalog.plotId, grid: catalog.grid, cellMeters: catalog.cellMeters, facilityCityId: facility.facilityCityId,
    building: catalog.building, dockFace: catalog.dockFace, gate: catalog.gate,
    dockSlots: catalog.dockSlots.map(d => ({ ...d, state: d.fixed ? "fixed" : slotState(d.slot) })),
    coldRoomSlot: { ...catalog.coldRoomSlot, state: structures.find(s => s.structureType === "cold_room")?.status ?? "empty" },
    closedZones: catalog.closedZones,
    structures,
    construction: active ? { structureId: active.structureId, finishAt: active.finishAt.toDate().toISOString(),
      remainingMs: active.finishAt.toMillis() - nowMs } : null,
    capacity: facilityCapacity(catalog, facility.structures),
    nextBuilds: nextBuilds(catalog, facility.structures, level),
    cancelRefundBps: catalog.cancelRefundBps,
    cancelRefund: { refundBps: catalog.cancelRefundBps, ad: { refundBps, dailyLimit, usedToday: adCancelUsed,
      remainingToday: Math.max(0, dailyLimit - adCancelUsed), verification: adVerification } },
    speedUp: { altin: "deferred", rewardedAd: "deferred" },
  };
}

/** Read-only: never creates, repairs, materializes or writes a receipt. */
export async function readMyFacilityState(db: Firestore, auth: { uid: string } | undefined, data: unknown, clock: ServerClock = serverClock) {
  assertLocalEnvironment(process.env, true);
  const uid = requireUid(auth); validateIdentityRequest(data);
  try {
    return await db.runTransaction(async tx => {
      const state = await readFoundation(tx, db, uid);
      if (!state.economy) return { protocolVersion: 1, serverTime: iso(clockTime(clock)),
        result: { hasCompany: !!state.companyData, economyReady: false, facilityReady: false } };
      const facility = await readFacility(tx, db, state);
      const counter = facility.ready ? (await tx.get(adCancelCounterRef(state))).data() : undefined;
      // Ş3 (CITY_UNLOCK_CONTRACT §6a): the facility moved to the HQ; the shown city is the HQ's (old id form for a start city).
      const cities = facility.ready ? await readCityState(tx, state) : null;
      const now = clockTime(clock), { currency, scale } = state.economy.config;
      return { protocolVersion: 1, serverTime: iso(now), result: facility.ready
        ? { hasCompany: true, economyReady: true, facilityReady: true, ...facilityDto(facility.catalog, facility.facility, state.economy.level, now,
          adCancelUsedToday(counter, state.companyId, now)),
          facilityCityId: warehouseInputs(facility, cities?.headquartersCityId ?? null).facilityCityId, currency, scale }
        : { hasCompany: true, economyReady: true, facilityReady: false, currency, scale } };
    }, { readOnly: true });
  } catch (error) {
    if (error instanceof CommandError) throw error;
    throw unexpectedReadError(error, "getMyFacilityState");
  }
}
