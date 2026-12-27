import { DocumentData, Timestamp } from "firebase-admin/firestore";
import { CommandError } from "./commands";
import { configHash, EconomyConfig, exact, invalid, safe, versionId } from "./economyModel";
import { digest } from "./logisticsModel";
import { FacilityCatalog, facilityCatalogHash, fixedRampCount, MAX_DURATION_MS, StructureType, structureDef } from "./facilityModel";
import { catalogApproval } from "./runtimeEnvironment";

/** OFFLINE_EARNINGS_CONTRACT v2.0 pure model. Deterministic: no Firestore, clock or randomness. */
export const HOUR_MS = 3600000;
export const OFFLINE_POLICY = "offline_facility_v1";

export function validateOfflineRules(data: DocumentData | undefined, version: string, economy: EconomyConfig, facility: FacilityCatalog) {
  exact(data, "schemaVersion,version,approval,economyVersion,economyHash,facilityCatalogVersion,facilityCatalogHash," +
    "staffCatalogVersion,staffCatalogHash,policy,baseArrivalPerHour,arrivalPerQueueSlot,baseFeePerLoad,baseCapMs,managerCapBonusMs,premiumCapBonusMs,minClaimWindowMs,maxClaimMinor");
  if (data.schemaVersion !== 1 || data.version !== versionId(version) || data.approval !== catalogApproval() ||
      data.economyVersion !== economy.version || data.economyHash !== configHash(economy) ||
      data.facilityCatalogVersion !== facility.version || data.facilityCatalogHash !== facilityCatalogHash(facility) ||
      data.policy !== OFFLINE_POLICY) invalid();
  // STAFF catalog is Day 5–6. Until it exists the pin is null and every headcount is 0 (production 0).
  if (data.staffCatalogVersion === null) { if (data.staffCatalogHash !== null) invalid(); }
  else if (versionId(data.staffCatalogVersion) && (typeof data.staffCatalogHash !== "string" || !/^[a-f0-9]{64}$/.test(data.staffCatalogHash))) invalid();
  const baseCapMs = safe(data.baseCapMs, MAX_DURATION_MS);
  if (baseCapMs < 1 || data.premiumCapBonusMs !== 0) invalid();
  return { schemaVersion: 1, version, approval: catalogApproval(), economyVersion: economy.version, economyHash: configHash(economy),
    facilityCatalogVersion: facility.version, facilityCatalogHash: facilityCatalogHash(facility),
    staffCatalogVersion: data.staffCatalogVersion as string | null, staffCatalogHash: data.staffCatalogHash as string | null, policy: OFFLINE_POLICY,
    baseArrivalPerHour: safe(data.baseArrivalPerHour, 1000000), arrivalPerQueueSlot: safe(data.arrivalPerQueueSlot, 1000000), baseFeePerLoad: safe(data.baseFeePerLoad, economy.maxBalance), baseCapMs,
    managerCapBonusMs: safe(data.managerCapBonusMs, MAX_DURATION_MS), premiumCapBonusMs: 0,
    minClaimWindowMs: safe(data.minClaimWindowMs, baseCapMs), maxClaimMinor: positive(data.maxClaimMinor, economy.maxBalance) };
}
function positive(value: unknown, max: number): number { const n = safe(value, max); if (n < 1) invalid(); return n; }
export type OfflineRules = ReturnType<typeof validateOfflineRules>;

/** Aggregated facility staff (STAFF_CONTRACT §5), built from the pinned STAFF catalog by staffModel.staffCapacity.
 * forkliftLoadsPerHour holds one entry per forklift operator; only the best min(ramps, operators) count.
 */
export type StaffCapacity = { prepLoadsPerHour: number; forkliftLoadsPerHour: number[]; salaryPerHour: number; capBonus: boolean };
export const NO_STAFF: StaffCapacity = { prepLoadsPerHour: 0, forkliftLoadsPerHour: [], salaryPerHour: 0, capBonus: false };
export const MAX_STAFF_ENTRIES = 10000;
/** Sum of the best `ramps` operators (one operator per ramp/forklift). */
export function rampLoadsPerHour(forkliftLoadsPerHour: readonly number[], ramps: number): { loadsPerHour: number; activeForklifts: number } {
  const sorted = [...forkliftLoadsPerHour].sort((a, b) => b - a), active = Math.min(safe(ramps), sorted.length);
  return { loadsPerHour: safe(sorted.slice(0, active).reduce((sum, n) => sum + n, 0)), activeForklifts: active };
}
function validateCapacity(staff: StaffCapacity) {
  safe(staff.prepLoadsPerHour); safe(staff.salaryPerHour);
  if (!Array.isArray(staff.forkliftLoadsPerHour) || staff.forkliftLoadsPerHour.length > MAX_STAFF_ENTRIES || typeof staff.capBonus !== "boolean") invalid();
  staff.forkliftLoadsPerHour.forEach(n => safe(n));
}

export type AccrualInput = {
  rules: OfflineRules; facilityCatalog: FacilityCatalog; staff: StaffCapacity;
  /** Non-cancelled structures, including those still under construction. Effects start at finishAtMs. */
  structures: { type: StructureType; finishAtMs: number }[];
  anchorMs: number; nowMs: number; pendingMinor: number; pendingCreditedMs: number;
};
export type Rate = { loadsPerHour: number; feePerLoad: number; salaryPerHour: number };

/** Hourly rate with the structures effective at atMs (finishAtMs <= atMs). Facility v3: ramps and queue slots
 * start at the fixed ramp count and grow by the extra ramp effects; arrivals scale with queue slots.
 */
export function rateAt(input: Pick<AccrualInput, "rules" | "facilityCatalog" | "staff" | "structures">, atMs: number): Rate {
  const { rules, facilityCatalog: catalog, staff } = input;
  let ramps = fixedRampCount(catalog), queueSlots = fixedRampCount(catalog);
  for (const s of input.structures) {
    if (s.finishAtMs > atMs) continue;
    const e = structureDef(catalog, s.type).effects;
    ramps += e.loadingDocks; queueSlots += e.queueSlots;
  }
  const arrival = safe(rules.baseArrivalPerHour + rules.arrivalPerQueueSlot * queueSlots);
  const rampCap = rampLoadsPerHour(staff.forkliftLoadsPerHour, ramps).loadsPerHour;
  return { loadsPerHour: safe(Math.min(rampCap, staff.prepLoadsPerHour, arrival)), feePerLoad: safe(rules.baseFeePerLoad), salaryPerHour: safe(staff.salaryPerHour) };
}

export function computeOfflineAccrual(input: AccrualInput) {
  const { rules, anchorMs, nowMs } = input;
  for (const n of [anchorMs, nowMs, input.pendingMinor, input.pendingCreditedMs]) safe(n);
  validateCapacity(input.staff);
  if (input.pendingMinor > rules.maxClaimMinor) invalid();
  const capMs = rules.baseCapMs + (input.staff.capBonus ? rules.managerCapBonusMs : 0) + rules.premiumCapBonusMs;
  const remainingCap = Math.max(0, capMs - input.pendingCreditedMs);
  // A server clock that steps backwards credits nothing rather than failing the read.
  const windowEnd = Math.max(anchorMs, Math.min(nowMs, anchorMs + remainingCap));
  const cuts = [...new Set(input.structures.map(s => safe(s.finishAtMs)).filter(t => t > anchorMs && t < windowEnd))].sort((a, b) => a - b);
  const points = [anchorMs, ...cuts, windowEnd];
  const segments: (Rate & { fromMs: number; toMs: number })[] = [];
  let grossNum = 0n, salaryNum = 0n;
  for (let i = 0; i + 1 < points.length; i++) {
    const fromMs = points[i]!, toMs = points[i + 1]!;
    if (toMs <= fromMs) continue;
    const rate = rateAt(input, fromMs), ms = BigInt(toMs - fromMs);
    grossNum += BigInt(rate.loadsPerHour) * BigInt(rate.feePerLoad) * ms;
    salaryNum += BigInt(rate.salaryPerHour) * ms;
    segments.push({ fromMs, toMs, ...rate });
  }
  const H = BigInt(HOUR_MS);
  const grossMinor = toSafe(grossNum / H), salaryMinor = toSafe((salaryNum + H - 1n) / H);
  const windowNetMinor = Math.max(0, grossMinor - salaryMinor);
  const windowMs = windowEnd - anchorMs;
  return {
    capMs, windowStartMs: anchorMs, windowEndMs: windowEnd, windowMs, creditedMs: input.pendingCreditedMs + windowMs,
    cappedMs: Math.max(0, nowMs - windowEnd), capped: nowMs > windowEnd,
    grossMinor, salaryMinor, windowNetMinor, pendingMinor: input.pendingMinor,
    claimableMinor: Math.min(input.pendingMinor + windowNetMinor, rules.maxClaimMinor), segments,
  };
}
function toSafe(value: bigint): number {
  const n = Number(value);
  if (!Number.isSafeInteger(n) || BigInt(n) !== value) invalid();
  return n;
}
export type Accrual = ReturnType<typeof computeOfflineAccrual>;

/** Contract §6 step 6: nothing to pay, or a live window shorter than the anti-spam minimum. */
export function claimNotReady(rules: OfflineRules, accrual: Accrual, nowMs: number): boolean {
  return (accrual.pendingMinor === 0 && nowMs - accrual.windowStartMs < rules.minClaimWindowMs) || accrual.claimableMinor === 0;
}

/** STAFF_CONTRACT §4: a rate-changing command (hire/fire) freezes the old window into pending
 * inside its own transaction before changing headcount. No wallet or ledger write.
 */
export function rebaseOffline(input: AccrualInput) {
  const accrual = computeOfflineAccrual(input);
  return { anchorMs: Math.max(input.anchorMs, input.nowMs), pendingMinor: accrual.claimableMinor, pendingCreditedMs: accrual.creditedMs };
}

export function validateOfflineState(data: DocumentData | undefined, companyId: string, rules: OfflineRules) {
  exact(data, "schemaVersion,companyId,rulesVersion,rulesHash,anchorAt,lastSeenAt,pendingMinor,pendingCreditedMs,claimSeq,createdAt,updatedAt");
  if (data.schemaVersion !== 1 || data.companyId !== companyId || data.rulesVersion !== rules.version || data.rulesHash !== offlineRulesHash(rules) ||
      !(data.anchorAt instanceof Timestamp) || !(data.lastSeenAt instanceof Timestamp) ||
      !(data.createdAt instanceof Timestamp) || !(data.updatedAt instanceof Timestamp) || data.anchorAt.toMillis() < data.lastSeenAt.toMillis()) invalid();
  return { anchorMs: data.anchorAt.toMillis(), lastSeenMs: data.lastSeenAt.toMillis(), pendingMinor: safe(data.pendingMinor, rules.maxClaimMinor),
    pendingCreditedMs: safe(data.pendingCreditedMs), claimSeq: safe(data.claimSeq) };
}
export function offlineRulesHash(rules: OfflineRules): string { return digest(rules); }

export function claimOfflinePayload(payload: unknown): { claimSeq: number } {
  const p = payload as DocumentData;
  if (typeof p !== "object" || p === null || Object.keys(p).join(",") !== "claimSeq" ||
      typeof p.claimSeq !== "number" || !Number.isSafeInteger(p.claimSeq) || p.claimSeq < 0) throw new CommandError("INVALID_ARGUMENT");
  return { claimSeq: p.claimSeq };
}
