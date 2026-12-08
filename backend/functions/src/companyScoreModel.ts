import { DocumentData, Timestamp } from "firebase-admin/firestore";
import { exact, invalid, safe, versionId } from "./economyModel";
import { digest } from "./logisticsModel";

/** COMPANY_SCORE_CONTRACT §1. Integer-only, pure. Any change to SCORE_RULES is a new scoreVersion (the hash is pinned
 * in every score document). Numbers are CANDIDATE.
 * scoreVersion 2 (10 December owner decision): level weighs less, delivery is the main source.
 */
export const SCORE_VERSION = 2;
export const SCORE_RULES = {
  scoreVersion: SCORE_VERSION,
  delivery: { base: 25, maxPerDelivery: 2500, cap: 150000 },
  cargoBps: { general: 10000, electronics: 12000, cold: 13000, heavy: 15000 },
  cargoCapabilities: { electronics: ["electronics"], heavy: ["heavy", "heavy_haul"] },
  statusBps: { onTime: 10000, late: 6000 },
  progression: { linear: 100, sqrt: 50, cap: 6000 },
  assets: { sqrt: 8, cap: 24000 },
  finance: { sqrt: 7, softCapMajor: 80000, overflowSqrt: 2, cap: 8000 },
  week: { offsetMs: 3 * 3600000 },
} as const;
export const SCORE_RULES_HASH = digest(SCORE_RULES);
export const SCORE_REASONS = ["delivery", "facility", "fleet"] as const;
export type ScoreReason = typeof SCORE_REASONS[number];

function isqrtBig(v: bigint): bigint {
  if (v < 2n) return v;
  let x = v, y = (x + 1n) / 2n;
  while (y < x) { x = y; y = (x + v / x) / 2n; }
  return x;
}
/** floor(sqrt(n)) for a non-negative safe integer, exact (BigInt Newton). */
export function isqrt(n: number): number { return Number(isqrtBig(BigInt(safe(n)))); }
/** floor(1000 × sqrt(n)), exact. */
export function sqrtMilli(n: number): number { return Number(isqrtBig(BigInt(safe(n)) * 1_000_000n)); }

export type CargoClass = keyof typeof SCORE_RULES.cargoBps;
/** Highest matching difficulty: cold chain, electronics or heavy capability, else general. */
export function cargoClass(coldChain: boolean, capability: string): CargoClass {
  const r = SCORE_RULES, classes: CargoClass[] = ["general"];
  if (coldChain) classes.push("cold");
  if ((r.cargoCapabilities.electronics as readonly string[]).includes(capability)) classes.push("electronics");
  if ((r.cargoCapabilities.heavy as readonly string[]).includes(capability)) classes.push("heavy");
  return classes.reduce((a, b) => (r.cargoBps[b] > r.cargoBps[a] ? b : a));
}
/** Per-delivery points: 25 × sqrt(distance) × cargo × status, at most 2500. */
export function deliveryPoints(distanceKm: number, coldChain: boolean, capability: string, onTime = true): number {
  const r = SCORE_RULES, cargo = r.cargoBps[cargoClass(coldChain, capability)];
  const status = onTime ? r.statusBps.onTime : r.statusBps.late;
  const raw = BigInt(r.delivery.base) * BigInt(sqrtMilli(Math.min(safe(distanceKm), 1_000_000))) * BigInt(cargo) * BigInt(status) / (1000n * 10000n * 10000n);
  return Math.min(r.delivery.maxPerDelivery, Number(raw));
}
export function progressionPoints(level: number): number {
  const r = SCORE_RULES.progression, l = Math.max(0, safe(level, 100000) - 1);
  return Math.min(r.cap, r.linear * l + Math.floor(r.sqrt * sqrtMilli(l) / 1000));
}
function major(minor: number, scale: number): number { return Math.floor(safe(minor) / 10 ** safe(scale, 6)); }
export function assetPoints(valueMinor: number, scale: number): number {
  return Math.floor(SCORE_RULES.assets.sqrt * sqrtMilli(major(valueMinor, scale)) / 1000);
}
export function cashCurve(valueMajor: number): number {
  const r = SCORE_RULES.finance, m = safe(valueMajor);
  return Math.floor(r.sqrt * sqrtMilli(Math.min(m, r.softCapMajor)) / 1000) +
    Math.floor(r.overflowSqrt * sqrtMilli(Math.max(0, m - r.softCapMajor)) / 1000);
}

export type ScoreInputs = { deliveryPoints: number; deliveries: number; level: number; facilityValue: number; fleetValue: number; peakNetWorth: number };
export type ScoreComponents = { delivery: number; progression: number; assets: number; finance: number; reputation: number; penalty: number };
/** Economy facts the formula needs: money scale and the starting balance (finance baseline). */
export type ScoreEconomy = { scale: number; startingBalance: number };

export function initialInputs(economy: ScoreEconomy): ScoreInputs {
  return { deliveryPoints: 0, deliveries: 0, level: 1, facilityValue: 0, fleetValue: 0, peakNetWorth: economy.startingBalance };
}
export function components(i: ScoreInputs, economy: ScoreEconomy): ScoreComponents {
  const r = SCORE_RULES;
  return {
    delivery: Math.min(r.delivery.cap, i.deliveryPoints),
    progression: progressionPoints(i.level),
    assets: Math.min(r.assets.cap, assetPoints(i.facilityValue, economy.scale) + assetPoints(i.fleetValue, economy.scale)),
    finance: Math.min(r.finance.cap, Math.max(0, cashCurve(major(i.peakNetWorth, economy.scale)) - cashCurve(major(economy.startingBalance, economy.scale)))),
    reputation: 0, penalty: 0,
  };
}
export function totalOf(c: ScoreComponents): number {
  return Math.max(0, c.delivery + c.progression + c.assets + c.finance + c.reputation - c.penalty);
}

/** Monday 00:00 UTC+3 week; key is the ISO-8601 week of the shifted instant ("2026-W50"). */
export function scoreWeek(nowMs: number) {
  const offset = SCORE_RULES.week.offsetMs, local = new Date(safe(nowMs) + offset);
  const dayIndex = (local.getUTCDay() + 6) % 7; // Monday = 0
  const mondayLocal = Date.UTC(local.getUTCFullYear(), local.getUTCMonth(), local.getUTCDate() - dayIndex);
  const startsAt = mondayLocal - offset, endsAt = startsAt + 7 * 86400000;
  // ISO week-year: the year of this week's Thursday.
  const thursday = new Date(mondayLocal + 3 * 86400000), year = thursday.getUTCFullYear();
  const week = Math.floor((thursday.getTime() - Date.UTC(year, 0, 1)) / (7 * 86400000)) + 1;
  return { weekKey: `${year}-W${String(week).padStart(2, "0")}`, startsAt, endsAt };
}

/** One score event: what the triggering command adds. Fields not given keep their previous value. */
export type ScoreEvent = { reason: ScoreReason; nowMs: number; level: number; deliveryPoints?: number;
  facilityValue?: number; fleetValueDelta?: number; netWorth?: number };
export type ScoreState = { inputs: ScoreInputs; components: ScoreComponents; total: number; weekKey: string | null; weekly: number; weekEvents: number; events: number };

export function emptyScore(economy: ScoreEconomy): ScoreState {
  const inputs = initialInputs(economy), c = components(inputs, economy);
  return { inputs, components: c, total: totalOf(c), weekKey: null, weekly: 0, weekEvents: 0, events: 0 };
}
function safeSigned(n: number): number { if (!Number.isSafeInteger(n)) invalid(); return Math.max(0, n); }
/** Pure transition. Every input is monotonic, so the total never decreases (delta ≥ 0). */
export function applyScoreEvent(prev: ScoreState, e: ScoreEvent, economy: ScoreEconomy) {
  const i = prev.inputs, gained = e.reason === "delivery" ? safe(e.deliveryPoints ?? 0) : 0;
  const inputs: ScoreInputs = {
    deliveryPoints: safe(i.deliveryPoints + gained),
    deliveries: safe(i.deliveries + (e.reason === "delivery" ? 1 : 0)),
    level: Math.max(i.level, safe(e.level)),
    facilityValue: Math.max(i.facilityValue, safe(e.facilityValue ?? 0)),
    fleetValue: safe(i.fleetValue + safe(e.fleetValueDelta ?? 0)),
    peakNetWorth: e.netWorth === undefined ? i.peakNetWorth : Math.max(i.peakNetWorth, safeSigned(e.netWorth)),
  };
  const c = components(inputs, economy), total = totalOf(c), delta = total - prev.total;
  if (delta < 0) invalid();
  const week = scoreWeek(e.nowMs), same = prev.weekKey === week.weekKey;
  const weekly = (same ? prev.weekly : 0) + delta, weekEvents = (same ? prev.weekEvents : 0) + 1;
  return { next: { inputs, components: c, total, weekKey: week.weekKey, weekly, weekEvents, events: prev.events + 1 } as ScoreState,
    delta, deliveryPoints: c.delivery - prev.components.delivery, week };
}

const INPUT_KEYS = "deliveryPoints,deliveries,level,facilityValue,fleetValue,peakNetWorth";
const COMPONENT_KEYS = "delivery,progression,assets,finance,reputation,penalty";
export const SCORE_DOC_KEYS = "schemaVersion,companyId,scoreVersion,rulesHash,inputs,components,total,weekKey,weekly,weekEvents,events,updatedAt";
/** Strict stored score; components and total are re-derived from the inputs. Missing document = empty score. */
export function validateScoreDoc(raw: DocumentData | undefined, companyId: string, economy: ScoreEconomy): ScoreState {
  if (raw === undefined) return emptyScore(economy);
  exact(raw, SCORE_DOC_KEYS); exact(raw.inputs, INPUT_KEYS); exact(raw.components, COMPONENT_KEYS);
  if (raw.schemaVersion !== 1 || raw.companyId !== companyId || raw.scoreVersion !== SCORE_VERSION || raw.rulesHash !== SCORE_RULES_HASH ||
      !(raw.updatedAt instanceof Timestamp) || typeof raw.weekKey !== "string" || !/^\d{4}-W\d{2}$/.test(raw.weekKey)) invalid();
  const inputs: ScoreInputs = { deliveryPoints: safe(raw.inputs.deliveryPoints), deliveries: safe(raw.inputs.deliveries),
    level: safe(raw.inputs.level, 100000), facilityValue: safe(raw.inputs.facilityValue), fleetValue: safe(raw.inputs.fleetValue),
    peakNetWorth: safe(raw.inputs.peakNetWorth) };
  if (inputs.level < 1 || inputs.peakNetWorth < economy.startingBalance) invalid();
  const c = components(inputs, economy), total = totalOf(c);
  if (digest(c) !== digest(raw.components) || raw.total !== total || safe(raw.weekly, total) < 0 || safe(raw.weekEvents, raw.events) < 1 || safe(raw.events) < 1) invalid();
  return { inputs, components: c, total, weekKey: versionId(raw.weekKey), weekly: raw.weekly, weekEvents: raw.weekEvents, events: raw.events };
}
/** Read DTO (COMPANY_SCORE_CONTRACT §5.3). A stored week other than the current one reads as weekly 0. */
export function scoreDto(s: ScoreState, nowMs: number) {
  const week = scoreWeek(nowMs);
  return { scoreVersion: SCORE_VERSION, total: s.total, weekly: s.weekKey === week.weekKey ? s.weekly : 0, weekKey: week.weekKey,
    weekStartsAt: new Date(week.startsAt).toISOString(), weekEndsAt: new Date(week.endsAt).toISOString(),
    components: { ...s.components }, deliveries: s.inputs.deliveries, leaderboard: "deferred_v2_1" };
}
