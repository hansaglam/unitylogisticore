// 25 Dec road_events_v4 (ROUTE_CHOICE_CONTRACT "Olay çeşitleri eki"): ten kinds of events. v3's rules, hash and events stay
// byte-identical; the new kinds keep to their roads; roads are more varied but not slower than under v3. Pure: no emulator.
import test from 'node:test';
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { trRoadNetwork } from '../functions/lib/roadNetworkModel.js';
import {
  activeEventAt, activeEvents, eventInBucket, requireRoadEventPolicy, roadEventPolicyHash, ROAD_EVENT_POLICY, ROAD_EVENT_RULES_V3, ROAD_EVENT_RULES_V4,
} from '../functions/lib/roadEventsModel.js';
import { eventEdgesAt } from '../functions/lib/routePlanModel.js';

const network = trRoadNetwork(), H = 3600000, V3 = 'road_events_v3', V4 = 'road_events_v4';
const JUNE = Date.UTC(2026, 5, 1), JANUARY = Date.UTC(2027, 0, 1);
const NEW = ['fog', 'storm', 'flock', 'wedding_convoy', 'traffic'];
const code = c => e => e.details?.code === c || e.message === c;

test('v3 is untouched: its hash and a year of events; v4 is a new pinned policy and the world summary', () => {
  assert.equal(roadEventPolicyHash(V3), '12b68e4d5c98ed0763e00d3df235aa603e46e7e31f15fba11caab309177e29e0');
  const h = createHash('sha256');
  for (let t = Date.UTC(2026, 0, 1); t < Date.UTC(2027, 0, 1); t += 12 * H) h.update(JSON.stringify(activeEvents(network, t, V3)));
  assert.equal(h.digest('hex'), '4eb4f8dbc05cf765f31e2e509f0872be59a941b1ec7d5f1b6573a19665cb90ae');
  assert.equal(requireRoadEventPolicy(V4, roadEventPolicyHash(V4)), V4);
  assert.throws(() => requireRoadEventPolicy(V4, roadEventPolicyHash(V3)), code('FAILED_PRECONDITION'));
  assert.equal(ROAD_EVENT_POLICY, 'road_events_v5', 'the world summary moved on to v5');
});

test('v4 rules: the winter rows and the clear road are v3\'s, the bad events stay under one roll', () => {
  const row = (rules, type) => { const { stateRoadOnly, ...rest } = rules.types.find(t => t.type === type); return rest; };
  for (const type of ['pass_closure', 'snow', 'clear_road']) assert.deepEqual(row(ROAD_EVENT_RULES_V4, type), row(ROAD_EVENT_RULES_V3, type), type);
  assert.deepEqual(ROAD_EVENT_RULES_V4.types.map(t => t.type), ['pass_closure', 'snow', 'accident', 'road_works', ...NEW, 'clear_road']);
  assert.ok(ROAD_EVENT_RULES_V4.types.reduce((a, t) => a + t.chanceBps, 0) < ROAD_EVENT_RULES_V4.rollScale);
});

test('every new kind appears, on its own roads, within its ranges, summer and winter', () => {
  const byType = Object.fromEntries(ROAD_EVENT_RULES_V4.types.map(t => [t.type, t]));
  for (const from of [JUNE, JANUARY]) {
    const seen = new Map();
    for (let b = from / H; b < from / H + 24 * 30; b++) for (const e of network.edges) {
      const ev = eventInBucket(network.version, e, b, V4);
      if (!ev) continue;
      seen.set(ev.type, (seen.get(ev.type) ?? 0) + 1);
      const t = byType[ev.type], minutes = (ev.endsAt - ev.startsAt) / 60000;
      assert.ok(minutes >= t.durationMinutes[0] && minutes <= t.durationMinutes[1], ev.type);
      if (ev.type !== 'clear_road') assert.ok(ev.extraMinutes >= t.extraMinutes[0] && ev.extraMinutes <= t.extraMinutes[1], ev.type);
      if (ev.type === 'traffic' || ev.type === 'clear_road') assert.equal(e.roadClass, 'motorway', ev.type);
      if (ev.type === 'flock' || ev.type === 'wedding_convoy') assert.notEqual(e.roadClass, 'motorway', ev.type);
    }
    for (const type of NEW) assert.ok(seen.get(type) > 50, `${type} ${seen.get(type)}`);
  }
});

test('more kinds at once than v3, and the roads are not slower', () => {
  const measure = (from, policy) => {
    let kinds = 0, extra = 0, slowing = 0, n = 0;
    for (let t = from; t < from + 30 * 24 * H; t += 2 * H) {
      const events = activeEvents(network, t, policy); n++;
      kinds += new Set(events.map(e => e.type)).size;
      for (const e of events) if (e.type !== 'clear_road') { extra += e.extraMinutes; slowing++; }
    }
    return { kinds: kinds / n, extra: extra / n, slowing: slowing / n };
  };
  for (const from of [JUNE, JANUARY]) {
    const before = measure(from, V3), after = measure(from, V4);
    assert.ok(after.kinds >= before.kinds + 1, `${before.kinds} → ${after.kinds}`);
    assert.ok(after.extra <= before.extra * 1.05, `${before.extra} → ${after.extra}`);
    assert.ok(after.slowing <= before.slowing * 1.2, `${before.slowing} → ${after.slowing}`);
  }
});

test('the new kinds count as road events for the decision strip and the quests; a clear road does not', () => {
  for (const type of [...NEW, 'clear_road']) {
    let found = null;
    for (let t = JUNE; !found && t < JUNE + 60 * 24 * H; t += 10 * 60000) for (const e of network.edges)
      if (activeEventAt(network.version, e, t, V4)?.type === type) { found = { e, t }; break; }
    assert.ok(found, type);
    assert.equal(eventEdgesAt(network, [found.e.id], found.t, V4).size, type === 'clear_road' ? 0 : 1, type);
  }
});
