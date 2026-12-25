// İ10 road_events_v3 (ROUTE_CHOICE_CONTRACT "İ10 eki", 20 Dec): road_events_v2's four rows plus clear_road, a good surprise on
// motorway edges only (every season, 270 bps, 60–120 min, −25…−10 drive minutes), clamped so an edge never takes less than 50% of
// its base drive. v1/v2 rules, hashes and events stay byte-identical; the world summary moves to v3. Pure: no emulator.
import test from 'node:test';
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { trRoadNetwork } from '../functions/lib/roadNetworkModel.js';
import {
  activeEventAt, activeEvents, eventInBucket, requireRoadEventPolicy, roadEventDto, roadEventPolicyHash, ROAD_EVENT_POLICY,
  ROAD_EVENT_POLICY_V3, ROAD_EVENT_RULES_V2, ROAD_EVENT_RULES_V3,
} from '../functions/lib/roadEventsModel.js';
import { schedule } from '../functions/lib/routePlanModel.js';

const network = trRoadNetwork();
const H = 3600000;
const code = c => e => e.details?.code === c || e.message === c;
const edge = id => network.edges.find(e => e.id === id);
const motorways = network.edges.filter(e => e.roadClass === 'motorway');
const JUNE = Date.UTC(2026, 5, 1), JANUARY = Date.UTC(2027, 0, 1);

test('v1 and v2 are untouched: rule hashes and a year of events are byte-identical; v3 is a new pinned policy', () => {
  assert.equal(roadEventPolicyHash('road_events_v1'), '84327132808ee25b10fe09de40429712c0647c4bca26a603cafb932b84ac8d98');
  assert.equal(roadEventPolicyHash('road_events_v2'), '447b839c4bf884448adea401349b12dfaca6cd49b50d54eaa9e9b2e01f2a145e');
  const year = policy => {
    const h = createHash('sha256');
    for (let t = Date.UTC(2026, 0, 1); t < Date.UTC(2027, 0, 1); t += 12 * H) h.update(JSON.stringify(activeEvents(network, t, policy)));
    return h.digest('hex');
  };
  assert.equal(year('road_events_v1'), '4fa5f5cfaea4d4e0d12f9e5d1987c66664b25bc3ef2868b6d10b059ae875dfa8');
  assert.equal(year('road_events_v2'), 'f130c5c8d113cadd947263c6a984a78f0fb36d5bfbe42cecf4b8b09539c8a829');
  assert.equal(ROAD_EVENT_POLICY_V3, 'road_events_v3');
  assert.match(roadEventPolicyHash('road_events_v3'), /^[0-9a-f]{64}$/);
  assert.notEqual(roadEventPolicyHash('road_events_v3'), roadEventPolicyHash('road_events_v2'));
  assert.equal(requireRoadEventPolicy('road_events_v3', roadEventPolicyHash('road_events_v3')), 'road_events_v3');
  assert.throws(() => requireRoadEventPolicy('road_events_v3', roadEventPolicyHash('road_events_v2')), code('FAILED_PRECONDITION'));
  assert.equal(ROAD_EVENT_POLICY, 'road_events_v4', 'the world summary moved on to v4');
});

test('v3 rules: v2 rows first, then clear_road on motorways in every season; the 50% floor is part of the hashed rules', () => {
  assert.equal(ROAD_EVENT_RULES_V3.policy, 'road_events_v3');
  for (const k of ['bucketMs', 'rollScale', 'utcOffsetMinutes', 'winterMonths']) assert.deepEqual(ROAD_EVENT_RULES_V3[k], ROAD_EVENT_RULES_V2[k], k);
  assert.equal(ROAD_EVENT_RULES_V3.types.length, 5);
  ROAD_EVENT_RULES_V2.types.forEach((t, i) => assert.deepEqual({ ...ROAD_EVENT_RULES_V3.types[i], motorwayOnly: undefined }, { ...t, motorwayOnly: undefined }, t.type));
  assert.ok(ROAD_EVENT_RULES_V3.types.slice(0, 4).every(t => t.motorwayOnly === false));
  assert.deepEqual({ ...ROAD_EVENT_RULES_V3.types[4] }, { type: 'clear_road', mountainPassOnly: false, motorwayOnly: true, winterOnly: false,
    chanceBps: 270, durationMinutes: [60, 120], extraMinutes: [-25, -10] });
  assert.equal(ROAD_EVENT_RULES_V3.minEdgeDurationPct, 50);
  assert.equal(motorways.length, 23);
});

/** Every v3 event rolled on the edges in [from, from + hours). */
function rolled(edges, from, hours) {
  const out = [];
  for (let b = from / H; b < from / H + hours; b++) for (const e of edges) { const ev = eventInBucket(network.version, e, b, 'road_events_v3'); if (ev) out.push([e, ev]); }
  return out;
}

test('clear_road only on motorway edges, summer and winter; other edges and v2 never roll it', () => {
  for (const from of [JUNE, JANUARY]) {
    const events = rolled(network.edges, from, 24 * 20), clear = events.filter(([, ev]) => ev.type === 'clear_road');
    assert.ok(clear.length > 100, `${new Date(from).toISOString()}: ${clear.length}`);
    assert.ok(clear.every(([e]) => e.roadClass === 'motorway'));
    assert.ok(events.filter(([e]) => e.roadClass !== 'motorway').every(([, ev]) => ev.type !== 'clear_road'));
    assert.ok(new Set(clear.map(([e]) => e.id)).size === 23, 'every motorway edge gets clear roads');
  }
  for (let b = JUNE / H; b < JUNE / H + 24 * 30; b++)
    for (const e of motorways) assert.notEqual(eventInBucket(network.version, e, b, 'road_events_v2')?.type, 'clear_road');
});

test('clear_road shortens the edge by 10–25 minutes, never below half of its base drive', () => {
  const clear = rolled(motorways, JUNE, 24 * 60).filter(([, ev]) => ev.type === 'clear_road');
  for (const [e, ev] of clear) {
    const floor = Math.floor(e.driveMinutes / 2);
    assert.ok(ev.extraMinutes <= -1 && ev.extraMinutes >= Math.max(-25, -floor), `${e.id} ${e.driveMinutes} ${ev.extraMinutes}`);
    assert.ok(ev.extraMinutes <= -Math.min(10, floor), `${e.id} ${ev.extraMinutes}`);
    assert.ok(e.driveMinutes + ev.extraMinutes >= e.driveMinutes / 2);
    const minutes = (ev.endsAt - ev.startsAt) / 60000;
    assert.ok(minutes >= 60 && minutes <= 120 && Number.isInteger(minutes));
    assert.equal(roadEventDto(ev).extraMinutes, ev.extraMinutes, 'the DTO shows the clamped value');
  }
  // e-gebze-77 (19 min): the floor is −9, below the −10 minimum: every clear road there is exactly −9.
  const short = clear.filter(([e]) => e.id === 'e-gebze-77');
  assert.ok(short.length > 0); assert.ok(short.every(([, ev]) => ev.extraMinutes === -9));
  assert.ok(new Set(clear.map(([, ev]) => ev.extraMinutes)).size >= 10, 'values spread over the range');
});

test('deterministic and edge-bound: the same inputs give the same event; v3 needs the edge road class and drive time', () => {
  const e = edge('e-81-14');
  for (let b = JUNE / H; b < JUNE / H + 200; b++)
    assert.deepEqual(eventInBucket(network.version, e, b, 'road_events_v3'), eventInBucket(network.version, { ...e }, b, 'road_events_v3'));
  assert.throws(() => eventInBucket(network.version, { id: e.id, mountainPass: e.mountainPass }, JUNE / H, 'road_events_v3'), code('FAILED_PRECONDITION'));
  assert.doesNotThrow(() => eventInBucket(network.version, { id: e.id, mountainPass: e.mountainPass }, JUNE / H, 'road_events_v2'));
});

test('good-surprise share of active events: about 17% outside winter, about 11% in winter', () => {
  const share = from => {
    let good = 0, all = 0;
    for (let t = from; t < from + 30 * 24 * H; t += 2 * H) for (const ev of activeEvents(network, t, 'road_events_v3')) { all++; if (ev.type === 'clear_road') good++; }
    return good / all;
  };
  const summer = share(JUNE), winter = share(JANUARY);
  assert.ok(summer >= 0.12 && summer <= 0.23, `summer ${summer}`);
  assert.ok(winter >= 0.07 && winter <= 0.15, `winter ${winter}`);
});

test('a worse event on the same edge wins over a clear road (largest extra minutes)', () => {
  let checked = 0;
  for (let t = JUNE; t < JUNE + 90 * 24 * H && checked < 3; t += 10 * 60000) {
    for (const e of motorways) {
      const bucket = Math.floor(t / H), seen = [];
      for (let b = bucket - 5; b <= bucket; b++) { const ev = eventInBucket(network.version, e, b, 'road_events_v3'); if (ev && ev.startsAt <= t && t < ev.endsAt) seen.push(ev); }
      if (seen.some(ev => ev.type === 'clear_road') && seen.some(ev => ev.type !== 'clear_road')) {
        assert.notEqual(activeEventAt(network.version, e, t, 'road_events_v3').type, 'clear_road'); checked++;
      }
    }
  }
  assert.ok(checked > 0, 'no overlap found');
});

test('schedule: a clear road entered on the way arrives earlier by extraMinutes × msPerDriveMinute (negative extraMs)', () => {
  const e = edge('e-81-14');
  let found;
  for (let t = JUNE; !found && t < JUNE + 60 * 24 * H; t += 60000) { const ev = activeEventAt(network.version, e, t, 'road_events_v3'); if (ev?.type === 'clear_road') found = { t, ev }; }
  assert.ok(found);
  const s = schedule(network, [e.a, e.b], [e.id], [{ routeId: 'x', fromNodeIndex: 0, startedAtMs: found.t }], 600, found.t, 'road_events_v3');
  assert.equal(s.delays.length, 1); assert.equal(s.delays[0].extraMs, found.ev.extraMinutes * 600); assert.ok(s.delays[0].extraMs < 0);
  assert.equal(s.arrival, found.t + (e.driveMinutes + found.ev.extraMinutes) * 600);
  const v2 = schedule(network, [e.a, e.b], [e.id], [{ routeId: 'x', fromNodeIndex: 0, startedAtMs: found.t }], 600, found.t, 'road_events_v2');
  assert.ok(v2.delays.every(d => d.event.type !== 'clear_road'));
});
