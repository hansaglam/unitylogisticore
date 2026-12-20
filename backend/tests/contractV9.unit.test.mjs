// İ10 (ROUTE_CHOICE_CONTRACT "İ10 eki", 20 Dec): lc_dev_contract_v9 = lc_dev_contract_v8 with eventPolicy road_events_v3 (clear
// roads on motorways) and _v9 template ids. Pay, XP, costs, durations, routes and the cargo draw are v8's exactly; the v8 catalog
// and delivery rules documents stay byte-identical. Pure: no emulator.
import test from 'node:test';
import assert from 'node:assert/strict';
import { trRoadNetwork, trRoadNetworkDigest } from '../functions/lib/roadNetworkModel.js';
import { makeTerms, validateAnyContractConfig } from '../functions/lib/contractModel.js';
import { validateCostCatalog } from '../functions/lib/operatingCosts.js';
import { devWorldDocuments, DEV_ROAD_JOBS_V8, DEV_ROAD_JOBS_V9 } from '../functions/lib/devWorld.js';
import { LOCAL_DEV_CONTRACT_V9 } from '../functions/lib/devContractIds.js';
import { roadEventPolicyHash } from '../functions/lib/roadEventsModel.js';
import { validateConfig } from '../functions/lib/economyModel.js';
import { digest, validateCatalog } from '../functions/lib/logisticsModel.js';

const network = trRoadNetwork();
const world = Object.fromEntries(devWorldDocuments().map(d => [d.path, d.data]));
const economy = validateConfig(world['v2WorldConfig/lc_dev_economy_v1'], 'lc_dev_economy_v1');
const logistics = validateCatalog(world['v2LogisticsCatalog/lc_dev_fleet_v2'], 'lc_dev_fleet_v2');
const costs = validateCostCatalog(world['v2OperatingCostCatalog/lc_dev_operating_cost_v3'], 'lc_dev_operating_cost_v3', logistics, economy);
const v8Doc = world['v2ContractCatalog/lc_dev_contract_v8'], v9Doc = world['v2ContractCatalog/lc_dev_contract_v9'];
const v8 = validateAnyContractConfig(v8Doc, 'lc_dev_contract_v8', logistics, economy);
const v9 = validateAnyContractConfig(v9Doc, 'lc_dev_contract_v9', logistics, economy);
const assets = [{ assetId: 'lc_starter_driver', kind: 'driver' }, { assetId: 'lc_starter_truck', kind: 'truck' }];
const facility = { facilityCityId: 'ankara', loadingDocks: 2, coldRoom: false };
const offer = (config, slot, companyId, epoch) => makeTerms(config, slot, assets, economy, costs, undefined, undefined, undefined, undefined,
  facility, { companyId, epoch, network, networkHash: trRoadNetworkDigest() });

test('v8 catalog and delivery rules are byte-identical (FB12 documents untouched)', () => {
  assert.equal(digest(v8Doc), '00b7b97dc53b2d1f45821e26dbe5ca0122a993a78bb9cd2891bfce3a37a3925b');
  assert.equal(digest(world['v2DeliveryRules/lc_dev_contract_v8']), 'd05f4593ace73c304d91c0e373adc9b24eb90bb372f6dfc98a0de7158303f40a');
  assert.equal(v8Doc.roadNetwork.eventPolicy, 'road_events_v2');
});

test('catalog: v9 = v8 with road_events_v3 and _v9 template ids; delivery rules v9 = v8 rules for the v9 config', () => {
  assert.equal(LOCAL_DEV_CONTRACT_V9, 'lc_dev_contract_v9');
  assert.deepEqual(DEV_ROAD_JOBS_V9.map(j => j.id), ['lc_tr_job_near_ankara_v9', 'lc_tr_job_regional_ankara_cold_v9', 'lc_tr_job_long_ankara_v9',
    'lc_tr_job_regional_any_v9', 'lc_tr_job_long_any_cold_v9']);
  assert.deepEqual(DEV_ROAD_JOBS_V9.map(j => ({ ...j, id: undefined })), DEV_ROAD_JOBS_V8.map(j => ({ ...j, id: undefined })));
  assert.deepEqual(v9Doc.roadNetwork, { ...v8Doc.roadNetwork, eventPolicy: 'road_events_v3', eventPolicyHash: roadEventPolicyHash('road_events_v3') });
  assert.deepEqual(v9Doc.templates.map(t => t.id), DEV_ROAD_JOBS_V9.map(j => j.id));
  assert.deepEqual({ ...v9Doc, version: undefined, roadNetwork: undefined, templates: undefined }, { ...v8Doc, version: undefined, roadNetwork: undefined, templates: undefined });
  assert.deepEqual(v9Doc.templates.map(t => ({ ...t, id: undefined })), v8Doc.templates.map(t => ({ ...t, id: undefined })));
  const rules8 = world['v2DeliveryRules/lc_dev_contract_v8'], rules9 = world['v2DeliveryRules/lc_dev_contract_v9'];
  assert.deepEqual(rules9, { ...rules8, version: 'lc_dev_contract_v9', contractConfigHash: digest(v9) });
});

test('every v9 offer pays, earns XP, costs, drives and draws cargo exactly like the v8 offer; only the event policy and ids differ', () => {
  for (let slot = 0; slot < v9.templates.length; slot++) {
    for (let i = 0; i < 60; i++) {
      const a = offer(v8, slot, `i10_${i}`, 9000 + i), b = offer(v9, slot, `i10_${i}`, 9000 + i);
      assert.equal(b.configVersion, 'lc_dev_contract_v9'); assert.equal(b.templateId, v9.templates[slot].id);
      for (const k of ['reward', 'route', 'routing', 'settlement', 'warehouse', 'coldChain', 'minLevel', 'requirements', 'cargo', 'quantity'])
        assert.deepEqual(b[k], a[k], `${slot} ${k}`);
      assert.equal(b.routeChoice.eventPolicy, 'road_events_v3'); assert.equal(b.routeChoice.eventPolicyHash, roadEventPolicyHash('road_events_v3'));
      assert.equal(a.routeChoice.eventPolicy, 'road_events_v2');
      assert.deepEqual({ ...b.routeChoice, eventPolicy: undefined, eventPolicyHash: undefined, options: undefined },
        { ...a.routeChoice, eventPolicy: undefined, eventPolicyHash: undefined, options: undefined });
      assert.deepEqual(b.routeChoice.options.map(o => ({ ...o })), a.routeChoice.options.map(o => ({ ...o })), `${slot} options`);
    }
  }
});
