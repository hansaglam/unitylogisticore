// CONTRACT_CONTRACT "Sunucunun kendi teklif üretimi" (owner, 22 Dec): the server builds offers itself, after selectHeadquarters
// (first setup) and on the first getMyContracts page (refresh), with the REAL commands on the in-memory Firestore over the real
// dev world. The client's own first-setup chain only (no repin, no dev command): one pool per epoch, open cities only, the
// read never fails because of generation, concurrent reads build one pool.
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
const { ensureContractOffers, autoOffersKey, AUTO_REPIN_KEY } = await import('../functions/lib/offerRefresh.js');
const { NEW_OFFER_CONTRACT_VERSION } = await import('../functions/lib/devContractIds.js');
const { freeNeighbourCityIds, startCityIds } = await import('../functions/lib/cityUnlockModel.js');
const { trRoadNetwork } = await import('../functions/lib/roadNetworkModel.js');

const EPOCH = DEV_CONTRACT_V4_POOL.epochDurationMs;
const network = trRoadNetwork();
const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
let n = 0;

/** A fresh company through the client's first-setup chain (CLIENT_CONTRACTS "First setup"), stopping before `stopBefore`. */
async function setup({ hq = 'tr-42-konya', order = ['economy', 'fleet', 'facility', 'hq'] } = {}) {
  const clock = { now: (Math.floor(Date.parse('2027-01-11T06:00:00Z') / EPOCH) + 1) * EPOCH + 60000 };
  const tick = () => clock.now;
  const db = new FakeFirestore(tick);
  for (const { path, data } of devWorldDocuments()) db.seed(path, data);
  const uid = `synthetic-offer-refresh-${++n}`, auth = { uid }, co = companyIdForUid(uid), root = `v2Companies/${co}`;
  await initializeIdentity(db, auth, { protocolVersion: 1 });
  await createCompanyCommand(db, auth, req('company', { name: 'Offer Refresh' }));
  const steps = {
    economy: () => initializeCompanyEconomyCommand(db, auth, req('economy')),
    fleet: () => provisionCompanyStarterFleetCommand(db, auth, req('fleet')),
    facility: () => F.provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick),
    hq: () => C.selectHeadquartersCommand(db, auth, req('hq', { cityId: hq }), tick),
  };
  const s = { db, clock, tick, uid, auth, co, root, steps,
    epoch: () => Math.floor(clock.now / EPOCH),
    pools: () => [...db.docs.keys()].filter(p => p.startsWith(`${root}/contractPools/`)).sort(),
    contracts: () => [...db.docs.entries()].filter(([p]) => p.startsWith(`${root}/contracts/`)).map(([, d]) => d),
    read: (data = { protocolVersion: 1 }) => readMyContracts(db, auth, data, tick).then(r => r.result),
    open: async () => (await s.read()).items.filter(i => i.status === 'offered' && !i.expired),
    open_cities: () => new Set([...startCityIds(network), hq, ...freeNeighbourCityIds(network, hq)]),
  };
  for (const step of order) await steps[step]();
  return s;
}

test('first setup: the client chain alone (no repin, no dev command) ends with a pool built after selectHeadquarters', async () => {
  const s = await setup();
  assert.deepEqual(s.pools(), [`${s.root}/contractPools/epoch_${s.epoch()}`]);
  const contracts = s.contracts();
  assert.equal(contracts.length, 5);
  const open = s.open_cities();
  for (const c of contracts) {
    assert.equal(c.status, 'offered'); assert.equal(c.epoch, s.epoch()); assert.equal(c.terms.configVersion, NEW_OFFER_CONTRACT_VERSION);
    assert.deepEqual(c.terms.cityAccess.openCityIds, [...open].sort(), 'open cities pinned');
    assert.ok(open.has(c.terms.route.originCityId) && open.has(c.terms.route.destinationCityId), `${c.terms.route.originCityId}->${c.terms.route.destinationCityId}`);
    assert.ok(c.terms.warehouse, 'the facility existed, so the warehouse bonus is pinned');
  }
  // The server moved the starter fleet to v2 itself and used its own keys.
  assert.equal(s.db.get(`${s.root}/provisioning/logisticsCatalogRepin`).toVersion, 'lc_dev_fleet_v2');
  assert.ok(s.db.get(`v2Players/${s.uid}/commands/${AUTO_REPIN_KEY}`));
  assert.ok(s.db.get(`v2Players/${s.uid}/commands/${autoOffersKey(s.epoch())}`));
  // The read shows them open, and the player can accept one with the normal command.
  assert.equal((await s.open()).length, 5);
  const accepted = await acceptContractCommand(s.db, s.auth, req('accept', { contractId: contracts[0].contractId }), s.tick);
  assert.equal(accepted.result.status, 'accepted');
});

test('selectHeadquarters result and replay are unchanged by the generation', async () => {
  const s = await setup({ order: ['economy', 'fleet', 'facility'] });
  const out = await s.steps.hq();
  assert.deepEqual(Object.keys(out.result).sort(), ['freeNeighbourCityIds', 'headquartersCityId', 'openCityCount']);
  const commits = s.db.commits;
  assert.deepEqual(await s.steps.hq(), out, 'replay: same result');
  assert.equal(s.db.commits, commits, 'replay in the same epoch writes nothing (the pool exists)');
});

test('refresh on read: next epoch builds one new pool on the first page only; same epoch builds nothing', async () => {
  const s = await setup();
  const before = s.pools().length;
  await s.read(); assert.equal(s.pools().length, before, 'same epoch: no second pool');
  s.clock.now += EPOCH; // the first pool has expired
  const page = await s.read({ protocolVersion: 1, limit: 3 });
  assert.equal(s.pools().length, before + 1);
  const fresh = (await s.open()).length;
  assert.equal(fresh, 5, 'five open offers again');
  const commits = s.db.commits;
  await s.read(); await s.read();
  assert.equal(s.db.commits, commits, 'further reads in the epoch write nothing');
  s.clock.now += EPOCH;
  await s.read({ protocolVersion: 1, limit: 3, after: page.nextCursor });
  assert.equal(s.pools().length, before + 1, 'a later page never generates');
  await s.read();
  assert.equal(s.pools().length, before + 2);
  // Accepting does not let a second pool open in the same epoch (one pool per company per epoch).
  const offered = s.contracts().filter(c => c.epoch === s.epoch());
  await acceptContractCommand(s.db, s.auth, req('accept_now', { contractId: offered[0].contractId }), s.tick);
  await s.read();
  assert.equal(s.pools().length, before + 2);
});

test('no HQ (legacy player) or no starter fleet: reads generate nothing and still answer', async () => {
  const noHq = await setup({ order: ['economy', 'fleet', 'facility'] });
  assert.deepEqual(noHq.pools(), []);
  assert.deepEqual((await noHq.read()).items, []);
  assert.equal(await ensureContractOffers(noHq.db, noHq.uid, noHq.tick), 'no_headquarters');
  assert.deepEqual(noHq.pools(), []);
  // HQ before the fleet (other order): the HQ cannot generate yet; the first read after the fleet does.
  const early = await setup({ order: ['economy', 'hq'] });
  assert.deepEqual(early.pools(), []);
  assert.equal(await ensureContractOffers(early.db, early.uid, early.tick), 'no_fleet');
  await early.steps.fleet(); await early.steps.facility();
  assert.equal((await early.open()).length, 5);
  // No company at all: the read answers as before.
  const db = new FakeFirestore(() => 1_800_000_000_000); const auth = { uid: 'synthetic-offer-refresh-none' };
  await initializeIdentity(db, auth, { protocolVersion: 1 });
  await assert.rejects(readMyContracts(db, auth, { protocolVersion: 1 }), e => e.details?.code === 'FAILED_PRECONDITION');
});

test('a pool made another way this epoch (dev command) is left alone; a failed generation never fails the read', async () => {
  const s = await setup({ order: ['economy', 'fleet', 'facility'] });
  // The dev command needs the v2 fleet; the server's repin runs once with its key.
  assert.equal(await ensureContractOffers(s.db, s.uid, s.tick), 'no_headquarters');
  await s.steps.hq();
  s.clock.now += EPOCH;
  await generateCompanyContractOffersCommand(s.db, s.auth, req('dev_pool'), s.tick);
  assert.equal(await ensureContractOffers(s.db, s.uid, s.tick), 'pool_exists');
  assert.equal(s.db.get(`v2Players/${s.uid}/commands/${autoOffersKey(s.epoch())}`), undefined);
  // Next epoch with the contract catalog gone: generation fails, the read still returns the existing offers.
  s.clock.now += EPOCH;
  const catalog = `v2ContractCatalog/${NEW_OFFER_CONTRACT_VERSION}`, saved = s.db.get(catalog);
  s.db.docs.delete(catalog);
  assert.equal(await ensureContractOffers(s.db, s.uid, s.tick), 'failed');
  const items = (await s.read()).items;
  assert.equal(items.length, 10, 'the two earlier pools, all expired now');
  assert.ok(items.every(i => i.expired));
  assert.equal(s.pools().length, 2);
  s.db.seed(catalog, saved);
  assert.equal((await s.open()).length, 5, 'the next read recovers');
});

test('concurrent first-page reads in a new epoch build exactly one pool', async () => {
  const s = await setup();
  s.clock.now += EPOCH;
  const results = await Promise.all(Array.from({ length: 6 }, () => s.read()));
  assert.equal(s.pools().length, 2);
  assert.equal(s.contracts().filter(c => c.epoch === s.epoch()).length, 5);
  for (const r of results) assert.ok(Array.isArray(r.items));
  const outcomes = await Promise.all(Array.from({ length: 6 }, () => ensureContractOffers(s.db, s.uid, s.tick)));
  assert.deepEqual([...new Set(outcomes)], ['pool_exists']);
});
