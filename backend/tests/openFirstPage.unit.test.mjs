// CONTRACT_CONTRACT "Açık kayıtlar ilk sayfada" (25 Dec): the game reads one page only and document ids are hashes, so a long
// history must never push today's offers or a truck on the road off that page. REAL commands on the in-memory Firestore.
import test from 'node:test';
import assert from 'node:assert/strict';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { FakeFirestore } from './fakeFirestore.mjs';

Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { initializeIdentity } = await import('../functions/lib/identity.js');
const { createCompanyCommand } = await import('../functions/lib/company.js');
const { initializeCompanyEconomyCommand } = await import('../functions/lib/economy.js');
const { provisionCompanyStarterFleetCommand, STARTER_DRIVER, STARTER_TRUCK } = await import('../functions/lib/fleet.js');
const { provisionCompanyStarterFacilityCommand } = await import('../functions/lib/facility.js');
const { selectHeadquartersCommand } = await import('../functions/lib/cities.js');
const { readMyContracts, acceptContractCommand } = await import('../functions/lib/contracts.js');
const { readMyDeliveries, startDeliveryCommand, claimDeliveryRewardCommand } = await import('../functions/lib/deliveries.js');
const { openFirstPage, WALK_START } = await import('../functions/lib/openFirstPage.js');

const EPOCH = 1200000, req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
async function company(uid) {
  const clock = { now: Math.ceil(Date.parse('2027-01-11T06:00:00Z') / EPOCH) * EPOCH + 60000 }, tick = () => clock.now;
  const db = new FakeFirestore(tick), auth = { uid };
  for (const { path, data } of devWorldDocuments()) db.seed(path, data);
  await initializeIdentity(db, auth, { protocolVersion: 1 });
  await createCompanyCommand(db, auth, req('company', { name: 'Open First' }));
  await initializeCompanyEconomyCommand(db, auth, req('economy'));
  await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
  await provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);
  await selectHeadquartersCommand(db, auth, req('hq', { cityId: 'tr-06-ankara' }), tick);
  return { db, auth, clock, tick, next: () => { clock.now = (Math.floor(clock.now / EPOCH) + 1) * EPOCH + 60000; },
    contracts: (data = {}) => readMyContracts(db, auth, { protocolVersion: 1, ...data }, tick).then(r => r.result),
    deliveries: (data = {}) => readMyDeliveries(db, auth, { protocolVersion: 1, ...data }, tick).then(r => r.result) };
}
const isOpen = i => i.status === 'offered' && !i.expired;

test('forty pools later the page the game reads still holds all current offers', async () => {
  const s = await company('open-first-offers');
  for (let i = 0; i < 40; i++) {
    const page = await s.contracts();
    assert.equal(page.items.filter(isOpen).length, 5, `pool ${i}`);
    assert.ok(page.items.length <= 20);
    assert.equal(new Set(page.items.map(x => x.contractId)).size, page.items.length);
    s.next();
  }
  // Walking on from the game's page reaches every contract; an explicit limit keeps the plain id walk.
  const seen = new Set(); let page = await s.contracts();
  for (;;) { page.items.forEach(i => seen.add(i.contractId)); if (!page.nextCursor) break; page = await s.contracts({ after: page.nextCursor }); }
  assert.equal(seen.size, [...s.db.docs.keys()].filter(p => p.includes('/contracts/')).length);
  const plain = (await s.contracts({ limit: 20 })).items.map(i => i.contractId);
  assert.deepEqual(plain, [...s.db.docs.keys()].filter(p => p.includes('/contracts/')).map(p => p.split('/').at(-1)).sort().slice(0, 20));
});

test('a truck on the road and its job stay on the page after more than twenty deliveries', async () => {
  const s = await company('open-first-trucks');
  for (let i = 0; i < 24; i++) {
    const job = (await s.contracts()).items.find(isOpen);
    assert.ok(job, `pool ${i}`);
    await acceptContractCommand(s.db, s.auth, req(`accept_${i}`, { contractId: job.contractId }), s.tick);
    assert.ok((await s.contracts()).items.some(x => x.contractId === job.contractId && x.status === 'accepted'));
    const { result } = await startDeliveryCommand(s.db, s.auth, req(`start_${i}`, { contractId: job.contractId, driverId: STARTER_DRIVER, truckId: STARTER_TRUCK }), s.tick);
    const road = (await s.deliveries()).items;
    assert.equal(road.filter(d => d.status === 'active').length, 1, `delivery ${i}`);
    assert.ok(road.length <= 20);
    assert.ok((await s.contracts()).items.some(x => x.contractId === job.contractId && x.status === 'in_progress'));
    s.clock.now += 3600000;
    await claimDeliveryRewardCommand(s.db, s.auth, req(`claim_${i}`, { deliveryId: result.deliveryId }), s.tick);
    s.next();
  }
  assert.ok((await s.deliveries()).nextCursor);
});

test('openFirstPage: a page full of open records starts the walk over, a short history has no cursor', () => {
  const doc = id => ({ id }), walk = ids => ({ size: ids.length, docs: ids.map(doc) });
  assert.deepEqual(openFirstPage([doc('d'), doc('c')], walk(['a', 'b', 'c']), 2), { docs: [doc('c'), doc('d')], nextCursor: WALK_START });
  assert.deepEqual(openFirstPage([doc('c')], walk(['a', 'b', 'c']), 5), { docs: [doc('a'), doc('b'), doc('c')], nextCursor: null });
  assert.deepEqual(openFirstPage([doc('c')], walk(['a', 'b', 'c', 'd']), 3), { docs: [doc('a'), doc('b'), doc('c')], nextCursor: 'c' });
});
