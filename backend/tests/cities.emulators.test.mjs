// CITY_UNLOCK_CONTRACT §6b/§7 (Ş4) against the real Firestore emulator: concurrent unlocks of one city pay once,
// concurrent unlocks of different cities never overdraw, the HQ is selected once, refusals write nothing, the read matches.
import test from 'node:test';
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { assertLocalEnvironment } from '../functions/lib/localEnvironment.js';
assertLocalEnvironment(process.env);
const { createLocalFirestore, initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand } = await import('../functions/lib/company.js');
const { runEconomyCommand } = await import('../functions/lib/economy.js');
const C = await import('../functions/lib/cities.js');
const { cityTerms, freeNeighbourCityIds } = await import('../functions/lib/cityUnlockModel.js');
const { trRoadNetwork } = await import('../functions/lib/roadNetworkModel.js');

const network = trRoadNetwork();
const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
const code = c => e => e.details?.code === c;
// Three ring-2 cities at 12,400 LGC each (population tier 3-4), none a free neighbour of Ankara.
const RING2 = ['tr-40-kirsehir', 'tr-14-bolu', 'tr-19-corum'];

test('cities: real emulator unlocks, races and reads', { timeout: 120000 }, async t => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore();
  const uid = `synthetic-cities-${randomUUID()}`, auth = { uid }, co = companyIdForUid(uid);
  const version = `synthetic_cities_${randomUUID()}`;
  for (const id of RING2) assert.equal(cityTerms(network, id).priceMinor, 1240000, id);
  const config = { schemaVersion: 1, version, approval: 'synthetic_emulator_only', currency: 'LGC', scale: 2, maxBalance: 100000000,
    startingBalance: 2 * 1240000 + 100, maxXp: 1000, initialXp: 7, thresholds: [0, 1, 2, 3, 4, 5, 6, 7], rulesVersion: 'synthetic_v1' };
  const cleanup = [db.doc(`v2WorldConfig/${version}`), db.doc(`v2Players/${uid}`), db.doc(`v2Companies/${co}`)];
  const unlock = (cityId, key) => C.unlockCityCommand(db, auth, req(key, { cityId }));
  const balance = async () => (await db.doc(`v2Companies/${co}/state/finance`).get()).data().balance;
  try {
    await db.doc(`v2WorldConfig/${version}`).set(config);
    await initializeIdentity(db, auth, { protocolVersion: 1 });
    await createCompanyCommand(db, auth, req('create', { name: 'Synthetic Cities' }));
    await runEconomyCommand(db, auth, req('economy'), { kind: 'initialize', id: version });
    await t.test('before an HQ: the read shows the 8 start cities; unlock asks for an HQ and writes nothing', async () => {
      const r = (await C.readMyCityState(db, auth, { protocolVersion: 1 })).result;
      assert.equal(r.headquartersCityId, null); assert.equal(r.openCityCount, 8); assert.equal(r.cities.length, 81);
      assert.equal(r.headquartersOptions.length, 81, 'HQ preview while no HQ');
      await assert.rejects(unlock('tr-40-kirsehir', 'early'), code('HEADQUARTERS_REQUIRED'));
      assert.equal((await db.doc(`v2Players/${uid}/commands/early`).get()).exists, false);
    });
    await t.test('selectHeadquarters: eight concurrent first selections, one wins; once per player', async () => {
      const results = await Promise.allSettled(Array.from({ length: 8 }, (_, i) =>
        C.selectHeadquartersCommand(db, auth, req(`hq_${i}`, { cityId: 'tr-06-ankara' }))));
      assert.equal(results.filter(r => r.status === 'fulfilled').length, 1);
      for (const r of results.filter(r => r.status === 'rejected')) assert.equal(r.reason.details?.code, 'HEADQUARTERS_ALREADY_SELECTED');
      await assert.rejects(C.selectHeadquartersCommand(db, auth, req('hq_other', { cityId: 'tr-50-nevsehir' })), code('HEADQUARTERS_ALREADY_SELECTED'));
      const state = (await db.doc(`v2Companies/${co}/state/cities`).get()).data();
      assert.equal(state.headquartersCityId, 'tr-06-ankara');
      assert.deepEqual(state.freeNeighbourCityIds, freeNeighbourCityIds(network, 'tr-06-ankara'));
      cleanup.push(...Array.from({ length: 8 }, (_, i) => db.doc(`v2Players/${uid}/commands/hq_${i}`)), db.doc(`v2Players/${uid}/commands/hq_other`));
    });
    await t.test('eight concurrent unlocks of one city with different keys: one payment, one ledger row', async () => {
      const results = await Promise.allSettled(Array.from({ length: 8 }, (_, i) => unlock('tr-40-kirsehir', `same_${i}`)));
      assert.equal(results.filter(r => r.status === 'fulfilled').length, 1);
      for (const r of results.filter(r => r.status === 'rejected')) assert.equal(r.reason.details?.code, 'CITY_ALREADY_OPEN');
      assert.equal(await balance(), 1240000 + 100);
      const state = (await db.doc(`v2Companies/${co}/state/cities`).get()).data();
      assert.deepEqual(state.unlockedCityIds, ['tr-40-kirsehir']);
      const won = results.find(r => r.status === 'fulfilled').value.result;
      const ledger = (await db.doc(`v2Companies/${co}/ledger/${won.operationId}`).get()).data();
      assert.equal(ledger.reason, 'city_unlock'); assert.equal(ledger.delta, -1240000);
      cleanup.push(...Array.from({ length: 8 }, (_, i) => db.doc(`v2Players/${uid}/commands/same_${i}`)));
    });
    await t.test('two other cities race for money for one: exactly one is bought, never below zero', async () => {
      const results = await Promise.allSettled([unlock(RING2[1], 'race_a'), unlock(RING2[2], 'race_b')]);
      assert.equal(results.filter(r => r.status === 'fulfilled').length, 1);
      assert.equal(results.find(r => r.status === 'rejected').reason.details?.code, 'INSUFFICIENT_FUNDS');
      assert.equal(await balance(), 100);
      cleanup.push(db.doc(`v2Players/${uid}/commands/race_a`), db.doc(`v2Players/${uid}/commands/race_b`));
    });
    await t.test('the read reflects the purchases; start cities and the HQ stay unbuyable', async () => {
      const r = (await C.readMyCityState(db, auth, { protocolVersion: 1 })).result;
      assert.equal(r.headquartersCityId, 'tr-06-ankara'); assert.equal(r.openCityCount, 8 + 2 + 2);
      assert.equal('headquartersOptions' in r, false, 'no preview once the HQ exists');
      assert.equal(r.cities.find(c => c.cityId === 'tr-40-kirsehir').open, true);
      await assert.rejects(unlock('tr-06-ankara', 'hq'), code('CITY_ALREADY_OPEN'));
      await assert.rejects(unlock('tr-35-izmir', 'start'), code('CITY_ALREADY_OPEN'));
      await assert.rejects(unlock('tr-71-kirikkale', 'free'), code('CITY_ALREADY_OPEN'));
      assert.equal(await balance(), 100);
    });
  } finally {
    for (const ref of cleanup) await db.recursiveDelete(ref);
    await db.terminate(); if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});

test('cities: real emulator HQ preview equals selectHeadquarters for all 81 cities', { timeout: 300000 }, async () => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore();
  const version = `synthetic_hq_preview_${randomUUID()}`;
  const config = { schemaVersion: 1, version, approval: 'synthetic_emulator_only', currency: 'LGC', scale: 2, maxBalance: 100000000,
    startingBalance: 100, maxXp: 1000, initialXp: 7, thresholds: [0, 1, 2, 3, 4, 5, 6, 7], rulesVersion: 'synthetic_v1' };
  const cleanup = [db.doc(`v2WorldConfig/${version}`)];
  const player = async () => {
    const uid = `synthetic-hq-preview-${randomUUID()}`, auth = { uid };
    cleanup.push(db.doc(`v2Players/${uid}`), db.doc(`v2Companies/${companyIdForUid(uid)}`));
    await initializeIdentity(db, auth, { protocolVersion: 1 });
    await createCompanyCommand(db, auth, req('create', { name: 'Synthetic Preview' }));
    await runEconomyCommand(db, auth, req('economy'), { kind: 'initialize', id: version });
    return { auth, read: async () => (await C.readMyCityState(db, auth, { protocolVersion: 1 })).result };
  };
  try {
    await db.doc(`v2WorldConfig/${version}`).set(config);
    const options = (await (await player()).read()).headquartersOptions;
    assert.equal(options.length, 81);
    assert.deepEqual(options.map(o => o.cityId), [...new Set(options.map(o => o.cityId))].sort(), 'unique, cityId order');
    for (let i = 0; i < options.length; i += 9) {
      await Promise.all(options.slice(i, i + 9).map(async ({ cityId, freeNeighbourCityIds: shown }) => {
        const p = await player();
        assert.deepEqual((await p.read()).headquartersOptions, options, `${cityId}: same preview for a fresh player`);
        const out = (await C.selectHeadquartersCommand(db, p.auth, req(`hq_${cityId}`, { cityId }))).result;
        assert.deepEqual(out.freeNeighbourCityIds, shown, `${cityId}: preview == selectHeadquarters`);
        const after = await p.read();
        assert.equal(after.headquartersCityId, cityId);
        assert.equal('headquartersOptions' in after, false, `${cityId}: absent after the HQ`);
      }));
    }
  } finally {
    for (const ref of cleanup) await db.recursiveDelete(ref);
    await db.terminate(); if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
