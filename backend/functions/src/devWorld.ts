import { configHash, EconomyConfig, validateConfig } from "./economyModel";
import { LOCAL_DEV_ECONOMY_VERSION } from "./economy";
import { DEV_FLEET_V2_CITIES, devFleetV2Document, LOCAL_DEV_FLEET_V2, validateDevFleetV2 } from "./devFleetCatalog";
import { LOCAL_DEV_FLEET_VERSION } from "./fleet";
import { validateCatalog, digest } from "./logisticsModel";
import { contractRouteFromNetworkV2, devRouteNetworkV2Document, LOCAL_DEV_ROUTE_NETWORK_V2, validateDevRouteNetworkV2 } from "./devRouteNetworkV2";
import { assertContractRoutesOnNetwork, ROUTE_NETWORK_COLLECTION } from "./routeNetworkModel";
import { validateCostCatalog } from "./operatingCosts";
import { validateContractConfig } from "./contractModel";
import { validateDeliveryRules } from "./deliveryModel";
import { DEV_CONTRACT_V4_POOL, DEV_FIRST_CONTRACT_CANDIDATES as C, LOCAL_DEV_CONTRACT_V2, LOCAL_DEV_CONTRACT_V3, LOCAL_DEV_CONTRACT_V4, LOCAL_DEV_CONTRACT_V5, LOCAL_DEV_CONTRACT_V6, LOCAL_DEV_CONTRACT_V7, LOCAL_DEV_CONTRACT_V8, LOCAL_DEV_CONTRACT_V9, LOCAL_DEV_CONTRACT_V10, LOCAL_DEV_CONTRACT_V11, LOCAL_DEV_CONTRACT_V12, LOCAL_DEV_CONTRACT_VERSION, DEV_CARGO_STEP_KG, DEV_COLD_CARGO_V1, DEV_GENERAL_CARGO_V1, DEV_GENERAL_CARGO_V2 } from "./devContractIds";
import { CITY_CARGO_V1, TYPICAL_CARGO_SHARE_BPS } from "./cityCargo";
import { ROAD_EVENT_POLICY_V1, ROAD_EVENT_POLICY_V2, ROAD_EVENT_POLICY_V3, ROAD_EVENT_POLICY_V4, ROAD_EVENT_POLICY_V5, roadEventPolicyHash } from "./roadEventsModel";
import { ROUTE_CHOICE_POLICY, ROUTE_CHOICE_POLICY_V2, ROUTE_CHOICE_POLICY_V3 } from "./routePlanModel";
import { ROAD_NETWORK_COLLECTION, TR_ROAD_NETWORK_VERSION, trRoadNetwork, trRoadNetworkDigest, trRoadNetworkDocument } from "./roadNetworkModel";
import { assertRoadConfigOnNetwork, validateRoadContractConfig } from "./roadContractModel";
import { ROUTING_RULES_POLICY, validateRoutingDeliveryRules } from "./deliveryModel";
import { WAREHOUSE_BONUS_POLICY } from "./warehouseBonus";
import { devFacilityCatalogDocument, devOfflineRulesDocument } from "./devFacilityCatalog";
import { devStaffCatalogDocument } from "./devStaffCatalog";
import { validateFacilityCatalog } from "./facilityModel";
import { validateStaffCatalog } from "./staffModel";
import { validateOfflineRules } from "./offlineEarningsModel";
import { LOCAL_DEV_FACILITY_VERSION, LOCAL_DEV_OFFLINE_RULES_VERSION, LOCAL_DEV_STAFF_VERSION } from "./facility";
import { devDailyQuestRulesDocument } from "./devDailyQuests";
import { DAILY_QUEST_RULES_COLLECTION, LOCAL_DEV_DAILY_QUEST_RULES_V2, LOCAL_DEV_DAILY_QUEST_RULES_V3, LOCAL_DEV_DAILY_QUEST_RULES_V4, LOCAL_DEV_DAILY_QUEST_RULES_V5, LOCAL_DEV_DAILY_QUEST_RULES_VERSION } from "./dailyQuests";
import { devCommerceCatalogDocument, devCommerceCatalogV2Document, LOCAL_DEV_COMMERCE_V2, LOCAL_DEV_COMMERCE_VERSION } from "./devCommerceCatalog";
import { validateCommerceCatalog } from "./commerceModel";
import { validateDailyQuestRules } from "./dailyQuestsModel";
import { catalogApproval } from "./runtimeEnvironment";

/** Full emulator dev world (seed + tests). UNAPPROVED CANDIDATE numbers from docs/design/v2-ekonomi-tablosu.md
 * (§2 R1/R2 net, §7 thresholds). Not a runtime default: callables only read the seeded, validated documents.
 * Every document is self-validated through the same model the callables use, in dependency order.
 */
export const LOCAL_DEV_COST_CATALOG_VERSION = "lc_dev_operating_cost_v1";

export function devEconomyDocument(): Record<string, unknown> {
  return {
    schemaVersion: 1, version: LOCAL_DEV_ECONOMY_VERSION, approval: catalogApproval(), currency: "LGC", scale: 2,
    maxBalance: 100000000000, startingBalance: 1500000, maxXp: 1000000, initialXp: 0,
    thresholds: [0, 100, 250, 500, 850, 1300, 1900, 2600, 3500, 4600], rulesVersion: "synthetic_v1",
  };
}

/** lc_dev_fleet_v1: the catalog provisionCompanyStarterFleet pins; the repin moves companies to lc_dev_fleet_v2. */
export function devFleetV1Document(): Record<string, unknown> {
  return {
    schemaVersion: 1, version: LOCAL_DEV_FLEET_VERSION, approval: catalogApproval(),
    assets: [{ id: "lc_starter_truck", kind: "truck" }, { id: "lc_starter_driver", kind: "driver" }],
    starter: { packageVersion: "lc_starter_pkg_v1", truck: "lc_starter_truck", driver: "lc_starter_driver" },
    cities: [...DEV_FLEET_V2_CITIES], warehouses: [],
  };
}

/** R1 (net 3100 LGC) and R2 (net 8200 LGC) money in minor units; costs fuel/driver/maintenance/toll. */
const TIERS = {
  r1: { gross: 450000, costs: { fuelCost: 70000, driverCost: 40000, maintenanceCost: 20000, tollCost: 10000 }, durationMs: 120000, xp: 20 },
  r2: { gross: 1200000, costs: { fuelCost: 190000, driverCost: 100000, maintenanceCost: 50000, tollCost: 40000 }, durationMs: 600000, xp: 35 },
} as const;
/** Domestic ROAD jobs. Four start in ankara (the v2.0 start city and dev facility city), so the warehouse bonus is
 * visible; two of those are cold chain. One inbound job (istanbul-ankara) shows a contract without the bonus.
 */
export const DEV_WORLD_JOBS = [
  { id: "lc_dev_job_ankara_bursa_v1", routeId: "ankara-bursa", tier: "r1", coldChain: false },
  { id: "lc_dev_job_ankara_antalya_cold_v1", routeId: "ankara-antalya", tier: "r1", coldChain: true },
  { id: "lc_dev_job_ankara_istanbul_v1", routeId: "ankara-istanbul", tier: "r2", coldChain: false },
  { id: "lc_dev_job_ankara_adana_cold_v1", routeId: "ankara-adana", tier: "r2", coldChain: true },
  { id: "lc_dev_job_istanbul_ankara_v1", routeId: "istanbul-ankara", tier: "r2", coldChain: false },
] as const;

/** İ2 candidate numbers (CONTRACT_CONTRACT / OPERATING_COST_CONTRACT İ2 eki); İ6 retunes them. Minor units. */
export const LOCAL_DEV_COST_CATALOG_V2 = "lc_dev_operating_cost_v2";
export const ROAD_RATES = { fuelPerKm: 230, maintenancePerKm: 65, tollPerMotorwayKm: 60, driverPerDriveHour: 10000 } as const;
export const ROAD_TIMING = { msPerDriveMinute: 600, minDurationMs: 30000, maxDurationMs: 1800000 } as const;
/** İ3 route choice (lc_dev_contract_v3): at most two reroutes per delivery (candidate; İ6 tunes it). */
export const ROUTE_CHOICE_LIMITS = { maxReroutes: 2 } as const;
const ROAD_TIERS = {
  regional: { minKm: 100, maxKm: 400, rewardPerUnitPerKmMilli: 1500, xpBase: 10, xpPer100Km: 3 },
  long: { minKm: 400, maxKm: 1300, rewardPerUnitPerKmMilli: 2000, xpBase: 15, xpPer100Km: 4 },
} as const;
export const START_CITY_ID = "tr-06-ankara";
/** Pool slots of lc_dev_contract_v2: three leave the start city (one cold), two start anywhere in Türkiye. */
export const DEV_ROAD_JOBS = [
  { id: "lc_tr_job_regional_ankara_v1", originCityId: START_CITY_ID, tier: "regional", coldChain: false },
  { id: "lc_tr_job_regional_ankara_cold_v1", originCityId: START_CITY_ID, tier: "regional", coldChain: true },
  { id: "lc_tr_job_long_ankara_v1", originCityId: START_CITY_ID, tier: "long", coldChain: false },
  { id: "lc_tr_job_regional_any_v1", originCityId: "any", tier: "regional", coldChain: false },
  { id: "lc_tr_job_long_any_cold_v1", originCityId: "any", tier: "long", coldChain: true },
] as const;

/** İ6 economy tuning (docs/design/v2-ekonomi-tablosu.md "İ6"). UNAPPROVED CANDIDATE numbers, minor units.
 * Costs: tolls up so the no-motorway route saves money, driver per hour slightly down; with the route_choice_v2 speed premium
 * the fastest route pays for its tolls with time. */
export const LOCAL_DEV_COST_CATALOG_V3 = "lc_dev_operating_cost_v3";
export const ROAD_RATES_V3 = { fuelPerKm: 170, maintenancePerKm: 50, tollPerMotorwayKm: 180, driverPerDriveHour: 9000 } as const;
export const ROUTE_CHOICE_LIMITS_V4 = { maxReroutes: 2 } as const;
/** İ6: one drive hour = 48 s of game time (was 36 s): a 20-minute pool of 5 keeps one truck busy (~26 min), so a session earns
 * what the Day-1 table expects; the shortest near-Ankara job takes 1.5 min, a 1300 km haul about 15 min. */
export const ROAD_TIMING_V4 = { msPerDriveMinute: 800, minDurationMs: 30000, maxDurationMs: 1800000 } as const;
const ROAD_TIERS_V4 = {
  near: { minKm: 80, maxKm: 300, rewardPerUnitPerKmMilli: 1450, xpBase: 12, xpPer100Km: 3 },
  regional: { minKm: 100, maxKm: 480, rewardPerUnitPerKmMilli: 1450, xpBase: 12, xpPer100Km: 3 },
  regionalAny: { minKm: 100, maxKm: 400, rewardPerUnitPerKmMilli: 1450, xpBase: 12, xpPer100Km: 3 },
  long: { minKm: 400, maxKm: 1300, rewardPerUnitPerKmMilli: 1600, xpBase: 15, xpPer100Km: 4 },
} as const;
/** Pool slots of lc_dev_contract_v4. Slot 0 (near Ankara) may offer a single route when the map has no alternative
 * (OWNER DECISION pending, ROUTE_CHOICE_CONTRACT "İ6 eki"); every other slot keeps the 2–3 route rule. */
export const DEV_ROAD_JOBS_V4 = [
  { id: "lc_tr_job_near_ankara_v4", originCityId: START_CITY_ID, tier: "near", coldChain: false, minRouteOptions: 1 },
  { id: "lc_tr_job_regional_ankara_cold_v4", originCityId: START_CITY_ID, tier: "regional", coldChain: true, minRouteOptions: 2 },
  { id: "lc_tr_job_long_ankara_v4", originCityId: START_CITY_ID, tier: "long", coldChain: false, minRouteOptions: 2 },
  { id: "lc_tr_job_regional_any_v4", originCityId: "any", tier: "regionalAny", coldChain: false, minRouteOptions: 2 },
  { id: "lc_tr_job_long_any_cold_v4", originCityId: "any", tier: "long", coldChain: true, minRouteOptions: 2 },
] as const;

/** İ6b (owner APPROVED 12 Dec 2026, docs/design/v2-ekonomi-tablosu.md "İ6b"): near/regional 1.30 LGC/km, XP 10 + 2/100 km;
 * long 400–900 km, 1.10 LGC/km, XP 12 + 2/100 km. Everything else as lc_dev_contract_v4. */
export const ROAD_TIERS_V5 = {
  near: { minKm: 80, maxKm: 300, rewardPerUnitPerKmMilli: 1300, xpBase: 10, xpPer100Km: 2 },
  regional: { minKm: 100, maxKm: 480, rewardPerUnitPerKmMilli: 1300, xpBase: 10, xpPer100Km: 2 },
  regionalAny: { minKm: 100, maxKm: 400, rewardPerUnitPerKmMilli: 1300, xpBase: 10, xpPer100Km: 2 },
  long: { minKm: 400, maxKm: 900, rewardPerUnitPerKmMilli: 1100, xpBase: 12, xpPer100Km: 2 },
} as const;
/** Pool slots of lc_dev_contract_v5: the v4 slots under new template ids. */
export const DEV_ROAD_JOBS_V5 = DEV_ROAD_JOBS_V4.map(j => ({ ...j, id: j.id.replace(/_v4$/, "_v5") }));

/** FB8 (13 Dec): pool slots of lc_dev_contract_v6, the v5 slots (same pay, XP, ranges and minRouteOptions) under new ids. */
export const DEV_ROAD_JOBS_V6 = DEV_ROAD_JOBS_V4.map(j => ({ ...j, id: j.id.replace(/_v4$/, "_v6") }));

/** FB11 (14 Dec, owner decision (a) for every job type): pool slots of lc_dev_contract_v7, the v6 slots under new ids with
 * minRouteOptions 1 everywhere, so a pair without a meaningful second route is offered with the shortest route only. */
export const DEV_ROAD_JOBS_V7 = DEV_ROAD_JOBS_V4.map(j => ({ ...j, id: j.id.replace(/_v4$/, "_v7"), minRouteOptions: 1 as const }));

/** FB12 (14 Dec): pool slots of lc_dev_contract_v8, the v7 slots under new ids; each offer draws its cargo and weight from its
 * slot's set (cold slots from the cold-chain set, the others from the general set). */
export const DEV_ROAD_JOBS_V8 = DEV_ROAD_JOBS_V4.map(j => ({ ...j, id: j.id.replace(/_v4$/, "_v8"), minRouteOptions: 1 as const,
  cargoOptions: (j.coldChain ? DEV_COLD_CARGO_V1 : DEV_GENERAL_CARGO_V1).map(o => ({ ...o })) }));

/** İ10 (20 Dec): pool slots of lc_dev_contract_v9, the v8 slots (cargo options included) under new ids. */
export const DEV_ROAD_JOBS_V9 = DEV_ROAD_JOBS_V8.map(j => ({ ...j, id: j.id.replace(/_v8$/, "_v9"), cargoOptions: j.cargoOptions.map(o => ({ ...o })) }));

/** City character (24 Dec): pool slots of lc_dev_contract_v10, the v9 slots under new ids; the dry slots can also draw dry food. */
export const DEV_ROAD_JOBS_V10 = DEV_ROAD_JOBS_V9.map(j => ({ ...j, id: j.id.replace(/_v9$/, "_v10"),
  cargoOptions: (j.coldChain ? DEV_COLD_CARGO_V1 : DEV_GENERAL_CARGO_V2).map(o => ({ ...o })) }));

/** Growing pools (25 Dec): lc_dev_contract_v11, the v10 slots under new ids, then the slots a 2nd, 3rd and 4th truck open (two each).
 * Every size keeps at least half of the jobs leaving the HQ and about 4 cold jobs in 10. */
const v11 = (from: number, id: string, change: { originCityId?: string; coldChain?: boolean; tier?: keyof typeof ROAD_TIERS_V5 } = {}) => {
  const coldChain = change.coldChain ?? DEV_ROAD_JOBS_V10[from]!.coldChain;
  return { ...DEV_ROAD_JOBS_V10[from]!, ...change, id: `lc_tr_job_${id}_v11`, from, coldChain,
    cargoOptions: (coldChain ? DEV_COLD_CARGO_V1 : DEV_GENERAL_CARGO_V2).map(o => ({ ...o })) };
};
export const DEV_ROAD_JOBS_V11 = [
  ...DEV_ROAD_JOBS_V10.map((j, slot) => v11(slot, j.id.slice("lc_tr_job_".length, -"_v10".length))),
  v11(0, "near_ankara_2"), v11(3, "regional_any_cold", { coldChain: true }),
  v11(0, "regional_ankara", { tier: "regional" }), v11(2, "long_any", { originCityId: "any" }),
  v11(1, "regional_ankara_cold_2"), v11(3, "regional_any_2"),
];
/** 26 Dec: pool slots of lc_dev_contract_v12, the v11 slots under new ids. */
export const DEV_ROAD_JOBS_V12 = DEV_ROAD_JOBS_V11.map(j => ({ ...j, id: j.id.replace(/_v11$/, "_v12"), cargoOptions: j.cargoOptions.map(o => ({ ...o })) }));
export const DEV_OFFER_POOL_V11 = { policy: "offer_pool_v1", baseOffers: 5, offersPerExtraTruck: 2, recentPools: 3, freshWeight: 6 } as const;

export type SeedDocument = { path: string; data: Record<string, unknown> };

/** Builds and validates every dev-world document. Order = write order. */
export function devWorldDocuments(): SeedDocument[] {
  const economyDoc = devEconomyDocument();
  const economy: EconomyConfig = validateConfig(economyDoc, LOCAL_DEV_ECONOMY_VERSION);
  const fleetV1 = devFleetV1Document();
  validateCatalog(fleetV1, LOCAL_DEV_FLEET_VERSION);
  const fleetV2Doc = devFleetV2Document(), logistics = validateDevFleetV2(fleetV2Doc);
  const networkDoc = devRouteNetworkV2Document(), network = validateDevRouteNetworkV2(networkDoc);
  const routes = [...new Set(DEV_WORLD_JOBS.map(j => j.routeId))].map(contractRouteFromNetworkV2);
  const cargo = { id: C.cargoId, unit: "kg", capability: C.cargoCapability };
  const costDoc = {
    schemaVersion: 1, version: LOCAL_DEV_COST_CATALOG_VERSION, approval: catalogApproval(),
    economyVersion: economy.version, economyHash: configHash(economy), logisticsVersion: logistics.version, logisticsHash: digest(logistics),
    policy: "synthetic_net_claim_v1", currency: economy.currency, scale: economy.scale, maxCost: 10000000,
    entries: DEV_WORLD_JOBS.map(j => ({ templateId: j.id, routeId: j.routeId, cargoId: cargo.id, costs: { ...TIERS[j.tier].costs } })),
  };
  const costs = validateCostCatalog(costDoc, LOCAL_DEV_COST_CATALOG_VERSION, logistics, economy);
  const contractDoc = {
    schemaVersion: 2, version: LOCAL_DEV_CONTRACT_VERSION, approval: catalogApproval(),
    logisticsVersion: logistics.version, logisticsHash: digest(logistics), economyVersion: economy.version, economyHash: configHash(economy),
    epochDurationMs: C.epochDurationMs, offerTtlMs: C.offerTtlMs, maxOffers: DEV_WORLD_JOBS.length, maxAcceptedPerEpoch: DEV_WORLD_JOBS.length,
    routes, cargo: [cargo],
    // Every job is minLevel 1: offer generation checks eligibility for the whole pool.
    templates: DEV_WORLD_JOBS.map(j => ({ id: j.id, routeId: j.routeId, cargoId: cargo.id, quantity: C.quantity,
      rewardPerUnit: TIERS[j.tier].gross / C.quantity, minLevel: 1, truckCapability: C.truckCapability,
      driverCapability: C.driverCapability, trailerCapability: null, coldChain: j.coldChain })),
    costCatalogVersion: costs.version, costCatalogHash: digest(costs), warehouseBonusPolicy: WAREHOUSE_BONUS_POLICY,
  };
  const config = validateContractConfig(contractDoc, LOCAL_DEV_CONTRACT_VERSION, logistics, economy);
  assertContractRoutesOnNetwork(config, network);
  const rulesDoc = {
    schemaVersion: 1, version: LOCAL_DEV_CONTRACT_VERSION, approval: catalogApproval(),
    contractConfigHash: digest(config), logisticsHash: config.logisticsHash, economyHash: config.economyHash,
    routes: DEV_WORLD_JOBS.map(j => ({ routeId: j.routeId, cargoId: cargo.id, durationMs: TIERS[j.tier].durationMs, xp: TIERS[j.tier].xp })),
  };
  for (const route of config.routes) {
    validateDeliveryRules(rulesDoc, { configVersion: config.version, configHash: digest(config), logisticsHash: config.logisticsHash,
      economyHash: config.economyHash, route, cargo: config.cargo[0]! } as unknown as Parameters<typeof validateDeliveryRules>[1]);
  }
  // İ2 network world: road network, rate cost catalog, network contract catalog, routing delivery rules.
  const roadDoc = trRoadNetworkDocument(), road = trRoadNetwork();
  const costV2Doc = {
    schemaVersion: 2, version: LOCAL_DEV_COST_CATALOG_V2, approval: catalogApproval(),
    economyVersion: economy.version, economyHash: configHash(economy), logisticsVersion: logistics.version, logisticsHash: digest(logistics),
    policy: "synthetic_net_claim_v1", currency: economy.currency, scale: economy.scale, maxCost: 10000000, rates: { ...ROAD_RATES },
  };
  const costsV2 = validateCostCatalog(costV2Doc, LOCAL_DEV_COST_CATALOG_V2, logistics, economy);
  const contractV2Doc = {
    schemaVersion: 2, version: LOCAL_DEV_CONTRACT_V2, approval: catalogApproval(),
    logisticsVersion: logistics.version, logisticsHash: digest(logistics), economyVersion: economy.version, economyHash: configHash(economy),
    epochDurationMs: C.epochDurationMs, offerTtlMs: C.offerTtlMs, maxOffers: DEV_ROAD_JOBS.length, maxAcceptedPerEpoch: DEV_ROAD_JOBS.length,
    roadNetwork: { version: TR_ROAD_NETWORK_VERSION, hash: trRoadNetworkDigest(), routeKind: "shortest", ...ROAD_TIMING },
    cargo: [cargo],
    templates: DEV_ROAD_JOBS.map(j => ({ id: j.id, originCityId: j.originCityId, ...ROAD_TIERS[j.tier], cargoId: cargo.id, quantity: C.quantity,
      minLevel: 1, truckCapability: C.truckCapability, driverCapability: C.driverCapability, trailerCapability: null, coldChain: j.coldChain })),
    costCatalogVersion: costsV2.version, costCatalogHash: digest(costsV2), warehouseBonusPolicy: WAREHOUSE_BONUS_POLICY,
  };
  const configV2 = validateRoadContractConfig(contractV2Doc, LOCAL_DEV_CONTRACT_V2, logistics, economy);
  assertRoadConfigOnNetwork(configV2, road);
  const rulesV2Doc = {
    schemaVersion: 2, version: LOCAL_DEV_CONTRACT_V2, approval: catalogApproval(), contractConfigHash: digest(configV2),
    logisticsHash: configV2.logisticsHash, economyHash: configV2.economyHash, policy: ROUTING_RULES_POLICY,
  };
  validateRoutingDeliveryRules(rulesV2Doc, { configVersion: configV2.version, configHash: digest(configV2), logisticsHash: configV2.logisticsHash, economyHash: configV2.economyHash });
  // İ3: route-choice catalog on the same network and cost catalog; same templates as v2.
  const contractV3Doc = { ...contractV2Doc, version: LOCAL_DEV_CONTRACT_V3,
    roadNetwork: { ...contractV2Doc.roadNetwork, routePolicy: ROUTE_CHOICE_POLICY, eventPolicy: ROAD_EVENT_POLICY_V1, eventPolicyHash: roadEventPolicyHash(ROAD_EVENT_POLICY_V1),
      maxReroutes: ROUTE_CHOICE_LIMITS.maxReroutes } };
  const configV3 = validateRoadContractConfig(contractV3Doc, LOCAL_DEV_CONTRACT_V3, logistics, economy);
  assertRoadConfigOnNetwork(configV3, road, costsV2, economy.maxXp);
  const rulesV3Doc = { ...rulesV2Doc, version: LOCAL_DEV_CONTRACT_V3, contractConfigHash: digest(configV3) };
  validateRoutingDeliveryRules(rulesV3Doc, { configVersion: configV3.version, configHash: digest(configV3), logisticsHash: configV3.logisticsHash, economyHash: configV3.economyHash });
  // İ6: economy-tuned route-choice catalog on its own cost catalog; v1–v3 documents stay unchanged.
  const costV3Doc = { ...costV2Doc, version: LOCAL_DEV_COST_CATALOG_V3, rates: { ...ROAD_RATES_V3 } };
  const costsV3 = validateCostCatalog(costV3Doc, LOCAL_DEV_COST_CATALOG_V3, logistics, economy);
  const contractV4Doc = {
    schemaVersion: 2, version: LOCAL_DEV_CONTRACT_V4, approval: catalogApproval(),
    logisticsVersion: logistics.version, logisticsHash: digest(logistics), economyVersion: economy.version, economyHash: configHash(economy),
    epochDurationMs: DEV_CONTRACT_V4_POOL.epochDurationMs, offerTtlMs: DEV_CONTRACT_V4_POOL.offerTtlMs,
    maxOffers: DEV_ROAD_JOBS_V4.length, maxAcceptedPerEpoch: DEV_ROAD_JOBS_V4.length,
    roadNetwork: { version: TR_ROAD_NETWORK_VERSION, hash: trRoadNetworkDigest(), routeKind: "shortest", ...ROAD_TIMING_V4,
      routePolicy: ROUTE_CHOICE_POLICY_V2, eventPolicy: ROAD_EVENT_POLICY_V2, eventPolicyHash: roadEventPolicyHash(ROAD_EVENT_POLICY_V2),
      maxReroutes: ROUTE_CHOICE_LIMITS_V4.maxReroutes },
    cargo: [cargo],
    templates: DEV_ROAD_JOBS_V4.map(j => ({ id: j.id, originCityId: j.originCityId, ...ROAD_TIERS_V4[j.tier], cargoId: cargo.id, quantity: C.quantity,
      minLevel: 1, truckCapability: C.truckCapability, driverCapability: C.driverCapability, trailerCapability: null, coldChain: j.coldChain,
      minRouteOptions: j.minRouteOptions })),
    costCatalogVersion: costsV3.version, costCatalogHash: digest(costsV3), warehouseBonusPolicy: WAREHOUSE_BONUS_POLICY,
  };
  const configV4 = validateRoadContractConfig(contractV4Doc, LOCAL_DEV_CONTRACT_V4, logistics, economy);
  assertRoadConfigOnNetwork(configV4, road, costsV3, economy.maxXp);
  const rulesV4Doc = { ...rulesV2Doc, version: LOCAL_DEV_CONTRACT_V4, contractConfigHash: digest(configV4) };
  validateRoutingDeliveryRules(rulesV4Doc, { configVersion: configV4.version, configHash: digest(configV4), logisticsHash: configV4.logisticsHash, economyHash: configV4.economyHash });
  // İ6b: the approved economy catalog. Same rules, costs and pools as v4; pay, XP and the long range change.
  const contractV5Doc = { ...contractV4Doc, version: LOCAL_DEV_CONTRACT_V5,
    templates: DEV_ROAD_JOBS_V5.map(j => ({ id: j.id, originCityId: j.originCityId, ...ROAD_TIERS_V5[j.tier], cargoId: cargo.id, quantity: C.quantity,
      minLevel: 1, truckCapability: C.truckCapability, driverCapability: C.driverCapability, trailerCapability: null, coldChain: j.coldChain,
      minRouteOptions: j.minRouteOptions })) };
  const configV5 = validateRoadContractConfig(contractV5Doc, LOCAL_DEV_CONTRACT_V5, logistics, economy);
  assertRoadConfigOnNetwork(configV5, road, costsV3, economy.maxXp);
  const rulesV5Doc = { ...rulesV2Doc, version: LOCAL_DEV_CONTRACT_V5, contractConfigHash: digest(configV5) };
  validateRoutingDeliveryRules(rulesV5Doc, { configVersion: configV5.version, configHash: digest(configV5), logisticsHash: configV5.logisticsHash, economyHash: configV5.economyHash });
  // FB8: v5 under route_choice_v3 (only meaningful fastest / no-motorway options); v5 stays unchanged.
  const contractV6Doc = { ...contractV5Doc, version: LOCAL_DEV_CONTRACT_V6, roadNetwork: { ...contractV5Doc.roadNetwork, routePolicy: ROUTE_CHOICE_POLICY_V3 },
    templates: contractV5Doc.templates.map((t, slot) => ({ ...t, id: DEV_ROAD_JOBS_V6[slot]!.id })) };
  const configV6 = validateRoadContractConfig(contractV6Doc, LOCAL_DEV_CONTRACT_V6, logistics, economy);
  assertRoadConfigOnNetwork(configV6, road, costsV3, economy.maxXp);
  const rulesV6Doc = { ...rulesV2Doc, version: LOCAL_DEV_CONTRACT_V6, contractConfigHash: digest(configV6) };
  validateRoutingDeliveryRules(rulesV6Doc, { configVersion: configV6.version, configHash: digest(configV6), logisticsHash: configV6.logisticsHash, economyHash: configV6.economyHash });
  // FB11: v6 with minRouteOptions 1 in every slot (single-route jobs everywhere); v6 stays unchanged.
  const contractV7Doc = { ...contractV6Doc, version: LOCAL_DEV_CONTRACT_V7,
    templates: contractV6Doc.templates.map((t, slot) => ({ ...t, id: DEV_ROAD_JOBS_V7[slot]!.id, minRouteOptions: DEV_ROAD_JOBS_V7[slot]!.minRouteOptions })) };
  const configV7 = validateRoadContractConfig(contractV7Doc, LOCAL_DEV_CONTRACT_V7, logistics, economy);
  assertRoadConfigOnNetwork(configV7, road, costsV3, economy.maxXp);
  const rulesV7Doc = { ...rulesV2Doc, version: LOCAL_DEV_CONTRACT_V7, contractConfigHash: digest(configV7) };
  validateRoutingDeliveryRules(rulesV7Doc, { configVersion: configV7.version, configHash: digest(configV7), logisticsHash: configV7.logisticsHash, economyHash: configV7.economyHash });
  // FB12: v7 with varied cargo and weight per offer (cargo_draw_v1); pay basis (cargoId of the first option, quantity 1000), pay, XP,
  // costs and routes unchanged. v7 stays unchanged.
  const drawCargo = [...DEV_GENERAL_CARGO_V1, ...DEV_COLD_CARGO_V1].map(o => ({ id: o.cargoId, unit: "kg", capability: C.cargoCapability }));
  const contractV8Doc = { ...contractV7Doc, version: LOCAL_DEV_CONTRACT_V8, cargo: drawCargo,
    cargoDraw: { policy: "cargo_draw_v1", stepQuantity: DEV_CARGO_STEP_KG, coldCargoIds: DEV_COLD_CARGO_V1.map(o => o.cargoId) },
    templates: contractV7Doc.templates.map((t, slot) => ({ ...t, id: DEV_ROAD_JOBS_V8[slot]!.id, cargoId: DEV_ROAD_JOBS_V8[slot]!.cargoOptions[0]!.cargoId,
      cargoOptions: DEV_ROAD_JOBS_V8[slot]!.cargoOptions })) };
  const configV8 = validateRoadContractConfig(contractV8Doc, LOCAL_DEV_CONTRACT_V8, logistics, economy);
  assertRoadConfigOnNetwork(configV8, road, costsV3, economy.maxXp);
  const rulesV8Doc = { ...rulesV2Doc, version: LOCAL_DEV_CONTRACT_V8, contractConfigHash: digest(configV8) };
  validateRoutingDeliveryRules(rulesV8Doc, { configVersion: configV8.version, configHash: digest(configV8), logisticsHash: configV8.logisticsHash, economyHash: configV8.economyHash });
  // İ10: v8 pinned to road_events_v3 (clear roads on motorways), _v9 template ids; pay, XP, costs, routes and cargo draw unchanged.
  const contractV9Doc = { ...contractV8Doc, version: LOCAL_DEV_CONTRACT_V9,
    roadNetwork: { ...contractV8Doc.roadNetwork, eventPolicy: ROAD_EVENT_POLICY_V3, eventPolicyHash: roadEventPolicyHash(ROAD_EVENT_POLICY_V3) },
    templates: contractV8Doc.templates.map((t, slot) => ({ ...t, id: DEV_ROAD_JOBS_V9[slot]!.id })) };
  const configV9 = validateRoadContractConfig(contractV9Doc, LOCAL_DEV_CONTRACT_V9, logistics, economy);
  assertRoadConfigOnNetwork(configV9, road, costsV3, economy.maxXp);
  const rulesV9Doc = { ...rulesV2Doc, version: LOCAL_DEV_CONTRACT_V9, contractConfigHash: digest(configV9) };
  validateRoutingDeliveryRules(rulesV9Doc, { configVersion: configV9.version, configHash: digest(configV9), logisticsHash: configV9.logisticsHash, economyHash: configV9.economyHash });
  // City character (24 Dec): v9 with the city's typical cargo (cargo_draw_v2) and dry food in the dry slots, _v10 template ids; pay,
  // XP, costs, routes, events and which slots are cold unchanged.
  const contractV10Doc = { ...contractV9Doc, version: LOCAL_DEV_CONTRACT_V10,
    cargo: [...DEV_GENERAL_CARGO_V2, ...DEV_COLD_CARGO_V1].map(o => ({ id: o.cargoId, unit: "kg", capability: C.cargoCapability })),
    cargoDraw: { ...contractV9Doc.cargoDraw, policy: "cargo_draw_v2", typicalShareBps: TYPICAL_CARGO_SHARE_BPS, cityCargo: CITY_CARGO_V1.map(c => ({ ...c })) },
    templates: contractV9Doc.templates.map((t, slot) => ({ ...t, id: DEV_ROAD_JOBS_V10[slot]!.id, cargoOptions: DEV_ROAD_JOBS_V10[slot]!.cargoOptions })) };
  const configV10 = validateRoadContractConfig(contractV10Doc, LOCAL_DEV_CONTRACT_V10, logistics, economy);
  assertRoadConfigOnNetwork(configV10, road, costsV3, economy.maxXp);
  const rulesV10Doc = { ...rulesV2Doc, version: LOCAL_DEV_CONTRACT_V10, contractConfigHash: digest(configV10) };
  validateRoutingDeliveryRules(rulesV10Doc, { configVersion: configV10.version, configHash: digest(configV10), logisticsHash: configV10.logisticsHash, economyHash: configV10.economyHash });
  // Growing pools (25 Dec): v10 with offer_pool_v1 and six more slots; the slots of a tier keep that tier's range, pay and XP. Pinned to
  // road_events_v4 (ten kinds of events).
  const contractV11Doc = { ...contractV10Doc, version: LOCAL_DEV_CONTRACT_V11, maxOffers: DEV_ROAD_JOBS_V11.length, maxAcceptedPerEpoch: DEV_ROAD_JOBS_V11.length,
    offerPool: { ...DEV_OFFER_POOL_V11 },
    roadNetwork: { ...contractV10Doc.roadNetwork, eventPolicy: ROAD_EVENT_POLICY_V4, eventPolicyHash: roadEventPolicyHash(ROAD_EVENT_POLICY_V4) },
    templates: DEV_ROAD_JOBS_V11.map(j => ({ ...contractV10Doc.templates[j.from]!, ...ROAD_TIERS_V5[j.tier], id: j.id, originCityId: j.originCityId,
      coldChain: j.coldChain, cargoId: j.cargoOptions[0]!.cargoId, cargoOptions: j.cargoOptions })) };
  const configV11 = validateRoadContractConfig(contractV11Doc, LOCAL_DEV_CONTRACT_V11, logistics, economy);
  assertRoadConfigOnNetwork(configV11, road, costsV3, economy.maxXp);
  const rulesV11Doc = { ...rulesV2Doc, version: LOCAL_DEV_CONTRACT_V11, contractConfigHash: digest(configV11) };
  validateRoutingDeliveryRules(rulesV11Doc, { configVersion: configV11.version, configHash: digest(configV11), logisticsHash: configV11.logisticsHash, economyHash: configV11.economyHash });
  // 26 Dec: v11 pinned to road_events_v5 (hours, days, weather areas), _v12 template ids; everything else unchanged.
  const contractV12Doc = { ...contractV11Doc, version: LOCAL_DEV_CONTRACT_V12,
    roadNetwork: { ...contractV11Doc.roadNetwork, eventPolicy: ROAD_EVENT_POLICY_V5, eventPolicyHash: roadEventPolicyHash(ROAD_EVENT_POLICY_V5) },
    templates: contractV11Doc.templates.map((t, slot) => ({ ...t, id: DEV_ROAD_JOBS_V12[slot]!.id })) };
  const configV12 = validateRoadContractConfig(contractV12Doc, LOCAL_DEV_CONTRACT_V12, logistics, economy);
  assertRoadConfigOnNetwork(configV12, road, costsV3, economy.maxXp);
  const rulesV12Doc = { ...rulesV2Doc, version: LOCAL_DEV_CONTRACT_V12, contractConfigHash: digest(configV12) };
  validateRoutingDeliveryRules(rulesV12Doc, { configVersion: configV12.version, configHash: digest(configV12), logisticsHash: configV12.logisticsHash, economyHash: configV12.economyHash });
  // İ6b: 2nd–4th truck and driver prices (COMMERCE_CONTRACT "İ6b eki").
  const commerceDoc = devCommerceCatalogDocument(economy, logistics);
  validateCommerceCatalog(commerceDoc, LOCAL_DEV_COMMERCE_VERSION, logistics, economy);
  const commerceV2Doc = devCommerceCatalogV2Document(economy, logistics);
  validateCommerceCatalog(commerceV2Doc, LOCAL_DEV_COMMERCE_V2, logistics, economy);
  const facilityDoc = devFacilityCatalogDocument(economy);
  const facility = validateFacilityCatalog(facilityDoc, LOCAL_DEV_FACILITY_VERSION, economy);
  const staffDoc = devStaffCatalogDocument(economy, facility);
  const staff = validateStaffCatalog(staffDoc, LOCAL_DEV_STAFF_VERSION, economy, facility);
  const offlineDoc = devOfflineRulesDocument(economy, facility, staff);
  validateOfflineRules(offlineDoc, LOCAL_DEV_OFFLINE_RULES_VERSION, economy, facility);
  const dailyDoc = devDailyQuestRulesDocument(economy);
  validateDailyQuestRules(dailyDoc, LOCAL_DEV_DAILY_QUEST_RULES_VERSION, economy);
  const dailyV2Doc = devDailyQuestRulesDocument(economy, LOCAL_DEV_DAILY_QUEST_RULES_V2);
  validateDailyQuestRules(dailyV2Doc, LOCAL_DEV_DAILY_QUEST_RULES_V2, economy);
  const dailyV3Doc = devDailyQuestRulesDocument(economy, LOCAL_DEV_DAILY_QUEST_RULES_V3);
  validateDailyQuestRules(dailyV3Doc, LOCAL_DEV_DAILY_QUEST_RULES_V3, economy);
  const dailyV4Doc = devDailyQuestRulesDocument(economy, LOCAL_DEV_DAILY_QUEST_RULES_V4);
  validateDailyQuestRules(dailyV4Doc, LOCAL_DEV_DAILY_QUEST_RULES_V4, economy);
  const dailyV5Doc = devDailyQuestRulesDocument(economy, LOCAL_DEV_DAILY_QUEST_RULES_V5);
  validateDailyQuestRules(dailyV5Doc, LOCAL_DEV_DAILY_QUEST_RULES_V5, economy);
  return [
    { path: `v2WorldConfig/${LOCAL_DEV_ECONOMY_VERSION}`, data: economyDoc },
    { path: `v2LogisticsCatalog/${LOCAL_DEV_FLEET_VERSION}`, data: fleetV1 },
    { path: `v2LogisticsCatalog/${LOCAL_DEV_FLEET_V2}`, data: fleetV2Doc },
    { path: `${ROUTE_NETWORK_COLLECTION}/${LOCAL_DEV_ROUTE_NETWORK_V2}`, data: networkDoc },
    { path: `v2OperatingCostCatalog/${LOCAL_DEV_COST_CATALOG_VERSION}`, data: costDoc },
    { path: `v2ContractCatalog/${LOCAL_DEV_CONTRACT_VERSION}`, data: contractDoc },
    { path: `v2DeliveryRules/${LOCAL_DEV_CONTRACT_VERSION}`, data: rulesDoc },
    { path: `${ROAD_NETWORK_COLLECTION}/${TR_ROAD_NETWORK_VERSION}`, data: roadDoc },
    { path: `v2OperatingCostCatalog/${LOCAL_DEV_COST_CATALOG_V2}`, data: costV2Doc },
    { path: `v2ContractCatalog/${LOCAL_DEV_CONTRACT_V2}`, data: contractV2Doc },
    { path: `v2DeliveryRules/${LOCAL_DEV_CONTRACT_V2}`, data: rulesV2Doc },
    { path: `v2ContractCatalog/${LOCAL_DEV_CONTRACT_V3}`, data: contractV3Doc },
    { path: `v2DeliveryRules/${LOCAL_DEV_CONTRACT_V3}`, data: rulesV3Doc },
    { path: `v2OperatingCostCatalog/${LOCAL_DEV_COST_CATALOG_V3}`, data: costV3Doc },
    { path: `v2ContractCatalog/${LOCAL_DEV_CONTRACT_V4}`, data: contractV4Doc },
    { path: `v2DeliveryRules/${LOCAL_DEV_CONTRACT_V4}`, data: rulesV4Doc },
    { path: `v2ContractCatalog/${LOCAL_DEV_CONTRACT_V5}`, data: contractV5Doc },
    { path: `v2DeliveryRules/${LOCAL_DEV_CONTRACT_V5}`, data: rulesV5Doc },
    { path: `v2CommerceCatalog/${LOCAL_DEV_COMMERCE_VERSION}`, data: commerceDoc },
    { path: `v2FacilityCatalog/${LOCAL_DEV_FACILITY_VERSION}`, data: facilityDoc },
    { path: `v2StaffCatalog/${LOCAL_DEV_STAFF_VERSION}`, data: staffDoc },
    { path: `v2OfflineEarningsRules/${LOCAL_DEV_OFFLINE_RULES_VERSION}`, data: offlineDoc },
    { path: `${DAILY_QUEST_RULES_COLLECTION}/${LOCAL_DEV_DAILY_QUEST_RULES_VERSION}`, data: dailyDoc },
    { path: `${DAILY_QUEST_RULES_COLLECTION}/${LOCAL_DEV_DAILY_QUEST_RULES_V2}`, data: dailyV2Doc },
    { path: `v2ContractCatalog/${LOCAL_DEV_CONTRACT_V6}`, data: contractV6Doc },
    { path: `v2DeliveryRules/${LOCAL_DEV_CONTRACT_V6}`, data: rulesV6Doc },
    { path: `v2ContractCatalog/${LOCAL_DEV_CONTRACT_V7}`, data: contractV7Doc },
    { path: `v2DeliveryRules/${LOCAL_DEV_CONTRACT_V7}`, data: rulesV7Doc },
    { path: `v2ContractCatalog/${LOCAL_DEV_CONTRACT_V8}`, data: contractV8Doc },
    { path: `v2DeliveryRules/${LOCAL_DEV_CONTRACT_V8}`, data: rulesV8Doc },
    { path: `v2ContractCatalog/${LOCAL_DEV_CONTRACT_V9}`, data: contractV9Doc },
    { path: `v2DeliveryRules/${LOCAL_DEV_CONTRACT_V9}`, data: rulesV9Doc },
    // İ10: road and facility quests (DAILY_QUESTS_CONTRACT "İ10 eki"); active over v2 once seeded.
    { path: `${DAILY_QUEST_RULES_COLLECTION}/${LOCAL_DEV_DAILY_QUEST_RULES_V3}`, data: dailyV3Doc },
    { path: `v2CommerceCatalog/${LOCAL_DEV_COMMERCE_V2}`, data: commerceV2Doc },
    { path: `v2ContractCatalog/${LOCAL_DEV_CONTRACT_V10}`, data: contractV10Doc },
    { path: `v2DeliveryRules/${LOCAL_DEV_CONTRACT_V10}`, data: rulesV10Doc },
    { path: `v2ContractCatalog/${LOCAL_DEV_CONTRACT_V11}`, data: contractV11Doc },
    { path: `v2DeliveryRules/${LOCAL_DEV_CONTRACT_V11}`, data: rulesV11Doc },
    { path: `v2ContractCatalog/${LOCAL_DEV_CONTRACT_V12}`, data: contractV12Doc },
    { path: `v2DeliveryRules/${LOCAL_DEV_CONTRACT_V12}`, data: rulesV12Doc },
    // 25 Dec: 5 Altın on login day 7 (DAILY_QUESTS_CONTRACT §3.3); active over v3 once seeded.
    { path: `${DAILY_QUEST_RULES_COLLECTION}/${LOCAL_DEV_DAILY_QUEST_RULES_V4}`, data: dailyV4Doc },
    // 27 Dec: three different things to do every day (DAILY_QUESTS_CONTRACT §3.4); active over v4 once seeded.
    { path: `${DAILY_QUEST_RULES_COLLECTION}/${LOCAL_DEV_DAILY_QUEST_RULES_V5}`, data: dailyV5Doc },
  ];
}
