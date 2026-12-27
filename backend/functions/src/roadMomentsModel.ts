import { createHash } from "node:crypto";
import { DocumentData } from "firebase-admin/firestore";
import { CommandError } from "./commands";
import { dayWindow } from "./dailyQuestsModel";
import { exact, invalid, safe, versionId } from "./economyModel";
import { digest } from "./logisticsModel";
import type { RoadNetwork } from "./roadNetworkModel";
import { edgeIndexOf } from "./roadNetworkModel";

/**
 * ROAD_MOMENTS_CONTRACT road_moments_v2 pure model: one small thing that happens to one truck on some deliveries, with two answers.
 * Every answer gives something and costs something (time, money or a risk); an unanswered moment changes nothing. startDelivery decides
 * whether and which (from the company's pace document and a hash of the delivery), so it never depends on the client. Amounts are a
 * share of the job's own pay.
 */
export const ROAD_MOMENT_POLICY = "road_moments_v2";
export const ROAD_MOMENT_TYPES = ["stranded_car", "convoy", "flat_tire", "extra_parcel", "shortcut", "rest_stop", "loose_load", "cheap_fuel"] as const;
export type RoadMomentType = typeof ROAD_MOMENT_TYPES[number];
/** payBps: share of the job's pay (negative: a cost). luckPct: chance that extraMs and payBps happen, else those of `otherwise`. */
export type RoadMomentChoice = { choiceId: string; extraMs: number; payBps: number; xp: number; luckPct?: number; otherwise?: { extraMs: number; payBps: number } };

/** Code constants; any change needs a new policy id. */
export const ROAD_MOMENT_RULES = Object.freeze({
  policy: ROAD_MOMENT_POLICY, currency: "LGC", scale: 2, utcOffsetMinutes: 180,
  /** Chance (percent) by the number of deliveries started since the last moment: never two in a row, the fourth always has one. */
  chancePct: [0, 40, 60, 100], dailyLimit: 8, opensAtPct: [15, 40], minWindowMs: 60000, roundMinor: 1000, minPayMinor: 10000,
  /** A kind does not come back before this many others, while another one fits. */
  recentKinds: 3,
  types: [
    { type: "stranded_car", weight: 2, choices: [{ choiceId: "help", extraMs: 30000, payBps: 800, xp: 3 }, { choiceId: "tow", extraMs: 0, payBps: -200, xp: 8 }] },
    // State roads only, Friday evening and the weekend, when weddings are.
    { type: "convoy", weight: 3, choices: [{ choiceId: "join", extraMs: 30000, payBps: 500, xp: 4 },
      { choiceId: "overtake", extraMs: -30000, payBps: 0, xp: 0, luckPct: 60, otherwise: { extraMs: 30000, payBps: 0 } }] },
    { type: "flat_tire", weight: 2, choices: [{ choiceId: "change", extraMs: 35000, payBps: 400, xp: 6 }, { choiceId: "roadside", extraMs: -35000, payBps: -400, xp: 0 }] },
    // Needs a town on the way.
    { type: "extra_parcel", weight: 2, choices: [{ choiceId: "take", extraMs: 35000, payBps: 1200, xp: 1 },
      { choiceId: "squeeze", extraMs: 0, payBps: 1000, xp: 0, luckPct: 60, otherwise: { extraMs: 0, payBps: -600 } }] },
    // State roads only: a motorway has no shortcut.
    { type: "shortcut", weight: 2, choices: [{ choiceId: "shortcut", extraMs: -40000, payBps: 300, xp: 0, luckPct: 60, otherwise: { extraMs: 40000, payBps: 0 } },
      { choiceId: "toll", extraMs: -35000, payBps: -400, xp: 0 }] },
    { type: "rest_stop", weight: 2, choices: [{ choiceId: "tea", extraMs: 35000, payBps: 0, xp: 9 }, { choiceId: "coffee", extraMs: -30000, payBps: -300, xp: 0 }] },
    { type: "loose_load", weight: 2, choices: [{ choiceId: "tie", extraMs: 25000, payBps: 500, xp: 3 },
      { choiceId: "risk", extraMs: -20000, payBps: 0, xp: 0, luckPct: 65, otherwise: { extraMs: 0, payBps: -600 } }] },
    { type: "cheap_fuel", weight: 2, choices: [{ choiceId: "queue", extraMs: 45000, payBps: 1200, xp: 0 },
      { choiceId: "haggle", extraMs: 0, payBps: 800, xp: 0, luckPct: 55, otherwise: { extraMs: 25000, payBps: 0 } }] },
  ] as readonly { type: RoadMomentType; weight: number; choices: readonly RoadMomentChoice[] }[],
});
export function roadMomentRulesHash(): string { return digest(ROAD_MOMENT_RULES); }

/** The company's pace: deliveries since the last moment, the last kinds (newest first) and today's count (Turkish day). */
export type RoadMomentPace = { dayKey: string; today: number; sinceLast: number; recent: readonly RoadMomentType[] };
export const NEW_PACE: RoadMomentPace = Object.freeze({ dayKey: "", today: 0, sinceLast: 0, recent: [] });
export function validatePace(raw: DocumentData | undefined): RoadMomentPace {
  if (raw === undefined) return NEW_PACE;
  exact(raw, "schemaVersion,policy,dayKey,today,sinceLast,recent");
  if (raw.schemaVersion !== 1 || raw.policy !== ROAD_MOMENT_POLICY || typeof raw.dayKey !== "string" || !/^\d{4}-\d{2}-\d{2}$/.test(raw.dayKey) ||
      !Array.isArray(raw.recent) || raw.recent.length > ROAD_MOMENT_RULES.recentKinds || new Set(raw.recent).size !== raw.recent.length ||
      raw.recent.some(t => !(ROAD_MOMENT_TYPES as readonly unknown[]).includes(t))) invalid();
  return { dayKey: raw.dayKey, today: safe(raw.today, ROAD_MOMENT_RULES.dailyLimit), sinceLast: safe(raw.sinceLast, 1000), recent: [...raw.recent] };
}
export function paceDocument(p: RoadMomentPace): DocumentData { return { schemaVersion: 1, policy: ROAD_MOMENT_POLICY, ...p, recent: [...p.recent] }; }

/** What the delivery document keeps; the answer is written once. `lucky` only for an answer with a chance in it. */
export type RoadMomentAnswer = { choiceId: string; answeredAtMs: number; extraMs: number; rewardMinor: number; rewardXp: number; lucky?: boolean };
export type RoadMoment = { policy: typeof ROAD_MOMENT_POLICY; type: RoadMomentType; opensAtMs: number; answer: RoadMomentAnswer | null };
/** An answered moment's time on the road: added to the first road entered after the answer (routePlanModel schedule). */
export type RoadHalt = { atMs: number; extraMs: number };
export function haltOf(moment: RoadMoment | null): RoadHalt | null {
  return moment?.answer && moment.answer.extraMs !== 0 ? { atMs: moment.answer.answeredAtMs, extraMs: moment.answer.extraMs } : null;
}

function words(companyId: string, deliveryId: string, key: string): Buffer {
  return createHash("sha256").update(`${ROAD_MOMENT_POLICY}|${companyId}|${deliveryId}|${key}`).digest();
}
/** Friday from 17:00 and the weekend from 10:00, until 23:00, Turkish time. */
export function weddingTime(timeMs: number): boolean {
  const at = new Date(safe(timeMs) + ROAD_MOMENT_RULES.utcOffsetMinutes * 60000), day = at.getUTCDay(), hour = at.getUTCHours();
  return hour < 23 && (day === 5 ? hour >= 17 : (day === 6 || day === 0) && hour >= 10);
}
const CITY = /^tr-\d{2}-/;
type Route = { nodeIds: readonly string[]; edgeIds: readonly string[] };
/** Next province centre the truck reaches after `timeMs` and before its destination, if any. */
export function townAhead(route: Route, nodeTimes: readonly number[], timeMs: number): string | null {
  for (let i = 1; i < route.nodeIds.length - 1; i++) if (nodeTimes[i]! > timeMs && CITY.test(route.nodeIds[i]!)) return route.nodeIds[i]!;
  return null;
}
/** The last moment an answer can still count: entering the last road. */
export function closesAtMs(nodeTimes: readonly number[]): number { return nodeTimes[nodeTimes.length - 2]!; }

/** startDelivery: whether this delivery gets a moment, which one and when; and the company's next pace. */
export function planRoadMoment(input: { companyId: string; deliveryId: string; startedAtMs: number; network: RoadNetwork; route: Route; msPerDriveMinute: number;
  pace: RoadMomentPace }): { moment: RoadMoment | null; pace: RoadMomentPace } {
  const R = ROAD_MOMENT_RULES, { network, route, startedAtMs } = input, dayKey = dayWindow(startedAtMs).dayKey;
  const today = input.pace.dayKey === dayKey ? input.pace.today : 0, since = input.pace.sinceLast;
  const none = { moment: null, pace: { dayKey, today, sinceLast: Math.min(since + 1, 1000), recent: input.pace.recent } };
  const h = words(input.companyId, input.deliveryId, "plan");
  if (today >= R.dailyLimit || h.readUInt32BE(0) % 100 >= R.chancePct[Math.min(since, R.chancePct.length - 1)]!) return none;
  const byId = edgeIndexOf(network), nodeTimes = [startedAtMs];
  for (const id of route.edgeIds) { const edge = byId.get(id); if (!edge) invalid(); nodeTimes.push(nodeTimes[nodeTimes.length - 1]! + edge.driveMinutes * input.msPerDriveMinute); }
  const duration = nodeTimes[nodeTimes.length - 1]! - startedAtMs, [from, to] = R.opensAtPct as [number, number];
  const open = (pct: number) => startedAtMs + Math.floor(duration * pct / 100);
  let opensAtMs = open(from + h.readUInt32BE(4) % (to - from + 1));
  if (closesAtMs(nodeTimes) - opensAtMs < R.minWindowMs) opensAtMs = open(from);
  // A short hop has no room for an answer.
  if (route.edgeIds.length < 2 || closesAtMs(nodeTimes) - opensAtMs < R.minWindowMs) return none;
  let at = 0; while (at + 1 < route.edgeIds.length && nodeTimes[at + 1]! <= opensAtMs) at++;
  const stateRoad = byId.get(route.edgeIds[at]!)!.roadClass !== "motorway";
  const fits = R.types.filter(t => t.type === "convoy" ? stateRoad && weddingTime(opensAtMs) : t.type === "shortcut" ? stateRoad : t.type === "extra_parcel" ? townAhead(route, nodeTimes, opensAtMs) !== null : true);
  const fresh = fits.filter(t => !input.pace.recent.includes(t.type)), pool = fresh.length ? fresh : fits;
  let pick = h.readUInt32BE(8) % pool.reduce((sum, t) => sum + t.weight, 0), type = pool[0]!.type;
  for (const t of pool) { if (pick < t.weight) { type = t.type; break; } pick -= t.weight; }
  return { moment: { policy: ROAD_MOMENT_POLICY, type, opensAtMs, answer: null }, pace: { dayKey, today: today + 1, sinceLast: 0, recent: [type, ...input.pace.recent.filter(t => t !== type)].slice(0, R.recentKinds) } };
}

/** A share of the job's pay, rounded to whole tens of LGC and never below the smallest sum. */
export function momentPay(jobPayMinor: number, payBps: number): number {
  if (payBps === 0) return 0;
  const R = ROAD_MOMENT_RULES, size = Math.max(R.minPayMinor, Math.floor(safe(jobPayMinor) * Math.abs(payBps) / 10000 / R.roundMinor) * R.roundMinor);
  return payBps < 0 ? -size : size;
}
function ruleOf(type: RoadMomentType) { const rule = ROAD_MOMENT_RULES.types.find(t => t.type === type); if (!rule) invalid(); return rule; }
export function choiceOf(type: RoadMomentType, choiceId: string): RoadMomentChoice | null { return ruleOf(type).choices.find(c => c.choiceId === choiceId) ?? null; }
/** Time that can still be made up: half of every road not entered yet (roads never take less than half their drive). */
function catchUp(extraMs: number, spareMs: number): number { return extraMs < 0 ? 0 - Math.min(-extraMs, safe(spareMs)) : extraMs; }

/** Fixed by the delivery, not by the time of the tap. */
export function luckHolds(companyId: string, deliveryId: string, choice: RoadMomentChoice): boolean {
  return choice.luckPct === undefined || words(companyId, deliveryId, "luck").readUInt32BE(0) % 100 < choice.luckPct;
}
function effectOf(companyId: string, deliveryId: string, choice: RoadMomentChoice): { extraMs: number; payBps: number } {
  return luckHolds(companyId, deliveryId, choice) ? choice : choice.otherwise!;
}
/** The most an answer can cost, as a negative sum (0 when it can't). A company that has less is refused before the luck is known. */
export function worstPay(jobPayMinor: number, choice: RoadMomentChoice): number {
  return Math.min(0, momentPay(jobPayMinor, choice.payBps), choice.otherwise ? momentPay(jobPayMinor, choice.otherwise.payBps) : 0);
}
export function answerRoadMoment(moment: RoadMoment, choice: RoadMomentChoice, input: { companyId: string; deliveryId: string; nowMs: number; jobPayMinor: number;
  spareMs: number }): RoadMomentAnswer {
  if (moment.answer) invalid();
  const effect = effectOf(input.companyId, input.deliveryId, choice);
  return { choiceId: choice.choiceId, answeredAtMs: safe(input.nowMs), extraMs: catchUp(effect.extraMs, input.spareMs), rewardMinor: momentPay(input.jobPayMinor, effect.payBps),
    rewardXp: choice.xp, ...(choice.luckPct === undefined ? {} : { lucky: effect === choice }) };
}

export function momentDocument(m: RoadMoment): DocumentData {
  return { policy: m.policy, type: m.type, opensAtMs: m.opensAtMs, ...(m.answer ? { answer: { ...m.answer } } : {}) };
}
/** Strict read of the delivery's field; the answer must be one its rules allow for this delivery and its pay. */
export function validateRoadMoment(raw: DocumentData | undefined, pins: { companyId: string; deliveryId: string; startedAtMs: number; jobPayMinor: number }): RoadMoment | null {
  if (raw === undefined) return null;
  exact(raw, "policy,type,opensAtMs" + (raw?.answer === undefined ? "" : ",answer"));
  if (raw.policy !== ROAD_MOMENT_POLICY || !(ROAD_MOMENT_TYPES as readonly unknown[]).includes(raw.type) || safe(raw.opensAtMs, 253402300799999) <= pins.startedAtMs) invalid();
  const base = { policy: ROAD_MOMENT_POLICY, type: raw.type as RoadMomentType, opensAtMs: raw.opensAtMs as number } as const;
  if (raw.answer === undefined) return { ...base, answer: null };
  const a = raw.answer as DocumentData;
  exact(a, "choiceId,answeredAtMs,extraMs,rewardMinor,rewardXp" + (a?.lucky === undefined ? "" : ",lucky"));
  const choice = choiceOf(base.type, a.choiceId);
  if (!choice || safe(a.answeredAtMs, 253402300799999) < base.opensAtMs || !Number.isSafeInteger(a.extraMs)) invalid();
  const effect = effectOf(pins.companyId, pins.deliveryId, choice), full = effect.extraMs, lucky = choice.luckPct === undefined ? undefined : effect === choice;
  if (a.lucky !== lucky || (full < 0 ? a.extraMs < full || a.extraMs > 0 : a.extraMs !== full) || a.rewardMinor !== momentPay(pins.jobPayMinor, effect.payBps) || a.rewardXp !== choice.xp) invalid();
  return { ...base, answer: { choiceId: a.choiceId, answeredAtMs: a.answeredAtMs, extraMs: a.extraMs, rewardMinor: a.rewardMinor, rewardXp: a.rewardXp,
    ...(lucky === undefined ? {} : { lucky }) } };
}

/** getMyDeliveries roadMoment: what can be answered (from before it opens until it closes) or what was answered; else absent. */
export function roadMomentDto(m: RoadMoment | null, input: { active: boolean; nowMs: number; route: Route; nodeTimes: readonly number[]; jobPayMinor: number; spareMs: number }) {
  if (!m) return null;
  const R = ROAD_MOMENT_RULES, town = m.type === "extra_parcel" ? townAhead(input.route, input.nodeTimes, m.opensAtMs) : null;
  const base = { policy: m.policy, type: m.type, opensAt: new Date(m.opensAtMs).toISOString(), currency: R.currency, scale: R.scale, ...(town ? { cityId: town } : {}) };
  if (m.answer) return { ...base, answer: answerDto(m) };
  const closes = closesAtMs(input.nodeTimes);
  if (!input.active || input.nowMs >= closes || m.opensAtMs >= closes) return null;
  return { ...base, closesAt: new Date(closes).toISOString(), choices: ruleOf(m.type).choices.map(c => ({ choiceId: c.choiceId, extraMs: catchUp(c.extraMs, input.spareMs),
    rewardMinor: String(momentPay(input.jobPayMinor, c.payBps)), rewardXp: c.xp, ...(c.luckPct === undefined ? {} : { luckPct: c.luckPct,
      otherwiseMs: catchUp(c.otherwise!.extraMs, input.spareMs), otherwiseMinor: String(momentPay(input.jobPayMinor, c.otherwise!.payBps)) }) })) };
}
/** `lucky` only for a choice with luckPct: whether it went well. */
export function answerDto(m: RoadMoment) {
  const a = m.answer!;
  return { choiceId: a.choiceId, answeredAt: new Date(a.answeredAtMs).toISOString(), extraMs: a.extraMs, rewardMinor: String(a.rewardMinor), rewardXp: a.rewardXp,
    ...(a.lucky === undefined ? {} : { lucky: a.lucky }) };
}

/** resolveRoadMoment payload: exactly {deliveryId, choiceId}. */
export function roadMomentPayload(value: unknown): { deliveryId: string; choiceId: string } {
  try {
    exact(value as DocumentData, "deliveryId,choiceId"); const raw = value as DocumentData;
    if (typeof raw.choiceId !== "string" || !/^[a-z]{2,16}$/.test(raw.choiceId)) invalid();
    return { deliveryId: versionId(raw.deliveryId), choiceId: raw.choiceId };
  } catch { throw new CommandError("INVALID_ARGUMENT"); }
}
export function roadMomentSource(deliveryId: string): string { return `roadmoment_${versionId(deliveryId)}`; }
