// ECONOMY_CONTRACT "Seviye bandı": levelFloorXp/nextLevelXp come from the pinned config's thresholds, the same curve levelFor uses.
// Pure: no emulator.
import test from 'node:test';
import assert from 'node:assert/strict';
import { levelBand, levelFor, validateConfig } from '../functions/lib/economyModel.js';
import { devWorldDocuments } from '../functions/lib/devWorld.js';

const synthetic = validateConfig({ schemaVersion: 1, version: 'synthetic_band', approval: 'synthetic_emulator_only', currency: 'TST', scale: 2,
  maxBalance: 10000, startingBalance: 100, maxXp: 1000, initialXp: 0, thresholds: [0, 10, 50], rulesVersion: 'synthetic_v1' }, 'synthetic_band');

test('level band: floor and next threshold at every boundary, null at the last level', () => {
  assert.deepEqual(levelBand(0, synthetic), { levelFloorXp: 0, nextLevelXp: 10 });
  assert.deepEqual(levelBand(9, synthetic), { levelFloorXp: 0, nextLevelXp: 10 });
  assert.deepEqual(levelBand(10, synthetic), { levelFloorXp: 10, nextLevelXp: 50 });
  assert.deepEqual(levelBand(49, synthetic), { levelFloorXp: 10, nextLevelXp: 50 });
  assert.deepEqual(levelBand(50, synthetic), { levelFloorXp: 50, nextLevelXp: null });
  assert.deepEqual(levelBand(1000, synthetic), { levelFloorXp: 50, nextLevelXp: null });
  const single = validateConfig({ ...synthetic, version: 'synthetic_one', thresholds: [0] }, 'synthetic_one');
  assert.deepEqual(levelBand(0, single), { levelFloorXp: 0, nextLevelXp: null });
});

test('level band rejects the same invalid XP that levelFor rejects', () => {
  for (const xp of [-1, 1001, 1.5, Number.NaN, '10']) {
    assert.throws(() => levelBand(xp, synthetic), e => e.details?.code === 'FAILED_PRECONDITION');
    assert.throws(() => levelFor(xp, synthetic), e => e.details?.code === 'FAILED_PRECONDITION');
  }
});

test('level band on the dev economy config agrees with levelFor across the whole curve', () => {
  const world = Object.fromEntries(devWorldDocuments().map(d => [d.path, d.data]));
  const config = validateConfig(world['v2WorldConfig/lc_dev_economy_v1'], 'lc_dev_economy_v1');
  const probes = new Set([0, config.maxXp]);
  for (const t of config.thresholds) { probes.add(t); if (t > 0) probes.add(t - 1); if (t < config.maxXp) probes.add(t + 1); }
  for (const xp of probes) {
    const level = levelFor(xp, config); const band = levelBand(xp, config);
    assert.equal(band.levelFloorXp, config.thresholds[level - 1]);
    assert.ok(band.levelFloorXp <= xp);
    if (level === config.thresholds.length) assert.equal(band.nextLevelXp, null);
    else { assert.equal(band.nextLevelXp, config.thresholds[level]); assert.ok(xp < band.nextLevelXp); }
  }
});
