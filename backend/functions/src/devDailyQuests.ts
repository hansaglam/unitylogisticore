import { configHash, EconomyConfig } from "./economyModel";
import { LOCAL_DEV_DAILY_QUEST_RULES_V2, LOCAL_DEV_DAILY_QUEST_RULES_VERSION } from "./dailyQuests";
import { DAY_OFFSET_MS, QUEST_SLOTS } from "./dailyQuestsModel";

/** Immutable in-source emulator fixture (DAILY_QUESTS_CONTRACT §3.1). Quest rewards are UNAPPROVED CANDIDATE values from
 * docs/design/v2-ekonomi-tablosu.md §6; the login table is the 9 December owner decision. Money in minor units (LGC scale 2).
 * The easy pool holds only multi-step delivery quests, so the dev player seed always shows one quest in progress.
 */
type Rewards = Record<"easy" | "medium" | "hard", { rewardMinor: number; rewardXp: number }>;
const REWARD_V1: Rewards = { easy: { rewardMinor: 50000, rewardXp: 20 }, medium: { rewardMinor: 150000, rewardXp: 40 }, hard: { rewardMinor: 300000, rewardXp: 80 } };
/** İ6b (owner APPROVED 12 Dec 2026): quest XP 10 / 20 / 40, LGC rewards unchanged. lc_dev_daily_quests_v2. */
const REWARD_V2: Rewards = { easy: { rewardMinor: 50000, rewardXp: 10 }, medium: { rewardMinor: 150000, rewardXp: 20 }, hard: { rewardMinor: 300000, rewardXp: 40 } };
export const DEV_DAILY_QUEST_REWARDS: Record<string, Rewards> = { [LOCAL_DEV_DAILY_QUEST_RULES_VERSION]: REWARD_V1, [LOCAL_DEV_DAILY_QUEST_RULES_V2]: REWARD_V2 };
export const DEV_LOGIN_REWARDS_LGC = [1000, 1500, 2000, 2500, 3000, 4000, 10000] as const;

/** lc_dev_daily_quests_v1 (default) or v2: same quests and login table, only the quest rewards differ. */
export function devDailyQuestRulesDocument(economy: EconomyConfig, version: string = LOCAL_DEV_DAILY_QUEST_RULES_VERSION): Record<string, unknown> {
  const rewards = DEV_DAILY_QUEST_REWARDS[version];
  if (!rewards) throw new Error(`unknown dev daily quest rules ${version}`);
  const quest = (questId: string, difficulty: keyof Rewards, type: string, target: number, requiredLevel: number, params: Record<string, unknown> = {}) =>
    ({ questId, type, difficulty, requiredLevel, target, ...rewards[difficulty], params });
  return {
    schemaVersion: 1, version, approval: "synthetic_emulator_only",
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
    ],
    loginRewards: DEV_LOGIN_REWARDS_LGC.map((lgc, i) => ({ day: i + 1, rewardMinor: lgc * 10 ** economy.scale, rewardXp: 0, altin: 0 })),
  };
}
