import { createHash } from "node:crypto";
import { DocumentData } from "firebase-admin/firestore";
import { CommandError } from "./commands";
import { exact, invalid, safe } from "./economyModel";
import { DAY_OFFSET_MS, dayWindow } from "./dailyQuestsModel";
import { digest } from "./logisticsModel";

/** FACILITY_MOMENTS_CONTRACT facility_moments_v2 pure model. Deterministic: no Firestore, clock or randomness.
 * Moments are never stored: one sha256 roll per 20-minute bucket of trusted server time and company id.
 */
export const FACILITY_MOMENT_POLICY = "facility_moments_v2";
export const MOMENT_TYPES = ["pallet_tipped", "truck_at_gate", "staff_break", "door_stuck", "forklift_fault"] as const;
export type MomentType = typeof MOMENT_TYPES[number];
export type AnchorKind = "ramp" | "gate" | "staff";

/** §2: code constants; any change needs a new policy id. Amounts are LGC minor units (scale 2). */
export const FACILITY_MOMENT_RULES = Object.freeze({
  policy: FACILITY_MOMENT_POLICY, bucketMs: 1200000, activeMs: 1800000, maxActive: 3, dailyLimit: 6, dayOffsetMs: DAY_OFFSET_MS,
  currency: "LGC", scale: 2,
  types: Object.freeze([
    Object.freeze({ type: "pallet_tipped" as MomentType, anchor: "ramp" as AnchorKind, rewardMinor: 15000, rewardXp: 5 }),
    Object.freeze({ type: "truck_at_gate" as MomentType, anchor: "gate" as AnchorKind, rewardMinor: 10000, rewardXp: 3 }),
    Object.freeze({ type: "staff_break" as MomentType, anchor: "staff" as AnchorKind, rewardMinor: 10000, rewardXp: 3 }),
    Object.freeze({ type: "door_stuck" as MomentType, anchor: "ramp" as AnchorKind, rewardMinor: 15000, rewardXp: 5 }),
    Object.freeze({ type: "forklift_fault" as MomentType, anchor: "ramp" as AnchorKind, rewardMinor: 15000, rewardXp: 5 }),
  ]),
});
export function facilityMomentRulesHash(): string { return digest(FACILITY_MOMENT_RULES); }

const MINUTE_MS = 60000;
const START_MINUTES = FACILITY_MOMENT_RULES.bucketMs / MINUTE_MS;

/** §2.1 inputs, read from existing server state: claimed ramps (facilityCapacity.loadingDocks), forklift operators and all
 * employees of the staff roster. */
export type MomentFacility = { loadingDocks: number; forkliftOperators: number; staff: number };
export type FacilityMoment = {
  momentId: string; bucket: number; type: MomentType; anchor: { kind: AnchorKind; index: number };
  startsAt: number; endsAt: number; rewardMinor: number; rewardXp: number;
};

function eligible(type: MomentType, f: MomentFacility): boolean {
  if (type === "pallet_tipped" || type === "forklift_fault") return f.loadingDocks >= 1 && f.forkliftOperators >= 1;
  if (type === "door_stuck") return f.loadingDocks >= 1;
  if (type === "staff_break") return f.staff >= 1;
  return true;
}

function words(companyId: string, key: string): Buffer {
  return createHash("sha256").update(`${FACILITY_MOMENT_POLICY}|${companyId}|${key}`).digest();
}

/** §2.2: the n types in the company's own order for one block of n buckets (Fisher-Yates over sha256 words). */
function shuffled(companyId: string, n: number, block: number): number[] {
  const h = words(companyId, `types|${n}|${block}`), order = Array.from({ length: n }, (_, i) => i);
  for (let i = n - 1; i > 0; i--) {
    const j = h.readUInt32BE((n - 1 - i) * 4) % (i + 1), at = order[i]!;
    order[i] = order[j]!; order[j] = at;
  }
  return order;
}

/** §2.2: which of the n eligible types bucket b gets. Up to three moments are active at once, and with three or more eligible
 * types they are always different ones: fewer than five types come round in the company's one fixed order; five come in blocks
 * of five, each block its own order, whose first two places keep clear of the last two of the block before. */
function typeIndex(companyId: string, n: number, bucket: number): number {
  if (n < 5) return shuffled(companyId, n, 0)[bucket % n]!;
  const block = Math.floor(bucket / n), order = shuffled(companyId, n, block);
  if (block > 0) {
    const [older, last] = shuffled(companyId, n, block - 1).slice(-2) as [number, number];
    // The last two places never move, so the block before is read as it was shuffled.
    const head = order.slice(0, n - 2);
    const first = head.find(t => t !== older && t !== last)!;
    const rest = head.filter(t => t !== first), second = rest.find(t => t !== last)!;
    order.splice(0, n - 2, first, second, ...rest.filter(t => t !== second));
  }
  return order[bucket % n]!;
}

/** §2.2: the moment of bucket b under the facility's current state. truck_at_gate is always eligible, so every bucket has one. */
export function momentInBucket(companyId: string, facility: MomentFacility, bucket: number): FacilityMoment {
  safe(bucket); safe(facility.loadingDocks); safe(facility.forkliftOperators); safe(facility.staff);
  const h = words(companyId, String(bucket));
  const types = FACILITY_MOMENT_RULES.types.filter(t => eligible(t.type, facility));
  const rule = types[typeIndex(companyId, types.length, bucket)]!;
  const startsAt = bucket * FACILITY_MOMENT_RULES.bucketMs + (h.readUInt32BE(4) % START_MINUTES) * MINUTE_MS;
  const count = rule.anchor === "ramp" ? facility.loadingDocks : rule.anchor === "staff" ? facility.staff : 1;
  return { momentId: `fm-${bucket}`, bucket, type: rule.type, anchor: { kind: rule.anchor, index: h.readUInt32BE(8) % count },
    startsAt, endsAt: startsAt + FACILITY_MOMENT_RULES.activeMs, rewardMinor: rule.rewardMinor, rewardXp: rule.rewardXp };
}

function isActive(m: FacilityMoment, nowMs: number): boolean { return m.startsAt <= nowMs && nowMs < m.endsAt; }

/** §2.2: moments active at nowMs (buckets b, b−1, b−2; at most 3), ordered by startsAt, then momentId. */
export function momentsAt(companyId: string, facility: MomentFacility, nowMs: number): FacilityMoment[] {
  const b = Math.floor(safe(nowMs) / FACILITY_MOMENT_RULES.bucketMs), out: FacilityMoment[] = [];
  for (let i = FACILITY_MOMENT_RULES.maxActive - 1; i >= 0; i--) {
    if (b - i < 0) continue;
    const m = momentInBucket(companyId, facility, b - i);
    if (isActive(m, nowMs)) out.push(m);
  }
  return out.sort((x, y) => x.startsAt - y.startsAt || (x.momentId < y.momentId ? -1 : x.momentId > y.momentId ? 1 : 0));
}

/** §4 step 3: the moment with this id if it is active at nowMs under the current state, else null. */
export function momentById(companyId: string, facility: MomentFacility, momentId: string, nowMs: number): FacilityMoment | null {
  const bucket = Number(momentId.slice(3));
  if (!/^fm-[0-9]{1,15}$/.test(momentId) || !Number.isSafeInteger(bucket * FACILITY_MOMENT_RULES.bucketMs + FACILITY_MOMENT_RULES.activeMs * 2)) return null;
  const m = momentInBucket(companyId, facility, bucket);
  return isActive(m, nowMs) ? m : null;
}

/** §2: the Turkish day (boundary 21:00:00.000Z), same dayKey as DAILY_QUESTS_CONTRACT §2. */
export function momentDayKey(nowMs: number): string { return dayWindow(nowMs).dayKey; }

export type MomentDay = { resolvedIds: string[]; count: number };
/** §5: strict counter document; count = resolvedIds.length <= dailyLimit, else FAILED_PRECONDITION (fail-closed). */
export function validateMomentDay(raw: DocumentData | undefined): MomentDay {
  if (raw === undefined) return { resolvedIds: [], count: 0 };
  exact(raw, "schemaVersion,resolvedIds,count");
  if (raw.schemaVersion !== 1 || !Array.isArray(raw.resolvedIds)) invalid();
  const count = safe(raw.count, FACILITY_MOMENT_RULES.dailyLimit), ids = raw.resolvedIds as unknown[];
  if (ids.length !== count || new Set(ids).size !== count || !ids.every(id => typeof id === "string" && /^fm-[0-9]{1,15}$/.test(id))) invalid();
  return { resolvedIds: [...ids] as string[], count };
}

/** §3: active moments minus the ones already paid; none once today's count reached the limit. */
export function visibleMoments(active: FacilityMoment[], resolved: ReadonlySet<string>, resolvedToday: number): FacilityMoment[] {
  if (resolvedToday >= FACILITY_MOMENT_RULES.dailyLimit) return [];
  return active.filter(m => !resolved.has(m.momentId));
}

export function momentDto(m: FacilityMoment) {
  return { momentId: m.momentId, type: m.type, anchor: { kind: m.anchor.kind, index: m.anchor.index }, startsAt: new Date(m.startsAt).toISOString(),
    endsAt: new Date(m.endsAt).toISOString(), rewardMinor: String(m.rewardMinor), rewardXp: m.rewardXp,
    currency: FACILITY_MOMENT_RULES.currency, scale: FACILITY_MOMENT_RULES.scale };
}

/** §4 payload: exactly {momentId}. */
export function momentPayload(payload: unknown): { momentId: string } {
  const p = payload as DocumentData;
  if (typeof p !== "object" || p === null || Array.isArray(p) || Object.keys(p).join(",") !== "momentId" ||
      typeof p.momentId !== "string" || !/^fm-[0-9]{1,15}$/.test(p.momentId)) throw new CommandError("INVALID_ARGUMENT");
  return { momentId: p.momentId };
}

/** §4 step 5: the reward source, shared by the claim and ledger ids. */
export function momentSource(momentId: string): string { return `moment_${momentId}`; }
