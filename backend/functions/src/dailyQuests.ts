import { FieldValue, Firestore, Transaction } from "firebase-admin/firestore";
import { CommandError, executeCommand, Json, unexpectedReadError } from "./commands";
import { readFoundation } from "./company";
import { clockTime, ServerClock, serverClock } from "./contractModel";
import { operationId, planEconomyMutation } from "./economy";
import { invalid } from "./economyModel";
import { assertGoldSourceUnused, planGoldMutation, readGold } from "./gold";
import { requireUid, validateIdentityRequest } from "./identity";
import { CompanyState } from "./logisticsContext";
import { assertRuntimeEnvironment } from "./runtimeEnvironment";
import {
  applyQuestEvent, DailyQuestRules, dailyRulesHash, DayState, dayWindow, freshDay, loginPayload, loginView, nextStreakDay, QuestEvent,
  questPayload, questView, validateDailyQuestRules, validateDayDoc, validateLoginDoc,
} from "./dailyQuestsModel";

/** DAILY_QUESTS_CONTRACT §3: the active rules version is server-owned. */
export const LOCAL_DEV_DAILY_QUEST_RULES_VERSION = "lc_dev_daily_quests_v1";
/** İ6b (owner APPROVED 12 Dec 2026): quest XP 10 / 20 / 40. Active when seeded; v1 stays readable (§3.2). */
export const LOCAL_DEV_DAILY_QUEST_RULES_V2 = "lc_dev_daily_quests_v2";
/** İ10 ("İ10 eki"): v2 + the road and facility quests. Active when seeded. */
export const LOCAL_DEV_DAILY_QUEST_RULES_V3 = "lc_dev_daily_quests_v3";
/** §3.3 (owner decision, 25 Dec): v3 + 5 Altın on login day 7. Active when seeded. */
export const LOCAL_DEV_DAILY_QUEST_RULES_V4 = "lc_dev_daily_quests_v4";
/** §3.4 (27 Dec): v4 with three different things to do every day. Active when seeded. */
export const LOCAL_DEV_DAILY_QUEST_RULES_V5 = "lc_dev_daily_quests_v5";
/** The versions before Altın. */
export const DEV_DAILY_QUEST_RULES_VERSIONS = [LOCAL_DEV_DAILY_QUEST_RULES_V3, LOCAL_DEV_DAILY_QUEST_RULES_V2, LOCAL_DEV_DAILY_QUEST_RULES_VERSION] as const;
/** Newest first: the first seeded version is active; a day pinned to any of them keeps its own rules (§3.2). */
const KNOWN_RULES_VERSIONS: readonly string[] = [LOCAL_DEV_DAILY_QUEST_RULES_V5, LOCAL_DEV_DAILY_QUEST_RULES_V4, ...DEV_DAILY_QUEST_RULES_VERSIONS];
export const DAILY_QUEST_RULES_COLLECTION = "v2DailyQuestRules";

/** One rules version, or null when not seeded or seeded for another economy version (rules never apply across economies).
 * Rules for the company's economy version that are corrupt or hash-drifted fail closed. Read phase only.
 */
async function readRulesVersion(tx: Transaction, db: Firestore, state: CompanyState, version: string): Promise<DailyQuestRules | null> {
  const raw = (await tx.get(db.collection(DAILY_QUEST_RULES_COLLECTION).doc(version))).data();
  if (raw === undefined || raw.economyVersion !== state.economy!.config.version) return null;
  return validateDailyQuestRules(raw, version, state.economy!.config);
}
/** The active rules (§3.2: the newest seeded version), or null when not ready. Read phase only. */
export async function readDailyRules(tx: Transaction, db: Firestore, state: CompanyState): Promise<DailyQuestRules | null> {
  if (!state.economy) return null;
  for (const version of KNOWN_RULES_VERSIONS) {
    const rules = await readRulesVersion(tx, db, state, version);
    if (rules) return rules;
  }
  return null;
}
/** Ledger uniqueness of a reward source (same check as facility.assertSourceUnused; kept local to avoid an import cycle). */
async function assertSourceUnused(tx: Transaction, state: CompanyState, source: string) {
  const refs = [state.companyRef.collection("claims").doc(source), state.companyRef.collection("ledger").doc(operationId(state.companyId, source))];
  if ((await tx.getAll(...refs)).some(doc => doc.exists)) invalid();
}
function dayRef(state: CompanyState, dayKey: string) { return state.companyRef.collection("dailyQuests").doc(dayKey); }
export function loginRef(state: CompanyState) { return state.companyRef.collection("state").doc("loginStreak"); }

/** The day and the rules it runs on. §3.2: a stored day keeps the rules version it was opened with (a day opened under v1
 * finishes under v1); a missing day uses the active rules. Read phase only. */
async function readDay(tx: Transaction, db: Firestore, state: CompanyState, active: DailyQuestRules, dayKey: string) {
  const raw = (await tx.get(dayRef(state, dayKey))).data();
  let rules = active;
  if (raw !== undefined && raw.rulesVersion !== active.version) {
    if (!KNOWN_RULES_VERSIONS.includes(raw.rulesVersion)) invalid();
    rules = await readRulesVersion(tx, db, state, raw.rulesVersion as string) ?? invalid();
  }
  const stored = validateDayDoc(raw, state.companyId, dayKey, rules);
  // §4: a missing day uses the current (pre-event) level; it is pinned when the document is written.
  return { rules, day: stored ?? freshDay(rules, state.companyId, dayKey, state.economy!.level) };
}
function writeDay(tx: Transaction, state: CompanyState, rules: DailyQuestRules, dayKey: string, day: DayState) {
  const time = FieldValue.serverTimestamp();
  tx.set(dayRef(state, dayKey), { schemaVersion: 1, companyId: state.companyId, dayKey, rulesVersion: rules.version, rulesHash: dailyRulesHash(rules),
    level: day.level, slots: day.slots.map(s => ({ slot: s.slot, questId: s.questId, progress: s.progress, claimed: s.claimed })),
    createdAt: day.createdAt ?? time, updatedAt: time });
}

/** §4 progress hook for an existing command. Call in the command's read phase, after its clock read and before any write;
 * apply() is write-only and takes every event of the command at once (one write). Without seeded rules it reads one document
 * and writes nothing.
 */
export async function prepareDailyQuestProgress(tx: Transaction, db: Firestore, state: CompanyState, nowMs: number) {
  assertRuntimeEnvironment();
  const rules = await readDailyRules(tx, db, state);
  if (rules === null) return { apply(..._events: QuestEvent[]) { /* not ready: no progress */ } };
  const { dayKey } = dayWindow(nowMs), { rules: dayRules, day } = await readDay(tx, db, state, rules, dayKey);
  return { apply(...events: QuestEvent[]) { writeDay(tx, state, dayRules, dayKey, events.reduce((d, e) => applyQuestEvent(dayRules, d, e), day)); } };
}

function dailyCommand<P extends { [key: string]: Json } & { dayKey: string }>(db: Firestore, auth: { uid: string } | undefined, data: unknown, name: string,
  validate: (payload: unknown) => P, clock: ServerClock,
  apply: (tx: Transaction, state: CompanyState, rules: DailyQuestRules, payload: P, nowMs: number) => Promise<Json>) {
  const attempts = new WeakMap<Transaction, { state: CompanyState; rules: DailyQuestRules }>();
  return executeCommand(db, auth, data, {
    name, validate,
    async resolveCompany(tx, uid) {
      const state = await readFoundation(tx, db, uid);
      const rules = await readDailyRules(tx, db, state);
      if (!rules) throw new CommandError("DAILY_QUESTS_NOT_READY");
      attempts.set(tx, { state, rules });
      return state.companyId;
    },
    async apply(tx, _uid, payload) {
      const { state, rules } = attempts.get(tx)!;
      const now = clockTime(clock);
      if (payload.dayKey !== dayWindow(now).dayKey) throw new CommandError("QUEST_EXPIRED");
      return apply(tx, state, rules, payload, now);
    },
  });
}

/** §6.1 */
export function claimLoginRewardCommand(db: Firestore, auth: { uid: string } | undefined, data: unknown, clock: ServerClock = serverClock) {
  return dailyCommand(db, auth, data, "claimLoginReward", loginPayload, clock, async (tx, state, rules, payload) => {
    // v2.0: rewarded-ad verification is deferred; an ad claim is rejected whole (no silent fallback).
    if (payload.adRewardId !== null) throw new CommandError("AD_VERIFICATION_UNAVAILABLE");
    const { dayKey } = payload, source = `login_reward_${dayKey}`;
    const login = validateLoginDoc((await tx.get(loginRef(state))).data(), state.companyId);
    if (login?.lastDayKey === dayKey) throw new CommandError("LOGIN_REWARD_CLAIMED");
    if (login !== null && login.lastDayKey > dayKey) invalid();
    await assertSourceUnused(tx, state, source);
    const streakDay = nextStreakDay(login, dayKey), reward = rules.loginRewards[streakDay - 1]!;
    const plan = planEconomyMutation(tx, state, state.economy!.config, source, reward.rewardMinor, reward.rewardXp, "login_reward");
    // §3.3: day 7 brings Altın beside the LGC, in its own ledger, once, in the same commit.
    const wallet = reward.altin > 0 ? planGoldMutation(tx, state, await readGold(tx, state)) : null;
    if (wallet) { await assertGoldSourceUnused(tx, state, source); wallet.income("gold_login", reward.altin, source); }
    // Write phase.
    tx.set(loginRef(state), { schemaVersion: 1, companyId: state.companyId, lastDayKey: dayKey, streakDay, claims: (login?.claims ?? 0) + 1,
      updatedAt: FieldValue.serverTimestamp() });
    const paid = plan.apply();
    wallet?.apply();
    return { dayKey, status: "claimed", streakDay, rewardMinor: String(reward.rewardMinor), rewardXp: reward.rewardXp,
      currency: paid.currency, scale: paid.scale, balance: paid.balance, xp: paid.xp, level: paid.level, operationId: paid.operationId,
      adDouble: { status: "deferred" }, ...(wallet ? { altin: reward.altin, goldBalance: wallet.state.balance } : {}) };
  });
}

/** §6.2 */
export function claimQuestRewardCommand(db: Firestore, auth: { uid: string } | undefined, data: unknown, clock: ServerClock = serverClock) {
  return dailyCommand(db, auth, data, "claimQuestReward", questPayload, clock, async (tx, state, active, { dayKey, slot }) => {
    const source = `daily_quest_${dayKey}_${slot}`, { rules, day } = await readDay(tx, db, state, active, dayKey);
    const index = day.slots.findIndex(s => s.slot === slot), entry = day.slots[index]!;
    const quest = rules.quests.find(q => q.questId === entry.questId)!;
    if (entry.claimed) throw new CommandError("QUEST_ALREADY_CLAIMED");
    if (entry.progress < quest.target) throw new CommandError("QUEST_NOT_COMPLETE");
    await assertSourceUnused(tx, state, source);
    const plan = planEconomyMutation(tx, state, state.economy!.config, source, quest.rewardMinor, quest.rewardXp, "daily_quest_reward");
    // Write phase. The pinned level stays (the reward XP never reshuffles today's quests).
    writeDay(tx, state, rules, dayKey, { ...day, slots: day.slots.map((s, i) => (i === index ? { ...s, claimed: true } : s)) });
    const paid = plan.apply();
    return { dayKey, slot, questId: quest.questId, status: "claimed", rewardMinor: String(quest.rewardMinor), rewardXp: quest.rewardXp,
      currency: paid.currency, scale: paid.scale, balance: paid.balance, xp: paid.xp, level: paid.level, operationId: paid.operationId };
  });
}

/** §5 getMyDailyState. Read-only: never creates the day or streak documents. */
export async function readMyDailyState(db: Firestore, auth: { uid: string } | undefined, data: unknown, clock: ServerClock = serverClock) {
  assertRuntimeEnvironment();
  const uid = requireUid(auth); validateIdentityRequest(data);
  try {
    return await db.runTransaction(async tx => {
      const state = await readFoundation(tx, db, uid);
      const active = await readDailyRules(tx, db, state);
      const now = clockTime(clock), serverTime = new Date(now).toISOString();
      if (!active) return { protocolVersion: 1, serverTime, result: { hasCompany: !!state.companyData, economyReady: !!state.economy, dailyReady: false } };
      const window = dayWindow(now), { rules, day } = await readDay(tx, db, state, active, window.dayKey);
      const login = validateLoginDoc((await tx.get(loginRef(state))).data(), state.companyId);
      const { currency, scale } = state.economy!.config;
      return { protocolVersion: 1, serverTime, result: {
        hasCompany: true, economyReady: true, dailyReady: true, dayKey: window.dayKey,
        dayStartsAt: new Date(window.startsAt).toISOString(), nextResetAt: new Date(window.endsAt).toISOString(),
        rulesVersion: rules.version, level: day.level, quests: questView(rules, day), login: loginView(active, login, window.dayKey), currency, scale } };
    }, { readOnly: true });
  } catch (error) {
    if (error instanceof CommandError) throw error;
    throw unexpectedReadError(error, "getMyDailyState");
  }
}
