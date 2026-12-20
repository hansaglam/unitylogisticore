// İ10 road place names (ROUTE_CHOICE_CONTRACT "İ10 eki", 20 Dec): an optional display-name key per edge (`place.tr.bolu_dagi`),
// kept outside the network data that feeds lc_tr_roads_v1's hash. Road event DTOs and plan.delays[] items carry it only when the
// edge has a name; the client names it from its Map tables. Pure: no emulator.
import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { ROAD_PLACE_KEYS, placeKeyForEdge } from '../functions/lib/roadPlaceNames.js';
import { TR_ROAD_ROWS } from '../functions/lib/trGeoData.js';
import { trRoadNetwork, trRoadNetworkDigest, trRoadNetworkDocument, TR_ROAD_NETWORK_VERSION } from '../functions/lib/roadNetworkModel.js';
import { roadEventDto, roadDelayDto, activeEventAt } from '../functions/lib/roadEventsModel.js';

const KEY = /^place\.[a-z]{2}\.[a-z0-9_]+$/;
const edges = new Map(TR_ROAD_ROWS.map(r => [r[0], r]));

test('every mountain pass edge has a place key; every key names an existing edge and has the contract format', () => {
  const passes = TR_ROAD_ROWS.filter(r => r[5]).map(r => r[0]);
  assert.equal(passes.length, 12);
  for (const id of passes) assert.ok(ROAD_PLACE_KEYS[id], `${id} has no place key`);
  for (const [edgeId, key] of Object.entries(ROAD_PLACE_KEYS)) {
    assert.ok(edges.has(edgeId), `${edgeId} is not an lc_tr_roads_v1 edge`);
    assert.match(key, KEY);
  }
  assert.equal(new Set(Object.values(ROAD_PLACE_KEYS)).size, Object.keys(ROAD_PLACE_KEYS).length, 'one edge per place');
  assert.ok(Object.isFrozen(ROAD_PLACE_KEYS));
});

test('known places: Bolu Dağı, Sertavul, Zigana, Kop and the Istanbul bridges', () => {
  assert.equal(placeKeyForEdge('e-81-14'), 'place.tr.bolu_dagi');
  assert.equal(placeKeyForEdge('e-70-33'), 'place.tr.sertavul');
  assert.equal(placeKeyForEdge('e-61-29'), 'place.tr.zigana');
  assert.equal(placeKeyForEdge('e-69-25'), 'place.tr.kop');
  assert.equal(placeKeyForEdge('e-34-gebze'), 'place.tr.istanbul_bridges');
  assert.equal(placeKeyForEdge('e-22-39'), undefined, 'an unnamed edge has no key');
  assert.equal(placeKeyForEdge('nope'), undefined);
  assert.equal(placeKeyForEdge('__proto__'), undefined);
});

test('names stay outside the hashed network: lc_tr_roads_v1 hash and document unchanged', () => {
  assert.equal(TR_ROAD_NETWORK_VERSION, 'lc_tr_roads_v1');
  assert.equal(trRoadNetworkDigest(), 'a8bbce1fb86be8d741473ebebc21283f7b3595b1da218edd92b335b041da0877');
  assert.ok(!JSON.stringify(trRoadNetworkDocument()).includes('place.'));
});

/** First (bucket, edge) with an event on a named edge, and one on an unnamed edge. */
function findEvents() {
  const network = trRoadNetwork(), found = {};
  for (let t = Date.UTC(2026, 11, 20); t < Date.UTC(2026, 11, 30) && !(found.named && found.unnamed); t += 3600000) {
    for (const edge of network.edges) {
      const e = activeEventAt(network.version, edge, t, 'road_events_v2');
      if (!e) continue;
      if (placeKeyForEdge(edge.id) && !found.named) found.named = { e, edge };
      if (!placeKeyForEdge(edge.id) && !found.unnamed) found.unnamed = { e, edge };
    }
  }
  return found;
}

test('event DTO: placeKey only on a named edge; the field is absent (not null) otherwise', () => {
  const { named, unnamed } = findEvents();
  assert.ok(named && unnamed);
  const a = roadEventDto(named.e);
  assert.equal(a.placeKey, placeKeyForEdge(named.edge.id));
  assert.deepEqual(Object.keys(a), ['eventId', 'edgeId', 'type', 'extraMinutes', 'startsAt', 'endsAt', 'placeKey']);
  const b = roadEventDto(unnamed.e);
  assert.ok(!Object.hasOwn(b, 'placeKey'));
  assert.deepEqual(Object.keys(b), ['eventId', 'edgeId', 'type', 'extraMinutes', 'startsAt', 'endsAt']);
});

test('plan.delays[] item: same fields as before, plus placeKey on a named edge', () => {
  const { named, unnamed } = findEvents();
  const delay = (e, at) => ({ edgeIndex: 0, event: e, appliedAt: at, extraMs: e.extraMinutes * 800 });
  const a = roadDelayDto(delay(named.e, named.e.startsAt));
  assert.deepEqual(a, { eventId: named.e.eventId, edgeId: named.e.edgeId, type: named.e.type, extraMinutes: named.e.extraMinutes,
    extraMs: named.e.extraMinutes * 800, appliedAt: new Date(named.e.startsAt).toISOString(), placeKey: placeKeyForEdge(named.edge.id) });
  const b = roadDelayDto(delay(unnamed.e, unnamed.e.startsAt));
  assert.deepEqual(b, { eventId: unnamed.e.eventId, edgeId: unnamed.e.edgeId, type: unnamed.e.type, extraMinutes: unnamed.e.extraMinutes,
    extraMs: unnamed.e.extraMinutes * 800, appliedAt: new Date(unnamed.e.startsAt).toISOString() });
});

test('the client can name every place: each key is a MapContent constant', () => {
  const content = readFileSync(new URL('../../Assets/Game/Map/MapContent.cs', import.meta.url), 'utf8');
  for (const key of Object.values(ROAD_PLACE_KEYS)) assert.ok(content.includes(`"${key}"`), `${key} missing in MapContent.cs`);
});
