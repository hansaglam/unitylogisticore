// İ6 economy tuning (ROUTE_CHOICE_CONTRACT "İ6 eki", OPERATING_COST_CONTRACT "İ6 eki"): speed premium math, road_events_v2 beside
// road_events_v1, the lc_dev_contract_v4 pools (detour cap, single-route slot 0, minRouteOptions pinned) and the paid net.
// Pure: no emulator.
import test from 'node:test';
import assert from 'node:assert/strict';
import { trRoadNetwork, trRoadNetworkDigest, routeCandidates } from '../functions/lib/roadNetworkModel.js';
import { validateRouteChoice, optionTerms, distinctPaths } from '../functions/lib/routePlanModel.js';
import {
  ROAD_EVENT_RULES_V1, ROAD_EVENT_RULES_V2, eventInBucket, roadEventPolicyHash, requireRoadEventPolicy,
} from '../functions/lib/roadEventsModel.js';
import { makeTerms, validateAnyContractConfig } from '../functions/lib/contractModel.js';
import { paidNetReward, settlementDto, validateCostCatalog } from '../functions/lib/operatingCosts.js';
import { speedPremiumBps, speedPremiumAmount, speedPremiumOf, withinDetourCap, ROUTE_CHOICE_V2_RULES } from '../functions/lib/speedPremium.js';
import { devWorldDocuments, DEV_ROAD_JOBS_V4 } from '../functions/lib/devWorld.js';
import { validateConfig } from '../functions/lib/economyModel.js';
import { validateCatalog } from '../functions/lib/logisticsModel.js';

const network = trRoadNetwork();
const H = 3600000;
const code = c => e => e.details?.code === c || e.message === c;
const world = Object.fromEntries(devWorldDocuments().map(d => [d.path, d.data]));
const economy = validateConfig(world['v2WorldConfig/lc_dev_economy_v1'], 'lc_dev_economy_v1');
const logistics = validateCatalog(world['v2LogisticsCatalog/lc_dev_fleet_v2'], 'lc_dev_fleet_v2');
const costsV2 = validateCostCatalog(world['v2OperatingCostCatalog/lc_dev_operating_cost_v2'], 'lc_dev_operating_cost_v2', logistics, economy);
const costsV3 = validateCostCatalog(world['v2OperatingCostCatalog/lc_dev_operating_cost_v3'], 'lc_dev_operating_cost_v3', logistics, economy);
const v3 = validateAnyContractConfig(world['v2ContractCatalog/lc_dev_contract_v3'], 'lc_dev_contract_v3', logistics, economy);
const v4 = validateAnyContractConfig(world['v2ContractCatalog/lc_dev_contract_v4'], 'lc_dev_contract_v4', logistics, economy);
const v5 = validateAnyContractConfig(world['v2ContractCatalog/lc_dev_contract_v5'], 'lc_dev_contract_v5', logistics, economy);
const assets = [{ assetId: 'lc_starter_driver', kind: 'driver' }, { assetId: 'lc_starter_truck', kind: 'truck' }];
const facility = { facilityCityId: 'ankara', loadingDocks: 2, coldRoom: false };
const road = (companyId, epoch) => ({ companyId, epoch, network, networkHash: trRoadNetworkDigest() });
const offer = (config, costs, slot, companyId, epoch) =>
  makeTerms(config, slot, assets, economy, costs, undefined, undefined, undefined, undefined, facility, road(companyId, epoch));

test('speed premium: 3 × the saved share of the standard drive time, at most 15 % of gross; never for a slower or equal route', () => {
  assert.deepEqual(ROUTE_CHOICE_V2_RULES, { policy: 'route_choice_v2', premiumPerSavedPct: 300, maxPremiumBps: 1500, maxDetourPct: 150 });
  // Ankara–Nevşehir: fastest 227 vs standard 237 drive minutes → floor(10 × 10000 / 237) = 421 bps saved → 1263 bps.
  assert.equal(speedPremiumBps(237, 227), 1263);
  assert.equal(speedPremiumAmount(398000, 1263), 50267);
  assert.equal(speedPremiumBps(100, 100), 0); assert.equal(speedPremiumBps(100, 130), 0);
  assert.equal(speedPremiumBps(100, 50), 1500); assert.equal(speedPremiumBps(1000, 999), 30);
  assert.equal(withinDetourCap(200, 300), true); assert.equal(withinDetourCap(200, 301), false);
  // Only route_choice_v2 terms pay it.
  assert.equal(speedPremiumOf({ reward: 1000, routing: { driveMinutes: 90 }, routeChoice: { policy: 'route_choice_v1', options: [{ driveMinutes: 100 }] } }), null);
  assert.deepEqual(speedPremiumOf({ reward: 10000, routing: { driveMinutes: 90 }, routeChoice: { policy: 'route_choice_v2', options: [{ driveMinutes: 100 }] } }),
    { bps: 1500, amount: 1500 });
});

test('road events: road_events_v2 is a separate pinned policy; v1 rolls are unchanged; v2 winter is milder', () => {
  assert.notEqual(roadEventPolicyHash('road_events_v1'), roadEventPolicyHash('road_events_v2'));
  assert.equal(roadEventPolicyHash(), roadEventPolicyHash('road_events_v1'));
  assert.equal(requireRoadEventPolicy('road_events_v2', roadEventPolicyHash('road_events_v2')), 'road_events_v2');
  assert.throws(() => requireRoadEventPolicy('road_events_v2', roadEventPolicyHash('road_events_v1')), code('FAILED_PRECONDITION'));
  assert.throws(() => requireRoadEventPolicy('road_events_v3', '0'.repeat(64)), code('FAILED_PRECONDITION'));
  const pass = network.edges.find(e => e.mountainPass), plain = network.edges.find(e => !e.mountainPass);
  const JAN = Math.floor(Date.UTC(2027, 0, 5) / H);
  for (let b = JAN; b < JAN + 50; b++) assert.deepEqual(eventInBucket(network.version, pass, b), eventInBucket(network.version, pass, b, 'road_events_v1'));
  const count = (policy, edge) => { let n = 0; for (let b = JAN; b < JAN + 24 * 60; b++) if (eventInBucket(network.version, edge, b, policy)) n++; return n; };
  const [p1, p2] = [count('road_events_v1', pass), count('road_events_v2', pass)];
  assert.ok(p2 < p1, `${p2} < ${p1}`);
  assert.ok(count('road_events_v2', plain) <= count('road_events_v1', plain) + 10);
  assert.equal(ROAD_EVENT_RULES_V1.types.find(t => t.type === 'snow').chanceBps, 1200);
  assert.equal(ROAD_EVENT_RULES_V2.types.find(t => t.type === 'snow').chanceBps, 800);
});

test('lc_dev_contract_v4 offers: slot 0 may have one route, every other slot 2–3; detour cap; v2 pins; premium in the paid net', () => {
  let single = 0, premiums = 0, offers = 0;
  for (let c = 0; c < 30; c++) for (let epoch = 1; epoch <= 4; epoch++) {
    for (let slot = 0; slot < DEV_ROAD_JOBS_V4.length; slot++) {
      const t = offer(v4, costsV3, slot, `co_${c}`, epoch); offers++;
      const choice = t.routeChoice, min = DEV_ROAD_JOBS_V4[slot].minRouteOptions;
      assert.equal(choice.policy, 'route_choice_v2'); assert.equal(choice.eventPolicy, 'road_events_v2');
      assert.equal(choice.eventPolicyHash, roadEventPolicyHash('road_events_v2')); assert.equal(choice.minRouteOptions, min);
      assert.ok(choice.options.length >= min && choice.options.length <= 3);
      if (choice.options.length === 1) { single++; assert.equal(slot, 0); }
      assert.equal(validateRouteChoice(choice, t), choice);
      const shortest = choice.options[0];
      if (slot < 3) assert.equal(t.route.originCityId, 'tr-06-ankara');
      for (const o of choice.options) {
        assert.ok(o.distanceKm * 100 <= shortest.distanceKm * 150);
        const eff = optionTerms(t, o), bps = speedPremiumBps(shortest.driveMinutes, o.driveMinutes), premium = speedPremiumAmount(t.reward, bps);
        assert.ok(o.settlement.netReward > 0);
        assert.equal(paidNetReward(eff), o.settlement.netReward + eff.warehouse.bonus + premium);
        const dto = settlementDto(eff).settlement;
        assert.equal(dto.speedPremiumBps, bps); assert.equal(dto.speedPremium, String(premium)); assert.equal(dto.netReward, String(paidNetReward(eff)));
        if (premium > 0) premiums++;
      }
      // Tampering the pinned minimum or the policy fails closed.
      assert.throws(() => validateRouteChoice({ ...choice, minRouteOptions: 4 }, t), code('FAILED_PRECONDITION'));
      assert.throws(() => validateRouteChoice({ ...choice, policy: 'route_choice_v1' }, t), code('FAILED_PRECONDITION'));
    }
  }
  assert.ok(single > 0 && premiums > 0, `${single} ${premiums} of ${offers}`);
  // The v3 catalog is unchanged: no minRouteOptions, no premium fields, at least two routes everywhere.
  const t3 = offer(v3, costsV2, 0, 'co_0', 1);
  assert.equal(t3.routeChoice.policy, 'route_choice_v1'); assert.equal(t3.routeChoice.eventPolicy, 'road_events_v1');
  assert.equal(Object.hasOwn(t3.routeChoice, 'minRouteOptions'), false); assert.ok(t3.routeChoice.options.length >= 2);
  for (const o of t3.routeChoice.options) {
    const dto = settlementDto(optionTerms(t3, o)).settlement;
    assert.equal(Object.hasOwn(dto, 'speedPremium'), false); assert.equal(Object.hasOwn(dto, 'speedPremiumBps'), false);
  }
});

test('lc_dev_contract_v4 candidate pairs: slot 0 covers every Ankara destination in 80–300 km; long jobs earn more per job, not much more per minute', () => {
  const near = v4.templates[0];
  const pairs = routeCandidates(network, near.originCityId, near.minKm, near.maxKm);
  const seen = new Map();
  for (let c = 0; c < 200; c++) { const t = offer(v4, costsV3, 0, `co_${c}`, 1); seen.set(t.route.destinationCityId, t.routeChoice.options.length); }
  assert.equal(pairs.length, 13); assert.equal(seen.size, 13);
  // The 2–3 route rule alone would leave 4 of these 13 (sparse network); the 150 % detour cap also drops the no-motorway detours
  // of Aksaray (350 vs 229 km), Karabük (350 vs 220) and Düzce (618 vs 235), so only Nevşehir (fastest via Aksaray) offers a choice.
  // The single-route slot is the İ6 answer (owner decision).
  assert.equal(pairs.filter(p => distinctPaths(network, p.originCityId, p.destinationCityId).length >= 2).length, 4);
  assert.deepEqual([...seen].filter(([, n]) => n >= 2).map(([d]) => d), ['tr-50-nevsehir']);
  // Per drive minute on the shortest route: long (slot 2) pays at most 1.3 × regional (slot 1), per job much more.
  const rate = slot => {
    let net = 0, minutes = 0, jobs = 0;
    for (let c = 0; c < 60; c++) { const t = offer(v4, costsV3, slot, `co_${c}`, 2); net += t.settlement.netReward; minutes += t.routing.driveMinutes; jobs++; }
    return { perMinute: net / minutes, perJob: net / jobs };
  };
  const regional = rate(1), long = rate(2);
  assert.ok(long.perMinute > regional.perMinute && long.perMinute < regional.perMinute * 1.3, JSON.stringify({ regional, long }));
  assert.ok(long.perJob > 2 * regional.perJob);
});

test('lc_dev_contract_v5 (İ6b, owner APPROVED): same pairs as v4, 1.30/1.10 LGC per km, lower XP, long jobs 400–900 km and ≈ 2× a near job', () => {
  const perKm = { 0: 1300, 1: 1300, 2: 1100, 3: 1300, 4: 1100 }, xpBase = { 0: 10, 1: 10, 2: 12, 3: 10, 4: 12 };
  const net = { near: [], long: [] };
  for (let c = 0; c < 80; c++) {
    for (let slot = 0; slot < 5; slot++) {
      const t5 = offer(v5, costsV3, slot, `co_${c}`, 3), t4 = offer(v4, costsV3, slot, `co_${c}`, 3);
      assert.equal(t5.configVersion, 'lc_dev_contract_v5'); assert.equal(t5.templateId, v5.templates[slot].id);
      assert.equal(t5.routeChoice.minRouteOptions, v4.templates[slot].minRouteOptions);
      const km = t5.route.distance;
      assert.equal(t5.routing.xp, xpBase[slot] + Math.floor(km * 2 / 100), `${slot} ${km}`);
      // Gross pays per job km: within one minor unit per unit of cargo of the approved rate.
      assert.ok(Math.abs(t5.reward - Math.round(t5.quantity * km * perKm[slot] / 1000)) <= t5.quantity, `${slot} ${t5.reward} ${km}`);
      if (slot === 2 || slot === 4) { assert.ok(km >= 400 && km <= 900, `${slot} ${km}`); net.long.push(t5.settlement.netReward + t5.warehouse.bonus); }
      else {
        // Near and regional slots keep the v4 ranges, so the same company and epoch get the same destination at a lower pay and XP.
        assert.equal(t5.route.destinationCityId, t4.route.destinationCityId); assert.ok(t5.reward < t4.reward); assert.ok(t5.routing.xp < t4.routing.xp);
        if (slot === 0) net.near.push(t5.settlement.netReward + t5.warehouse.bonus);
      }
    }
  }
  const avg = a => a.reduce((x, y) => x + y, 0) / a.length, ratio = avg(net.long) / avg(net.near);
  // Owner goal: a long job earns about 2× a near job (İ6b simulation: 2.02×), not 3.5× as in v4.
  assert.ok(ratio > 1.6 && ratio < 2.4, String(ratio));
});
