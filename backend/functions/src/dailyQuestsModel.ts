import { createHash } from "node:crypto";
import { DocumentData, Timestamp } from "firebase-admin/firestore";
import { CommandError } from "./commands";
import { configHash, EconomyConfig, exact, invalid, safe, versionId } from "./economyModel";
import { digest } from "./logisticsModel";
import { canonicalCityId } from "./roadNetworkModel";
import { isWinter, ROAD_EVENT_POLICY } from "./roadEventsModel";
import { catalogApproval } from "./runtimeEnvironment";

/** DAILY_QUESTS_CONTRACT v1 pure model. Deterministic: no Firestore, clock or randomness. */
export const DAY_MS = 86400000;
/** §2: UTC+3 day boundary (8 December owner decision). Fixed; the rules document must carry exactly this value. */
export const DAY_OFFSET_MS = 3 * 3600000;
export const QUEST_SLOTS = ["easy", "medium", "hard"] as const;
export type QuestSlot = typeof QUEST_SLOTS[number];
export const QUEST_TYPES = ["delivery", "city", "build", "staff", "fleet", "road", "facility"] as const;
export type QuestType = typeof QUEST_TYPES[number];
/** İ10 (DAILY_QUESTS_CONTRACT "İ10 eki"): the kinds of a road quest. */
export const ROAD_QUEST_KINDS = ["avoid_event", "reroute_event", "winter_pass"] as const;
export type RoadQuestKind = typeof ROAD_QUEST_KINDS[number];
export const LOGIN_DAYS = 7;
/** §3.4: no two quests of a day ask for the same thing. */
export const QUEST_VARIETY = "distinct_subjects";
const MAX_QUESTS = 32, MAX_TARGET = 100, MAX_LEVEL = 100000, MAX_LOGIN_GOLD = 100;

export type QuestDef = { questId: string; type: QuestType; difficulty: QuestSlot; requiredLevel: number; target: number;
  rewardMinor: number; rewardXp: number; params: { minDistanceKm?: number; cityId?: string; kind?: RoadQuestKind } };
export type LoginReward = { day: number; rewardMinor: number; rewardXp: number; altin: number };

function questParams(type: QuestType, raw: unknown): QuestDef["params"] {
  const p = raw as DocumentData;
  if (type === "delivery") { exact(p, "minDistanceKm"); return { minDistanceKm: safe(p.minDistanceKm, 100000) }; }
  if (type === "city") { exact(p, "cityId"); return { cityId: versionId(p.cityId) }; }
  if (type === "road") {
    exact(p, "kind");
    if (!(ROAD_QUEST_KINDS as readonly unknown[]).includes(p.kind)) invalid();
    return { kind: p.kind as RoadQuestKind };
  }
  if (typeof p !== "object" || p === null || Array.isArray(p) || Object.keys(p).length !== 0) invalid();
  return {};
}

/** §3: strict rules document, pinned to the company's economy config. */
export function validateDailyQuestRules(data: DocumentData | undefined, version: string, economy: EconomyConfig) {
  // §3.4: schema 3 = schema 2 + `variety`; the older schemas do not know the field and keep their hashes.
  const varied = data?.schemaVersion === 3;
  exact(data, `schemaVersion,version,approval,economyVersion,economyHash,dayOffsetMs,streakGraceDays,slots,quests,loginRewards${varied ? ",variety" : ""}`);
  if (varied && data.variety !== QUEST_VARIETY) invalid();
  // §3.3: schema 2 carries Altın on the last login day; schema 1 (v1-v3) has none and keeps its hash.
  const withGold = varied || data.schemaVersion === 2;
  if ((!withGold && data.schemaVersion !== 1) || data.version !== versionId(version) || data.approval !== catalogApproval() ||
      data.economyVersion !== economy.version || data.economyHash !== configHash(economy) ||
      data.dayOffsetMs !== DAY_OFFSET_MS || data.streakGraceDays !== 0 || digest(data.slots) !== digest(QUEST_SLOTS)) invalid();
  if (!Array.isArray(data.quests) || data.quests.length < 1 || data.quests.length > MAX_QUESTS) invalid();
  const ids = new Set<string>();
  const quests: QuestDef[] = data.quests.map((q: DocumentData) => {
    exact(q, "questId,type,difficulty,requiredLevel,target,rewardMinor,rewardXp,params");
    const questId = versionId(q.questId);
    if (ids.has(questId) || !(QUEST_TYPES as readonly string[]).includes(q.type) || !(QUEST_SLOTS as readonly string[]).includes(q.difficulty)) invalid();
    ids.add(questId);
    const requiredLevel = safe(q.requiredLevel, MAX_LEVEL), target = safe(q.target, MAX_TARGET);
    if (requiredLevel < 1 || target < 1) invalid();
    return { questId, type: q.type as QuestType, difficulty: q.difficulty as QuestSlot, requiredLevel, target,
      rewardMinor: safe(q.rewardMinor, economy.maxBalance), rewardXp: safe(q.rewardXp, economy.maxXp), params: questParams(q.type, q.params) };
  });
  // Every slot must be fillable at level 1.
  for (const slot of QUEST_SLOTS) if (!quests.some(q => q.difficulty === slot && q.requiredLevel === 1)) invalid();
  if (!Array.isArray(data.loginRewards) || data.loginRewards.length !== LOGIN_DAYS) invalid();
  const loginRewards: LoginReward[] = data.loginRewards.map((r: DocumentData, i: number) => {
    exact(r, "day,rewardMinor,rewardXp,altin");
    const lastWithGold = withGold && i === LOGIN_DAYS - 1, altin = safe(r.altin, lastWithGold ? MAX_LOGIN_GOLD : 0);
    if (r.day !== i + 1 || r.rewardXp !== 0 || (lastWithGold && altin < 1)) invalid();
    return { day: i + 1, rewardMinor: safe(r.rewardMinor, economy.maxBalance), rewardXp: 0, altin };
  });
  return { schemaVersion: varied ? 3 : withGold ? 2 : 1, version, approval: catalogApproval(), economyVersion: economy.version, economyHash: configHash(economy),
    dayOffsetMs: DAY_OFFSET_MS, streakGraceDays: 0, slots: [...QUEST_SLOTS], quests, loginRewards, ...(varied ? { variety: QUEST_VARIETY } : {}) };
}
export type DailyQuestRules = ReturnType<typeof validateDailyQuestRules>;
export function dailyRulesHash(rules: DailyQuestRules): string { return digest(rules); }

/** §2: dayKey of the UTC+3 calendar day containing nowMs, with its [start, next reset) window. */
export function dayWindow(nowMs: number) {
  const shifted = safe(nowMs) + DAY_OFFSET_MS, localMidnight = shifted - (shifted % DAY_MS);
  const startsAt = localMidnight - DAY_OFFSET_MS;
  return { dayKey: new Date(localMidnight).toISOString().slice(0, 10), startsAt, endsAt: startsAt + DAY_MS };
}
export function previousDayKey(dayKey: string): string {
  if (!isDayKey(dayKey)) invalid();
  return new Date(Date.parse(`${dayKey}T00:00:00.000Z`) - DAY_MS).toISOString().slice(0, 10);
}
export function isDayKey(value: unknown): value is string {
  if (typeof value !== "string" || !/^\d{4}-\d{2}-\d{2}$/.test(value)) return false;
  const ms = Date.parse(`${value}T00:00:00.000Z`);
  return Number.isFinite(ms) && new Date(ms).toISOString().slice(0, 10) === value;
}

/** İ10: a quest day is a winter day when it starts (UTC+3 midnight) in a winter month of the road events (ROUTE_CHOICE_CONTRACT §4). */
export function isWinterDay(dayKey: string): boolean {
  if (!isDayKey(dayKey)) invalid();
  return isWinter(Date.parse(`${dayKey}T00:00:00.000Z`) - DAY_OFFSET_MS, ROAD_EVENT_POLICY);
}
function seasonal(q: QuestDef): boolean { return q.type === "road" && q.params.kind === "winter_pass"; }

/** §3.4: what a quest asks for. Short and long deliveries are two things to the player; the rest is the quest's type. */
export function questSubject(q: QuestDef): string {
  return q.type === "delivery" && q.params.minDistanceKm! > 0 ? "long_delivery" : q.type;
}
/** §3.4: the medium pool is the widest, so it is picked last and finds something else in every season and at every level. */
const VARIED_ORDER: readonly QuestSlot[] = ["easy", "hard", "medium"];

/** §4: deterministic pick per slot among the slot's quests unlocked at `level`, ordered by questId. İ10: winter_pass enters the
 * pool only on winter days (rules without it select exactly as before). §3.4: varied rules leave out what another slot of the day already asks
 * for, unless nothing else is left. */
export function selectQuests(rules: DailyQuestRules, companyId: string, dayKey: string, level: number): QuestDef[] {
  safe(level, MAX_LEVEL);
  const winter = rules.quests.some(seasonal) ? isWinterDay(dayKey) : false;
  const varied = "variety" in rules, picked = new Map<QuestSlot, QuestDef>();
  for (const slot of varied ? VARIED_ORDER : QUEST_SLOTS) {
    const all = rules.quests.filter(q => q.difficulty === slot && q.requiredLevel <= level && (winter || !seasonal(q)))
      .sort((a, b) => (a.questId < b.questId ? -1 : a.questId > b.questId ? 1 : 0));
    const taken = new Set([...picked.values()].map(questSubject)), other = varied ? all.filter(q => !taken.has(questSubject(q))) : all;
    const pool = other.length > 0 ? other : all;
    if (pool.length === 0) invalid();
    const h = createHash("sha256").update(`${companyId}:${dayKey}:${rules.version}:${slot}`).digest();
    picked.set(slot, pool[h.readUInt32BE(0) % pool.length]!);
  }
  return QUEST_SLOTS.map(slot => picked.get(slot)!);
}

export type SlotState = { slot: QuestSlot; questId: string; progress: number; claimed: boolean };
export type DayState = { level: number; slots: SlotState[]; createdAt: Timestamp | null };
export function freshDay(rules: DailyQuestRules, companyId: string, dayKey: string, level: number): DayState {
  return { level, createdAt: null,
    slots: selectQuests(rules, companyId, dayKey, level).map(q => ({ slot: q.difficulty, questId: q.questId, progress: 0, claimed: false })) };
}

/** Strict stored day; the slots must equal the deterministic selection for the pinned level. */
export function validateDayDoc(raw: DocumentData | undefined, companyId: string, dayKey: string, rules: DailyQuestRules): DayState | null {
  if (raw === undefined) return null;
  exact(raw, "schemaVersion,companyId,dayKey,rulesVersion,rulesHash,level,slots,createdAt,updatedAt");
  if (raw.schemaVersion !== 1 || raw.companyId !== companyId || raw.dayKey !== dayKey || raw.rulesVersion !== rules.version ||
      raw.rulesHash !== dailyRulesHash(rules) || !(raw.createdAt instanceof Timestamp) || !(raw.updatedAt instanceof Timestamp) ||
      !Array.isArray(raw.slots) || raw.slots.length !== QUEST_SLOTS.length) invalid();
  const level = safe(raw.level, MAX_LEVEL);
  if (level < 1) invalid();
  const selected = selectQuests(rules, companyId, dayKey, level);
  const slots = raw.slots.map((s: DocumentData, i: number) => {
    exact(s, "slot,questId,progress,claimed");
    const q = selected[i]!, progress = safe(s.progress, q.target);
    if (s.slot !== q.difficulty || s.questId !== q.questId || typeof s.claimed !== "boolean" || (s.claimed && progress !== q.target)) invalid();
    return { slot: q.difficulty, questId: q.questId, progress, claimed: s.claimed as boolean };
  });
  return { level, slots, createdAt: raw.createdAt };
}

/** §4 events. Delivery facts come from the pinned contract terms. */
export type QuestEvent =
  | { kind: "delivery"; distanceKm: number; originCityId: string; destinationCityId: string }
  | { kind: "build" } | { kind: "staff" } | { kind: "fleet" }
  | { kind: "road"; roadKind: RoadQuestKind } | { kind: "facility" };
export function questMatches(q: QuestDef, e: QuestEvent): boolean {
  switch (q.type) {
    case "delivery": return e.kind === "delivery" && e.distanceKm >= q.params.minDistanceKm!;
    // İ2: legacy dev ids ("istanbul") and network ids ("tr-34-istanbul") name the same city.
    case "city": return e.kind === "delivery" && [e.originCityId, e.destinationCityId].some(id => canonicalCityId(id) === canonicalCityId(q.params.cityId!));
    case "road": return e.kind === "road" && e.roadKind === q.params.kind;
    default: return e.kind === q.type;
  }
}
/** Pure transition: +1 (capped at target) on every unclaimed matching slot. */
export function applyQuestEvent(rules: DailyQuestRules, day: DayState, e: QuestEvent): DayState {
  const byId = new Map(rules.quests.map(q => [q.questId, q]));
  return { ...day, slots: day.slots.map(s => {
    const q = byId.get(s.questId)!;
    return !s.claimed && questMatches(q, e) ? { ...s, progress: Math.min(q.target, s.progress + 1) } : s;
  }) };
}

/** §6.1 streak: yesterday claimed → next day of the 7-day cycle (7 wraps to 1); anything else → day 1. */
export type LoginState = { lastDayKey: string; streakDay: number; claims: number } | null;
export function nextStreakDay(login: LoginState, dayKey: string): number {
  if (login === null || login.lastDayKey !== previousDayKey(dayKey)) return 1;
  return (login.streakDay % LOGIN_DAYS) + 1;
}
export function validateLoginDoc(raw: DocumentData | undefined, companyId: string): LoginState {
  if (raw === undefined) return null;
  exact(raw, "schemaVersion,companyId,lastDayKey,streakDay,claims,updatedAt");
  if (raw.schemaVersion !== 1 || raw.companyId !== companyId || !isDayKey(raw.lastDayKey) || !(raw.updatedAt instanceof Timestamp)) invalid();
  const streakDay = safe(raw.streakDay, LOGIN_DAYS), claims = safe(raw.claims);
  if (streakDay < 1 || claims < streakDay) invalid();
  return { lastDayKey: raw.lastDayKey, streakDay, claims };
}
/** §5 login view. */
export function loginView(rules: DailyQuestRules, login: LoginState, dayKey: string) {
  const claimedToday = login?.lastDayKey === dayKey;
  const alive = claimedToday || login?.lastDayKey === previousDayKey(dayKey);
  const todayDay = claimedToday ? login!.streakDay : nextStreakDay(login, dayKey);
  return { streakDay: alive ? login!.streakDay : 0, claimedToday, claimableToday: !claimedToday, todayDay,
    todayRewardMinor: String(rules.loginRewards[todayDay - 1]!.rewardMinor),
    rewards: rules.loginRewards.map(r => ({ day: r.day, rewardMinor: String(r.rewardMinor), rewardXp: r.rewardXp, altin: r.altin })),
    adDouble: { status: "deferred" } };
}
export function questView(rules: DailyQuestRules, day: DayState) {
  const byId = new Map(rules.quests.map(q => [q.questId, q]));
  return day.slots.map(s => {
    const q = byId.get(s.questId)!, completed = s.progress >= q.target;
    return { slot: s.slot, questId: q.questId, type: q.type, difficulty: q.difficulty, target: q.target, progress: s.progress,
      completed, claimable: completed && !s.claimed, claimed: s.claimed, rewardMinor: String(q.rewardMinor), rewardXp: q.rewardXp, params: { ...q.params } };
  });
}

function badArgument(): never { throw new CommandError("INVALID_ARGUMENT"); }
/** §6.1 payload: {dayKey} (an adRewardId is answered by the command with AD_VERIFICATION_UNAVAILABLE). */
export function loginPayload(payload: unknown): { dayKey: string; adRewardId: string | null } {
  const p = payload as DocumentData, keys = typeof p === "object" && p !== null ? Object.keys(p).sort().join(",") : "";
  if (keys !== "dayKey" && keys !== "adRewardId,dayKey") badArgument();
  if (!isDayKey(p.dayKey)) badArgument();
  if (keys === "dayKey") return { dayKey: p.dayKey, adRewardId: null };
  if (typeof p.adRewardId !== "string" || !/^[A-Za-z0-9_-]{1,128}$/.test(p.adRewardId)) badArgument();
  return { dayKey: p.dayKey, adRewardId: p.adRewardId };
}
/** §6.2 payload: {dayKey, slot}. */
export function questPayload(payload: unknown): { dayKey: string; slot: QuestSlot } {
  const p = payload as DocumentData;
  if (typeof p !== "object" || p === null || Object.keys(p).sort().join(",") !== "dayKey,slot" || !isDayKey(p.dayKey) ||
      !(QUEST_SLOTS as readonly string[]).includes(p.slot)) badArgument();
  return { dayKey: p.dayKey, slot: p.slot as QuestSlot };
}
