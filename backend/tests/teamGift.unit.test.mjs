// FLEET_CONTRACT "İkinci tır hediyesi" (2 Jan 2027): a second truck with its driver, once per company, from level 2. REAL command
// code on the in-memory Firestore over the real dev world. No emulator needed.
import test from 'node:test';
import assert from 'node:assert/strict';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { FakeFirestore } from './fakeFirestore.mjs';
import { runPlayerSeed } from '../scripts/seed-emulator-player.mjs';

Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { claimTeamGiftCommand, GIFT_TRUCK, GIFT_DRIVER } = await import('../functions/lib/teamGift.js');
const { companyIdForUid, readMyCompanyState } = await import('../functions/lib/company.js');
const { refreshMyAcquisitionOffersCommand } = await import('../functions/lib/acquisitionOffers.js');
const { readMyFleetState } = await import('../functions/lib/logisticsReads.js');
const { initializeIdentity } = await import('../functions/lib/identity.js');
const world = devWorldDocuments(), auth = { uid: 'oVzAaTajRgPMQzwlFTFectt0Sypu' }, root = `v2Companies/${companyIdForUid(auth.uid)}`;

async function company(level, xp) {
  const clock = { now: 1_800_000_060_000 }, tick = () => clock.now, db = new FakeFirestore(tick);
  for (const { path, data } of world) db.seed(path, data);
  const deps = { log() {}, clock: tick, now: tick, sleep: async ms => { clock.now += ms; }, read: async p => db.get(p), create: async (p, d) => db.seed(p, d) };
  await runPlayerSeed(db, deps);
  Object.assign(db.docs.get(`${root}/state/progression`), { level, xp });
  const claim = (key, payload = {}) => claimTeamGiftCommand(db, auth, { protocolVersion: 1, idempotencyKey: key, payload });
  const shop = async key => (await refreshMyAcquisitionOffersCommand(db, auth, { protocolVersion: 1, idempotencyKey: key, payload: {} }, tick)).result.offers.map(o => o.itemId);
  return { db, claim, shop, gift: async () => (await readMyCompanyState(db, auth, { protocolVersion: 1 }, tick)).result.teamGift,
    fleet: async () => (await readMyFleetState(db, auth, { protocolVersion: 1 })).result.items };
}
const fails = (promise, code) => assert.rejects(promise, e => e.details?.code === code);

test('below level 2 the gift is shown but not given', async () => {
  const c = await company(1, 90);
  assert.deepEqual(await c.gift(), { status: 'locked', requiredLevel: 2 });
  const commits = c.db.commits;
  await fails(c.claim('early'), 'TEAM_GIFT_LOCKED');
  await fails(c.claim('bad', { level: 2 }), 'INVALID_ARGUMENT');
  assert.equal(c.db.commits, commits);
});

test('from level 2: one truck with its driver, free, once; a repeated key is the same gift', async () => {
  const c = await company(2, 100);
  assert.deepEqual(await c.gift(), { status: 'ready', requiredLevel: 2 });
  const money = { ...c.db.get(`${root}/state/finance`) }, xp = { ...c.db.get(`${root}/state/progression`) };
  const given = await c.claim('gift');
  assert.deepEqual(given.result, { companyId: companyIdForUid(auth.uid), truckId: GIFT_TRUCK, driverId: GIFT_DRIVER });
  assert.deepEqual(c.db.get(`${root}/state/finance`), money, 'no money moves');
  assert.deepEqual(c.db.get(`${root}/state/progression`), xp);
  assert.deepEqual((await c.claim('gift')).result, given.result);
  assert.deepEqual(await c.gift(), { status: 'taken', requiredLevel: 2 });
  await fails(c.claim('again'), 'TEAM_GIFT_TAKEN');
  const assets = await c.fleet();
  const truck = assets.find(a => a.assetId === GIFT_TRUCK), driver = assets.find(a => a.assetId === GIFT_DRIVER);
  assert.ok(truck && driver);
  const sold = world.find(d => d.path === 'v2CommerceCatalog/lc_dev_commerce_v2').data;
  for (const id of [GIFT_TRUCK, GIFT_DRIVER]) assert.equal(c.db.get(`${root}/assets/${id}`).catalogVersion, sold.logisticsVersion, 'the same kind as the ones on sale');
  assert.deepEqual([truck.available, driver.available], [true, true], 'ready for a job');
  const plates = assets.filter(a => a.plate).map(a => a.plate);
  assert.equal(new Set(plates).size, 2, `its own plate: ${plates}`);
});

test('the shop sells no second truck while the gift waits, and the third one afterwards', async () => {
  const c = await company(2, 100);
  assert.deepEqual(await c.shop('before'), ['lc_dev_driver']);
  await c.claim('gift');
  assert.deepEqual(await c.shop('after'), ['lc_dev_truck_driver_3', 'lc_dev_driver']);
});
