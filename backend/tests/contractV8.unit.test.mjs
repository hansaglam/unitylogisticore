// FB12 (CONTRACT_CONTRACT "FB12 eki", 14 Dec): lc_dev_contract_v8 = lc_dev_contract_v7 with cargo_draw_v1. Each offer draws its
// cargo (from the slot's set: cold slots cold-chain cargo, the others general cargo) and its weight in kg (whole 500 kg steps
// within the cargo's range, at most the 5,000 kg starter truck). Pay, XP, costs, duration and routes are v7's exactly: the
// template's own cargoId and quantity 1000 stay the pay basis. Pure: no emulator.
import test from 'node:test';
import assert from 'node:assert/strict';
import { trRoadNetwork, trRoadNetworkDigest } from '../functions/lib/roadNetworkModel.js';
import { makeTerms, validateAnyContractConfig } from '../functions/lib/contractModel.js';
import { validateCostCatalog } from '../functions/lib/operatingCosts.js';
import { devWorldDocuments, DEV_ROAD_JOBS_V8 } from '../functions/lib/devWorld.js';
import { DEV_COLD_CARGO_V1, DEV_GENERAL_CARGO_V1, LOCAL_DEV_CONTRACT_V8 } from '../functions/lib/devContractIds.js';
import { CARGO_DRAW_POLICY, drawCargo } from '../functions/lib/roadContractModel.js';
import { validateConfig } from '../functions/lib/economyModel.js';
import { validateCatalog } from '../functions/lib/logisticsModel.js';

const network = trRoadNetwork();
const code = c => e => e.details?.code === c || e.message === c;
const world = Object.fromEntries(devWorldDocuments().map(d => [d.path, d.data]));
const economy = validateConfig(world['v2WorldConfig/lc_dev_economy_v1'], 'lc_dev_economy_v1');
const logistics = validateCatalog(world['v2LogisticsCatalog/lc_dev_fleet_v2'], 'lc_dev_fleet_v2');
const costs = validateCostCatalog(world['v2OperatingCostCatalog/lc_dev_operating_cost_v3'], 'lc_dev_operating_cost_v3', logistics, economy);
const v7Doc = world['v2ContractCatalog/lc_dev_contract_v7'], v8Doc = world['v2ContractCatalog/lc_dev_contract_v8'];
const v7 = validateAnyContractConfig(v7Doc, 'lc_dev_contract_v7', logistics, economy);
const v8 = validateAnyContractConfig(v8Doc, 'lc_dev_contract_v8', logistics, economy);
const assets = [{ assetId: 'lc_starter_driver', kind: 'driver' }, { assetId: 'lc_starter_truck', kind: 'truck' }];
const facility = { facilityCityId: 'ankara', loadingDocks: 2, coldRoom: false };
const offer = (config, slot, companyId, epoch) => makeTerms(config, slot, assets, economy, costs, undefined, undefined, undefined, undefined,
  facility, { companyId, epoch, network, networkHash: trRoadNetworkDigest() });
const GENERAL = DEV_GENERAL_CARGO_V1.map(o => o.cargoId), COLD = DEV_COLD_CARGO_V1.map(o => o.cargoId);
const RANGE = Object.fromEntries([...DEV_GENERAL_CARGO_V1, ...DEV_COLD_CARGO_V1].map(o => [o.cargoId, [o.minQuantity, o.maxQuantity]]));
const SAMPLES = 300;
const reject = (doc, label) => assert.throws(() => validateAnyContractConfig(doc, 'lc_dev_contract_v8', logistics, economy), code('FAILED_PRECONDITION'), label);

test('catalog: v8 ids, nine fixed cargo ids, cold slots draw only cold cargo; pay fields and routes as v7', () => {
  assert.equal(LOCAL_DEV_CONTRACT_V8, 'lc_dev_contract_v8');
  assert.deepEqual(GENERAL, ['lc_cargo_general_v1', 'lc_cargo_textiles_v1', 'lc_cargo_machinery_v1', 'lc_cargo_building_v1', 'lc_cargo_furniture_v1']);
  assert.deepEqual(COLD, ['lc_cargo_frozen_food_v1', 'lc_cargo_fresh_produce_v1', 'lc_cargo_dairy_v1', 'lc_cargo_pharma_v1']);
  assert.deepEqual(v8.cargo.map(c => c.id), [...GENERAL, ...COLD]);
  assert.ok(v8.cargo.every(c => c.unit === 'kg' && c.capability === 'road_freight'), 'same capability: the starter truck carries all, score class unchanged');
  assert.deepEqual(v8.cargoDraw, { policy: CARGO_DRAW_POLICY, stepQuantity: 500, coldCargoIds: COLD });
  assert.deepEqual(DEV_ROAD_JOBS_V8.map(j => j.id), ['lc_tr_job_near_ankara_v8', 'lc_tr_job_regional_ankara_cold_v8', 'lc_tr_job_long_ankara_v8',
    'lc_tr_job_regional_any_v8', 'lc_tr_job_long_any_cold_v8']);
  v8.templates.forEach(t => assert.deepEqual(t.cargoOptions.map(o => o.cargoId), t.coldChain ? COLD : GENERAL, t.id));
  const pay = t => ({ ...t, id: undefined, cargoId: undefined, cargoOptions: undefined });
  assert.deepEqual(v8.templates.map(pay), v7.templates.map(pay));
  assert.ok(v8.templates.every(t => t.quantity === 1000), 'pay basis stays 1000');
  const truck = logistics.assets.find(a => a.id === 'lc_starter_truck');
  assert.ok(Object.values(RANGE).every(([lo, hi]) => lo >= 500 && hi <= truck.capacity.amount && lo % 500 === 0 && hi % 500 === 0));
});

test('every v8 offer pays, earns XP, costs and drives exactly like the v7 offer of the same company/epoch/slot; cargo varies', () => {
  for (let slot = 0; slot < v8.templates.length; slot++) {
    const seen = new Set(), weights = new Set();
    for (let i = 0; i < SAMPLES; i++) {
      const a = offer(v7, slot, `fb12_${i}`, 7000 + i), b = offer(v8, slot, `fb12_${i}`, 7000 + i);
      assert.equal(b.configVersion, 'lc_dev_contract_v8'); assert.equal(b.templateId, v8.templates[slot].id);
      for (const k of ['reward', 'route', 'routing', 'settlement', 'warehouse', 'coldChain', 'minLevel', 'requirements']) assert.deepEqual(b[k], a[k], `${slot} ${k}`);
      assert.deepEqual(b.routeChoice.options.map(o => ({ ...o })), a.routeChoice.options.map(o => ({ ...o })), `${slot} options`);
      assert.equal(a.cargo.id, 'lc_dev_general_freight_v1'); assert.equal(a.quantity, 1000);
      assert.ok((v8.templates[slot].coldChain ? COLD : GENERAL).includes(b.cargo.id), `${slot} ${b.cargo.id}`);
      const [lo, hi] = RANGE[b.cargo.id];
      assert.ok(b.quantity >= lo && b.quantity <= hi && b.quantity % 500 === 0, `${b.cargo.id} ${b.quantity}`);
      assert.deepEqual(drawCargo(v8, slot, `fb12_${i}`, 7000 + i), { cargoId: b.cargo.id, quantity: b.quantity }); // deterministic
      seen.add(b.cargo.id); weights.add(b.quantity);
    }
    assert.equal(seen.size, (v8.templates[slot].coldChain ? COLD : GENERAL).length, `slot ${slot}: every cargo type appears`);
    assert.ok(weights.size >= 6, `slot ${slot}: weights vary (${[...weights]})`);
  }
});

test('v7 and older catalogs draw nothing: the template cargo and quantity, unchanged', () => {
  for (let slot = 0; slot < 5; slot++) assert.deepEqual(drawCargo(v7, slot, 'x', 1), { cargoId: 'lc_dev_general_freight_v1', quantity: 1000 });
  assert.equal(Object.hasOwn(v7, 'cargoDraw'), false); assert.ok(v7.templates.every(t => !Object.hasOwn(t, 'cargoOptions')));
});

test('validation: cargo list cap, cold/general split, steps, truck capacity, first option = template cargo, shape', () => {
  const doc = () => structuredClone(v8Doc);
  let d = doc(); d.cargoDraw.coldCargoIds = ['lc_cargo_general_v1', ...COLD]; reject(d, 'general cargo marked cold');
  d = doc(); d.templates[0].cargoOptions.push({ cargoId: 'lc_cargo_dairy_v1', minQuantity: 1000, maxQuantity: 2000 }); reject(d, 'cold cargo in a general slot');
  d = doc(); d.templates[1].cargoOptions.push({ cargoId: 'lc_cargo_textiles_v1', minQuantity: 1000, maxQuantity: 2000 }); reject(d, 'general cargo in a cold slot');
  d = doc(); d.templates[0].cargoOptions[0].maxQuantity = 5500; reject(d, 'above the 5,000 kg truck');
  d = doc(); d.templates[0].cargoOptions[0].minQuantity = 1250; reject(d, 'not a 500 kg step');
  d = doc(); d.templates[0].cargoOptions[0].minQuantity = 5000; d.templates[0].cargoOptions[0].maxQuantity = 4500; reject(d, 'min > max');
  d = doc(); d.templates[0].cargoId = 'lc_cargo_textiles_v1'; reject(d, 'template cargo is not the first option');
  d = doc(); d.templates[0].cargoOptions.push({ ...d.templates[0].cargoOptions[0] }); reject(d, 'duplicate option');
  d = doc(); d.templates[0].cargoOptions = []; reject(d, 'no option');
  d = doc(); d.templates[0].cargoOptions[0].extra = 1; reject(d, 'unknown option field');
  d = doc(); delete d.templates[0].cargoOptions; reject(d, 'draw catalog without options');
  d = doc(); d.cargoDraw.policy = 'cargo_draw_v2'; reject(d, 'unknown policy');
  d = doc(); d.cargo = Array.from({ length: 17 }, (_, i) => ({ id: `lc_cargo_x${i}_v1`, unit: 'kg', capability: 'road_freight' })); reject(d, 'more than 16 cargo');
  d = structuredClone(v7Doc); d.cargo = v8Doc.cargo.slice(0, 6); d.cargo[0] = v7Doc.cargo[0];
  assert.throws(() => validateAnyContractConfig(d, 'lc_dev_contract_v7', logistics, economy), code('FAILED_PRECONDITION'), 'without cargoDraw the 1..5 cap stays');
  d = structuredClone(v7Doc); d.templates[0].cargoOptions = v8Doc.templates[0].cargoOptions;
  assert.throws(() => validateAnyContractConfig(d, 'lc_dev_contract_v7', logistics, economy), code('FAILED_PRECONDITION'), 'options need cargoDraw');
});
