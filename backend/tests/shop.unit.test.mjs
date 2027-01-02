// COMMERCE_CONTRACT "Mağaza eki": catalog rules, offer ids and the publisher with the REAL command code on the in-memory
// Firestore over the real dev world. No emulator needed.
import test from 'node:test';
import assert from 'node:assert/strict';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { FakeFirestore } from './fakeFirestore.mjs';
import { runPlayerSeed } from '../scripts/seed-emulator-player.mjs';
import { runShopRefresh } from '../scripts/seed-emulator-shop.mjs';

Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { validateConfig } = await import('../functions/lib/economyModel.js');
const { validateCatalog } = await import('../functions/lib/logisticsModel.js');
const { validateCommerceCatalog } = await import('../functions/lib/commerceModel.js');
const { publishedOfferId, refreshMyAcquisitionOffersCommand, ACQUISITION_OFFER_TTL_MS } = await import('../functions/lib/acquisitionOffers.js');
const { claimTeamGiftCommand } = await import('../functions/lib/teamGift.js');
const { readMyAcquisitionOffers } = await import('../functions/lib/commerce.js');
const world = devWorldDocuments(), doc = path => world.find(d => d.path === path).data;

test('a package item needs a truck, a driver, a truck share within the price and a truck number from 2', () => {
  const economy = validateConfig(doc('v2WorldConfig/lc_dev_economy_v1'), 'lc_dev_economy_v1');
  const logistics = validateCatalog(doc('v2LogisticsCatalog/lc_dev_fleet_v2'), 'lc_dev_fleet_v2');
  const raw = doc('v2CommerceCatalog/lc_dev_commerce_v2'), check = change =>
    validateCommerceCatalog({ ...raw, items: [{ ...raw.items[0], ...change }] }, 'lc_dev_commerce_v2', logistics, economy);
  check({});
  for (const bad of [{ driverCatalogId: 'lc_starter_truck' }, { catalogId: 'lc_starter_driver' }, { truckPrice: 0 }, { truckPrice: raw.items[0].price + 1 },
    { truckNumber: 1 }, { truckNumber: 33 }, { expectedLevel: 1 }, { extra: 1 }]) assert.throws(() => check(bad), JSON.stringify(bad));
  const { truckPrice, ...missing } = raw.items[0]; assert.ok(truckPrice);
  assert.throws(() => validateCommerceCatalog({ ...raw, items: [missing] }, 'lc_dev_commerce_v2', logistics, economy));
  assert.throws(() => validateCommerceCatalog({ ...raw, items: [{ ...raw.items[3], truckNumber: 2 }] }, 'lc_dev_commerce_v2', logistics, economy));
});

test('offer ids: deterministic, different per sequence, newer first', () => {
  const a = publishedOfferId('co_x', 'lc_dev_driver', 1), b = publishedOfferId('co_x', 'lc_dev_driver', 2);
  assert.equal(a, publishedOfferId('co_x', 'lc_dev_driver', 1)); assert.notEqual(a, b); assert.ok(b < a);
  assert.notEqual(a.slice(15), publishedOfferId('co_y', 'lc_dev_driver', 1).slice(15));
  assert.match(a, /^[A-Za-z0-9][A-Za-z0-9_-]{0,63}$/);
  assert.throws(() => publishedOfferId('co_x', 'lc_dev_driver', 0));
});

test('publisher: two offers once, no second while they are open, new ones after expiry; reads never publish; no payload', async () => {
  const clock = { now: 1_800_000_060_000 }, tick = () => clock.now, db = new FakeFirestore(tick), auth = { uid: 'oVzAaTajRgPMQzwlFTFectt0Sypu' };
  for (const { path, data } of world) db.seed(path, data);
  const deps = { log() {}, clock: tick, now: tick, sleep: async ms => { clock.now += ms; }, read: async p => db.get(p), create: async (p, d) => db.seed(p, d) };
  await runPlayerSeed(db, deps);
  const list = async () => (await readMyAcquisitionOffers(db, auth, { protocolVersion: 1 }, tick)).result.items;
  assert.equal((await list()).length, 0);
  // The seeded company is past level 2: its second truck is the gift, so the shop goes on with the third (FLEET_CONTRACT "İkinci tır hediyesi").
  await claimTeamGiftCommand(db, auth, { protocolVersion: 1, idempotencyKey: 'gift', payload: {} });
  const first = await runShopRefresh(db, deps);
  assert.equal(first.created, 2);
  assert.deepEqual(first.offers.map(o => [o.kind, o.itemId]), [['buyTruckWithDriver', 'lc_dev_truck_driver_3'], ['hireDriver', 'lc_dev_driver']]);
  assert.ok(first.offers.every(o => Date.parse(o.expiresAt) === clock.now + ACQUISITION_OFFER_TTL_MS));
  clock.now += ACQUISITION_OFFER_TTL_MS - 1;
  const same = await runShopRefresh(db, deps);
  assert.equal(same.created, 0); assert.deepEqual(same.offers, first.offers); assert.equal((await list()).length, 2);
  clock.now += 1;
  assert.ok((await list()).every(o => o.expired)); assert.equal((await list()).length, 2, 'a read publishes nothing');
  const next = await runShopRefresh(db, deps);
  assert.equal(next.created, 2); assert.ok(next.offers.every(o => !first.offers.some(p => p.offerId === o.offerId)));
  const rows = await list();
  assert.deepEqual(rows.map(o => o.expired), [false, false, true, true], 'the open offers come first');
  const commits = db.commits;
  await assert.rejects(refreshMyAcquisitionOffersCommand(db, auth, { protocolVersion: 1, idempotencyKey: 'spoof', payload: { kind: 'buyTruckWithDriver' } }, tick),
    e => e.details?.code === 'INVALID_ARGUMENT');
  assert.equal(db.commits, commits);
});
