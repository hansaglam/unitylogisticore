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
import { DEV_FIRST_CONTRACT_CANDIDATES as C, LOCAL_DEV_CONTRACT_VERSION } from "./devContractIds";
import { WAREHOUSE_BONUS_POLICY } from "./warehouseBonus";
import { devFacilityCatalogDocument, devOfflineRulesDocument } from "./devFacilityCatalog";
import { devStaffCatalogDocument } from "./devStaffCatalog";
import { validateFacilityCatalog } from "./facilityModel";
import { validateStaffCatalog } from "./staffModel";
import { validateOfflineRules } from "./offlineEarningsModel";
import { LOCAL_DEV_FACILITY_VERSION, LOCAL_DEV_OFFLINE_RULES_VERSION, LOCAL_DEV_STAFF_VERSION } from "./facility";
import { devDailyQuestRulesDocument } from "./devDailyQuests";
import { DAILY_QUEST_RULES_COLLECTION, LOCAL_DEV_DAILY_QUEST_RULES_VERSION } from "./dailyQuests";
import { validateDailyQuestRules } from "./dailyQuestsModel";

/** Full emulator dev world (seed + tests). UNAPPROVED CANDIDATE numbers from docs/design/v2-ekonomi-tablosu.md
 * (§2 R1/R2 net, §7 thresholds). Not a runtime default: callables only read the seeded, validated documents.
 * Every document is self-validated through the same model the callables use, in dependency order.
 */
export const LOCAL_DEV_COST_CATALOG_VERSION = "lc_dev_operating_cost_v1";

export function devEconomyDocument(): Record<string, unknown> {
  return {
    schemaVersion: 1, version: LOCAL_DEV_ECONOMY_VERSION, approval: "synthetic_emulator_only", currency: "LGC", scale: 2,
    maxBalance: 100000000000, startingBalance: 1500000, maxXp: 1000000, initialXp: 0,
    thresholds: [0, 100, 250, 500, 850, 1300, 1900, 2600, 3500, 4600], rulesVersion: "synthetic_v1",
  };
}

/** lc_dev_fleet_v1: the catalog provisionCompanyStarterFleet pins; the repin moves companies to lc_dev_fleet_v2. */
export function devFleetV1Document(): Record<string, unknown> {
  return {
    schemaVersion: 1, version: LOCAL_DEV_FLEET_VERSION, approval: "synthetic_emulator_only",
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
    schemaVersion: 1, version: LOCAL_DEV_COST_CATALOG_VERSION, approval: "synthetic_emulator_only",
    economyVersion: economy.version, economyHash: configHash(economy), logisticsVersion: logistics.version, logisticsHash: digest(logistics),
    policy: "synthetic_net_claim_v1", currency: economy.currency, scale: economy.scale, maxCost: 10000000,
    entries: DEV_WORLD_JOBS.map(j => ({ templateId: j.id, routeId: j.routeId, cargoId: cargo.id, costs: { ...TIERS[j.tier].costs } })),
  };
  const costs = validateCostCatalog(costDoc, LOCAL_DEV_COST_CATALOG_VERSION, logistics, economy);
  const contractDoc = {
    schemaVersion: 2, version: LOCAL_DEV_CONTRACT_VERSION, approval: "synthetic_emulator_only",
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
    schemaVersion: 1, version: LOCAL_DEV_CONTRACT_VERSION, approval: "synthetic_emulator_only",
    contractConfigHash: digest(config), logisticsHash: config.logisticsHash, economyHash: config.economyHash,
    routes: DEV_WORLD_JOBS.map(j => ({ routeId: j.routeId, cargoId: cargo.id, durationMs: TIERS[j.tier].durationMs, xp: TIERS[j.tier].xp })),
  };
  for (const route of config.routes) {
    validateDeliveryRules(rulesDoc, { configVersion: config.version, configHash: digest(config), logisticsHash: config.logisticsHash,
      economyHash: config.economyHash, route, cargo: config.cargo[0]! } as unknown as Parameters<typeof validateDeliveryRules>[1]);
  }
  const facilityDoc = devFacilityCatalogDocument(economy);
  const facility = validateFacilityCatalog(facilityDoc, LOCAL_DEV_FACILITY_VERSION, economy);
  const staffDoc = devStaffCatalogDocument(economy, facility);
  const staff = validateStaffCatalog(staffDoc, LOCAL_DEV_STAFF_VERSION, economy, facility);
  const offlineDoc = devOfflineRulesDocument(economy, facility, staff);
  validateOfflineRules(offlineDoc, LOCAL_DEV_OFFLINE_RULES_VERSION, economy, facility);
  const dailyDoc = devDailyQuestRulesDocument(economy);
  validateDailyQuestRules(dailyDoc, LOCAL_DEV_DAILY_QUEST_RULES_VERSION, economy);
  return [
    { path: `v2WorldConfig/${LOCAL_DEV_ECONOMY_VERSION}`, data: economyDoc },
    { path: `v2LogisticsCatalog/${LOCAL_DEV_FLEET_VERSION}`, data: fleetV1 },
    { path: `v2LogisticsCatalog/${LOCAL_DEV_FLEET_V2}`, data: fleetV2Doc },
    { path: `${ROUTE_NETWORK_COLLECTION}/${LOCAL_DEV_ROUTE_NETWORK_V2}`, data: networkDoc },
    { path: `v2OperatingCostCatalog/${LOCAL_DEV_COST_CATALOG_VERSION}`, data: costDoc },
    { path: `v2ContractCatalog/${LOCAL_DEV_CONTRACT_VERSION}`, data: contractDoc },
    { path: `v2DeliveryRules/${LOCAL_DEV_CONTRACT_VERSION}`, data: rulesDoc },
    { path: `v2FacilityCatalog/${LOCAL_DEV_FACILITY_VERSION}`, data: facilityDoc },
    { path: `v2StaffCatalog/${LOCAL_DEV_STAFF_VERSION}`, data: staffDoc },
    { path: `v2OfflineEarningsRules/${LOCAL_DEV_OFFLINE_RULES_VERSION}`, data: offlineDoc },
    { path: `${DAILY_QUEST_RULES_COLLECTION}/${LOCAL_DEV_DAILY_QUEST_RULES_VERSION}`, data: dailyDoc },
  ];
}
