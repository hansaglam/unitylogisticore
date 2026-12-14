// FB11 (ROUTE_CHOICE_CONTRACT "FB11 eki", owner decision 14 Dec): lc_dev_contract_v7 = lc_dev_contract_v6 with minRouteOptions 1 in
// every slot. route_choice_v3 still filters the options, but a pair without a meaningful second route is offered with the shortest
// route only, so the destinations FB8 lost come back. v6 offers keep their pinned options and minimum. Pure: no emulator.
import test from 'node:test';
import assert from 'node:assert/strict';
import { trRoadNetwork, trRoadNetworkDigest } from '../functions/lib/roadNetworkModel.js';
import { validateRouteChoice, optionTerms } from '../functions/lib/routePlanModel.js';
import { makeTerms, validateAnyContractConfig } from '../functions/lib/contractModel.js';
import { paidNetReward, validateCostCatalog } from '../functions/lib/operatingCosts.js';
import { devWorldDocuments, DEV_ROAD_JOBS_V7 } from '../functions/lib/devWorld.js';
import { LOCAL_DEV_CONTRACT_V7 } from '../functions/lib/devContractIds.js';
import { validateConfig } from '../functions/lib/economyModel.js';
import { validateCatalog } from '../functions/lib/logisticsModel.js';

const network = trRoadNetwork();
const code = c => e => e.details?.code === c || e.message === c;
const world = Object.fromEntries(devWorldDocuments().map(d => [d.path, d.data]));
const economy = validateConfig(world['v2WorldConfig/lc_dev_economy_v1'], 'lc_dev_economy_v1');
const logistics = validateCatalog(world['v2LogisticsCatalog/lc_dev_fleet_v2'], 'lc_dev_fleet_v2');
const costs = validateCostCatalog(world['v2OperatingCostCatalog/lc_dev_operating_cost_v3'], 'lc_dev_operating_cost_v3', logistics, economy);
const v6 = validateAnyContractConfig(world['v2ContractCatalog/lc_dev_contract_v6'], 'lc_dev_contract_v6', logistics, economy);
const v7 = validateAnyContractConfig(world['v2ContractCatalog/lc_dev_contract_v7'], 'lc_dev_contract_v7', logistics, economy);
const assets = [{ assetId: 'lc_starter_driver', kind: 'driver' }, { assetId: 'lc_starter_truck', kind: 'truck' }];
const facility = { facilityCityId: 'ankara', loadingDocks: 2, coldRoom: false };
const offer = (config, slot, companyId, epoch) => makeTerms(config, slot, assets, economy, costs, undefined, undefined, undefined, undefined,
  facility, { companyId, epoch, network, networkHash: trRoadNetworkDigest() });
const SAMPLES = 150;

test('catalog: v7 ids and minRouteOptions 1 in every slot; everything else is v6', () => {
  assert.equal(LOCAL_DEV_CONTRACT_V7, 'lc_dev_contract_v7');
  assert.deepEqual(DEV_ROAD_JOBS_V7.map(j => [j.id, j.minRouteOptions]), [
    ['lc_tr_job_near_ankara_v7', 1], ['lc_tr_job_regional_ankara_cold_v7', 1], ['lc_tr_job_long_ankara_v7', 1],
    ['lc_tr_job_regional_any_v7', 1], ['lc_tr_job_long_any_cold_v7', 1]]);
  assert.equal(v7.roadNetwork.routePolicy, 'route_choice_v3');
  const keep = t => ({ ...t, id: undefined, minRouteOptions: undefined });
  assert.deepEqual(v7.templates.map(keep), v6.templates.map(keep));
});

test('lc_dev_contract_v7 pools: 1–3 options, route_choice_v3 filter still holds, single-route offers in every slot, more destinations', () => {
  for (let slot = 0; slot < v7.templates.length; slot++) {
    let single = 0;
    const dest6 = new Set(), dest7 = new Set();
    for (let i = 0; i < SAMPLES; i++) {
      const t = offer(v7, slot, `fb11_${i}`, 5000 + i), choice = t.routeChoice, [s, ...rest] = choice.options;
      assert.equal(t.configVersion, 'lc_dev_contract_v7'); assert.equal(t.templateId, v7.templates[slot].id);
      assert.equal(choice.policy, 'route_choice_v3'); assert.equal(choice.minRouteOptions, 1);
      assert.ok(choice.options.length >= 1 && choice.options.length <= 3 && s.kind === 'shortest');
      validateRouteChoice(structuredClone(choice), t);
      if (choice.options.length === 1) single++;
      const base = paidNetReward(optionTerms(t, s)) - optionTerms(t, s).warehouse.bonus;
      for (const o of rest) {
        const terms = optionTerms(t, o);
        if (o.kind === 'fastest') assert.ok((s.driveMinutes - o.driveMinutes) * 10 >= s.driveMinutes, `${t.route.id} fastest`);
        else { const paid = paidNetReward(terms) - terms.warehouse.bonus; assert.ok((paid - base) * 10000 >= 300 * base, `${t.route.id} nomotorway`); }
      }
      dest7.add(t.route.destinationCityId);
      dest6.add(offer(v6, slot, `fb11_${i}`, 5000 + i).route.destinationCityId);
    }
    assert.ok(single > 0, `slot ${slot}: no single-route offer`);
    if (slot === 0) assert.ok(dest7.size === dest6.size, `slot 0 unchanged ${dest6.size} → ${dest7.size}`);
    else assert.ok(dest7.size > dest6.size, `slot ${slot}: destinations ${dest6.size} → ${dest7.size}`);
  }
});

test('a single-route offer is only valid with minRouteOptions 1; v6 offers keep their pinned two-option minimum', () => {
  let t = null;
  for (let i = 0; i < 400 && !t; i++) { const x = offer(v7, 1, `single_${i}`, 9000 + i); if (x.routeChoice.options.length === 1) t = x; }
  assert.ok(t, 'no single-route v7 offer in slot 1');
  validateRouteChoice(structuredClone(t.routeChoice), t);
  assert.throws(() => validateRouteChoice({ ...structuredClone(t.routeChoice), minRouteOptions: 2 }, t), code('FAILED_PRECONDITION'));
  for (let i = 0; i < 40; i++) {
    const old = offer(v6, 1, `single_${i}`, 9000 + i);
    assert.equal(old.routeChoice.minRouteOptions, 2); assert.ok(old.routeChoice.options.length >= 2);
    validateRouteChoice(structuredClone(old.routeChoice), old);
  }
});
