// 26 Dec road_events_v5 (ROUTE_CHOICE_CONTRACT "Mantıklı dünya eki"): v4's ten kinds in a world that makes sense. v4's rules, hash and
// events stay byte-identical; hours, days and weather areas decide what a road can get; no kind twice in a row on a road; roads are not
// slower than under v4. lc_dev_contract_v12 pins it and changes nothing else. Pure: no emulator.
import test from 'node:test';
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { trRoadNetwork } from '../functions/lib/roadNetworkModel.js';
import {
  activeEventAt, activeEvents, eventInBucket, requireRoadEventPolicy, roadEventDto, roadEventPolicyHash, ROAD_EVENT_POLICY, ROAD_EVENT_RULES_V4, ROAD_EVENT_RULES_V5,
} from '../functions/lib/roadEventsModel.js';
import { schedule, distinctPaths } from '../functions/lib/routePlanModel.js';
import { devWorldDocuments } from '../functions/lib/devWorld.js';

const network = trRoadNetwork(), H = 3600000, V4 = 'road_events_v4', V5 = 'road_events_v5';
const JUNE = Date.UTC(2027, 5, 6, 21), JANUARY = Date.UTC(2027, 0, 3, 21); // Monday 00:00 in Türkiye
const code = c => e => e.details?.code === c || e.message === c;
const local = b => { const at = new Date((b + 3) * H); return { hour: at.getUTCHours(), day: at.getUTCDay() }; };
const WEATHER = ['snow', 'fog', 'storm'];

test('v4 is untouched: its hash and a year of events; v5 is a new pinned policy and the world summary', () => {
  assert.equal(roadEventPolicyHash(V4), '7a5355a8033cc36776b0d6eab166aceac9e4af809dd0942a1fa6fd549d6f55be');
  const h = createHash('sha256');
  for (let t = Date.UTC(2026, 0, 1); t < Date.UTC(2027, 0, 1); t += 12 * H) h.update(JSON.stringify(activeEvents(network, t, V4)));
  assert.equal(h.digest('hex'), '76897697479f9f77e2d033a1a39cab2421ee560da72e4ee20061db640f562d78');
  assert.equal(requireRoadEventPolicy(V5, roadEventPolicyHash(V5)), V5);
  assert.throws(() => requireRoadEventPolicy(V5, roadEventPolicyHash(V4)), code('FAILED_PRECONDITION'));
  assert.equal(ROAD_EVENT_POLICY, V5);
});

test('the same ten kinds as v4: seven on single roads, three as weather', () => {
  const kinds = [...ROAD_EVENT_RULES_V5.types, ...ROAD_EVENT_RULES_V5.weather].map(t => t.type);
  assert.deepEqual([...kinds].sort(), ROAD_EVENT_RULES_V4.types.map(t => t.type).sort());
  for (const t of ROAD_EVENT_RULES_V5.types) for (const day of ['weekday', 'friday', 'weekend']) {
    assert.equal(t.hoursPct[day].length, 24, `${t.type} ${day}`);
    // Every hour's chances together stay under one roll, whatever the road.
  }
  for (const day of ['weekday', 'friday', 'weekend']) for (let hour = 0; hour < 24; hour++)
    assert.ok(ROAD_EVENT_RULES_V5.types.reduce((a, t) => a + t.chanceBps * t.hoursPct[day][hour] / 100, 0) < ROAD_EVENT_RULES_V5.rollScale);
});

test('what belongs to an hour or a day happens then: rush hours, weekend weddings, daytime flocks, morning fog', () => {
  const seen = {};
  for (const from of [JUNE, JANUARY]) for (let b = from / H; b < from / H + 24 * 28; b++) {
    const at = local(b), weekend = at.day === 0 || at.day === 6;
    for (const e of network.edges) {
      const ev = eventInBucket(network.version, e, b, V5);
      if (!ev) continue;
      (seen[ev.type] ??= []).push({ ...at, weekend });
      if (ev.type === 'traffic' || ev.type === 'clear_road') assert.equal(e.roadClass, 'motorway');
      if (ev.type === 'flock' || ev.type === 'wedding_convoy') assert.notEqual(e.roadClass, 'motorway');
      if (ev.type === 'pass_closure') assert.ok(e.mountainPass);
      if (ev.type === 'snow' || ev.type === 'pass_closure') assert.ok(from === JANUARY, 'winter only');
      assert.equal(ev.areaCityId !== undefined, WEATHER.includes(ev.type), 'only weather has an area');
    }
  }
  assert.equal(Object.keys(seen).length, 10);
  assert.ok(seen.wedding_convoy.every(x => (x.weekend && x.hour >= 8) || (x.day === 5 && x.hour >= 15)));
  assert.ok(seen.flock.every(x => x.hour >= 5 && x.hour <= 20));
  const share = (list, ok) => list.filter(ok).length / list.length;
  const rush = x => [7, 8, 9, 16, 17, 18, 19].includes(x.hour);
  assert.ok(share(seen.traffic.filter(x => !x.weekend), rush) > 0.6);
  assert.ok(share(seen.fog, x => x.hour <= 8 || x.hour >= 21) > 0.7);
  assert.ok(share(seen.road_works.filter(x => !x.weekend), x => x.hour >= 7 && x.hour <= 17) > 0.7);
});

test('weather covers an area: neighbouring roads share its centre, start and end', () => {
  let areas = 0, roads = 0, wide = 0;
  for (let b = JANUARY / H; b < JANUARY / H + 24 * 14; b++) {
    const byArea = new Map();
    for (const e of network.edges) {
      const ev = eventInBucket(network.version, e, b, V5);
      if (ev?.areaCityId) byArea.set(ev.areaCityId, [...(byArea.get(ev.areaCityId) ?? []), ev]);
    }
    for (const list of byArea.values()) {
      areas++; roads += list.length; if (list.length >= 3) wide++;
      assert.equal(new Set(list.map(e => `${e.type}|${e.startsAt}|${e.endsAt}`)).size, 1);
    }
  }
  assert.ok(areas > 100); assert.ok(roads / areas >= 3, `${roads / areas}`); assert.ok(wide / areas > 0.5, `${wide / areas}`);
  const ev = activeEvents(network, JANUARY + 6 * H, V5).find(e => e.areaCityId) ?? activeEvents(network, JANUARY + 30 * H, V5).find(e => e.areaCityId);
  assert.equal(roadEventDto(ev).areaCityId, ev.areaCityId);
  const other = activeEvents(network, JANUARY + 6 * H, V5).find(e => !e.areaCityId);
  assert.ok(!Object.hasOwn(roadEventDto(other), 'areaCityId'));
});

test('a road does not get the same kind again within six hours', () => {
  let repeatsV4 = 0;
  for (const e of network.edges) {
    const last = { [V4]: new Map(), [V5]: new Map() };
    for (let b = JANUARY / H; b < JANUARY / H + 24 * 28; b++) for (const policy of [V4, V5]) {
      const ev = eventInBucket(network.version, e, b, policy);
      if (!ev) continue;
      const before = last[policy].get(ev.type);
      if (before !== undefined && b - before <= 6) { if (policy === V4) repeatsV4++; else assert.fail(`${e.id} ${ev.type} ${b - before} h later`); }
      last[policy].set(ev.type, b);
    }
  }
  assert.ok(repeatsV4 > 0, 'v4 did repeat');
});

test('trips meet more events than under v4 and lose no more time', () => {
  const cities = network.cities.map(c => c.id);
  const drive = (policy, from) => {
    let seed = 11, slowed = 0, delay = 0, n = 0; const rnd = () => (seed = (seed * 1103515245 + 12345) & 0x7fffffff) / 0x7fffffff;
    while (n < 1500) {
      const a = cities[Math.floor(rnd() * 81)], b = cities[Math.floor(rnd() * 81)];
      if (a === b) continue;
      const path = distinctPaths(network, a, b)[0];
      if (!path || path.distanceKm < 100 || path.distanceKm > 900) continue;
      const at = from + Math.floor(rnd() * 28) * 24 * H + Math.floor((8 + rnd() * 16) * H); n++;
      const lost = schedule(network, path.nodeIds, path.edgeIds, [{ routeId: 'x', fromNodeIndex: 0, startedAtMs: at }], 800, 253402300799999, policy)
        .delays.reduce((a, d) => a + Math.max(0, d.extraMs), 0);
      delay += lost; if (lost > 0) slowed++;
    }
    return { slowed: slowed / n, delay: delay / n };
  };
  for (const from of [JUNE, JANUARY]) {
    const before = drive(V4, from), after = drive(V5, from);
    assert.ok(after.slowed > before.slowed, `${before.slowed} → ${after.slowed}`);
    assert.ok(after.delay <= Math.max(before.delay * 1.1, 6000), `${before.delay} → ${after.delay} ms`);
  }
});

test('v5 is the same whatever was asked before (its tables only save time)', () => {
  const t = JANUARY + 100 * H, first = JSON.stringify(activeEvents(network, t, V5));
  for (let x = t + 400 * H; x > t - 400 * H; x -= 3 * H) activeEventAt(network.version, network.edges[0], x, V5);
  for (let x = 0; x < 900; x++) activeEvents(network, JUNE + x * 5 * H, V5); // fills and empties the tables
  assert.equal(JSON.stringify(activeEvents(network, t, V5)), first);
});

test('lc_dev_contract_v12 = v11 pinned to road_events_v5 under new template ids', () => {
  const byPath = Object.fromEntries(devWorldDocuments().map(d => [d.path, d.data]));
  const v11 = byPath['v2ContractCatalog/lc_dev_contract_v11'], v12 = byPath['v2ContractCatalog/lc_dev_contract_v12'];
  assert.deepEqual(v12, { ...v11, version: 'lc_dev_contract_v12', roadNetwork: { ...v11.roadNetwork, eventPolicy: V5, eventPolicyHash: roadEventPolicyHash(V5) },
    templates: v11.templates.map(t => ({ ...t, id: t.id.replace(/_v11$/, '_v12') })) });
  const { contractConfigHash: a, version: va, ...r11 } = byPath['v2DeliveryRules/lc_dev_contract_v11'], { contractConfigHash: b, version: vb, ...r12 } = byPath['v2DeliveryRules/lc_dev_contract_v12'];
  assert.deepEqual(r12, r11); assert.notEqual(a, b); assert.deepEqual([va, vb], ['lc_dev_contract_v11', 'lc_dev_contract_v12']);
});
