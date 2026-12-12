// İ3 route choice, road events and reroutes (ROUTE_CHOICE_CONTRACT): route kinds and distinctness, the v3 offer terms,
// event seeding, schedule/duration extension math and reroute validation. Pure: no emulator.
import test from 'node:test';
import assert from 'node:assert/strict';
import { Timestamp } from 'firebase-admin/firestore';
import { trRoadNetwork, trRoadNetworkDigest, pathByKind, shortestRoute, routeCandidates, nodeKey } from '../functions/lib/roadNetworkModel.js';
import {
  distinctPaths, makeRouteChoice, validateRouteChoice, currentRoute, effectiveTerms, optionTerms, schedule, passedNodeIndex, reroutePath,
  validatePlan, firstLeg, rerouteQuote, parseRerouteId, MAX_ROUTE_NODES,
} from '../functions/lib/routePlanModel.js';
import {
  ROAD_EVENT_RULES, eventInBucket, activeEventAt, activeEvents, isWinter, roadEventPolicyHash, requireRoadEventPolicy,
} from '../functions/lib/roadEventsModel.js';
import { makeTerms, validateContract, contractDto, validateAnyContractConfig, contractIdFor, acceptPayload } from '../functions/lib/contractModel.js';
import { assertRoadConfigOnNetwork } from '../functions/lib/roadContractModel.js';
import { makeCostQuote, routeCostInputs, validateCostCatalog } from '../functions/lib/operatingCosts.js';
import { validateDeliveryRules, startPayload, reroutePayload } from '../functions/lib/deliveryModel.js';
import { devWorldDocuments } from '../functions/lib/devWorld.js';
import { validateConfig } from '../functions/lib/economyModel.js';
import { validateCatalog, digest } from '../functions/lib/logisticsModel.js';

const network = trRoadNetwork();
const H = 3600000;
const code = c => e => e.details?.code === c || e.message === c;
const world = Object.fromEntries(devWorldDocuments().map(d => [d.path, d.data]));
const economy = validateConfig(world['v2WorldConfig/lc_dev_economy_v1'], 'lc_dev_economy_v1');
const logistics = validateCatalog(world['v2LogisticsCatalog/lc_dev_fleet_v2'], 'lc_dev_fleet_v2');
const costs = validateCostCatalog(world['v2OperatingCostCatalog/lc_dev_operating_cost_v2'], 'lc_dev_operating_cost_v2', logistics, economy);
const config = validateAnyContractConfig(world['v2ContractCatalog/lc_dev_contract_v3'], 'lc_dev_contract_v3', logistics, economy);
const assets = [{ assetId: 'lc_starter_driver', kind: 'driver' }, { assetId: 'lc_starter_truck', kind: 'truck' }];
const facility = { facilityCityId: 'ankara', loadingDocks: 2, coldRoom: false };
const road = (companyId, epoch) => ({ companyId, epoch, network, networkHash: trRoadNetworkDigest() });
const offer = (slot, companyId = 'co_a', epoch = 7) => makeTerms(config, slot, assets, economy, costs, undefined, undefined, undefined, undefined, facility, road(companyId, epoch));
const cloneDoc = doc => ({ ...doc, terms: structuredClone(doc.terms) });
const key = p => p.edgeIds.join(',');

test('route kinds: shortest by km, fastest by drive minutes, nomotorway without motorways; distinct edge sequences in kind order', () => {
  // Ankara–Nevşehir: the motorway via Aksaray is longer but faster. Ankara–Karabük: the Gerede motorway, or 350 km without it.
  const nev = distinctPaths(network, 'tr-06-ankara', 'tr-50-nevsehir');
  assert.deepEqual(nev.map(p => [p.kind, p.distanceKm, p.driveMinutes]), [['shortest', 275, 237], ['fastest', 304, 227]]);
  const kar = distinctPaths(network, 'tr-06-ankara', 'tr-78-karabuk');
  assert.deepEqual(kar.map(p => [p.kind, p.distanceKm, p.motorwayKm]), [['shortest', 220, 139], ['nomotorway', 350, 0]]);
  // Over every province pair: the defining property of each kind holds, duplicates never appear, and it is deterministic.
  let pairs = 0, multi = 0;
  for (const o of network.cities) for (const d of network.cities) {
    if (o === d) continue;
    const paths = distinctPaths(network, o.id, d.id), all = Object.fromEntries(['shortest', 'fastest', 'nomotorway'].map(k => [k, pathByKind(network, o.id, d.id, k)]));
    assert.equal(paths[0].kind, 'shortest'); assert.equal(new Set(paths.map(key)).size, paths.length);
    assert.equal(all.shortest.distanceKm, shortestRoute(network, o.id, d.id).distanceKm);
    assert.ok(all.fastest.driveMinutes <= all.shortest.driveMinutes);
    if (all.nomotorway) { assert.equal(all.nomotorway.motorwayKm, 0); assert.ok(all.nomotorway.distanceKm >= all.shortest.distanceKm); }
    for (const p of paths) assert.equal(p.nodeIds[0], o.id), assert.equal(p.nodeIds.at(-1), d.id), assert.equal(p.edgeIds.length, p.nodeIds.length - 1);
    const km = all.shortest.distanceKm;
    if (km >= 100 && km <= 1300) { pairs++; if (paths.length >= 2) multi++; }
  }
  // ROUTE_CHOICE_CONTRACT §2 note: the sparse lc_tr_roads_v1 network gives 2–3 routes to 1804 of 5524 pairs in 100–1300 km.
  assert.deepEqual([pairs, multi], [5524, 1804]);
  assert.deepEqual(distinctPaths(network, 'tr-06-ankara', 'tr-78-karabuk'), kar);
  // From a junction (reroutes) to a city; a junction id key is its name.
  assert.ok(pathByKind(network, 'tr-j-gerede', 'tr-34-istanbul', 'shortest'));
  assert.equal(nodeKey(network, 'tr-j-gerede'), 'gerede'); assert.equal(nodeKey(network, 'tr-06-ankara'), '06');
});

test('v3 offers: every slot has 2–3 routes, options[0] is the top-level shortest, reward is the job\'s, costs/time/XP follow the route', () => {
  assertRoadConfigOnNetwork(config, network, costs, economy.maxXp);
  assert.throws(() => assertRoadConfigOnNetwork(config, network)); // a route-choice catalog needs the cost catalog
  for (const [companyId, epoch] of [['co_a', 7], ['co_b', 11], ['co_c', 500000]]) {
    for (let slot = 0; slot < config.templates.length; slot++) {
      const t = offer(slot, companyId, epoch), c = t.routeChoice, template = config.templates[slot];
      assert.ok(c.options.length >= 2 && c.options.length <= 3, `${companyId} ${slot}`);
      validateRouteChoice(c, t);
      assert.equal(c.policy, 'route_choice_v1'); assert.equal(c.eventPolicyHash, roadEventPolicyHash()); assert.equal(c.maxReroutes, 2);
      assert.equal(c.options[0].routeId, t.route.id); assert.equal(t.routing.distanceKm, t.route.distance);
      assert.equal(digest(c.options[0].settlement), digest(t.settlement));
      assert.equal(digest(optionTerms(t, c.options[0])), digest(t)); // shortest option = the offer itself (backward compatible)
      assert.equal(t.reward, template.quantity * Math.floor(template.rewardPerUnitPerKmMilli * t.route.distance / 1000));
      for (const o of c.options) {
        const plate = (id) => network.cities.find(x => x.id === id).plate;
        assert.equal(o.routeId, `rt-${plate(t.route.originCityId)}-${plate(t.route.destinationCityId)}-${o.kind}`);
        assert.equal(o.settlement.grossReward, t.reward); // reward never depends on the route
        assert.equal(o.settlement.fuelCost, 230 * o.distanceKm); assert.equal(o.settlement.tollCost, 60 * o.motorwayKm);
        assert.equal(o.settlement.driverCost, Math.floor(10000 * o.driveMinutes / 60));
        assert.equal(o.durationMs, o.driveMinutes * 600); assert.equal(o.xp, template.xpBase + Math.floor(o.distanceKm * template.xpPer100Km / 100));
        assert.ok(o.settlement.netReward > 0);
        const eff = optionTerms(t, o);
        assert.equal(eff.route.id, o.routeId); assert.equal(eff.route.distance, t.route.distance); // job distance for score/quests
        assert.equal(digest(makeCostQuote(costs, eff.templateId, eff.route.id, eff.cargo.id, eff.reward, routeCostInputs(eff))), digest(eff.settlement));
        assert.equal(validateDeliveryRules(world['v2DeliveryRules/lc_dev_contract_v3'], eff).rule.durationMs, o.durationMs);
      }
      const fastest = c.options.find(o => o.kind === 'fastest'), nomw = c.options.find(o => o.kind === 'nomotorway');
      if (fastest) assert.ok(fastest.driveMinutes < c.options[0].driveMinutes);
      if (nomw) assert.equal(nomw.settlement.tollCost, 0);
    }
  }
  assert.equal(digest(offer(3, 'co_b', 11)), digest(offer(3, 'co_b', 11))); // deterministic
  // Picks spread over the 2+ route pairs only.
  const picks = new Set();
  for (let epoch = 0; epoch < 40; epoch++) picks.add(offer(3, 'co_d', epoch).route.id);
  assert.ok(picks.size > 15, String(picks.size));
});

test('contract snapshot: routeChoice validates, tampering fails closed, accepted docs need a selected option, DTO lists the options', () => {
  const companyId = 'co_a', epoch = 7, slot = 0, terms = offer(slot);
  const id = contractIdFor(companyId, epoch, slot);
  const doc = { schemaVersion: 2, companyId, contractId: id, status: 'offered', epoch, slot, terms, termsHash: digest(terms),
    createdAt: Timestamp.fromMillis(epoch * H), expiresAt: Timestamp.fromMillis(epoch * H + H) };
  const contract = validateContract(cloneDoc(doc), id, companyId);
  assert.equal(contract.selectedRouteId, null);
  const dto = contractDto(contract, epoch * H + 1, ids => ids.slice(0, 1).map(e => `ev-x-${e}`));
  assert.equal(dto.selectedRouteId, null); assert.equal(dto.routeOptions.length, terms.routeChoice.options.length);
  dto.routeOptions.forEach((o, i) => {
    const src = terms.routeChoice.options[i];
    assert.deepEqual([o.routeId, o.kind, o.distanceKm, o.driveMinutes, o.durationMs, o.xp], [src.routeId, src.kind, src.distanceKm, src.driveMinutes, src.durationMs, src.xp]);
    assert.equal(o.settlement.grossReward, String(terms.reward)); assert.equal(o.settlement.tollCost, String(src.settlement.tollCost));
    assert.deepEqual(o.activeEventIds, [`ev-x-${src.edgeIds[0]}`]);
  });
  const accepted = { ...cloneDoc(doc), status: 'accepted', acceptedAt: Timestamp.fromMillis(epoch * H + 5) };
  assert.throws(() => validateContract(accepted, id, companyId)); // selectedRouteId missing
  assert.equal(validateContract({ ...accepted, selectedRouteId: terms.routeChoice.options[1].routeId }, id, companyId).selectedRouteId, terms.routeChoice.options[1].routeId);
  assert.throws(() => validateContract({ ...accepted, selectedRouteId: 'rt-06-34-fastest' }, id, companyId));
  const broken = [
    d => { d.terms.routeChoice.options[1].distanceKm += 1; },
    d => { d.terms.routeChoice.options[1].kind = 'shortest'; },
    d => { d.terms.routeChoice.options.reverse(); },
    d => { d.terms.routeChoice.options = d.terms.routeChoice.options.slice(0, 1); },
    d => { d.terms.routeChoice.eventPolicy = 'road_events_v0'; },
    d => { d.terms.routeChoice.options[1].settlement.grossReward += 1; },
    d => { d.terms.routeChoice.options[1].xp += 1; },
    d => { delete d.terms.routing.distanceKm; },
  ];
  for (const change of broken) {
    const d = cloneDoc(doc); change(d); d.termsHash = digest(d.terms);
    assert.throws(() => validateContract(d, id, companyId), code('FAILED_PRECONDITION'), change.toString());
  }
});

test('payloads: optional routeId on accept/start, strict reroute payload; malformed ids are INVALID_ARGUMENT', () => {
  assert.deepEqual(acceptPayload({ contractId: 'c1' }), { contractId: 'c1' });
  assert.deepEqual(acceptPayload({ contractId: 'c1', routeId: 'rt-06-34-fastest' }), { contractId: 'c1', routeId: 'rt-06-34-fastest' });
  for (const p of [{ contractId: 'c1', routeId: 'rt-06-34-scenic' }, { contractId: 'c1', routeId: 'rt-gerede-34-fastest' }, { contractId: 'c1', routeId: 7 },
    { contractId: 'c1', route: 'rt-06-34-fastest' }])
    assert.throws(() => acceptPayload(p), code('INVALID_ARGUMENT'), JSON.stringify(p));
  assert.deepEqual(startPayload({ contractId: 'c', truckId: 't', driverId: 'd', routeId: 'rt-06-34-nomotorway' }),
    { contractId: 'c', truckId: 't', driverId: 'd', routeId: 'rt-06-34-nomotorway' });
  assert.throws(() => startPayload({ contractId: 'c', truckId: 't', driverId: 'd', routeId: 'rt-06-34' }), code('INVALID_ARGUMENT'));
  assert.deepEqual(reroutePayload({ deliveryId: 'd1', routeId: 'rt-gerede-34-fastest' }), { deliveryId: 'd1', routeId: 'rt-gerede-34-fastest' });
  for (const p of [{ deliveryId: 'd1' }, { deliveryId: 'd1', routeId: 'rt-GEREDE-34-fastest' }, { deliveryId: 'd1', routeId: 'rt-gerede-34-fastest', x: 1 }])
    assert.throws(() => reroutePayload(p), code('INVALID_ARGUMENT'), JSON.stringify(p));
  assert.deepEqual(parseRerouteId('rt-gerede-34-fastest'), { from: 'gerede', to: '34', kind: 'fastest' });
});

// ---- Road events ------------------------------------------------------------------------------------------------------

const passEdges = network.edges.filter(e => e.mountainPass), plainEdges = network.edges.filter(e => !e.mountainPass);
const DEC_2026 = Date.UTC(2026, 11, 1), JUL_2026 = Date.UTC(2026, 6, 1);
const bucketsFrom = (start, days) => Array.from({ length: days * 24 }, (_, i) => Math.floor(start / H) + i);

test('event seeding: deterministic per edge and hour, winter-only snow and pass closures on mountain passes, ranges and rarity', () => {
  assert.equal(passEdges.length, 12);
  assert.equal(isWinter(Date.UTC(2026, 10, 30, 20, 59)), false); assert.equal(isWinter(Date.UTC(2026, 10, 30, 21, 0)), true); // 00:00 TR, 1 Dec
  assert.equal(isWinter(Date.UTC(2027, 2, 31, 20, 59)), true); assert.equal(isWinter(Date.UTC(2027, 2, 31, 21, 0)), false);
  const types = new Map(ROAD_EVENT_RULES.types.map(t => [t.type, t]));
  const count = { winter: {}, summer: {} };
  for (const [season, start] of [['winter', DEC_2026], ['summer', JUL_2026]]) {
    for (const b of bucketsFrom(start, 30)) for (const edge of network.edges) {
      const e = eventInBucket(network.version, edge, b);
      assert.deepEqual(eventInBucket(network.version, edge, b), e); // deterministic
      if (!e) continue;
      const rule = types.get(e.type);
      count[season][e.type] = (count[season][e.type] ?? 0) + 1;
      if (rule.mountainPassOnly) assert.ok(edge.mountainPass, `${e.type} on ${edge.id}`);
      if (rule.winterOnly) assert.equal(season, 'winter');
      assert.equal(e.eventId, `ev-${b}-${edge.id}`); assert.equal(e.edgeId, edge.id);
      assert.ok(e.startsAt >= b * H && e.startsAt < b * H + H);
      const minutes = (e.endsAt - e.startsAt) / 60000;
      assert.ok(minutes >= rule.durationMinutes[0] && minutes <= rule.durationMinutes[1]);
      assert.ok(e.extraMinutes >= rule.extraMinutes[0] && e.extraMinutes <= rule.extraMinutes[1]);
    }
  }
  assert.equal(count.summer.snow, undefined); assert.equal(count.summer.pass_closure, undefined);
  // Rates over 30 days (720 hours): accidents rare, road works common, snow the most frequent pass event in winter.
  const expect = (n, edges, bps) => n > 720 * edges * bps / 10000 * 0.6 && n < 720 * edges * bps / 10000 * 1.4;
  assert.ok(expect(count.winter.snow, 12, 1200), `snow ${count.winter.snow}`);
  assert.ok(expect(count.winter.road_works + count.summer.road_works, 2 * 152, 150) , `road works ${count.winter.road_works}`);
  assert.ok(count.summer.accident < count.summer.road_works / 2, `accidents ${count.summer.accident}`);
  // Active at a time: one per edge at most, found across earlier buckets (an event may outlast its hour).
  let crossing = 0;
  for (const b of bucketsFrom(DEC_2026, 3)) {
    const t = b * H + 30 * 60000, active = activeEvents(network, t);
    assert.equal(new Set(active.map(e => e.edgeId)).size, active.length);
    for (const e of active) { assert.ok(e.startsAt <= t && t < e.endsAt); if (Math.floor(e.startsAt / H) < b) crossing++; }
    assert.ok(active.length < 30, String(active.length));
  }
  assert.ok(crossing > 0);
  requireRoadEventPolicy('road_events_v1', roadEventPolicyHash());
  assert.throws(() => requireRoadEventPolicy('road_events_v1', '0'.repeat(64)), code('FAILED_PRECONDITION'));
});

/** First time at or after `from` (on minute steps) when an event is active on the edge. */
function eventTimeOn(edge, from) {
  for (let t = from; t < from + 60 * 24 * H; t += 60000) { const e = activeEventAt(network.version, edge, t); if (e) return { t, e }; }
  throw new Error(`no event on ${edge.id}`);
}

test('duration extension: an event on an edge at the entry time adds extraMinutes × msPerDriveMinute; unknown and later events do not', () => {
  const t = offer(0), choice = t.routeChoice, option = choice.options[0];
  const first = network.edges.find(e => e.id === option.edgeIds[0]);
  const { t: entry, e } = eventTimeOn(first, DEC_2026);
  const plan = firstLeg(option.routeId, entry), route = currentRoute(choice, plan, network);
  const known = schedule(network, route.nodeIds, route.edgeIds, plan.legs, 600, entry); // only the first edge is entered by `entry`
  assert.equal(known.delays.length, 1); assert.equal(known.delays[0].event.eventId, e.eventId); assert.equal(known.delays[0].extraMs, e.extraMinutes * 600);
  assert.equal(known.arrival, entry + option.driveMinutes * 600 + e.extraMinutes * 600);
  assert.equal(known.nodeTimes[1], entry + first.driveMinutes * 600 + e.extraMinutes * 600);
  const unknown = schedule(network, route.nodeIds, route.edgeIds, plan.legs, 600, entry - 1);
  assert.equal(unknown.arrival, entry + option.driveMinutes * 600); assert.equal(unknown.delays.length, 0);
  const full = schedule(network, route.nodeIds, route.edgeIds, plan.legs, 600, Number.MAX_SAFE_INTEGER);
  assert.ok(full.arrival >= known.arrival);
  assert.equal(full.arrival, known.arrival + full.delays.slice(1).reduce((s, d) => s + d.extraMs, 0));
  // A vehicle entering the edge after the event ended is not delayed.
  const after = firstLeg(option.routeId, e.endsAt);
  const s = schedule(network, route.nodeIds, route.edgeIds, after.legs, 600, e.endsAt);
  if (!activeEventAt(network.version, first, e.endsAt)) assert.equal(s.arrival, e.endsAt + option.driveMinutes * 600);
  assert.equal(passedNodeIndex(known, 0, entry), 0); assert.equal(passedNodeIndex(known, 0, known.nodeTimes[1]), 1);
  assert.equal(passedNodeIndex(known, 0, known.arrival), route.nodeIds.length - 1);
});

test('reroute: from the last passed node, a different path, within the limit; history is re-validated; costs and XP follow the new route', () => {
  // Ankara–Karabük: shortest via the Gerede motorway, or 350 km without motorways.
  const choice = makeRouteChoice(network, 'tr-06-ankara', 'tr-78-karabuk',
    { msPerDriveMinute: 600, minDurationMs: 30000, maxDurationMs: 1800000, maxReroutes: 2, xpBase: 10, xpPer100Km: 3, maxXp: 1000000,
      routePolicy: 'route_choice_v1', eventPolicy: 'road_events_v1', minOptions: 2 }, costs,
    { templateId: 'lc_tr_job_regional_ankara_v1', cargoId: 'lc_dev_general_freight_v1', reward: 330000 });
  assert.deepEqual(choice.options.map(o => o.routeId), ['rt-06-78-shortest', 'rt-06-78-nomotorway']);
  const t0 = JUL_2026 + 17 * H, plan = firstLeg('rt-06-78-shortest', t0);
  const route = currentRoute(choice, plan, network), s = schedule(network, route.nodeIds, route.edgeIds, plan.legs, 600, t0);
  // Still in Ankara: switching to the no-motorway route gives exactly that option's path.
  const atStart = reroutePath(network, route, 0, 'rt-06-78-nomotorway');
  assert.equal(key(atStart), key(choice.options[1])); assert.equal(atStart.facts.motorwayKm, 0);
  assert.equal(reroutePath(network, route, 0, 'rt-06-78-shortest'), null); // identical to the current remainder
  assert.equal(reroutePath(network, route, 0, 'rt-gerede-78-nomotorway'), null); // not the last passed node
  assert.equal(reroutePath(network, route, 0, 'rt-06-34-nomotorway'), null); // another destination
  assert.equal(reroutePath(network, route, route.nodeIds.length - 1, 'rt-78-78-nomotorway'), null); // arrived
  const leg1 = { routeId: 'rt-06-78-nomotorway', fromNodeIndex: 0, startedAtMs: t0 + 10000 }; // Ankara–Gerede takes 59.4 s
  const rerouted = currentRoute(choice, validatePlan({ policy: 'route_plan_v1', legs: [...plan.legs, leg1] }, 2), network);
  assert.equal(rerouted.rerouteCount, 1); assert.equal(rerouted.kind, 'nomotorway'); assert.equal(key(rerouted), key(choice.options[1]));
  const quote = rerouteQuote(costs, { templateId: 'lc_tr_job_regional_ankara_v1', cargo: { id: 'lc_dev_general_freight_v1' }, reward: 330000 }, leg1.routeId, rerouted.facts);
  assert.equal(quote.tollCost, 0); assert.equal(quote.fuelCost, 230 * 350); assert.equal(quote.grossReward, 330000);
  assert.equal(rerouteQuote(costs, { templateId: 'x', cargo: { id: 'y' }, reward: 1000 }, leg1.routeId, rerouted.facts), null); // unprofitable
  // The new leg starts at the reroute time from the passed node; partial progress on the old edge is lost.
  const s1 = schedule(network, rerouted.nodeIds, rerouted.edgeIds, rerouted.legs, 600, leg1.startedAtMs);
  assert.equal(s1.nodeTimes[0], leg1.startedAtMs); assert.ok(s1.arrival > s.arrival);
  // After Gerede (node 1) on the shortest route, the passed node is the junction; its reroute id uses the junction name.
  const atGerede = s.nodeTimes[1] + 1000;
  assert.equal(passedNodeIndex(s, 0, atGerede), 1); assert.equal(route.nodeIds[1], 'tr-j-gerede');
  const fromGerede = reroutePath(network, route, 1, 'rt-gerede-78-nomotorway');
  if (fromGerede) {
    assert.deepEqual(fromGerede.nodeIds.slice(0, 2), ['tr-06-ankara', 'tr-j-gerede']); // the passed prefix is kept
    const r2 = currentRoute(choice, { policy: 'route_plan_v1', legs: [...plan.legs, { routeId: 'rt-gerede-78-nomotorway', fromNodeIndex: 1, startedAtMs: atGerede }] }, network);
    assert.equal(r2.facts.distanceKm, fromGerede.facts.distanceKm);
  }
  // Corrupt history fails closed: wrong passed node, time not after the previous leg, after arrival, beyond the limit, unknown option.
  const bad = [
    [...plan.legs, { ...leg1, fromNodeIndex: 1 }],
    [...plan.legs, { ...leg1, startedAtMs: t0 }],
    [...plan.legs, { ...leg1, startedAtMs: s.arrival }],
    [...plan.legs, { ...leg1, routeId: 'rt-06-78-shortest' }],
    [{ ...plan.legs[0], routeId: 'rt-06-78-fastest' }],
  ];
  for (const legs of bad) assert.throws(() => currentRoute(choice, { policy: 'route_plan_v1', legs }, network), code('FAILED_PRECONDITION'), JSON.stringify(legs));
  const three = [...plan.legs, leg1, { routeId: 'rt-06-78-shortest', fromNodeIndex: 0, startedAtMs: t0 + 20000 }, { routeId: 'rt-06-78-nomotorway', fromNodeIndex: 0, startedAtMs: t0 + 30000 }];
  assert.throws(() => validatePlan({ policy: 'route_plan_v1', legs: three }, 2), code('FAILED_PRECONDITION'));
  assert.equal(currentRoute(choice, validatePlan({ policy: 'route_plan_v1', legs: three.slice(0, 3) }, 2), network).rerouteCount, 2);
  assert.throws(() => validatePlan({ policy: 'route_plan_v1', legs: [{ ...plan.legs[0], fromNodeIndex: 1 }] }, 2));
  assert.ok(MAX_ROUTE_NODES >= 128);
});

test('effective terms: the shortest option equals the offer; another option swaps route id, routing, costs and warehouse bonus only', () => {
  const t = offer(0), other = t.routeChoice.options[1], eff = optionTerms(t, other);
  assert.deepEqual(eff, effectiveTerms(t, { routeId: other.routeId, kind: other.kind, facts: other }, other.settlement));
  for (const k of ['reward', 'quantity', 'templateId', 'configHash', 'candidateAssets', 'coldChain']) assert.deepEqual(eff[k], t[k], k);
  assert.deepEqual({ ...eff.route, id: t.route.id }, t.route);
  assert.equal(eff.routing.kind, other.kind); assert.equal(eff.routing.distanceKm, other.distanceKm); assert.equal(eff.routing.xp, other.xp);
  assert.equal(eff.warehouse.bonus, Math.floor(other.settlement.netReward * eff.warehouse.bonusBps / 10000));
  assert.throws(() => effectiveTerms(t, { routeId: other.routeId, kind: other.kind, facts: other }, { ...other.settlement, netReward: 1 }));
});
