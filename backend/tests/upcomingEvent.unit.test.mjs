// İ10 upcomingEvent (ROUTE_CHOICE_CONTRACT "İ10 eki", getMyDeliveries): on an active route-choice delivery, the first edge the vehicle
// has not entered yet (entry > now in the known schedule) whose event is active now and is not a clear road. enterInMs = that entry
// − now; reroutesLeft = maxReroutes − rerouteCount; continueArrivalDeltaMs = extraMinutes × msPerDriveMinute, 0 when the event ends
// before the entry. No such event → null (the field is not written). Pure: no emulator.
import test from 'node:test';
import assert from 'node:assert/strict';
import { trRoadNetwork, trRoadNetworkDigest } from '../functions/lib/roadNetworkModel.js';
import { makeTerms, validateAnyContractConfig } from '../functions/lib/contractModel.js';
import { validateCostCatalog } from '../functions/lib/operatingCosts.js';
import { devWorldDocuments } from '../functions/lib/devWorld.js';
import { validateConfig } from '../functions/lib/economyModel.js';
import { validateCatalog } from '../functions/lib/logisticsModel.js';
import { activeEventAt } from '../functions/lib/roadEventsModel.js';
import { currentRoute, firstLeg, schedule, upcomingEventDto } from '../functions/lib/routePlanModel.js';
import { placeKeyForEdge } from '../functions/lib/roadPlaceNames.js';

const network = trRoadNetwork(), edge = id => network.edges.find(e => e.id === id);
const world = Object.fromEntries(devWorldDocuments().map(d => [d.path, d.data]));
const economy = validateConfig(world['v2WorldConfig/lc_dev_economy_v1'], 'lc_dev_economy_v1');
const logistics = validateCatalog(world['v2LogisticsCatalog/lc_dev_fleet_v2'], 'lc_dev_fleet_v2');
const costs = validateCostCatalog(world['v2OperatingCostCatalog/lc_dev_operating_cost_v3'], 'lc_dev_operating_cost_v3', logistics, economy);
const config = v => validateAnyContractConfig(world[`v2ContractCatalog/lc_dev_contract_${v}`], `lc_dev_contract_${v}`, logistics, economy);
const assets = [{ assetId: 'lc_starter_driver', kind: 'driver' }, { assetId: 'lc_starter_truck', kind: 'truck' }];
const facility = { facilityCityId: 'ankara', loadingDocks: 2, coldRoom: false };
const H = 3600000, JUNE = Date.UTC(2026, 5, 1), JANUARY = Date.UTC(2027, 0, 4);

/** The long Ankara job (slot 2) of a v9 (or v8) pool: many edges, motorways included. */
function longJob(v = 'v9') {
  const c = config(v);
  for (let epoch = 9100; epoch < 9200; epoch++) { // first fixed epoch whose shortest route has ≥ 4 edges and a motorway after the first
    const t = makeTerms(c, 2, assets, economy, costs, undefined, undefined, undefined, undefined, facility,
      { companyId: 'co_upcoming', epoch, network, networkHash: trRoadNetworkDigest() });
    const choice = t.routeChoice, option = choice.options[0];
    if (option.edgeIds.length >= 4 && option.edgeIds.slice(1).some(id => edge(id).roadClass === 'motorway')) return { choice, option };
  }
  assert.fail('no long option with a motorway');
}
function at(job, startedAt, now, rerouteCount = 0) {
  const route = { ...currentRoute(job.choice, firstLeg(job.option.routeId, startedAt), network), rerouteCount };
  const known = schedule(network, route.nodeIds, route.edgeIds, route.legs, job.choice.msPerDriveMinute, now, job.choice.eventPolicy);
  return { route, known, dto: upcomingEventDto(network, route, known, now, job.choice.msPerDriveMinute, job.choice.maxReroutes, job.choice.eventPolicy) };
}
/** Contract rule, written out: index of the first not-entered edge with an active event other than a clear road. */
function expectedIndex(job, route, known, now) {
  for (let i = 0; i < route.edgeIds.length; i++) {
    if (known.nodeTimes[i] <= now) continue;
    const e = activeEventAt(network.version, edge(route.edgeIds[i]), now, job.choice.eventPolicy);
    if (e && e.type !== 'clear_road') return { i, e };
  }
  return null;
}
/** Scan start times (vehicle 1 s after the start) and collect the cases the tests need. */
function scan(job, from, hours) {
  const found = {};
  for (let t = from; t < from + hours * H; t += 10 * 60000) {
    const now = t + 1000, { route, known, dto } = at(job, t, now), want = expectedIndex(job, route, known, now);
    if (!want) {
      assert.equal(dto, null);
      if (!found.none) found.none = { t, now };
      const clear = route.edgeIds.findIndex((id, i) => known.nodeTimes[i] > now && activeEventAt(network.version, edge(id), now, job.choice.eventPolicy)?.type === 'clear_road');
      if (clear >= 0 && !found.clearOnly) found.clearOnly = { t, now, i: clear };
      continue;
    }
    const enterAt = known.nodeTimes[want.i];
    if (!found.ahead && want.e.endsAt > enterAt) found.ahead = { t, now, ...want, enterAt };
    if (!found.endsBefore && want.e.endsAt <= enterAt) found.endsBefore = { t, now, ...want, enterAt };
    const entered = activeEventAt(network.version, edge(route.edgeIds[0]), now, job.choice.eventPolicy);
    if (!found.entered && entered && entered.type !== 'clear_road') found.entered = { t, now, ...want, enterAt, first: entered };
    if (!found.named && placeKeyForEdge(want.e.edgeId)) found.named = { t, now, ...want, enterAt };
    if (!found.unnamed && !placeKeyForEdge(want.e.edgeId)) found.unnamed = { t, now, ...want, enterAt };
  }
  return found;
}

const job = longJob();
const summer = scan(job, JUNE, 24 * 40), winter = scan(job, JANUARY, 24 * 20);

test('an event ahead: eventId, edgeId, enterInMs > 0 (entry − now), reroutesLeft, continueArrivalDeltaMs = extra × msPerDriveMinute', () => {
  const c = summer.ahead; assert.ok(c);
  const { dto } = at(job, c.t, c.now);
  const ms = job.choice.msPerDriveMinute, placeKey = placeKeyForEdge(c.e.edgeId);
  assert.deepEqual(dto, { eventId: c.e.eventId, edgeId: c.e.edgeId, ...(placeKey ? { placeKey } : {}), enterInMs: c.enterAt - c.now,
    reroutesLeft: 2, continueArrivalDeltaMs: c.e.extraMinutes * ms });
  assert.ok(dto.enterInMs > 0); assert.ok(dto.continueArrivalDeltaMs > 0);
  assert.deepEqual(Object.keys(dto), ['eventId', 'edgeId', ...(placeKey ? ['placeKey'] : []), 'enterInMs', 'reroutesLeft', 'continueArrivalDeltaMs']);
});

test('placeKey on a named edge (winter passes), absent (not null) otherwise', () => {
  const c = winter.named ?? summer.named; assert.ok(c, 'no event on a named edge');
  const named = at(job, c.t, c.now).dto;
  assert.equal(named.edgeId, c.e.edgeId); assert.equal(named.placeKey, placeKeyForEdge(c.e.edgeId)); assert.match(named.placeKey, /^place\.tr\./);
  const u = summer.unnamed ?? winter.unnamed; assert.ok(u, 'no event on an unnamed edge');
  const unnamed = at(job, u.t, u.now).dto;
  assert.equal(unnamed.edgeId, u.e.edgeId); assert.ok(!Object.hasOwn(unnamed, 'placeKey'));
});

test('an event that ends before the planned entry previews 0 ms', () => {
  const c = summer.endsBefore ?? winter.endsBefore; assert.ok(c);
  const { dto } = at(job, c.t, c.now);
  assert.equal(dto.eventId, c.e.eventId); assert.equal(dto.continueArrivalDeltaMs, 0); assert.ok(dto.enterInMs > 0);
});

test('no event ahead → null; a clear road ahead is not an event; the edge the vehicle is on is not "upcoming"', () => {
  assert.ok(summer.none); assert.equal(at(job, summer.none.t, summer.none.now).dto, null);
  const clear = summer.clearOnly; assert.ok(clear, 'no clear road ahead found');
  assert.equal(at(job, clear.t, clear.now).dto, null);
  const entered = summer.entered ?? winter.entered; assert.ok(entered, 'no event on the entered edge found');
  const { dto } = at(job, entered.t, entered.now);
  assert.notEqual(dto.edgeId, job.option.edgeIds[0]); assert.ok(dto.enterInMs > 0);
});

test('reroutesLeft = maxReroutes − rerouteCount; at the limit the field stays with reroutesLeft 0', () => {
  const c = summer.ahead;
  assert.equal(at(job, c.t, c.now, 1).dto.reroutesLeft, 1);
  const limit = at(job, c.t, c.now, 2).dto;
  assert.equal(limit.reroutesLeft, 0); assert.equal(limit.eventId, c.e.eventId);
});

test('after arrival there is nothing upcoming; v8 (road_events_v2) deliveries use their own policy', () => {
  const c = summer.ahead, later = c.t + 48 * H, { known } = at(job, c.t, later);
  assert.ok(known.arrival < later); assert.equal(at(job, c.t, later).dto, null);
  const v8 = longJob('v8'), found = scan(v8, JUNE, 24 * 10);
  assert.ok(found.ahead);
  const { dto } = at(v8, found.ahead.t, found.ahead.now);
  assert.equal(dto.eventId, activeEventAt(network.version, edge(found.ahead.e.edgeId), found.ahead.now, 'road_events_v2').eventId);
});
