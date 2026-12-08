// Warehouse bonus end to end against the in-memory Firestore: facility -> offers pin the bonus -> accept
// regenerates identical terms after the facility changed -> delivery pays net + bonus. No emulator needed.
import test from 'node:test';
import assert from 'node:assert/strict';
import { Timestamp } from 'firebase-admin/firestore';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { FakeFirestore } from './fakeFirestore.mjs';
import { settlementFixtures } from './settlement.fixtures.mjs';

Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
const { validateConfig, configHash, levelFor } = await import('../functions/lib/economyModel.js');
const { companyIdForUid } = await import('../functions/lib/company.js');
const { digest } = await import('../functions/lib/logisticsModel.js');
const { validateFacilityCatalog } = await import('../functions/lib/facilityModel.js');
const { devFacilityCatalogDocument, devOfflineRulesDocument } = await import('../functions/lib/devFacilityCatalog.js');
const { devStaffCatalogDocument } = await import('../functions/lib/devStaffCatalog.js');
const { validateStaffCatalog } = await import('../functions/lib/staffModel.js');
const F = await import('../functions/lib/facility.js');
const { provisionStarterFleet } = await import('../functions/lib/fleet.js');
const { generateContractOffers, acceptContractCommand } = await import('../functions/lib/contracts.js');
const { startDeliveryCommand, claimDeliveryRewardCommand } = await import('../functions/lib/deliveries.js');
const { candidates } = await import('./contracts.fixtures.mjs');

const UID = 'synthetic-player-wh', CO = companyIdForUid(UID), V = 'synthetic_wh_flow';
const H = 3600000, T0 = 1_800_000_000_000 - (1_800_000_000_000 % 600000) + 1000;

/** Contract world (origin synthetic_city, gross 10000, costs 4000 -> net 6000) on an economy that can hold the facility tiers. */
function fixtures(cold) {
  const f = settlementFixtures(V, { gross: 10000, costs: { fuelCost: 1000, driverCost: 1000, maintenanceCost: 1000, tollCost: 1000 } });
  f.economy = { ...f.economy, currency: 'LGC', maxBalance: 100000000000, startingBalance: 1500000, maxXp: 1000000,
    thresholds: [0, 100, 300, 600, 1000, 1500, 2100, 2800, 3600, 4500] };
  const economy = validateConfig(f.economy, V), eh = configHash(economy);
  f.costCatalog = { ...f.costCatalog, economyHash: eh, currency: 'LGC', maxCost: economy.maxBalance };
  f.config = { ...f.config, economyHash: eh, costCatalogHash: digest(f.costCatalog), warehouseBonusPolicy: 'warehouse_bonus_v1',
    templates: f.config.templates.map((t, i) => ({ ...t, coldChain: cold[i] })) };
  f.rules = { ...f.rules, economyHash: eh, contractConfigHash: digest(validateConfigForHash(f, economy)) };
  return { f, economy };
}
// Delivery rules pin digest(validated config); validate through the real model to get the same normalized object.
const { validateContractConfig } = await import('../functions/lib/contractModel.js');
const { validateCatalog } = await import('../functions/lib/logisticsModel.js');
function validateConfigForHash(f, economy) { return validateContractConfig(f.config, V, validateCatalog(f.logistics, V), economy); }

async function setup({ cold = [false, true, false], facility = true, xp = 4500 } = {}) {
  const clock = { now: T0 }, db = new FakeFirestore(() => clock.now), ts = Timestamp.fromMillis(T0 - H);
  const { f, economy } = fixtures(cold);
  db.seed(`v2Players/${UID}`, { schemaVersion: 1, authUid: UID, identityStatus: 'active', createdAt: ts, companyId: CO });
  db.seed(`v2Companies/${CO}`, { schemaVersion: 1, ownerUid: UID, name: 'Synthetic Co', bootstrapStatus: 'economy_ready', createdAt: ts });
  db.seed(`v2WorldConfig/${V}`, f.economy);
  const common = { schemaVersion: 1, configVersion: V, configHash: configHash(economy), updatedAt: ts };
  db.seed(`v2Companies/${CO}/state/finance`, { ...common, balance: 100000000, currency: 'LGC', scale: 2 });
  db.seed(`v2Companies/${CO}/state/progression`, { ...common, xp, level: levelFor(xp, economy), rulesVersion: economy.rulesVersion });
  for (const [path, data] of [[`v2LogisticsCatalog/${V}`, f.logistics], [`v2ContractCatalog/${V}`, f.config],
    [`v2OperatingCostCatalog/${V}`, f.costCatalog], [`v2DeliveryRules/${V}`, f.rules]]) db.seed(path, data);
  // Facility in the contracts' origin city (the dev catalog says ankara; this synthetic world starts in synthetic_city).
  const facilityDoc = { ...devFacilityCatalogDocument(economy), starterCityId: 'synthetic_city' };
  db.seed(`v2FacilityCatalog/${F.LOCAL_DEV_FACILITY_VERSION}`, facilityDoc);
  const catalog = validateFacilityCatalog(facilityDoc, F.LOCAL_DEV_FACILITY_VERSION, economy);
  const staffDoc = devStaffCatalogDocument(economy, catalog);
  db.seed(`v2StaffCatalog/${F.LOCAL_DEV_STAFF_VERSION}`, staffDoc);
  db.seed(`v2OfflineEarningsRules/${F.LOCAL_DEV_OFFLINE_RULES_VERSION}`,
    devOfflineRulesDocument(economy, catalog, validateStaffCatalog(staffDoc, F.LOCAL_DEV_STAFF_VERSION, economy, catalog)));
  const auth = { uid: UID }, time = () => clock.now;
  const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
  await provisionStarterFleet(db, auth, req('fleet'), V);
  if (facility) await F.provisionCompanyStarterFacilityCommand(db, auth, req('prov'), time);
  const s = {
    db, clock, f,
    balance: () => db.get(`v2Companies/${CO}/state/finance`).balance,
    generate: async key => (await generateContractOffers(db, auth, req(key), { configVersion: V, epoch: Math.floor(clock.now / 600000), assets: candidates }, time)).result.contractIds,
    contract: id => db.get(`v2Companies/${CO}/contracts/${id}`),
    accept: (key, contractId) => acceptContractCommand(db, auth, req(key, { contractId }), time),
    start: (key, contractId) => startDeliveryCommand(db, auth, req(key, { contractId, truckId: 'starter_truck', driverId: 'starter_driver' }), time),
    claim: (key, deliveryId) => claimDeliveryRewardCommand(db, auth, req(key, { deliveryId }), time),
    place: (key, structureType, ordinal) => F.placeStructureCommand(db, auth, req(key, { structureType, ordinal }), time),
    claimStructure: (key, structureId) => F.claimStructureCompletionCommand(db, auth, req(key, { structureId }), time),
  };
  return s;
}

test('offers pin the bonus from the facility; claim pays net + bonus', async () => {
  const s = await setup();
  const ids = await s.generate('g1');
  const terms = ids.map(id => s.contract(id).terms);
  assert.deepEqual(terms.map(t => [t.coldChain, t.warehouse.bonusBps, t.warehouse.bonus]), [[false, 1500, 900], [true, 500, 300], [false, 1500, 900]]);
  assert.deepEqual(terms.map(t => [t.warehouse.facilityCityId, t.warehouse.loadingDocks, t.warehouse.coldRoom]), Array(3).fill(['synthetic_city', 2, false]));
  const accepted = await s.accept('a1', ids[1]);
  assert.equal(accepted.result.coldChain, true);
  assert.deepEqual([accepted.result.settlement.warehouseBonusBps, accepted.result.settlement.warehouseBonus, accepted.result.settlement.netReward], [500, '300', '6300']);
  const started = await s.start('s1', ids[1]);
  s.clock.now += 1;
  const before = s.balance();
  const claimed = await s.claim('c1', started.result.deliveryId);
  assert.equal(claimed.result.coldChain, true);
  assert.equal(claimed.result.settlement.netReward, '6300');
  assert.equal(s.balance(), before + 6300);
  const ledger = [...s.db.docs.entries()].find(([path, d]) => path.includes('/ledger/') && d.source === `delivery_${started.result.deliveryId}`)[1];
  assert.equal(ledger.delta, 6300); assert.equal(ledger.reason, 'delivery_net_reward');
});

test('a finished but unclaimed ramp or cold room gives no bonus share; next epoch after the claims it does', async () => {
  const s = await setup();
  const { result: ramp } = await s.place('p1', 'extra_ramp', 1);
  s.clock.now = Date.parse(ramp.finishAt);
  const { result: room } = await s.place('p2', 'cold_room', 1);
  s.clock.now = Date.parse(room.finishAt);
  // Both finished, neither claimed: still construction sites (FACILITY_CONTRACT §0.9) -> 2 ramps, no cold room.
  let terms = (await s.generate('g1')).map(id => s.contract(id).terms);
  assert.deepEqual(terms.map(t => [t.warehouse.loadingDocks, t.warehouse.coldRoom, t.warehouse.bonusBps, t.warehouse.bonus]),
    [[2, false, 1500, 900], [2, false, 500, 300], [2, false, 1500, 900]]);
  await s.claimStructure('k1', ramp.structureId);
  await s.claimStructure('k2', room.structureId);
  s.clock.now += 600000;
  terms = (await s.generate('g2')).map(id => s.contract(id).terms);
  // 3 ramps: dry 1500+200 = 1700 (1020); cold with a cold room 1500+200 = 1700.
  assert.deepEqual(terms.map(t => [t.warehouse.loadingDocks, t.warehouse.coldRoom, t.warehouse.bonusBps, t.warehouse.bonus]),
    [[3, true, 1700, 1020], [3, true, 1700, 1020], [3, true, 1700, 1020]]);
});

test('no facility at offer time: zero bonus pinned; a facility provisioned before accept does not reprice', async () => {
  const s = await setup({ facility: false });
  const ids = await s.generate('g1');
  const t = s.contract(ids[0]).terms;
  assert.deepEqual(t.warehouse, { policy: 'warehouse_bonus_v1', facilityCityId: null, loadingDocks: 2, coldRoom: false, bonusBps: 0, bonus: 0 });
  await F.provisionCompanyStarterFacilityCommand(s.db, { uid: UID }, { protocolVersion: 1, idempotencyKey: 'prov', payload: {} }, () => s.clock.now);
  assert.equal((await s.accept('a1', ids[0])).result.settlement.warehouseBonus, '0');
  const started = await s.start('s1', ids[0]);
  s.clock.now += 1;
  const before = s.balance();
  assert.equal((await s.claim('c1', started.result.deliveryId)).result.settlement.netReward, '6000');
  assert.equal(s.balance(), before + 6000);
});
