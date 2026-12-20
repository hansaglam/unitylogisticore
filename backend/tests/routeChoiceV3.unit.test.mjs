// FB8 route_choice_v3 (ROUTE_CHOICE_CONTRACT "FB8 eki"): fastest only when ≥ 10 % faster than the shortest route, no-motorway only
// when it pays ≥ 3 % more; lc_dev_contract_v6 pools; v5 offers keep their pinned (v2) options. Pure: no emulator.
import test from 'node:test';
import assert from 'node:assert/strict';
import { trRoadNetwork, trRoadNetworkDigest } from '../functions/lib/roadNetworkModel.js';
import { validateRouteChoice, optionTerms } from '../functions/lib/routePlanModel.js';
import { makeTerms, validateAnyContractConfig } from '../functions/lib/contractModel.js';
import { paidNetReward, settlementDto, validateCostCatalog } from '../functions/lib/operatingCosts.js';
import { meaningfulOption, premiumPolicy, speedPremiumOf, speedPremiumAmount, speedPremiumBps, ROUTE_CHOICE_V3_RULES } from '../functions/lib/speedPremium.js';
import { devWorldDocuments } from '../functions/lib/devWorld.js';
import { validateConfig } from '../functions/lib/economyModel.js';
import { validateCatalog } from '../functions/lib/logisticsModel.js';

const network = trRoadNetwork();
const code = c => e => e.details?.code === c || e.message === c;
const world = Object.fromEntries(devWorldDocuments().map(d => [d.path, d.data]));
const economy = validateConfig(world['v2WorldConfig/lc_dev_economy_v1'], 'lc_dev_economy_v1');
const logistics = validateCatalog(world['v2LogisticsCatalog/lc_dev_fleet_v2'], 'lc_dev_fleet_v2');
const costs = validateCostCatalog(world['v2OperatingCostCatalog/lc_dev_operating_cost_v3'], 'lc_dev_operating_cost_v3', logistics, economy);
const v5 = validateAnyContractConfig(world['v2ContractCatalog/lc_dev_contract_v5'], 'lc_dev_contract_v5', logistics, economy);
const v6 = validateAnyContractConfig(world['v2ContractCatalog/lc_dev_contract_v6'], 'lc_dev_contract_v6', logistics, economy);
const assets = [{ assetId: 'lc_starter_driver', kind: 'driver' }, { assetId: 'lc_starter_truck', kind: 'truck' }];
const facility = { facilityCityId: 'ankara', loadingDocks: 2, coldRoom: false };
const offer = (config, slot, companyId, epoch) => makeTerms(config, slot, assets, economy, costs, undefined, undefined, undefined, undefined,
  facility, { companyId, epoch, network, networkHash: trRoadNetworkDigest() });
const SAMPLES = 150;

test('rules: fastest needs ≥ 10 % fewer drive minutes; no-motorway needs ≥ 3 % more paid net; shortest always stays', () => {
  assert.deepEqual(ROUTE_CHOICE_V3_RULES, { policy: 'route_choice_v3', premiumPerSavedPct: 300, maxPremiumBps: 1500, maxDetourPct: 150,
    minFastestSavedBps: 1000, minNoMotorwayGainBps: 300 });
  assert.ok(premiumPolicy('route_choice_v2') && premiumPolicy('route_choice_v3') && !premiumPolicy('route_choice_v1') && !premiumPolicy(undefined));
  const s = { driveMinutes: 1000, net: 100000 };
  assert.equal(meaningfulOption('fastest', 500000, s, { driveMinutes: 900, net: 1 }), true);   // exactly 10 %
  assert.equal(meaningfulOption('fastest', 500000, s, { driveMinutes: 901, net: 1e9 }), false); // 9.9 %: never, whatever it pays
  // Ankara–Yalova (the owner's case): 333 vs 335 drive minutes.
  assert.equal(meaningfulOption('fastest', 627000, { driveMinutes: 335, net: 415790 }, { driveMinutes: 333, net: 399450 }), false);
  assert.equal(meaningfulOption('nomotorway', 500000, s, { driveMinutes: 1300, net: 103000 }), true);  // exactly 3 %
  assert.equal(meaningfulOption('nomotorway', 500000, s, { driveMinutes: 1300, net: 102999 }), false);
  assert.equal(meaningfulOption('nomotorway', 500000, s, { driveMinutes: 1300, net: 90000 }), false);  // slower and poorer
  // A no-motorway route that is also faster counts its speed premium: 900 min → 1500 bps of 500000 = 75000.
  assert.equal(meaningfulOption('nomotorway', 500000, s, { driveMinutes: 900, net: 40000 }), true);
  assert.equal(meaningfulOption('shortest', 500000, s, s), true);
  // v3 terms pay the premium like v2.
  assert.deepEqual(speedPremiumOf({ reward: 10000, routing: { driveMinutes: 90 }, routeChoice: { policy: 'route_choice_v3', options: [{ driveMinutes: 100 }] } }),
    { bps: 1500, amount: 1500 });
});

test('lc_dev_contract_v6 pools: every fastest option saves ≥ 10 % and shows the 15 % premium; every no-motorway option pays ≥ 3 % more', () => {
  let fastest = 0, nomotorway = 0;
  for (let slot = 0; slot < v6.templates.length; slot++) {
    for (let i = 0; i < SAMPLES; i++) {
      const t = offer(v6, slot, `fb8_${i}`, 5000 + i), choice = t.routeChoice, [s, ...rest] = choice.options;
      assert.equal(t.configVersion, 'lc_dev_contract_v6'); assert.equal(t.templateId, v6.templates[slot].id);
      assert.equal(choice.policy, 'route_choice_v3'); assert.equal(choice.minRouteOptions, v6.templates[slot].minRouteOptions);
      assert.ok(choice.options.length >= choice.minRouteOptions && s.kind === 'shortest');
      validateRouteChoice(structuredClone(choice), t);
      const base = paidNetReward(optionTerms(t, s)) - optionTerms(t, s).warehouse.bonus;
      for (const o of rest) {
        const terms = optionTerms(t, o), dto = settlementDto(terms).settlement;
        if (o.kind === 'fastest') {
          fastest++;
          assert.ok((s.driveMinutes - o.driveMinutes) * 10 >= s.driveMinutes, `${t.route.id} ${o.driveMinutes}/${s.driveMinutes}`);
          assert.equal(dto.speedPremiumBps, 1500); assert.ok(BigInt(dto.speedPremium) > 0n);
        } else {
          nomotorway++;
          const paid = paidNetReward(terms) - terms.warehouse.bonus;
          assert.ok((paid - base) * 10000 >= 300 * base, `${t.route.id} ${paid} vs ${base}`);
        }
      }
      // The shortest option's DTO carries the (zero) premium fields like v2.
      assert.equal(settlementDto(optionTerms(t, s)).settlement.speedPremiumBps, 0);
    }
  }
  assert.ok(fastest > 0 && nomotorway > 0, `${fastest} ${nomotorway}`);
});

test('Ankara–Yalova: v5 offered a fastest route 2 drive minutes faster; v6 offers shortest + no-motorway only', () => {
  const find = config => {
    for (let i = 0; i < 2000; i++) { const t = offer(config, 1, `yalova_${i}`, 7000 + i); if (t.route.destinationCityId === 'tr-77-yalova') return t; }
    throw new Error('no Ankara–Yalova offer');
  };
  const old = find(v5), now = find(v6);
  assert.deepEqual(old.routeChoice.options.map(o => [o.kind, o.driveMinutes]), [['shortest', 335], ['fastest', 333], ['nomotorway', 390]]);
  assert.deepEqual(now.routeChoice.options.map(o => [o.kind, o.driveMinutes]), [['shortest', 335], ['nomotorway', 390]]);
  // The old (v5) offer stays valid as pinned; the same options under route_choice_v3 fail closed.
  validateRouteChoice(structuredClone(old.routeChoice), old);
  assert.throws(() => validateRouteChoice({ ...structuredClone(old.routeChoice), policy: 'route_choice_v3' }, old), code('FAILED_PRECONDITION'));
  // A v6 offer with a no-motorway option swapped for one paying less than 3 % more fails closed too.
  const bad = structuredClone(now.routeChoice);
  bad.options[1].settlement = structuredClone(bad.options[0].settlement);
  assert.throws(() => validateRouteChoice(bad, now), code('FAILED_PRECONDITION'));
});

test('slots with minRouteOptions 2 draw only pairs that keep two meaningful options; slot 0 may be single-route', () => {
  for (let slot = 1; slot < v6.templates.length; slot++) {
    for (let i = 0; i < 60; i++) assert.ok(offer(v6, slot, `min_${i}`, 9000 + i).routeChoice.options.length >= 2);
  }
  let single = 0;
  for (let i = 0; i < 60; i++) if (offer(v6, 0, `min_${i}`, 9000 + i).routeChoice.options.length === 1) single++;
  assert.ok(single > 0);
});

test('premium cap, fixed inputs: a v5 fastest route saving 5–10 % (offered before FB8) is paid the 15 % cap, not 3 × its saving', () => {
  // co_42 / epoch 1042 / slot 2 (long Ankara job): Ankara–Kilis, shortest 661 drive minutes, fastest 597 (9.68 % saved, 3 × = 2904 bps).
  const t = offer(v5, 2, 'co_42', 1042), choice = t.routeChoice;
  assert.equal(t.route.originCityId, 'tr-06-ankara'); assert.equal(t.route.destinationCityId, 'tr-79-kilis'); assert.equal(t.reward, 843000);
  const s = choice.options[0], f = choice.options.find(o => o.kind === 'fastest');
  assert.equal(s.kind, 'shortest'); assert.equal(s.driveMinutes, 661); assert.equal(f.driveMinutes, 597);
  assert.ok((s.driveMinutes - f.driveMinutes) * 10 < s.driveMinutes, 'less than 10 % faster: route_choice_v3 would not offer it');
  assert.equal(speedPremiumBps(661, 597), 1500);
  const eff = optionTerms(t, f), premium = speedPremiumAmount(t.reward, 1500);
  assert.equal(premium, 126450);
  const dto = settlementDto(eff).settlement;
  assert.equal(dto.speedPremiumBps, 1500); assert.equal(dto.speedPremium, '126450');
  assert.equal(paidNetReward(eff), f.settlement.netReward + eff.warehouse.bonus + premium);
  assert.equal(dto.netReward, String(paidNetReward(eff)));
});
