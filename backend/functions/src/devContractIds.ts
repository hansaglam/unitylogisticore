/** Server-owned contract catalog id for a future 04C seed. Distance/unit are not frozen in source. */
export const LOCAL_DEV_CONTRACT_VERSION = "lc_dev_contract_v1";
/** İ2: network-driven catalog (81 provinces, ROAD, domestic). New pools use it; v1 stays readable. */
export const LOCAL_DEV_CONTRACT_V2 = "lc_dev_contract_v2";
/** İ3: route-choice catalog (2–3 routes per offer, road events, reroutes). New pools use it; v1 and v2 stay readable. */
export const LOCAL_DEV_CONTRACT_V3 = "lc_dev_contract_v3";
/** İ6: economy-tuned catalog (route_choice_v2 speed premium and detour cap, road_events_v2, lc_dev_operating_cost_v3, 20-minute
 * pools). New pools use it; v1, v2 and v3 stay readable and their contracts and deliveries keep working. */
export const LOCAL_DEV_CONTRACT_V4 = "lc_dev_contract_v4";
/** İ6b (owner APPROVED 12 Dec): same rules as v4 with the approved pay, XP and the 400–900 km long range. New pools use it;
 * v1–v4 stay readable and their contracts and deliveries keep working. Same 20-minute pools (DEV_CONTRACT_V4_POOL). */
export const LOCAL_DEV_CONTRACT_V5 = "lc_dev_contract_v5";
/** FB8 (13 Dec): lc_dev_contract_v5 under route_choice_v3 (fastest only when ≥ 10 % faster, no-motorway only when it pays
 * ≥ 3 % more; ROUTE_CHOICE_CONTRACT "FB8 eki"). New pools use it; v1–v5 stay readable and keep working. Same 20-minute pools. */
export const LOCAL_DEV_CONTRACT_V6 = "lc_dev_contract_v6";
/** FB11 (14 Dec, owner decision): lc_dev_contract_v6 with minRouteOptions 1 in every slot, so single-route jobs come back in
 * all slots (ROUTE_CHOICE_CONTRACT "FB11 eki"). Pay, XP, ranges, costs, pools and route_choice_v3 unchanged; v1–v6 keep working. */
export const LOCAL_DEV_CONTRACT_V7 = "lc_dev_contract_v7";
/** İ6 pool timing of lc_dev_contract_v4 (candidate): a new pool of 5 every 20 minutes, offers live for the whole epoch. */
export const DEV_CONTRACT_V4_POOL = { epochDurationMs: 1200000, offerTtlMs: 1200000 } as const;

/** Emulator-only candidates. Not production defaults. Route distance/unit remain OWNER HOLD. */
export const DEV_FIRST_CONTRACT_CANDIDATES = {
  originCityId: "izmir",
  destinationCityId: "istanbul",
  cargoId: "lc_dev_general_freight_v1",
  quantity: 1000,
  unit: "kg",
  cargoCapability: "road_freight",
  truckCapability: "road_freight",
  driverCapability: "road_driver",
  rewardPerUnit: 1,
  expectedReward: 1000,
  xp: 1,
  durationMs: 5000,
  epochDurationMs: 3600000,
  offerTtlMs: 3600000,
  minLevel: 1,
} as const;
