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
/** FB12 (14 Dec): lc_dev_contract_v7 with varied cargo (cargo_draw_v1): each offer draws its cargo and weight (kg) from its slot's
 * set (CONTRACT_CONTRACT "FB12 eki"). Pay, XP, costs, durations, ranges, pools and routes unchanged; v1–v7 keep working. */
export const LOCAL_DEV_CONTRACT_V8 = "lc_dev_contract_v8";
/** İ10 (20 Dec): lc_dev_contract_v8 pinned to road_events_v3 (clear roads on motorways) with _v9 template ids (ROUTE_CHOICE_CONTRACT
 * "İ10 eki"). Pay, XP, costs, durations, ranges, pools, routes and the cargo draw unchanged; v1–v8 keep working. */
export const LOCAL_DEV_CONTRACT_V9 = "lc_dev_contract_v9";
/** City character (24 Dec, owner decision): lc_dev_contract_v9 with cargo_draw_v2 (a city's typical cargo in half of the jobs leaving
 * it) and dry food in the dry slots, _v10 template ids (CONTRACT_CONTRACT "Şehir karakteri eki"). Pay, XP, costs, durations,
 * ranges, pools, routes, events and the cold slots unchanged; v1–v9 keep working. */
export const LOCAL_DEV_CONTRACT_V10 = "lc_dev_contract_v10";
/** Growing pools (25 Dec, owner decision "jobs grow with trucks"): lc_dev_contract_v10 with offer_pool_v1: 5 offers for one truck and 2
 * more for each further truck (11 at most), no route twice in a list and the routes of the last 3 lists drawn less often
 * (CONTRACT_CONTRACT "Tır sayısıyla büyüyen havuz eki"), under road_events_v4 (ten kinds of events). Slots 0–4, pay, XP, costs and durations unchanged; v1–v10 keep working. */
export const LOCAL_DEV_CONTRACT_V11 = "lc_dev_contract_v11";
/** A world that makes sense (26 Dec): lc_dev_contract_v11 pinned to road_events_v5 (hours, days and weather areas; ROUTE_CHOICE_CONTRACT
 * "Mantıklı dünya eki"), _v12 template ids. Pay, XP, costs, durations, ranges, pools, routes and cargo unchanged; v1–v11 keep working. */
export const LOCAL_DEV_CONTRACT_V12 = "lc_dev_contract_v12";
/** The catalog new offer pools come from (generateCompanyContractOffers). */
export const NEW_OFFER_CONTRACT_VERSION = LOCAL_DEV_CONTRACT_V12;
/** Görev 8 (ROUTE_CHOICE_CONTRACT "Görev 8 eki"): the msPerDriveMinute of NEW_OFFER_CONTRACT_VERSION's roadNetwork. getMyRoadEvents
 * gives each event's extraMs with it ("for new jobs"); a unit test keeps it equal to the catalog's value. */
export const NEW_OFFER_MS_PER_DRIVE_MINUTE = 800;
/** FB12: cargo ids (fixed; the client names them) and weight ranges in kg, multiples of DEV_CARGO_STEP_KG. Every truck the dev
 * world sells is lc_starter_truck (lc_dev_fleet_v2, 5,000 kg), so no range goes above 5,000 kg. */
export const DEV_CARGO_STEP_KG = 500;
export const DEV_GENERAL_CARGO_V1 = [
  { cargoId: "lc_cargo_general_v1", minQuantity: 1500, maxQuantity: 5000 },
  { cargoId: "lc_cargo_textiles_v1", minQuantity: 1000, maxQuantity: 3500 },
  { cargoId: "lc_cargo_machinery_v1", minQuantity: 2500, maxQuantity: 5000 },
  { cargoId: "lc_cargo_building_v1", minQuantity: 3000, maxQuantity: 5000 },
  { cargoId: "lc_cargo_furniture_v1", minQuantity: 1000, maxQuantity: 3000 },
] as const;
export const DEV_COLD_CARGO_V1 = [
  { cargoId: "lc_cargo_frozen_food_v1", minQuantity: 2000, maxQuantity: 5000 },
  { cargoId: "lc_cargo_fresh_produce_v1", minQuantity: 1500, maxQuantity: 4500 },
  { cargoId: "lc_cargo_dairy_v1", minQuantity: 2000, maxQuantity: 5000 },
  { cargoId: "lc_cargo_pharma_v1", minQuantity: 500, maxQuantity: 2000 },
] as const;
/** City character: the dry set of lc_dev_contract_v10, the FB12 set plus dry food (last, so the pay basis stays general cargo). */
export const DEV_GENERAL_CARGO_V2 = [
  ...DEV_GENERAL_CARGO_V1,
  { cargoId: "lc_cargo_dry_food_v1", minQuantity: 1500, maxQuantity: 5000 },
] as const;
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
