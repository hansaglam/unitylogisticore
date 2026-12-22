// CONTRACT_CONTRACT "Sunucunun kendi teklif üretimi" against the real Firestore emulator and its seeded dev world (read only):
// a synthetic company goes through the client's first-setup chain, gets its pool right after selectHeadquarters, and eight
// concurrent first-page reads in a later epoch build exactly one pool. Only the synthetic company's documents are written;
// the shared world documents (also used by the iOS trial) are never changed.
import test from 'node:test';
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { assertLocalEnvironment } from '../functions/lib/localEnvironment.js';
assertLocalEnvironment(process.env);
const { createLocalFirestore, initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand } = await import('../functions/lib/company.js');
const { initializeCompanyEconomyCommand } = await import('../functions/lib/economy.js');
const { provisionCompanyStarterFleetCommand } = await import('../functions/lib/fleet.js');
const F = await import('../functions/lib/facility.js');
const C = await import('../functions/lib/cities.js');
const { readMyContracts } = await import('../functions/lib/contracts.js');
const { DEV_CONTRACT_V4_POOL } = await import('../functions/lib/devContract.js');
const { NEW_OFFER_CONTRACT_VERSION } = await import('../functions/lib/devContractIds.js');
const { autoOffersKey } = await import('../functions/lib/offerRefresh.js');
const { freeNeighbourCityIds, startCityIds } = await import('../functions/lib/cityUnlockModel.js');
const { trRoadNetwork } = await import('../functions/lib/roadNetworkModel.js');

const EPOCH = DEV_CONTRACT_V4_POOL.epochDurationMs;
const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });

test('offers: real emulator first setup builds the pool after selectHeadquarters; concurrent reads build one pool per epoch',
  { timeout: 120000 }, async t => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore();
  const uid = `synthetic-offer-refresh-${randomUUID()}`, auth = { uid }, co = companyIdForUid(uid);
  const cleanup = [db.doc(`v2Players/${uid}`), db.doc(`v2Companies/${co}`)];
  // Start well inside an epoch so the whole test stays in it; later epochs are reached by moving the trusted clock.
  let offset = 0;
  const tick = () => Date.now() + offset;
  const epochNow = () => Math.floor(tick() / EPOCH);
  const pools = async () => (await db.collection(`v2Companies/${co}/contractPools`).get()).docs.map(d => d.id).sort();
  const contracts = async epoch => (await db.collection(`v2Companies/${co}/contracts`).where('epoch', '==', epoch).get()).docs.map(d => d.data());
  try {
    if (!(await db.doc(`v2ContractCatalog/${NEW_OFFER_CONTRACT_VERSION}`).get()).exists) {
      t.skip('the dev world is not seeded on this emulator (npm run seed:emulator)'); return;
    }
    // At least 6 minutes before the epoch ends: a pool built in the last 5 minutes lasts the next epoch ("Geç kurulan havuz uzar").
    if (EPOCH - (tick() % EPOCH) < 360000) offset = EPOCH - (tick() % EPOCH) + 1000;
    await initializeIdentity(db, auth, { protocolVersion: 1 });
    await createCompanyCommand(db, auth, req('company', { name: 'Offer Refresh' }));
    await initializeCompanyEconomyCommand(db, auth, req('economy'));
    await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
    await F.provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);
    assert.deepEqual(await pools(), [], 'no offers before the HQ');
    await C.selectHeadquartersCommand(db, auth, req('hq', { cityId: 'tr-42-konya' }), tick);

    await t.test('the pool exists right after selectHeadquarters, open cities only', async () => {
      const e = epochNow();
      assert.deepEqual(await pools(), [`epoch_${e}`]);
      const network = trRoadNetwork(), open = new Set([...startCityIds(network), 'tr-42-konya', ...freeNeighbourCityIds(network, 'tr-42-konya')]);
      const offered = await contracts(e);
      assert.equal(offered.length, 5);
      for (const c of offered) assert.ok(open.has(c.terms.route.originCityId) && open.has(c.terms.route.destinationCityId));
      assert.ok((await db.doc(`v2Players/${uid}/commands/${autoOffersKey(e)}`).get()).exists);
      const read = (await readMyContracts(db, auth, { protocolVersion: 1 }, tick)).result.items.filter(i => i.status === 'offered' && !i.expired);
      assert.equal(read.length, 5);
      assert.deepEqual(await pools(), [`epoch_${e}`], 'the read in the same epoch built nothing');
    });

    await t.test('eight concurrent first-page reads in the next epoch: every read answers, one pool, one receipt', async () => {
      offset += EPOCH;
      const e = epochNow();
      const results = await Promise.allSettled(Array.from({ length: 8 }, () => readMyContracts(db, auth, { protocolVersion: 1 }, tick)));
      assert.ok(results.every(r => r.status === 'fulfilled'), JSON.stringify(results.filter(r => r.status === 'rejected').map(r => r.reason?.details)));
      assert.equal((await pools()).length, 2);
      assert.equal((await contracts(e)).length, 5);
      for (const r of results) assert.ok(r.value.result.items.length >= 5);
    });
  } finally {
    for (const ref of cleanup) await db.recursiveDelete(ref);
    await db.terminate(); if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});

test('offers: real emulator, a pool built with 4:59 left lasts the next epoch, where eight concurrent reads build nothing',
  { timeout: 120000 }, async t => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore();
  const uid = `synthetic-offer-refresh-${randomUUID()}`, auth = { uid }, co = companyIdForUid(uid);
  // The trusted clock is moved to 4:59 before the end of the current epoch (CONTRACT_CONTRACT "Geç kurulan havuz uzar").
  const e = Math.floor(Date.now() / EPOCH) + 1;
  let offset = (e + 1) * EPOCH - 299000 - Date.now();
  const tick = () => Date.now() + offset;
  const pools = async () => (await db.collection(`v2Companies/${co}/contractPools`).get()).docs.map(d => d.id).sort();
  try {
    if (!(await db.doc(`v2ContractCatalog/${NEW_OFFER_CONTRACT_VERSION}`).get()).exists) {
      t.skip('the dev world is not seeded on this emulator (npm run seed:emulator)'); return;
    }
    await initializeIdentity(db, auth, { protocolVersion: 1 });
    await createCompanyCommand(db, auth, req('company', { name: 'Gec Kargo' }));
    await initializeCompanyEconomyCommand(db, auth, req('economy'));
    await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
    await F.provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);
    await C.selectHeadquartersCommand(db, auth, req('hq', { cityId: 'tr-01-adana' }), tick);
    assert.deepEqual(await pools(), [`epoch_${e}`]);
    assert.equal((await db.doc(`v2Companies/${co}/contractPools/epoch_${e}`).get()).data().offerTtlMs, 2 * EPOCH);
    offset += 5 * 60000; // e+1, about 0:01 in
    const results = await Promise.allSettled(Array.from({ length: 8 }, () => readMyContracts(db, auth, { protocolVersion: 1 }, tick)));
    assert.ok(results.every(r => r.status === 'fulfilled'));
    for (const r of results) {
      const open = r.value.result.items.filter(i => i.status === 'offered' && !i.expired);
      assert.equal(open.length, 5);
      assert.ok(open.every(i => Date.parse(i.expiresAt) === (e + 2) * EPOCH));
    }
    assert.deepEqual(await pools(), [`epoch_${e}`], 'no second pool in the next epoch');
  } finally {
    for (const ref of [db.doc(`v2Players/${uid}`), db.doc(`v2Companies/${co}`)]) await db.recursiveDelete(ref);
    await db.terminate(); if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
