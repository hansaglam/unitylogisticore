// CONTRACT_CONTRACT "Geç kurulan havuz uzar" (owner, 22 Dec): a pool the server builds with less than 5 minutes left in its
// 20-minute epoch lasts until the end of the next epoch, and the next epoch builds no second pool. Boundaries: exactly
// 5:00 left, 4:59 left, the epoch start. REAL commands, in-memory Firestore, real dev world, the client's setup chain.
import test from 'node:test';
import assert from 'node:assert/strict';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { FakeFirestore } from './fakeFirestore.mjs';

Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand } = await import('../functions/lib/company.js');
const { initializeCompanyEconomyCommand } = await import('../functions/lib/economy.js');
const { provisionCompanyStarterFleetCommand } = await import('../functions/lib/fleet.js');
const F = await import('../functions/lib/facility.js');
const C = await import('../functions/lib/cities.js');
const { readMyContracts, acceptContractCommand } = await import('../functions/lib/contracts.js');
const { generateCompanyContractOffersCommand, DEV_CONTRACT_V4_POOL } = await import('../functions/lib/devContract.js');
const { ensureContractOffers } = await import('../functions/lib/offerRefresh.js');

const E = DEV_CONTRACT_V4_POOL.epochDurationMs, MIN = 60000, SEC = 1000;
const BASE = Math.floor(Date.parse('2027-01-11T06:00:00Z') / E) + 1; // an epoch number
const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
let n = 0;

/** The client's setup chain with the clock at `at` (ms); selectHeadquarters builds the first pool at that moment. */
async function setupAt(at) {
  const clock = { now: at }, tick = () => clock.now;
  const db = new FakeFirestore(tick);
  for (const { path, data } of devWorldDocuments()) db.seed(path, data);
  const uid = `synthetic-late-epoch-${++n}`, auth = { uid }, root = `v2Companies/${companyIdForUid(uid)}`;
  await initializeIdentity(db, auth, { protocolVersion: 1 });
  await createCompanyCommand(db, auth, req('company', { name: 'Gec Kargo' }));
  await initializeCompanyEconomyCommand(db, auth, req('economy'));
  await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
  await F.provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);
  await C.selectHeadquartersCommand(db, auth, req('hq', { cityId: 'tr-01-adana' }), tick);
  let k = 0;
  return { db, clock, tick, auth, uid, root,
    pools: () => [...db.docs.keys()].filter(p => p.startsWith(`${root}/contractPools/`)).sort(),
    pool: e => db.get(`${root}/contractPools/epoch_${e}`),
    contracts: e => [...db.docs.values()].filter(d => d.contractId && d.companyId && d.epoch === e && d.terms),
    read: () => readMyContracts(db, auth, { protocolVersion: 1 }, tick).then(r => r.result),
    open: async () => (await readMyContracts(db, auth, { protocolVersion: 1 }, tick)).result.items.filter(i => i.status === 'offered' && !i.expired),
    accept: id => acceptContractCommand(db, auth, req(`accept_${++k}`, { contractId: id }), tick),
    snapshot: () => JSON.stringify([...db.docs].filter(([p]) => p.startsWith(root))),
  };
}
const expiry = (s, e) => s.contracts(e).map(c => c.expiresAt.toMillis());

test('exactly 5:00 left (15:00 into the epoch): a normal pool, it ends with its epoch, the next epoch builds a new one', async () => {
  const e = BASE, s = await setupAt(e * E + 15 * MIN);
  assert.equal(s.pool(e).offerTtlMs, E);
  assert.deepEqual(expiry(s, e), Array(5).fill((e + 1) * E));
  s.clock.now = (e + 1) * E + 10 * SEC;
  await s.read();
  assert.deepEqual(s.pools(), [`${s.root}/contractPools/epoch_${e}`, `${s.root}/contractPools/epoch_${e + 1}`]);
});

test('epoch start: a normal pool', async () => {
  const e = BASE, s = await setupAt(e * E);
  assert.equal(s.pool(e).offerTtlMs, E);
  assert.deepEqual(expiry(s, e), Array(5).fill((e + 1) * E));
});

test('4:59 left: the pool lasts to the end of the next epoch; that epoch builds no second pool; the epoch after builds the next one', async () => {
  const e = BASE, s = await setupAt(e * E + 15 * MIN + SEC);
  assert.equal(s.pool(e).offerTtlMs, 2 * E);
  assert.deepEqual(expiry(s, e), Array(5).fill((e + 2) * E));
  // Next epoch: start, middle and its own last seconds; every read answers with the same 5 open offers and writes nothing.
  for (const at of [(e + 1) * E, (e + 1) * E + 10 * MIN, (e + 2) * E - SEC]) {
    s.clock.now = at;
    const before = s.snapshot();
    const open = await s.open();
    assert.equal(open.length, 5, `open at +${(at - (e + 1) * E) / SEC}s`);
    assert.ok(open.every(i => Date.parse(i.expiresAt) === (e + 2) * E));
    assert.equal(s.snapshot(), before, 'no second pool, no write');
    assert.equal(await ensureContractOffers(s.db, s.uid, s.tick), 'pool_exists');
  }
  assert.deepEqual(s.pools(), [`${s.root}/contractPools/epoch_${e}`]);
  // Offers accept in the next epoch; the quota is the one pool's (5), not 5 per epoch.
  s.clock.now = (e + 1) * E + MIN;
  for (const c of s.contracts(e)) assert.equal((await s.accept(c.contractId)).result.status, 'accepted');
  assert.equal(s.pool(e).acceptedCount, 5);
  // The developer command is refused in the next epoch too (no second pool by any path), and writes nothing.
  const before = s.snapshot();
  await assert.rejects(generateCompanyContractOffersCommand(s.db, s.auth, req('dev_next'), s.tick), err => err.details?.code === 'FAILED_PRECONDITION');
  assert.equal(s.snapshot(), before);
  // At the end of the next epoch the pool is over; the epoch after builds the next (normal) pool.
  s.clock.now = (e + 2) * E + 10 * SEC;
  assert.equal((await s.open()).length, 5);
  assert.deepEqual(s.pools(), [`${s.root}/contractPools/epoch_${e}`, `${s.root}/contractPools/epoch_${e + 2}`]);
  assert.equal(s.pool(e + 2).offerTtlMs, E);
});

test('a late refresh read (not only setup) extends too; a normal pool before it does not block the next epoch', async () => {
  const e = BASE, s = await setupAt(e * E + MIN);
  assert.equal(s.pool(e).offerTtlMs, E);
  s.clock.now = (e + 1) * E + 16 * MIN; // 4:00 left in e+1
  await s.read();
  assert.equal(s.pool(e + 1).offerTtlMs, 2 * E);
  s.clock.now = (e + 2) * E + MIN;
  await s.read();
  assert.equal(s.pool(e + 2), undefined, 'e+2 is covered by the extended e+1 pool');
});

test('race guard, the other way: a late pool is not built when the next epoch already has one (clock skew between instances)', async () => {
  const e = BASE, s = await setupAt(e * E + MIN);
  s.clock.now = (e + 2) * E + MIN;
  await s.read(); // pool e+2
  s.clock.now = (e + 1) * E + 17 * MIN; // back to 3:00 left in e+1, no pool there yet
  const before = s.snapshot();
  assert.equal(await ensureContractOffers(s.db, s.uid, s.tick), 'failed');
  assert.equal(s.snapshot(), before);
  assert.equal(s.pool(e + 1), undefined);
});
