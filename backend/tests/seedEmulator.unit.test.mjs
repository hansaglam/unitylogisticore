// Emulator seed script: document building, immutability plan and environment guard (no emulator needed).
import test from 'node:test';
import assert from 'node:assert/strict';
import { assertSeedEnvironment, buildSeedDocuments, planSeed, ECONOMY_PATH } from '../scripts/seed-emulator.mjs';
import { validateConfig } from '../functions/lib/economyModel.js';
import { validateCatalog, digest } from '../functions/lib/logisticsModel.js';
import { validateRouteNetwork, assertContractRoutesOnNetwork } from '../functions/lib/routeNetworkModel.js';
import { validateCostCatalog } from '../functions/lib/operatingCosts.js';
import { validateContractConfig, validateAnyContractConfig } from '../functions/lib/contractModel.js';
import { validateRoadNetwork, trRoadNetworkDigest, routeCandidates } from '../functions/lib/roadNetworkModel.js';
import { assertRoadConfigOnNetwork } from '../functions/lib/roadContractModel.js';
import { validateRoutingDeliveryRules } from '../functions/lib/deliveryModel.js';
import { validateFacilityCatalog } from '../functions/lib/facilityModel.js';
import { validateStaffCatalog, staffCatalogHash } from '../functions/lib/staffModel.js';
import { validateOfflineRules } from '../functions/lib/offlineEarningsModel.js';
import { canonicalJson } from '../functions/lib/commands.js';
import { validateDailyQuestRules } from '../functions/lib/dailyQuestsModel.js';
import { roadEventPolicyHash } from '../functions/lib/roadEventsModel.js';
import { validateCommerceCatalog } from '../functions/lib/commerceModel.js';

const PATHS = ['v2WorldConfig/lc_dev_economy_v1', 'v2LogisticsCatalog/lc_dev_fleet_v1', 'v2LogisticsCatalog/lc_dev_fleet_v2',
  'v2RouteNetworkCatalog/lc_dev_route_network_v2', 'v2OperatingCostCatalog/lc_dev_operating_cost_v1', 'v2ContractCatalog/lc_dev_contract_v1',
  'v2DeliveryRules/lc_dev_contract_v1', 'v2RoadNetworkCatalog/lc_tr_roads_v1', 'v2OperatingCostCatalog/lc_dev_operating_cost_v2',
  'v2ContractCatalog/lc_dev_contract_v2', 'v2DeliveryRules/lc_dev_contract_v2', 'v2ContractCatalog/lc_dev_contract_v3', 'v2DeliveryRules/lc_dev_contract_v3',
  'v2OperatingCostCatalog/lc_dev_operating_cost_v3', 'v2ContractCatalog/lc_dev_contract_v4', 'v2DeliveryRules/lc_dev_contract_v4',
  'v2ContractCatalog/lc_dev_contract_v5', 'v2DeliveryRules/lc_dev_contract_v5', 'v2CommerceCatalog/lc_dev_commerce_v1',
  'v2FacilityCatalog/lc_dev_facility_v4', 'v2StaffCatalog/lc_dev_staff_v3',
  'v2OfflineEarningsRules/lc_dev_offline_v5', 'v2DailyQuestRules/lc_dev_daily_quests_v1', 'v2DailyQuestRules/lc_dev_daily_quests_v2',
  'v2ContractCatalog/lc_dev_contract_v6', 'v2DeliveryRules/lc_dev_contract_v6',
  'v2ContractCatalog/lc_dev_contract_v7', 'v2DeliveryRules/lc_dev_contract_v7',
  'v2ContractCatalog/lc_dev_contract_v8', 'v2DeliveryRules/lc_dev_contract_v8',
  'v2ContractCatalog/lc_dev_contract_v9', 'v2DeliveryRules/lc_dev_contract_v9', 'v2DailyQuestRules/lc_dev_daily_quests_v3', 'v2CommerceCatalog/lc_dev_commerce_v2',
  'v2ContractCatalog/lc_dev_contract_v10', 'v2DeliveryRules/lc_dev_contract_v10', 'v2ContractCatalog/lc_dev_contract_v11', 'v2DeliveryRules/lc_dev_contract_v11', 'v2ContractCatalog/lc_dev_contract_v12', 'v2DeliveryRules/lc_dev_contract_v12', 'v2DailyQuestRules/lc_dev_daily_quests_v4', 'v2DailyQuestRules/lc_dev_daily_quests_v5'];

test('builds the full dev world in dependency order; every pin matches the model the callables use', () => {
  assert.equal(ECONOMY_PATH, 'v2WorldConfig/lc_dev_economy_v1');
  const docs = buildSeedDocuments();
  assert.deepEqual(docs.map(d => d.path), PATHS);
  const byId = Object.fromEntries(docs.map(d => [d.path.split('/')[0] + '/' + d.path.split('/')[1], d.data]));
  const economy = validateConfig(byId[PATHS[0]], 'lc_dev_economy_v1');
  assert.equal(economy.startingBalance, 1500000); assert.equal(economy.rulesVersion, 'synthetic_v1');
  const logistics = validateCatalog(byId[PATHS[2]], 'lc_dev_fleet_v2');
  assert.equal(validateCatalog(byId[PATHS[1]], 'lc_dev_fleet_v1').starter.packageVersion, 'lc_starter_pkg_v1');
  const network = validateRouteNetwork(byId[PATHS[3]], 'lc_dev_route_network_v2');
  const costs = validateCostCatalog(byId[PATHS[4]], 'lc_dev_operating_cost_v1', logistics, economy);
  const config = validateContractConfig(byId[PATHS[5]], 'lc_dev_contract_v1', logistics, economy);
  assertContractRoutesOnNetwork(config, network);
  assert.equal(config.warehouseBonusPolicy, 'warehouse_bonus_v1'); assert.equal(config.costCatalogHash, digest(costs));
  assert.equal(config.epochDurationMs, 3600000);
  assert.ok(config.templates.some(t => t.coldChain) && config.templates.some(t => !t.coldChain));
  assert.ok(config.templates.filter(t => config.routes.find(r => r.id === t.routeId).originCityId === 'ankara').length >= 2);
  assert.ok(config.templates.every(t => t.minLevel === 1));
  assert.equal(byId[PATHS[6]].contractConfigHash, digest(config));
  // Every job pays the R1/R2 nets of the economy table (3100 / 8200 LGC).
  for (const t of config.templates) {
    const e = costs.entries.find(x => x.templateId === t.id);
    const net = t.quantity * t.rewardPerUnit - Object.values(e.costs).reduce((a, b) => a + b, 0);
    assert.ok([310000, 820000].includes(net), `${t.id} ${net}`);
  }
  // İ2 network world: v1 documents above stay unchanged; v2 adds the road network, rate costs, catalog and routing rules.
  const road = validateRoadNetwork(byId[PATHS[7]], 'lc_tr_roads_v1');
  assert.equal(digest(byId[PATHS[7]]), trRoadNetworkDigest()); assert.equal(road.cities.length, 81);
  const costsV2 = validateCostCatalog(byId[PATHS[8]], 'lc_dev_operating_cost_v2', logistics, economy);
  assert.equal(costsV2.schemaVersion, 2);
  const configV2 = validateAnyContractConfig(byId[PATHS[9]], 'lc_dev_contract_v2', logistics, economy);
  assertRoadConfigOnNetwork(configV2, road);
  assert.equal(configV2.roadNetwork.hash, trRoadNetworkDigest()); assert.equal(configV2.costCatalogHash, digest(costsV2));
  assert.equal(configV2.epochDurationMs, 3600000); assert.ok(configV2.templates.every(t => t.minLevel === 1));
  assert.deepEqual(configV2.templates.map(t => t.originCityId), ['tr-06-ankara', 'tr-06-ankara', 'tr-06-ankara', 'any', 'any']);
  assert.deepEqual(configV2.templates.map(t => t.coldChain), [false, true, false, false, true]);
  for (const t of configV2.templates) assert.ok(routeCandidates(road, t.originCityId, t.minKm, t.maxKm).length >= 5, t.id);
  validateRoutingDeliveryRules(byId[PATHS[10]], { configVersion: 'lc_dev_contract_v2', configHash: digest(configV2),
    logisticsHash: configV2.logisticsHash, economyHash: configV2.economyHash });
  // İ3 route-choice catalog: the v2 catalog plus route policy, event policy (pinned hash) and the reroute limit.
  const configV3 = validateAnyContractConfig(byId[PATHS[11]], 'lc_dev_contract_v3', logistics, economy);
  assertRoadConfigOnNetwork(configV3, road, costsV2, economy.maxXp);
  assert.deepEqual({ ...configV3.roadNetwork }, { ...configV2.roadNetwork, routePolicy: 'route_choice_v1', eventPolicy: 'road_events_v1',
    eventPolicyHash: roadEventPolicyHash('road_events_v1'), maxReroutes: 2 });
  assert.deepEqual(configV3.templates, configV2.templates);
  validateRoutingDeliveryRules(byId[PATHS[12]], { configVersion: 'lc_dev_contract_v3', configHash: digest(configV3),
    logisticsHash: configV3.logisticsHash, economyHash: configV3.economyHash });
  // İ6 economy catalog: its own rate catalog, route_choice_v2 + road_events_v2, 20-minute pools, slot 0 may offer one route.
  const costsV3 = validateCostCatalog(byId[PATHS[13]], 'lc_dev_operating_cost_v3', logistics, economy);
  assert.deepEqual(costsV3.rates, { fuelPerKm: 170, maintenancePerKm: 50, tollPerMotorwayKm: 180, driverPerDriveHour: 9000 });
  const configV4 = validateAnyContractConfig(byId[PATHS[14]], 'lc_dev_contract_v4', logistics, economy);
  assertRoadConfigOnNetwork(configV4, road, costsV3, economy.maxXp);
  assert.deepEqual({ ...configV4.roadNetwork }, { ...configV2.roadNetwork, msPerDriveMinute: 800, routePolicy: 'route_choice_v2', eventPolicy: 'road_events_v2',
    eventPolicyHash: roadEventPolicyHash('road_events_v2'), maxReroutes: 2 });
  assert.equal(configV4.costCatalogHash, digest(costsV3));
  assert.deepEqual([configV4.epochDurationMs, configV4.offerTtlMs, configV4.maxOffers, configV4.maxAcceptedPerEpoch], [1200000, 1200000, 5, 5]);
  assert.deepEqual(configV4.templates.map(t => [t.originCityId, t.coldChain, t.minRouteOptions]), [['tr-06-ankara', false, 1],
    ['tr-06-ankara', true, 2], ['tr-06-ankara', false, 2], ['any', false, 2], ['any', true, 2]]);
  assert.ok(configV4.templates.every(t => t.minLevel === 1));
  validateRoutingDeliveryRules(byId[PATHS[15]], { configVersion: 'lc_dev_contract_v4', configHash: digest(configV4),
    logisticsHash: configV4.logisticsHash, economyHash: configV4.economyHash });
  // İ6b (owner APPROVED): v4 rules with the approved pay, XP and the 400–900 km long range; v4 stays as it was.
  const configV5 = validateAnyContractConfig(byId[PATHS[16]], 'lc_dev_contract_v5', logistics, economy);
  assertRoadConfigOnNetwork(configV5, road, costsV3, economy.maxXp);
  const strip = c => ({ ...c, version: undefined, templates: undefined });
  assert.deepEqual(strip(configV5), strip(configV4));
  assert.deepEqual(configV5.templates.map(t => [t.id, t.minKm, t.maxKm, t.rewardPerUnitPerKmMilli, t.xpBase, t.xpPer100Km]), [
    ['lc_tr_job_near_ankara_v5', 80, 300, 1300, 10, 2], ['lc_tr_job_regional_ankara_cold_v5', 100, 480, 1300, 10, 2],
    ['lc_tr_job_long_ankara_v5', 400, 900, 1100, 12, 2], ['lc_tr_job_regional_any_v5', 100, 400, 1300, 10, 2],
    ['lc_tr_job_long_any_cold_v5', 400, 900, 1100, 12, 2]]);
  const keep = t => ({ ...t, id: undefined, maxKm: undefined, rewardPerUnitPerKmMilli: undefined, xpBase: undefined, xpPer100Km: undefined });
  assert.deepEqual(configV5.templates.map(keep), configV4.templates.map(keep));
  assert.deepEqual(configV4.templates.map(t => [t.rewardPerUnitPerKmMilli, t.maxKm]), [[1450, 300], [1450, 480], [1600, 1300], [1450, 400], [1600, 1300]]);
  validateRoutingDeliveryRules(byId[PATHS[17]], { configVersion: 'lc_dev_contract_v5', configHash: digest(configV5),
    logisticsHash: configV5.logisticsHash, economyHash: configV5.economyHash });
  // COMMERCE_CONTRACT "İ6b eki": 2nd–4th truck + driver = 80,000 / 120,000 / 170,000 LGC, level 3.
  const commerce = validateCommerceCatalog(byId[PATHS[18]], 'lc_dev_commerce_v1', logistics, economy);
  assert.deepEqual(commerce.items.map(i => [i.id, i.kind, i.catalogId, i.price, i.requiredLevel, i.expectedLevel]), [
    ['lc_dev_truck_2', 'buyVehicle', 'lc_starter_truck', 7500000, 3, 0], ['lc_dev_truck_3', 'buyVehicle', 'lc_starter_truck', 11500000, 3, 0],
    ['lc_dev_truck_4', 'buyVehicle', 'lc_starter_truck', 16500000, 3, 0], ['lc_dev_driver', 'hireDriver', 'lc_starter_driver', 500000, 3, 0]]);
  const driver = commerce.items.find(i => i.kind === 'hireDriver').price;
  assert.deepEqual(commerce.items.filter(i => i.kind === 'buyVehicle').map(i => i.price + driver), [8000000, 12000000, 17000000]);
  // "Mağaza eki" (22 Dec): v2 sells the truck only with its driver, at the same totals; the truck share is the v1 truck price.
  const shop = validateCommerceCatalog(byId['v2CommerceCatalog/lc_dev_commerce_v2'], 'lc_dev_commerce_v2', logistics, economy);
  assert.deepEqual(shop.items.map(i => [i.id, i.kind, i.price, i.truckPrice, i.truckNumber, i.requiredLevel]), [
    ['lc_dev_truck_driver_2', 'buyTruckWithDriver', 8000000, 7500000, 2, 3], ['lc_dev_truck_driver_3', 'buyTruckWithDriver', 12000000, 11500000, 3, 3],
    ['lc_dev_truck_driver_4', 'buyTruckWithDriver', 17000000, 16500000, 4, 3], ['lc_dev_driver', 'hireDriver', 500000, undefined, undefined, 3]]);
  const facility = validateFacilityCatalog(byId[PATHS[19]], 'lc_dev_facility_v4', economy);
  assert.equal(facility.starterCityId, 'ankara');
  const staff = validateStaffCatalog(byId[PATHS[20]], 'lc_dev_staff_v3', economy, facility);
  const v4 = validateOfflineRules(byId[PATHS[21]], 'lc_dev_offline_v5', economy, facility);
  assert.equal(v4.staffCatalogVersion, 'lc_dev_staff_v3'); assert.equal(v4.staffCatalogHash, staffCatalogHash(staff));
  // DAILY_QUESTS_CONTRACT §3.1: the dev world includes the quest catalog and the 9 December login table.
  const daily = validateDailyQuestRules(byId[PATHS[22]], 'lc_dev_daily_quests_v1', economy);
  // İ6b: v2 is the same catalog with quest XP 10 / 20 / 40 (v1: 20 / 40 / 80).
  const dailyV2 = validateDailyQuestRules(byId[PATHS[23]], 'lc_dev_daily_quests_v2', economy);
  assert.deepEqual(dailyV2.quests.map(q => [q.questId, q.rewardMinor, q.rewardXp * 2]), daily.quests.map(q => [q.questId, q.rewardMinor, q.rewardXp]));
  assert.deepEqual(dailyV2.loginRewards, daily.loginRewards);
  assert.deepEqual(daily.loginRewards.map(r => r.rewardMinor), [100000, 150000, 200000, 250000, 300000, 400000, 1000000]);
  assert.equal(daily.dayOffsetMs, 10800000);
  assert.deepEqual([...new Set(daily.quests.map(q => q.type))].sort(), ['build', 'city', 'delivery', 'fleet', 'staff']);
  assert.ok(daily.quests.filter(q => q.difficulty === 'easy').every(q => q.type === 'delivery' && q.target >= 2));
  // FB8: v6 = v5 under route_choice_v3 (same pay, XP, ranges, minRouteOptions), template ids _v6; v5 stays as it was.
  const configV6 = validateAnyContractConfig(byId[PATHS[24]], 'lc_dev_contract_v6', logistics, economy);
  assertRoadConfigOnNetwork(configV6, road, costsV3, economy.maxXp);
  assert.deepEqual({ ...configV6.roadNetwork }, { ...configV5.roadNetwork, routePolicy: 'route_choice_v3' });
  assert.deepEqual(strip({ ...configV6, roadNetwork: undefined }), strip({ ...configV5, roadNetwork: undefined }));
  assert.deepEqual(configV6.templates.map(t => ({ ...t, id: t.id.replace(/_v6$/, '_v5') })), configV5.templates);
  assert.equal(configV5.roadNetwork.routePolicy, 'route_choice_v2');
  validateRoutingDeliveryRules(byId[PATHS[25]], { configVersion: 'lc_dev_contract_v6', configHash: digest(configV6),
    logisticsHash: configV6.logisticsHash, economyHash: configV6.economyHash });
  // FB11: v7 = v6 with minRouteOptions 1 in every slot (single-route jobs everywhere), template ids _v7; v6 stays as it was.
  const configV7 = validateAnyContractConfig(byId[PATHS[26]], 'lc_dev_contract_v7', logistics, economy);
  assertRoadConfigOnNetwork(configV7, road, costsV3, economy.maxXp);
  assert.deepEqual({ ...configV7.roadNetwork }, { ...configV6.roadNetwork });
  assert.deepEqual(strip({ ...configV7, templates: undefined }), strip({ ...configV6, templates: undefined }));
  assert.deepEqual(configV7.templates.map(t => t.minRouteOptions), [1, 1, 1, 1, 1]);
  assert.deepEqual(configV6.templates.map(t => t.minRouteOptions), [1, 2, 2, 2, 2]);
  assert.deepEqual(configV7.templates.map(t => ({ ...t, id: t.id.replace(/_v7$/, '_v6'), minRouteOptions: undefined })),
    configV6.templates.map(t => ({ ...t, minRouteOptions: undefined })));
  validateRoutingDeliveryRules(byId[PATHS[27]], { configVersion: 'lc_dev_contract_v7', configHash: digest(configV7),
    logisticsHash: configV7.logisticsHash, economyHash: configV7.economyHash });
  // FB12: v8 = v7 with cargo_draw_v1 (nine cargo types, per-slot options); pay basis, pay, XP, routes and costs as v7.
  const configV8 = validateAnyContractConfig(byId[PATHS[28]], 'lc_dev_contract_v8', logistics, economy);
  assertRoadConfigOnNetwork(configV8, road, costsV3, economy.maxXp);
  assert.deepEqual(strip({ ...configV8, templates: undefined, cargo: undefined, cargoDraw: undefined }),
    strip({ ...configV7, templates: undefined, cargo: undefined, cargoDraw: undefined }));
  assert.deepEqual(configV8.templates.map(t => ({ ...t, id: t.id.replace(/_v8$/, '_v7'), cargoId: undefined, cargoOptions: undefined })),
    configV7.templates.map(t => ({ ...t, cargoId: undefined, cargoOptions: undefined })));
  assert.equal(configV8.cargo.length, 9); assert.equal(configV7.cargo.length, 1); assert.equal(configV7.cargoDraw, undefined);
  validateRoutingDeliveryRules(byId[PATHS[29]], { configVersion: 'lc_dev_contract_v8', configHash: digest(configV8),
    logisticsHash: configV8.logisticsHash, economyHash: configV8.economyHash });
  assert.deepEqual(buildSeedDocuments(), docs); // deterministic
  // Firestore-safe: plain JSON only (no undefined, Date or class instances), within the immutability comparison bounds.
  for (const d of docs) { assert.deepEqual(JSON.parse(JSON.stringify(d.data)), d.data); canonicalJson(d.data, 65536); }
});

test('plan creates missing, keeps identical, refuses changed versions before any write', () => {
  const docs = buildSeedDocuments();
  assert.deepEqual(planSeed(docs, new Map()).map(p => p.action), Array(PATHS.length).fill('create'));
  const existing = new Map([[docs[0].path, structuredClone(docs[0].data)], [docs[5].path, structuredClone(docs[5].data)]]);
  const plan = planSeed(docs, existing).map(p => p.action);
  assert.equal(plan[0], 'unchanged'); assert.equal(plan[5], 'unchanged'); assert.equal(plan.filter(a => a === 'create').length, PATHS.length - 2);
  const changed = structuredClone(docs[0].data); changed.startingBalance = 1;
  assert.throws(() => planSeed(docs, new Map([[docs[0].path, changed]])), /Immutable version.*v2WorldConfig/);
});

test('environment guard: demo project and local Firestore emulator only', () => {
  const ok = { FIRESTORE_EMULATOR_HOST: '127.0.0.1:8080' };
  assert.doesNotThrow(() => assertSeedEnvironment(ok));
  assert.doesNotThrow(() => assertSeedEnvironment({ ...ok, GCLOUD_PROJECT: 'demo-logisticore-local' }));
  for (const env of [{}, { FIRESTORE_EMULATOR_HOST: 'firestore.googleapis.com:443' }, { FIRESTORE_EMULATOR_HOST: '127.0.0.1:9999' },
    { ...ok, GCLOUD_PROJECT: 'logisticore-prod' }, { ...ok, GOOGLE_CLOUD_PROJECT: 'real-project' }, { ...ok, FIREBASE_PROJECT_ID: 'x' },
    { ...ok, GOOGLE_APPLICATION_CREDENTIALS: '/tmp/key.json' }, { ...ok, FIREBASE_TOKEN: 't' },
    { ...ok, FIREBASE_CONFIG: JSON.stringify({ projectId: 'real' }) }]) {
    assert.throws(() => assertSeedEnvironment(env), Error, JSON.stringify(env));
  }
  assert.throws(() => assertSeedEnvironment(ok, ['--project', 'real']), /no arguments/);
});
