// CITY_UNLOCK_CONTRACT §6b/§7 (Ş4) against the real Firestore emulator: concurrent unlocks of one city pay once,
// concurrent unlocks of different cities never overdraw, the HQ is selected once, refusals write nothing, the read matches.
import test from 'node:test';
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { assertLocalEnvironment } from '../functions/lib/localEnvironment.js';
assertLocalEnvironment(process.env);
const { createLocalFirestore, initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand, readFoundation } = await import('../functions/lib/company.js');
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
    await t.test('first-delivery bonus (owner decision a): destination only, once under concurrent claims; origin and HQ never', async () => {
      // The read + write phases claimDeliveryReward runs, in real emulator transactions (HQ Ankara: free Kırıkkale, Çankırı; bought Kırşehir).
      const free = freeNeighbourCityIds(network, 'tr-06-ankara');
      const access = { rulesVersion: 'city_unlock_v1', openCityIds: ['tr-06-ankara', 'tr-35-izmir', 'tr-40-kirsehir', ...free].sort() };
      const pay = (originCityId, destinationCityId) => db.runTransaction(async tx => {
        const state = await readFoundation(tx, db, uid);
        const prepared = await C.prepareCityFirstDeliveryBonus(tx, state, { route: { originCityId, destinationCityId }, cityAccess: access });
        return prepared?.apply({ balance: String(state.economy.balance), xp: state.economy.xp, level: state.economy.level }) ?? { bonuses: [], visit: null };
      });
      const bonusLines = async () => (await db.collection(`v2Companies/${co}/ledger`).where('reason', '==', 'city_first_delivery_bonus').get()).docs.map(d => d.data());
      const start = await balance();
      // Origin only: leaving Kırşehir (bought) or Kırıkkale (free) into the HQ or a start city pays nothing.
      for (const [o, d] of [['tr-40-kirsehir', 'tr-06-ankara'], [free[0], 'tr-35-izmir'], ['tr-40-kirsehir', 'tr-35-izmir']]) {
        assert.deepEqual((await pay(o, d)).bonuses, [], `${o} -> ${d}`);
      }
      assert.equal(await balance(), start); assert.deepEqual(await bonusLines(), []);
      // Into Kırşehir from Kırıkkale (both new): eight concurrent claims, one payment, the destination's.
      const results = await Promise.all(Array.from({ length: 8 }, () => pay(free[0], 'tr-40-kirsehir')));
      assert.equal(results.flatMap(r => r.bonuses).length, 1);
      assert.equal(results.flatMap(r => r.bonuses)[0].cityId, 'tr-40-kirsehir');
      assert.deepEqual(results.map(r => r.visit).filter(Boolean), [{ cityId: 'tr-40-kirsehir', xp: C.CITY_VISIT_V1.xp }], 'one visit, its XP once (§9a)');
      const bonus = cityTerms(network, 'tr-40-kirsehir').firstDeliveryBonusMinor;
      assert.equal(await balance(), start + bonus);
      assert.deepEqual((await bonusLines()).map(l => [l.source, l.delta]), [['city_bonus_tr-40-kirsehir', bonus]]);
      assert.equal((await db.doc(`v2Companies/${co}/claims/city_bonus_${free[0]}`).get()).exists, false, 'the origin is not claimed');
      // HQ as destination: none, even from the unpaid free neighbour.
      assert.deepEqual((await pay(free[1], 'tr-06-ankara')).bonuses, []);
      // Into the free neighbour: its own 25%, once.
      assert.deepEqual((await pay('tr-06-ankara', free[0])).bonuses.map(b => b.cityId), [free[0]]);
      assert.deepEqual((await pay('tr-35-izmir', free[0])).bonuses, []);
      assert.equal(await balance(), start + bonus + cityTerms(network, free[0]).firstDeliveryBonusMinor);
      // Legacy (no cityAccess): no bonus, even into the unpaid free neighbour; the city still counts as visited, once (§9a).
      const before = await balance(), legacy = () => db.runTransaction(async tx => {
        const state = await readFoundation(tx, db, uid);
        const prepared = await C.prepareCityFirstDeliveryBonus(tx, state, { route: { originCityId: 'tr-06-ankara', destinationCityId: free[1] } });
        return prepared?.apply({ balance: String(state.economy.balance), xp: state.economy.xp, level: state.economy.level }) ?? { bonuses: [], visit: null };
      });
      const [once, twice] = [await legacy(), await legacy()];
      assert.deepEqual([once.bonuses, twice.bonuses, twice.visit], [[], [], null]);
      assert.deepEqual(once.visit, { cityId: free[1], xp: C.CITY_VISIT_V1.xp }); assert.equal(await balance(), before);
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
