// ACHIEVEMENT_CONTRACT achievements_v1, the pure part: the twelve badges in their order, progress that never passes the target,
// earned exactly at the target, the region nearest to complete, and no badge a new company has without playing. No emulator.
import test from 'node:test';
import assert from 'node:assert/strict';
import { ACHIEVEMENT_POLICY, ACHIEVEMENTS, achievementRows, nearestRegion } from '../functions/lib/achievementsModel.js';
import { headquartersOptions, openCityIds } from '../functions/lib/cities.js';
import { trRoadNetwork } from '../functions/lib/roadNetworkModel.js';
import { TR_CITY_ROWS } from '../functions/lib/trGeoData.js';

const NEW = { deliveries: 0, trucks: 1, openedCities: 0, coldRoom: 0, ramps: 2, loginDays: 0, openCities: 11, region: { region: 'ege', open: 1, cities: 8 } };
const row = (facts, id) => achievementRows({ ...NEW, ...facts }).find(r => r.achievementId === id);
const inRegion = region => TR_CITY_ROWS.filter(r => r[2] === region).map(r => r[0]);

test('achievements_v1: twelve badges, easy to hard, pinned with their measures and targets', () => {
  assert.equal(ACHIEVEMENT_POLICY, 'achievements_v1');
  assert.deepEqual(ACHIEVEMENTS.map(a => [a.id, a.measure, a.target]), [
    ['first_delivery', 'deliveries', 1], ['trucks_2', 'trucks', 2], ['first_city', 'openedCities', 1], ['cold_room', 'coldRoom', 1],
    ['deliveries_25', 'deliveries', 25], ['trucks_4', 'trucks', 4], ['ramps_5', 'ramps', 5], ['deliveries_100', 'deliveries', 100],
    ['region_full', undefined, undefined], ['days_30', 'loginDays', 30], ['deliveries_500', 'deliveries', 500], ['cities_all', 'openCities', 81],
  ]);
  assert.ok(Object.isFrozen(ACHIEVEMENTS));
});

test('no company starts with a badge, whatever headquarters it chooses', () => {
  const options = headquartersOptions(trRoadNetwork());
  assert.equal(options.length, 81);
  for (const o of options) {
    const open = openCityIds({ headquartersCityId: o.cityId, freeNeighbourCityIds: o.freeNeighbourCityIds, unlockedCityIds: [] });
    const rows = achievementRows({ ...NEW, openCities: open.size, region: nearestRegion(open) });
    assert.ok(rows.every(r => !r.earned), o.cityId);
  }
});

test('earned exactly at the target, and progress never passes it; a row never carries a reward', () => {
  assert.equal(row({ deliveries: 24 }, 'deliveries_25').earned, false);
  assert.deepEqual(row({ deliveries: 25 }, 'deliveries_25'), { achievementId: 'deliveries_25', progress: 25, target: 25, earned: true });
  assert.deepEqual(row({ deliveries: 900 }, 'deliveries_500'), { achievementId: 'deliveries_500', progress: 500, target: 500, earned: true });
  assert.equal(row({ deliveries: 900 }, 'first_delivery').progress, 1);
  assert.throws(() => achievementRows({ ...NEW, deliveries: -1 }));
  assert.throws(() => achievementRows({ ...NEW, trucks: 1.5 }));
});

test('region_full shows the region with the fewest cities left, and stays on a finished one', () => {
  const ege = inRegion('ege');
  assert.equal(ege.length, 8);
  assert.deepEqual(nearestRegion(new Set(ege.slice(0, 6))), { region: 'ege', open: 6, cities: 8 });
  // Six of eight in one region and seven of nine in another: two left in both, the one with more open cities wins.
  const south = inRegion('guneydogu_anadolu');
  assert.equal(south.length, 9);
  assert.equal(nearestRegion(new Set([...ege.slice(0, 6), ...south.slice(0, 7)])).region, 'guneydogu_anadolu');
  const done = nearestRegion(new Set([...ege, ...south.slice(0, 8)]));
  assert.deepEqual(done, { region: 'ege', open: 8, cities: 8 });
  assert.deepEqual(row({ region: done }, 'region_full'), { achievementId: 'region_full', progress: 8, target: 8, earned: true, region: 'ege' });
  assert.throws(() => nearestRegion(new Set(['tr-99-atlantis'])));
});
