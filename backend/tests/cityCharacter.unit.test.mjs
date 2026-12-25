// City character (CONTRACT_CONTRACT "Şehir karakteri eki", owner decision 24 Dec): lc_dev_contract_v10 = lc_dev_contract_v9 with
// cargo_draw_v2 (the typical cargo of the city a job leaves takes half of the draw), dry food in the dry slots and _v10 template
// ids. Pay, XP, costs, durations, routes, events and the cold slots are v9's exactly; the v9 documents stay byte-identical.
// getMyCityState carries the same table. Pure: no emulator.
import test from 'node:test';
import assert from 'node:assert/strict';
import { trRoadNetwork, trRoadNetworkDigest } from '../functions/lib/roadNetworkModel.js';
import { makeTerms, validateAnyContractConfig } from '../functions/lib/contractModel.js';
import { validateCostCatalog } from '../functions/lib/operatingCosts.js';
import { devWorldDocuments, DEV_ROAD_JOBS_V9, DEV_ROAD_JOBS_V10 } from '../functions/lib/devWorld.js';
import { DEV_COLD_CARGO_V1, DEV_GENERAL_CARGO_V1, DEV_GENERAL_CARGO_V2, LOCAL_DEV_CONTRACT_V10, NEW_OFFER_CONTRACT_VERSION,
  NEW_OFFER_MS_PER_DRIVE_MINUTE } from '../functions/lib/devContractIds.js';
import { CITY_CARGO_V1, typicalCargoIds, TYPICAL_CARGO_SHARE_BPS } from '../functions/lib/cityCargo.js';
import { assertRoadConfigOnNetwork, drawCargo } from '../functions/lib/roadContractModel.js';
import { validateConfig } from '../functions/lib/economyModel.js';
import { digest, validateCatalog } from '../functions/lib/logisticsModel.js';

const network = trRoadNetwork();
const code = c => e => e.details?.code === c || e.message === c;
const world = Object.fromEntries(devWorldDocuments().map(d => [d.path, d.data]));
const economy = validateConfig(world['v2WorldConfig/lc_dev_economy_v1'], 'lc_dev_economy_v1');
const logistics = validateCatalog(world['v2LogisticsCatalog/lc_dev_fleet_v2'], 'lc_dev_fleet_v2');
const costs = validateCostCatalog(world['v2OperatingCostCatalog/lc_dev_operating_cost_v3'], 'lc_dev_operating_cost_v3', logistics, economy);
const v9Doc = world['v2ContractCatalog/lc_dev_contract_v9'], v10Doc = world['v2ContractCatalog/lc_dev_contract_v10'];
const v9 = validateAnyContractConfig(v9Doc, 'lc_dev_contract_v9', logistics, economy);
const v10 = validateAnyContractConfig(v10Doc, 'lc_dev_contract_v10', logistics, economy);
const assets = [{ assetId: 'lc_starter_driver', kind: 'driver' }, { assetId: 'lc_starter_truck', kind: 'truck' }];
const facility = { facilityCityId: 'ankara', loadingDocks: 2, coldRoom: false };
const offer = (config, slot, companyId, epoch) => makeTerms(config, slot, assets, economy, costs, undefined, undefined, undefined, undefined,
  facility, { companyId, epoch, network, networkHash: trRoadNetworkDigest() });
const DRY = DEV_GENERAL_CARGO_V2.map(o => o.cargoId), COLD = DEV_COLD_CARGO_V1.map(o => o.cargoId);
const RANGE = Object.fromEntries([...DEV_GENERAL_CARGO_V2, ...DEV_COLD_CARGO_V1].map(o => [o.cargoId, [o.minQuantity, o.maxQuantity]]));

test('v9 and v8 catalogs and delivery rules are byte-identical (issued offers keep their pinned documents)', () => {
  assert.equal(digest(v9Doc), '05e65a0589f1e782b684b1dddb6d51ed3eb29c0c2dcf46d61e521945628daba6');
  assert.equal(digest(world['v2DeliveryRules/lc_dev_contract_v9']), 'c181803ea11f9ed4592221f3de0eeedee3369a3afaff93298ab6d2c3157a2b38');
  assert.equal(digest(world['v2ContractCatalog/lc_dev_contract_v8']), '00b7b97dc53b2d1f45821e26dbe5ca0122a993a78bb9cd2891bfce3a37a3925b');
  assert.equal(v9Doc.cargoDraw.policy, 'cargo_draw_v1'); assert.equal(Object.hasOwn(v9Doc.cargoDraw, 'cityCargo'), false);
  assert.equal(v9Doc.cargo.some(c => c.id === 'lc_cargo_dry_food_v1'), false);
});

test('catalog: v10 = v9 with cargo_draw_v2, dry food in the dry slots and _v10 template ids; new pools use it', () => {
  assert.equal(LOCAL_DEV_CONTRACT_V10, 'lc_dev_contract_v10'); assert.equal(NEW_OFFER_CONTRACT_VERSION, 'lc_dev_contract_v11');
  assert.equal(v10Doc.roadNetwork.msPerDriveMinute, NEW_OFFER_MS_PER_DRIVE_MINUTE);
  const rest = d => ({ ...d, version: undefined, cargo: undefined, cargoDraw: undefined, templates: undefined });
  assert.deepEqual(rest(v10Doc), rest(v9Doc));
  assert.deepEqual(DRY, [...DEV_GENERAL_CARGO_V1.map(o => o.cargoId), 'lc_cargo_dry_food_v1']);
  assert.deepEqual(RANGE.lc_cargo_dry_food_v1, [1500, 5000]);
  assert.deepEqual(v10.cargo, [...DRY, ...COLD].map(id => ({ id, unit: 'kg', capability: 'road_freight' })));
  assert.deepEqual(DEV_ROAD_JOBS_V10.map(j => j.id), DEV_ROAD_JOBS_V9.map(j => j.id.replace(/_v9$/, '_v10')));
  // The pay basis (first option, quantity 1000), ranges, pay and XP of every slot are v9's: dry food is paid like any dry cargo.
  const pay = t => ({ ...t, id: undefined, cargoOptions: undefined });
  assert.deepEqual(v10.templates.map(pay), v9.templates.map(pay));
  assert.deepEqual(v10.templates.map(t => t.coldChain), [false, true, false, false, true]);
  v10.templates.forEach(t => assert.deepEqual(t.cargoOptions.map(o => o.cargoId), t.coldChain ? COLD : DRY, t.id));
  assert.deepEqual({ ...v10.cargoDraw, cityCargo: undefined }, { policy: 'cargo_draw_v2', stepQuantity: 500, coldCargoIds: COLD, typicalShareBps: 5000, cityCargo: undefined });
  assert.deepEqual(v10.cargoDraw.cityCargo, CITY_CARGO_V1); assert.equal(TYPICAL_CARGO_SHARE_BPS, 5000);
  assert.deepEqual(world['v2DeliveryRules/lc_dev_contract_v10'],
    { ...world['v2DeliveryRules/lc_dev_contract_v9'], version: 'lc_dev_contract_v10', contractConfigHash: digest(v10) });
});

test('city table: the 81 cities in id order, one dry and one cold cargo each; the owner\'s cities', () => {
  assert.deepEqual(CITY_CARGO_V1.map(c => c.cityId), network.cities.map(c => c.id).sort());
  for (const c of CITY_CARGO_V1) { assert.ok(DRY.includes(c.dryCargoId), c.cityId); assert.ok(COLD.includes(c.coldCargoId), c.cityId); }
  assert.deepEqual(typicalCargoIds('tr-20-denizli'), ['lc_cargo_textiles_v1', 'lc_cargo_fresh_produce_v1']);
  assert.deepEqual(typicalCargoIds('tr-33-mersin'), ['lc_cargo_dry_food_v1', 'lc_cargo_fresh_produce_v1']);
  assert.deepEqual(typicalCargoIds('tr-55-samsun'), ['lc_cargo_machinery_v1', 'lc_cargo_fresh_produce_v1']);
  assert.deepEqual(typicalCargoIds('tr-38-kayseri'), ['lc_cargo_furniture_v1', 'lc_cargo_frozen_food_v1']);
  assert.throws(() => typicalCargoIds('tr-99-yok'));
});

test('every v10 offer pays, earns XP, costs, drives and chooses its route exactly like the v9 offer; only cargo, weight and ids differ', () => {
  for (let slot = 0; slot < v10.templates.length; slot++) {
    for (let i = 0; i < 60; i++) {
      const a = offer(v9, slot, `city_${i}`, 9000 + i), b = offer(v10, slot, `city_${i}`, 9000 + i);
      assert.equal(b.configVersion, 'lc_dev_contract_v10'); assert.equal(b.templateId, v10.templates[slot].id);
      for (const k of ['reward', 'route', 'routing', 'settlement', 'warehouse', 'coldChain', 'minLevel', 'requirements', 'routeChoice'])
        assert.deepEqual(b[k], a[k], `${slot} ${k}`);
      assert.deepEqual(drawCargo(v10, slot, `city_${i}`, 9000 + i, b.route.originCityId), { cargoId: b.cargo.id, quantity: b.quantity });
      const [lo, hi] = RANGE[b.cargo.id];
      assert.ok(b.quantity >= lo && b.quantity <= hi && b.quantity % 500 === 0, `${b.cargo.id} ${b.quantity}`);
    }
  }
});

test('draw: half of a city\'s jobs carry its typical cargo, the slot\'s other options share the rest; whole weight range', () => {
  const N = 6000;
  for (const cityId of ['tr-20-denizli', 'tr-33-mersin', 'tr-55-samsun', 'tr-42-konya']) for (const slot of [0, 1]) {
    const cold = v10.templates[slot].coldChain, all = cold ? COLD : DRY, typical = typicalCargoIds(cityId)[cold ? 1 : 0];
    const seen = Object.fromEntries(all.map(id => [id, 0])), weights = new Set();
    for (let i = 0; i < N; i++) {
      const d = drawCargo(v10, slot, `draw_${i}`, 100 + i, cityId);
      seen[d.cargoId]++; if (d.cargoId === typical) weights.add(d.quantity);
    }
    for (const id of all) {
      const want = id === typical ? 0.5 : 0.5 / (all.length - 1);
      assert.ok(Math.abs(seen[id] / N - want) < 0.03, `${cityId} ${slot} ${id} ${seen[id] / N}`);
    }
    const [lo, hi] = RANGE[typical];
    assert.equal(weights.size, (hi - lo) / 500 + 1, `${cityId} ${typical}`);
  }
  assert.throws(() => drawCargo(v10, 0, 'x', 1), code('FAILED_PRECONDITION'), 'the origin city is required');
  assert.throws(() => drawCargo(v10, 0, 'x', 1, 'ankara'), code('FAILED_PRECONDITION'), 'an unknown city');
});

test('validation: share, table shape, order, dry/cold split, slot options and the network\'s cities', () => {
  const reject = (label, change) => {
    const d = structuredClone(v10Doc); change(d);
    assert.throws(() => validateAnyContractConfig(d, 'lc_dev_contract_v10', logistics, economy), code('FAILED_PRECONDITION'), label);
  };
  reject('no share', d => { d.cargoDraw.typicalShareBps = 0; });
  reject('share over 100 %', d => { d.cargoDraw.typicalShareBps = 10001; });
  reject('no table', d => { delete d.cargoDraw.cityCargo; });
  reject('a v1 draw with a table', d => { d.cargoDraw.policy = 'cargo_draw_v1'; });
  reject('unknown policy', d => { d.cargoDraw.policy = 'cargo_draw_v3'; });
  reject('extra field', d => { d.cargoDraw.cityCargo[0].why = 'x'; });
  reject('order', d => { d.cargoDraw.cityCargo.reverse(); });
  reject('a city twice', d => { d.cargoDraw.cityCargo[1] = { ...d.cargoDraw.cityCargo[0] }; });
  reject('cold cargo as dry', d => { d.cargoDraw.cityCargo[0].dryCargoId = 'lc_cargo_dairy_v1'; });
  reject('dry cargo as cold', d => { d.cargoDraw.cityCargo[0].coldCargoId = 'lc_cargo_textiles_v1'; });
  reject('unknown cargo', d => { d.cargoDraw.cityCargo[0].dryCargoId = 'lc_cargo_nope_v1'; });
  reject('a slot that cannot draw a city\'s cargo', d => { d.templates[3].cargoOptions = d.templates[3].cargoOptions.filter(o => o.cargoId !== 'lc_cargo_dry_food_v1'); });
  const short = structuredClone(v10Doc); short.cargoDraw.cityCargo.pop();
  const config = validateAnyContractConfig(short, 'lc_dev_contract_v10', logistics, economy);
  assert.throws(() => assertRoadConfigOnNetwork(config, network, costs, economy.maxXp), code('FAILED_PRECONDITION'), 'a city of the network is missing');
});
