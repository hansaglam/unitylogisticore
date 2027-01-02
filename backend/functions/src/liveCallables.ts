/** Calls the live (production) entrypoint answers — 10 Dec 2026 decision, docs/design/yil-sonu-plani.md
 * "10 Aralık kararları" and docs/backend/PRODUCTION_ENTRYPOINT_PLAN.md §4. Data only: this module holds no live project id,
 * location or deploy setting (owner HOLD) and is not imported by the emulator entrypoint (index.ts), which keeps exporting every callable locally.
 * Since 31 Dec they come in through one function, `game` (GAME_DOOR_CONTRACT); tests/liveLaunch.unit.test.mjs pins that every
 * index.ts export appears in exactly one of the two lists below.
 */
export const LIVE_CALLABLES: readonly string[] = Object.freeze([
  "getMyStart", "ensurePlayerIdentity", "createCompany", "getMyCompanyState",
  "getMyEconomyState", "initializeCompanyEconomy", "provisionCompanyStarterFleet", "provisionCompanyStarterFacility",
  "getMyFleetState", "getMyWarehouseState", "getMyAcquisitionOffers",
  "buyVehicle", "hireDriver", "acquireTrailer", "openWarehouse", "upgradeWarehouse",
  "acceptContract", "getMyContracts", "startDelivery", "claimDeliveryReward", "getMyDeliveries",
  "getMyFacilityState", "placeStructure", "cancelConstruction", "claimStructureCompletion",
  "getMyStaff", "getStaffHiringOptions", "hireStaff", "fireStaff", "getMyOfflineEarnings", "claimOfflineEarnings",
  "getMyDailyState", "claimLoginReward", "claimQuestReward",
  // 2 Jan 2027, owner (phone notes 1.4): the name can be changed, once free and then for LGC.
  "renameCompany",
  // 2 Jan 2027, owner (phone notes 2.4): the second truck is a gift at level 2.
  "claimTeamGift",
]);

/** The owner's word for the live launch, given by changing this line in a reviewed commit together with the client's switches
 * (ClientLaunchSwitches.cs): opened 30 Dec 2026 for the internal test (docs/release/ic-test.md). While it is false no live build can
 * be made and a live build that exists does not start. */
export const LIVE_LAUNCH_APPROVED: boolean = true;

/** maxInstances for the live door (10 Dec decision). The emulator entrypoint keeps 1. */
export const LIVE_MAX_INSTANCES = 10;

const BANK_CLOSED = "27 Dec owner decision: v2.0 has no bank screen, so nothing in the game calls it; opens with that screen (BANK_CONTRACT).";
const ADS_CLOSED = "29 Dec rewarded ads (AD_REWARD_CONTRACT §10): not part of the launch; opens only in a live build with the rewarded-ads feature.";
/** Callables that stay closed in live, with the reason. They remain exported on the emulator. */
export const LIVE_CLOSED_CALLABLES: Readonly<Record<string, string>> = Object.freeze({
  generateCompanyContractOffers: "Dev offer generator (devContract.ts); owner decision 10 Dec: not exported in live.",
  refreshMyAcquisitionOffers: "22 Dec shop offers (COMMERCE_CONTRACT \"Mağaza eki\"): opens with a live commerce catalog, with the owner (release checklist 3.12).",
  buyTruckWithDriver: "22 Dec truck + driver purchase (COMMERCE_CONTRACT \"Mağaza eki\"): opens together with refreshMyAcquisitionOffers, with the owner.",
  getMyMarketState: "10 Dec decision: the market stays closed in live (market arrives in v2.3).",
  getMyWorldEvents: "10 Dec decision: opened only if the client uses it; the Unity client never invokes it.",
  localHealth: "Emulator health check only.",
  getMyBankState: BANK_CLOSED,
  quoteCompanyLoan: BANK_CLOSED,
  cancelCompanyLoanQuote: BANK_CLOSED,
  takeCompanyLoan: BANK_CLOSED,
  repayCompanyLoan: BANK_CLOSED,
  deleteMyAccount: "İ7: opens at İ9 together with the client sign-in flag (AccountFeatures.SignIn). Both stores require it at launch.",
  rerouteDelivery: "İ3 reroute (ROUTE_CHOICE_CONTRACT §5): opens at İ9 once the client offers route changes.",
  resolveRoadMoment: "26 Dec road moments (ROAD_MOMENTS_CONTRACT): opens in live together with rerouteDelivery and getMyRoadEvents, with the owner.",
  getMyRoadEvents: "İ3 road events (ROUTE_CHOICE_CONTRACT §4): opens at İ9 once the client draws road events.",
  getMyFacilityMoments: "İ10 facility moments (FACILITY_MOMENTS_CONTRACT §9): opened in live together with the owner.",
  resolveFacilityMoment: "İ10 facility moments (FACILITY_MOMENTS_CONTRACT §9): opened in live together with the owner.",
  getMyAchievements: "25 Dec achievements (ACHIEVEMENT_CONTRACT): read-only badges; opened in live together with the owner.",
  registerMyPushToken: "B2 push tokens (PUSH_TOKEN_CONTRACT): opens in live with notifications (B1, B3–B5) together with the owner.",
  clearMyPushToken: "B2 push tokens (PUSH_TOKEN_CONTRACT): opens in live with notifications (B1, B3–B5) together with the owner.",
  selectHeadquarters: "Ş3 headquarters (CITY_UNLOCK_CONTRACT §6a): opens in live with the HQ selection screen (Ş9), with the owner.",
  unlockCity: "Ş4 city unlock (CITY_UNLOCK_CONTRACT §6b): opens in live with headquarters selection (Ş3) and the client flow, with the owner.",
  getMyCityState: "Ş4 city state (CITY_UNLOCK_CONTRACT §7): opens in live with headquarters selection (Ş3) and the client flow, with the owner.",
  getMyStore: "25 Dec packs and Altın (STORE_PURCHASE_CONTRACT): opens in live with the real store checks (plan step 8), with the owner.",
  claimStorePurchase: "25 Dec packs and Altın (STORE_PURCHASE_CONTRACT): opens in live with the real store checks (plan step 8), with the owner.",
  getMyAdRewards: ADS_CLOSED,
  beginAdReward: ADS_CLOSED,
  claimAdReward: ADS_CLOSED,
  adRewardCallback: ADS_CLOSED,
});

/** The closed ones that open with the launch, all at the same moment: v2.0 cannot be played without them (release checklist 3.3,
 * 3.10, 3.12, 3.14). The others stay closed after it, the ads' four until a build switches them on. */
export const LIVE_LAUNCH_CALLABLES: readonly string[] = Object.freeze([
  "refreshMyAcquisitionOffers", "buyTruckWithDriver", "deleteMyAccount", "rerouteDelivery", "resolveRoadMoment", "getMyRoadEvents",
  "getMyFacilityMoments", "resolveFacilityMoment", "getMyAchievements", "registerMyPushToken", "clearMyPushToken",
  "selectHeadquarters", "unlockCity", "getMyCityState", "getMyStore", "claimStorePurchase",
]);
/** The closed ones a feature of the live build opens (liveBuild.ts LIVE_FEATURES). */
export const LIVE_FEATURE_CALLABLES: Readonly<Record<string, readonly string[]>> = Object.freeze({
  "rewarded-ads": Object.freeze(["getMyAdRewards", "beginAdReward", "claimAdReward", "adRewardCallback"]),
});
/** The one function of the game (GAME_DOOR_CONTRACT) and the one address that is not the player's (AD_REWARD_CONTRACT §7). */
export const LIVE_DOOR = "game", AD_CALLBACK = "adRewardCallback";
const opened = (features: readonly string[]) => [...LIVE_CALLABLES, ...LIVE_LAUNCH_CALLABLES, ...features.flatMap(f => LIVE_FEATURE_CALLABLES[f] ?? [])];
/** What the live door lets through; it only opens after the approval above. */
export const liveCalls = (features: readonly string[] = []): readonly string[] => opened(features).filter(name => name !== AD_CALLBACK);
/** What live.ts exports: the functions of the live project. */
export const liveFunctions = (features: readonly string[] = []): readonly string[] => [LIVE_DOOR, ...opened(features).filter(name => name === AD_CALLBACK)];
