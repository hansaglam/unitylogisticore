// CITY_UNLOCK_CONTRACT §2–§5 (Ş2): pure pricing, rings, level gates and free neighbours from data/geo + trGeoData.
// Pins the owner's 21 Dec numbers. Pure: no emulator.
import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { trRoadNetwork } from '../functions/lib/roadNetworkModel.js';
import { TR_CITY_ROWS } from '../functions/lib/trGeoData.js';
import {
  CITY_UNLOCK_RULES_V1, cityTerms, cityTermsTable, firstDeliveryBonusMinor, freeNeighbourCityIds, levelAllowsUnlock,
  ringForKm, roadKm, startCityIds,
} from '../functions/lib/cityUnlockModel.js';

const network = trRoadNetwork();
const LGC = 100; // scale 2
const failed = e => e.details?.code === 'FAILED_PRECONDITION';
const locked = () => [...cityTermsTable(network).values()].filter(t => !t.start);
const START = ['tr-01-adana', 'tr-06-ankara', 'tr-07-antalya', 'tr-16-bursa', 'tr-21-diyarbakir', 'tr-34-istanbul', 'tr-35-izmir', 'tr-61-trabzon'];

test('start cities are exactly the 8 with a legacyId in tr-cities.json', () => {
  assert.deepEqual(startCityIds(network), START);
  const json = JSON.parse(readFileSync(new URL('../../data/geo/tr-cities.json', import.meta.url), 'utf8'));
  const rows = Array.isArray(json.cities) ? json.cities : json.items;
  assert.ok(Array.isArray(rows), 'city list in the JSON');
  assert.deepEqual(rows.filter(c => c.legacyId).map(c => c.id).sort(), START);
  assert.deepEqual(TR_CITY_ROWS.filter(r => r[6] !== null).map(r => r[0]).sort(), START);
  for (const id of START) assert.deepEqual(cityTerms(network, id), { cityId: id, start: true });
});

test('73 locked cities cost 942,400 LGC in all; rings 19/39/13/2 with the owner ranges', () => {
  const all = locked();
  assert.equal(cityTermsTable(network).size, 81);
  assert.equal(all.length, 73);
  assert.equal(all.reduce((sum, t) => sum + t.priceMinor, 0), 942400 * LGC);
  const expected = { 1: [19, 6200, 9300, 2], 2: [39, 12400, 15500, 4], 3: [13, 18600, 21700, 6], 4: [2, 24800, 24800, 8] };
  for (const [ring, [count, min, max, level]] of Object.entries(expected)) {
    const r = all.filter(t => t.ring === Number(ring));
    assert.equal(r.length, count, `ring ${ring} count`);
    assert.equal(Math.min(...r.map(t => t.priceMinor)), min * LGC, `ring ${ring} min`);
    assert.equal(Math.max(...r.map(t => t.priceMinor)), max * LGC, `ring ${ring} max`);
    for (const t of r) {
      assert.equal(t.requiredLevel, level);
      const tier = TR_CITY_ROWS.find(row => row[0] === t.cityId)[3];
      assert.equal(t.units, CITY_UNLOCK_RULES_V1.ringUnits[t.ring - 1] + (tier <= 2 ? 1 : 0), t.cityId);
      assert.equal(t.priceMinor, t.units * 3100 * LGC, t.cityId);
    }
  }
});

test('ring 4 is Ağrı 455 km and Iğdır 528 km at 24,800 LGC; ring bounds are inclusive', () => {
  assert.deepEqual(locked().filter(t => t.ring === 4).map(t => [t.cityId, t.distanceKm, t.priceMinor / LGC]),
    [['tr-04-agri', 455, 24800], ['tr-76-igdir', 528, 24800]]);
  const balikesir = cityTerms(network, 'tr-10-balikesir'), bartin = cityTerms(network, 'tr-74-bartin');
  assert.equal(balikesir.distanceKm, 151); assert.equal(balikesir.ring, 2);
  assert.equal(bartin.distanceKm, 301); assert.equal(bartin.ring, 3);
  assert.deepEqual([0, 150, 151, 300, 301, 450, 451, 99999].map(km => ringForKm(km)), [1, 1, 2, 2, 3, 3, 4, 4]);
  for (const km of [-1, 1.5, NaN, '150']) assert.throws(() => ringForKm(km), failed);
});

test('every locked city prices from its nearest start city by shortest road', () => {
  for (const t of locked()) {
    const kms = START.map(s => roadKm(network, s, t.cityId));
    assert.equal(t.distanceKm, Math.min(...kms), t.cityId);
    assert.equal(t.nearestStartCityId, START[kms.indexOf(Math.min(...kms))], t.cityId);
    assert.equal(t.ring, ringForKm(t.distanceKm), t.cityId);
  }
});

test('level gates 2/4/6/8; start cities need no level', () => {
  const ring = n => locked().find(t => t.ring === n);
  for (const [n, level] of [[1, 2], [2, 4], [3, 6], [4, 8]]) {
    assert.equal(levelAllowsUnlock(level - 1, ring(n)), false, `ring ${n} below`);
    assert.equal(levelAllowsUnlock(level, ring(n)), true, `ring ${n} at`);
    assert.equal(levelAllowsUnlock(10, ring(n)), true, `ring ${n} above`);
  }
  assert.equal(levelAllowsUnlock(1, cityTerms(network, 'tr-06-ankara')), true);
  for (const level of [0, -1, 1.5, '4']) assert.throws(() => levelAllowsUnlock(level, ring(1)), failed);
});

test('free neighbours: the 2 nearest closed cities by shortest road, tie by id', () => {
  assert.deepEqual(freeNeighbourCityIds(network, 'tr-06-ankara'), ['tr-71-kirikkale', 'tr-18-cankiri']);
  assert.deepEqual(freeNeighbourCityIds(network, 'tr-34-istanbul'), ['tr-77-yalova', 'tr-41-kocaeli']);
  assert.deepEqual(freeNeighbourCityIds(network, 'tr-04-agri'), ['tr-76-igdir', 'tr-25-erzurum']);
  assert.deepEqual(freeNeighbourCityIds(network, 'tr-76-igdir'), ['tr-36-kars', 'tr-04-agri']);
  // Nevşehir: Kayseri and Niğde are both 80 km; tr-38 comes before tr-51.
  assert.equal(roadKm(network, 'tr-50-nevsehir', 'tr-38-kayseri'), 80);
  assert.equal(roadKm(network, 'tr-50-nevsehir', 'tr-51-nigde'), 80);
  assert.deepEqual(freeNeighbourCityIds(network, 'tr-50-nevsehir'), ['tr-68-aksaray', 'tr-38-kayseri']);
  for (const hq of network.cities.map(c => c.id)) {
    const free = freeNeighbourCityIds(network, hq);
    assert.equal(free.length, 2, hq);
    assert.ok(free.every(id => id !== hq && !START.includes(id)), `${hq}: never the HQ or a start city`);
    const rest = locked().map(t => t.cityId).filter(id => id !== hq && !free.includes(id));
    const farthestFree = Math.max(...free.map(id => roadKm(network, hq, id)));
    assert.ok(rest.every(id => roadKm(network, hq, id) >= farthestFree), `${hq}: no closer closed city left out`);
  }
  assert.throws(() => freeNeighbourCityIds(network, 'tr-99-nowhere'), failed);
});

test('first-delivery bonus is 25 % rounded to 50 LGC, half up; unknown cities reject', () => {
  assert.deepEqual([2, 3, 4, 5, 6, 7, 8, 9].map(u => firstDeliveryBonusMinor(u * 3100 * LGC) / LGC),
    [1550, 2350, 3100, 3900, 4650, 5450, 6200, 7000]);
  assert.equal(firstDeliveryBonusMinor(0), 0);
  assert.equal(firstDeliveryBonusMinor(4900 * LGC), 1250 * LGC, '1225 rounds up to 1250');
  assert.equal(firstDeliveryBonusMinor(4800 * LGC), 1200 * LGC);
  assert.equal(locked().reduce((sum, t) => sum + t.firstDeliveryBonusMinor, 0), 236000 * LGC);
  for (const t of locked()) assert.equal(t.firstDeliveryBonusMinor, firstDeliveryBonusMinor(t.priceMinor), t.cityId);
  for (const bad of [-1, 1.5, NaN]) assert.throws(() => firstDeliveryBonusMinor(bad), failed);
  for (const bad of ['tr-99-nowhere', '', 'ankara']) assert.throws(() => cityTerms(network, bad), failed);
});

test('the economy table lists the same prices as the model', () => {
  const doc = readFileSync(new URL('../../docs/design/v2-ekonomi-tablosu.md', import.meta.url), 'utf8');
  const rows = doc.split('\n').filter(l => /^\| [1-4] \| tr-/.test(l)).map(l => l.split('|').map(x => x.trim()));
  assert.equal(rows.length, 73);
  for (const r of rows) {
    const t = cityTerms(network, r[2]);
    assert.equal(Number(r[1]), t.ring, r[2]); assert.equal(Number(r[4]), t.distanceKm, r[2]);
    assert.equal(Number(r[7].replace(/\./g, '')) * LGC, t.priceMinor, r[2]);
    assert.equal(Number(r[8].replace(/\./g, '')) * LGC, t.firstDeliveryBonusMinor, r[2]);
    assert.equal(Number(r[9]), t.requiredLevel, r[2]);
  }
});
