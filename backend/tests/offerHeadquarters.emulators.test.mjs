// CITY_UNLOCK_CONTRACT §8a (owner option B, 22 Dec) against the real Firestore emulator and its seeded dev world (read only):
// the device bug's setup, a synthetic company with HQ Adana, gets a first pool whose HQ slots leave from Adana, whose two
// first slots go to the free neighbours (Mersin, Osmaniye) and whose every end is open. Only the synthetic company's
// documents are written and then deleted; the shared world documents (also used by the iOS trial) are never changed.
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
const { DEV_CONTRACT_V4_POOL } = await import('../functions/lib/devContract.js');
const { NEW_OFFER_CONTRACT_VERSION } = await import('../functions/lib/devContractIds.js');

const EPOCH = DEV_CONTRACT_V4_POOL.epochDurationMs;
const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });

test('offers from the HQ: real emulator, HQ Adana: HQ slots leave from Adana, guarantee to Mersin and Osmaniye, every end open',
  { timeout: 120000 }, async t => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore();
  const uid = `synthetic-offer-hq-${randomUUID()}`, auth = { uid }, co = companyIdForUid(uid);
  let offset = 0;
  const tick = () => Date.now() + offset;
  try {
    const catalog = await db.doc(`v2ContractCatalog/${NEW_OFFER_CONTRACT_VERSION}`).get();
    if (!catalog.exists) { t.skip('the dev world is not seeded on this emulator (npm run seed:emulator)'); return; }
    if (EPOCH - (tick() % EPOCH) < 60000) offset = EPOCH - (tick() % EPOCH) + 1000;
    await initializeIdentity(db, auth, { protocolVersion: 1 });
    await createCompanyCommand(db, auth, req('company', { name: 'Deneme Kargo' }));
    await initializeCompanyEconomyCommand(db, auth, req('economy'));
    await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
    await F.provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);
    await C.selectHeadquartersCommand(db, auth, req('hq', { cityId: 'tr-01-adana' }), tick);
    const cities = C.validateCityState((await db.doc(`v2Companies/${co}/state/cities`).get()).data());
    assert.deepEqual(cities.freeNeighbourCityIds, ['tr-33-mersin', 'tr-80-osmaniye']);
    const open = C.openCityIds(cities);
    const e = Math.floor(tick() / EPOCH);
    const pool = (await db.collection(`v2Companies/${co}/contracts`).where('epoch', '==', e).get()).docs.map(d => d.data()).sort((a, b) => a.slot - b.slot);
    assert.equal(pool.length, 5);
    const hqSlots = catalog.data().templates.flatMap((tpl, slot) => tpl.originCityId === 'any' ? [] : [slot]);
    for (const c of pool) {
      const { originCityId: o, destinationCityId: d } = c.terms.route;
      assert.ok(open.has(o) && open.has(d), `${c.slot}: ${o} -> ${d}`);
      assert.equal(c.terms.cityAccess.rulesVersion, 'city_unlock_v3');
      assert.equal(c.terms.cityAccess.headquartersCityId, 'tr-01-adana');
      if (hqSlots.includes(c.slot)) assert.equal(o, 'tr-01-adana', `slot ${c.slot}`);
    }
    assert.deepEqual(pool.slice(0, 2).map(c => c.terms.route.destinationCityId), ['tr-33-mersin', 'tr-80-osmaniye']);
  } finally {
    for (const ref of [db.doc(`v2Players/${uid}`), db.doc(`v2Companies/${co}`)]) await db.recursiveDelete(ref);
    await db.terminate(); if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
