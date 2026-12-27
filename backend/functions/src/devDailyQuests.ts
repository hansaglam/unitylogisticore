import { configHash, EconomyConfig } from "./economyModel";
import { LOCAL_DEV_DAILY_QUEST_RULES_V2, LOCAL_DEV_DAILY_QUEST_RULES_V3, LOCAL_DEV_DAILY_QUEST_RULES_V4, LOCAL_DEV_DAILY_QUEST_RULES_V5,
  LOCAL_DEV_DAILY_QUEST_RULES_VERSION } from "./dailyQuests";
import { DAY_OFFSET_MS, QUEST_SLOTS, QUEST_VARIETY } from "./dailyQuestsModel";
import { catalogApproval } from "./runtimeEnvironment";

/** Immutable in-source emulator fixture (DAILY_QUESTS_CONTRACT §3.1). Quest rewards are UNAPPROVED CANDIDATE values from
 * docs/design/v2-ekonomi-tablosu.md §6; the login table is the 9 December owner decision. Money in minor units (LGC scale 2).
 * The easy pool holds only multi-step delivery quests, so the dev player seed always shows one quest in progress.
 */
type Rewards = Record<"easy" | "medium" | "hard", { rewardMinor: number; rewardXp: number }>;
const REWARD_V1: Rewards = { easy: { rewardMinor: 50000, rewardXp: 20 }, medium: { rewardMinor: 150000, rewardXp: 40 }, hard: { rewardMinor: 300000, rewardXp: 80 } };
/** İ6b (owner APPROVED 12 Dec 2026): quest XP 10 / 20 / 40, LGC rewards unchanged. lc_dev_daily_quests_v2. */
const REWARD_V2: Rewards = { easy: { rewardMinor: 50000, rewardXp: 10 }, medium: { rewardMinor: 150000, rewardXp: 20 }, hard: { rewardMinor: 300000, rewardXp: 40 } };
export const DEV_DAILY_QUEST_REWARDS: Record<string, Rewards> = { [LOCAL_DEV_DAILY_QUEST_RULES_VERSION]: REWARD_V1, [LOCAL_DEV_DAILY_QUEST_RULES_V2]: REWARD_V2,
  [LOCAL_DEV_DAILY_QUEST_RULES_V3]: REWARD_V2, [LOCAL_DEV_DAILY_QUEST_RULES_V4]: REWARD_V2,
  [LOCAL_DEV_DAILY_QUEST_RULES_V5]: REWARD_V2 };
export const DEV_LOGIN_REWARDS_LGC = [1000, 1500, 2000, 2500, 3000, 4000, 10000] as const;
/** §3.3 (owner decision, 25 Dec): from v4 on, on day 7. */
export const DEV_LOGIN_DAY7_GOLD = 5;

/** lc_dev_daily_quests_v1 (default) or v2: same quests and login table, only the quest rewards differ. İ10 v3 = v2 + the facility and
 * road quests (DAILY_QUESTS_CONTRACT "İ10 eki"; winter_pass is picked only on winter days). v4 = v3 + Altın on login day 7 (§3.3).
 * v5 = v4 + three different things to do every day (§3.4). */
export function devDailyQuestRulesDocument(economy: EconomyConfig, version: string = LOCAL_DEV_DAILY_QUEST_RULES_VERSION): Record<string, unknown> {
  const rewards = DEV_DAILY_QUEST_REWARDS[version];
  if (!rewards) throw new Error(`unknown dev daily quest rules ${version}`);
  const quest = (questId: string, difficulty: keyof Rewards, type: string, target: number, requiredLevel: number, params: Record<string, unknown> = {}) =>
    ({ questId, type, difficulty, requiredLevel, target, ...rewards[difficulty], params });
  const v5 = version === LOCAL_DEV_DAILY_QUEST_RULES_V5, v4 = v5 || version === LOCAL_DEV_DAILY_QUEST_RULES_V4;
  return {
    schemaVersion: v5 ? 3 : v4 ? 2 : 1, version, approval: catalogApproval(),
    economyVersion: economy.version, economyHash: configHash(economy), dayOffsetMs: DAY_OFFSET_MS, streakGraceDays: 0, slots: [...QUEST_SLOTS],
    quests: [
      quest("dq_easy_deliver_2", "easy", "delivery", 2, 1, { minDistanceKm: 0 }),
      quest("dq_easy_deliver_3", "easy", "delivery", 3, 1, { minDistanceKm: 0 }),
      quest("dq_medium_city_istanbul", "medium", "city", 1, 1, { cityId: "istanbul" }),
      quest("dq_medium_long_1", "medium", "delivery", 1, 1, { minDistanceKm: 450 }),
      // Worker hiring opens at level 2, the first extra ramp and vehicle purchases at level 3.
      quest("dq_medium_staff_1", "medium", "staff", 1, 2),
      quest("dq_medium_build_1", "medium", "build", 1, 3),
      quest("dq_hard_deliver_5", "hard", "delivery", 5, 1, { minDistanceKm: 0 }),
      quest("dq_hard_long_2", "hard", "delivery", 2, 1, { minDistanceKm: 450 }),
      quest("dq_hard_fleet_1", "hard", "fleet", 1, 3),
      ...(v4 || version === LOCAL_DEV_DAILY_QUEST_RULES_V3 ? [
        quest("dq_easy_facility_3", "easy", "facility", 3, 1),
        quest("dq_medium_road_avoid_1", "medium", "road", 1, 1, { kind: "avoid_event" }),
        quest("dq_medium_road_reroute_1", "medium", "road", 1, 1, { kind: "reroute_event" }),
        quest("dq_hard_road_winter_1", "hard", "road", 1, 1, { kind: "winter_pass" }),
      ] : []),
    ],
    loginRewards: DEV_LOGIN_REWARDS_LGC.map((lgc, i) => ({ day: i + 1, rewardMinor: lgc * 10 ** economy.scale, rewardXp: 0, altin: v4 && i === 6 ? DEV_LOGIN_DAY7_GOLD : 0 })),
    ...(v5 ? { variety: QUEST_VARIETY } : {}),
  };
}
