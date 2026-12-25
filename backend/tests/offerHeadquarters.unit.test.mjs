// CITY_UNLOCK_CONTRACT §8a (owner option B, 22 Dec): fixed-origin slots leave from the HQ, the open-city rule is unchanged,
// and every pool brings a job into each pending new city (first-delivery bonus not yet paid; more than two rotate by epoch).
// Pure tests on the real road network, then the REAL commands on the in-memory Firestore over the real dev world, the
// client's own first-setup chain (the device bug: an Adana HQ got Ankara/İstanbul/Bursa offers), and the 81-HQ floors.
import test from 'node:test';
import assert from 'node:assert/strict';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { FakeFirestore } from './fakeFirestore.mjs';

Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
const R = await import('../functions/lib/roadNetworkModel.js');
const { validateCityAccess, headquartersSlot, guaranteeAssignment } = await import('../functions/lib/roadContractModel.js');
const { freeNeighbourCityIds, startCityIds } = await import('../functions/lib/cityUnlockModel.js');
const C = await import('../functions/lib/cities.js');
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand } = await import('../functions/lib/company.js');
const { initializeCompanyEconomyCommand } = await import('../functions/lib/economy.js');
const { provisionCompanyStarterFleetCommand } = await import('../functions/lib/fleet.js');
const F = await import('../functions/lib/facility.js');
const { readMyContracts, acceptContractCommand } = await import('../functions/lib/contracts.js');
const { DEV_CONTRACT_V4_POOL, NEW_OFFER_CONTRACT_VERSION } = await import('../functions/lib/devContractIds.js');
const { simulateHeadquarters, weakReasons } = await import('../scripts/hq-offer-simulation.mjs');

const network = R.trRoadNetwork();
const EPOCH = DEV_CONTRACT_V4_POOL.epochDurationMs;
const START = new Set(startCityIds(network));
const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
const catalog = devWorldDocuments().find(d => d.path === `v2ContractCatalog/${NEW_OFFER_CONTRACT_VERSION}`).data;
// Every slot that leaves the HQ; a one-truck company's list has the first five slots (offer_pool_v1).
const ALL_HQ_SLOTS = catalog.templates.flatMap((t, slot) => t.originCityId === 'any' ? [] : [slot]);
const HQ_SLOTS = ALL_HQ_SLOTS.filter(slot => slot < catalog.offerPool.baseOffers);
let n = 0;

/** A fresh company through the client's first-setup chain; selectHeadquarters builds the first pool. */
async function setup(hq) {
  const clock = { now: (Math.floor(Date.parse('2027-01-11T06:00:00Z') / EPOCH) + 1) * EPOCH + 60000 }, tick = () => clock.now;
  const db = new FakeFirestore(tick);
  for (const { path, data } of devWorldDocuments()) db.seed(path, data);
  const uid = `synthetic-offer-hq-${++n}`, auth = { uid }, co = companyIdForUid(uid), root = `v2Companies/${co}`;
  await initializeIdentity(db, auth, { protocolVersion: 1 });
  await createCompanyCommand(db, auth, req('company', { name: 'Merkez Kargo' }));
  await initializeCompanyEconomyCommand(db, auth, req('economy'));
  await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
  await F.provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);
  await C.selectHeadquartersCommand(db, auth, req('hq', { cityId: hq }), tick);
  let k = 0;
  const s = { db, clock, tick, auth, root,
    epoch: () => Math.floor(clock.now / EPOCH),
    /** The current epoch's pool, slot order. */
    pool: () => [...db.docs.entries()].filter(([p, d]) => p.startsWith(`${root}/contracts/`) && d.epoch === s.epoch())
      .map(([, d]) => d).sort((a, b) => a.slot - b.slot),
    /** Next epoch, then the first getMyContracts page builds its pool. */
    next: async () => { clock.now = (s.epoch() + 1) * EPOCH + 30000; await readMyContracts(db, auth, { protocolVersion: 1 }, tick); return s.pool(); },
    cities: () => C.validateCityState(db.get(`${root}/state/cities`)),
    unlock: ids => db.seed(`${root}/state/cities`, { ...db.get(`${root}/state/cities`), unlockedCityIds: ids }),
    paid: id => db.seed(`${root}/claims/city_bonus_${id}`, { schemaVersion: 1, synthetic: true }),
    accept: id => acceptContractCommand(db, auth, req(`accept_${++k}`, { contractId: id }), tick),
  };
  return s;
}

test('window: every pending city when n <= 2; otherwise two consecutive ones from 2·epoch mod n, each city within ceil(n/2) pools', () => {
  assert.deepEqual(C.bonusCityWindow([], 7), []);
  assert.deepEqual(C.bonusCityWindow(['a'], 7), ['a']);
  assert.deepEqual(C.bonusCityWindow(['a', 'b'], 7), ['a', 'b']);
  assert.deepEqual(C.bonusCityWindow(['a', 'b', 'c'], 7), ['c', 'a']);
  assert.deepEqual(C.bonusCityWindow(['a', 'b', 'c'], 8), ['b', 'c']);
  for (const size of [3, 4, 5, 7]) {
    const pending = Array.from({ length: size }, (_, i) => `c${i}`);
    for (let first = 1000; first < 1000 + size; first++) {
      const seen = new Set();
      for (let e = first; e < first + Math.ceil(size / 2); e++) for (const id of C.bonusCityWindow(pending, e)) seen.add(id);
      assert.equal(seen.size, size, `n=${size} from epoch ${first}`);
    }
  }
});

test('forced route: HQ -> city when accepted; otherwise from the open city nearest to the destination; none -> undefined', () => {
  const open = new Set([...START, 'tr-01-adana', 'tr-33-mersin', 'tr-80-osmaniye']);
  const direct = R.pickForcedRoute(network, 'tr-01-adana', 'tr-33-mersin', open);
  assert.deepEqual([direct.originCityId, direct.destinationCityId], ['tr-01-adana', 'tr-33-mersin']);
  const refuseHq = { accept: o => o !== 'tr-01-adana' };
  const moved = R.pickForcedRoute(network, 'tr-01-adana', 'tr-33-mersin', open, refuseHq);
  assert.deepEqual([moved.originCityId, moved.destinationCityId], ['tr-80-osmaniye', 'tr-33-mersin'], 'Osmaniye is the nearest other open city to Mersin');
  assert.equal(R.pickForcedRoute(network, 'tr-01-adana', 'tr-33-mersin', open, { accept: () => false }), undefined);
  assert.throws(() => R.pickForcedRoute(network, 'tr-01-adana', 'tr-44-malatya', open), e => e.details?.code === 'FAILED_PRECONDITION', 'closed destination');
});

test('cityAccess v2/v3 pin: HQ open, 0–2 distinct open non-start non-HQ bonus cities; v1 unchanged; anything else fails closed', () => {
  const route = { originCityId: 'tr-01-adana', destinationCityId: 'tr-33-mersin' };
  const ids = [...new Set([...START, 'tr-01-adana', 'tr-33-mersin', 'tr-80-osmaniye'])].sort();
  const ok = { rulesVersion: 'city_unlock_v2', openCityIds: ids, headquartersCityId: 'tr-01-adana', bonusCityIds: ['tr-33-mersin', 'tr-80-osmaniye'] };
  assert.deepEqual(validateCityAccess(ok, route), ok);
  assert.deepEqual(validateCityAccess({ ...ok, bonusCityIds: [] }, route), { ...ok, bonusCityIds: [] });
  const v1 = { rulesVersion: 'city_unlock_v1', openCityIds: ids };
  assert.deepEqual(validateCityAccess(v1, route), v1);
  for (const bad of [{ ...v1, headquartersCityId: 'tr-01-adana' }, { ...ok, bonusCityIds: undefined }, { ...ok, headquartersCityId: 'tr-44-malatya' },
    { ...ok, bonusCityIds: ['tr-33-mersin', 'tr-33-mersin'] }, { ...ok, bonusCityIds: ['tr-33-mersin', 'tr-80-osmaniye', 'tr-01-adana'] },
    { ...ok, bonusCityIds: ['tr-06-ankara'] }, { ...ok, bonusCityIds: ['tr-01-adana'] }, { ...ok, bonusCityIds: ['tr-44-malatya'] },
    { ...ok, extra: 1 }, { ...ok, rulesVersion: 'city_unlock_v4' }]) {
    assert.throws(() => validateCityAccess(bad, route), e => e.details?.code === 'FAILED_PRECONDITION', JSON.stringify(bad));
  }
  const v3 = { ...ok, rulesVersion: 'city_unlock_v3' };
  assert.deepEqual(validateCityAccess(v3, route), v3);
  // v2 and v3 move a fixed origin to the HQ; v1 and the "any" slots keep the catalog.
  const config = { templates: catalog.templates }; // headquartersSlot reads the templates only
  assert.deepEqual(HQ_SLOTS, [0, 1, 2]); assert.deepEqual(ALL_HQ_SLOTS, [0, 1, 2, 5, 7, 9]);
  for (let slot = 0; slot < catalog.templates.length; slot++) {
    assert.equal(headquartersSlot(config, slot, v1), undefined);
    for (const access of [ok, v3]) assert.deepEqual(headquartersSlot(config, slot, access), ALL_HQ_SLOTS.includes(slot) ? { origin: 'tr-01-adana' } : undefined);
  }
});

test('guarantee slots: v2 puts the pending cities on the HQ slots in order; v3 moves one the HQ cannot reach to the next variety slot', () => {
  const config = { templates: catalog.templates }, base = { openCityIds: [], headquartersCityId: 'tr-41-kocaeli', bonusCityIds: ['tr-54-sakarya', 'tr-77-yalova'] };
  const reach = (slot, city) => city !== 'tr-54-sakarya'; // Kocaeli -> Sakarya (36 drive min) is under the minimum delivery time
  assert.deepEqual([...guaranteeAssignment(config, { ...base, rulesVersion: 'city_unlock_v2' }, reach)], [[0, 'tr-54-sakarya'], [1, 'tr-77-yalova']]);
  assert.deepEqual([...guaranteeAssignment(config, { ...base, rulesVersion: 'city_unlock_v3' }, reach)], [[1, 'tr-77-yalova'], [3, 'tr-54-sakarya']]);
  assert.deepEqual([...guaranteeAssignment(config, { ...base, rulesVersion: 'city_unlock_v3' }, () => true)], [[0, 'tr-54-sakarya'], [1, 'tr-77-yalova']]);
  assert.deepEqual([...guaranteeAssignment(config, { ...base, rulesVersion: 'city_unlock_v3' }, () => false)], [[3, 'tr-54-sakarya'], [4, 'tr-77-yalova']]);
  assert.deepEqual([...guaranteeAssignment(config, { rulesVersion: 'city_unlock_v1', openCityIds: [] }, reach)], []);
  assert.deepEqual([...guaranteeAssignment(config, undefined, reach)], []);
});

test('Kocaeli HQ (Sakarya too close to reach from the HQ): 3 jobs leave from Kocaeli, Yalova on an HQ slot, Sakarya on variety slot 3', async () => {
  const s = await setup('tr-41-kocaeli');
  const open = C.openCityIds(s.cities());
  assert.deepEqual(s.cities().freeNeighbourCityIds, ['tr-54-sakarya', 'tr-77-yalova']);
  for (const pool of [s.pool(), await s.next(), await s.next()]) {
    assert.equal(pool[0].terms.cityAccess.rulesVersion, 'city_unlock_v3');
    for (const d of pool) assert.ok(open.has(d.terms.route.originCityId) && open.has(d.terms.route.destinationCityId));
    assert.deepEqual(pool.filter(d => HQ_SLOTS.includes(d.slot)).map(d => d.terms.route.originCityId), ['tr-41-kocaeli', 'tr-41-kocaeli', 'tr-41-kocaeli']);
    assert.equal(pool[1].terms.route.destinationCityId, 'tr-77-yalova');
    assert.equal(pool[3].terms.route.destinationCityId, 'tr-54-sakarya');
    assert.notEqual(pool[3].terms.route.originCityId, 'tr-41-kocaeli');
    // Slot 0 is a regular near HQ job (80–300 km band or the nearest-open fallback), not Sakarya.
    assert.notEqual(pool[0].terms.route.destinationCityId, 'tr-54-sakarya');
  }
  assert.equal((await s.accept(s.pool()[3].contractId)).result.status, 'accepted', 'the moved guarantee job accepts (terms regenerate from the v3 pin)');
});

test('device bug (Adana HQ): the first pool leaves from Adana in the HQ slots, every end is open, both free neighbours get a job', async () => {
  const s = await setup('tr-01-adana');
  const cities = s.cities(), open = C.openCityIds(cities);
  assert.deepEqual(cities.freeNeighbourCityIds, ['tr-33-mersin', 'tr-80-osmaniye']);
  for (const pool of [s.pool(), await s.next(), await s.next()]) {
    assert.equal(pool.length, 5);
    for (const d of pool) {
      const { originCityId: o, destinationCityId: dest } = d.terms.route;
      assert.ok(open.has(o) && open.has(dest), `${d.slot}: ${o} -> ${dest}`);
      assert.deepEqual(d.terms.cityAccess, { rulesVersion: 'city_unlock_v3', openCityIds: [...open].sort(), headquartersCityId: 'tr-01-adana',
        bonusCityIds: ['tr-33-mersin', 'tr-80-osmaniye'] });
      if (HQ_SLOTS.includes(d.slot)) {
        assert.equal(o, 'tr-01-adana', `slot ${d.slot} leaves from the HQ`);
        assert.equal(d.terms.warehouse.facilityCityId, 'tr-01-adana');
        assert.ok(d.terms.warehouse.bonusBps > 0, 'the warehouse bonus applies to HQ jobs');
      }
    }
    assert.deepEqual(pool.slice(0, 2).map(d => d.terms.route.destinationCityId), ['tr-33-mersin', 'tr-80-osmaniye'], 'guarantee, HQ-slot order');
    // Slot 2 (long, 400–900 km) is a regular HQ job inside its band.
    assert.ok(pool[2].terms.route.distance >= 400 && pool[2].terms.route.distance <= 900, `${pool[2].terms.route.distance} km`);
  }
  // The guaranteed offer accepts (terms regenerate byte for byte from the pin).
  assert.equal((await s.accept(s.pool()[0].contractId)).result.status, 'accepted');
});

test('guarantee follows the bonus: a paid city leaves the window, a bought city joins it, >2 pending rotate; issued offers untouched', async () => {
  const s = await setup('tr-65-van');
  const free = s.cities().freeNeighbourCityIds; // Bitlis, Hakkari
  const issued = s.pool().map(d => d.termsHash);
  s.paid(free[0]);
  let pool = await s.next();
  assert.deepEqual(pool[0].terms.cityAccess.bonusCityIds, [free[1]]);
  assert.equal(pool[0].terms.route.destinationCityId, free[1]);
  assert.equal(pool[1].terms.route.originCityId, 'tr-65-van', 'a slot without a pending city is a normal HQ job');
  // Bought cities join after the free neighbours, in unlock order.
  const bought = ['tr-49-mus', 'tr-04-agri', 'tr-30-hakkari'].filter(id => !free.includes(id)).slice(0, 2);
  s.unlock(bought);
  const pending = [free[1], ...bought];
  assert.equal(pending.length, 3);
  const seen = new Set();
  for (let i = 0; i < 2; i++) {
    pool = await s.next();
    const want = C.bonusCityWindow(pending, s.epoch());
    assert.deepEqual(pool[0].terms.cityAccess.bonusCityIds, want);
    assert.deepEqual(pool.slice(0, 2).map(d => d.terms.route.destinationCityId), want);
    for (const id of want) seen.add(id);
  }
  assert.equal(seen.size, 3, 'with three pending cities every one is covered within two pools');
  // The first pool's offers were never rewritten.
  const firstEpochDocs = [...s.db.docs.values()].filter(d => d.termsHash && issued.includes(d.termsHash));
  assert.equal(firstEpochDocs.length, issued.length);
  // Everything paid: no guarantee, the HQ slots are regular HQ jobs in their bands.
  for (const id of pending) s.paid(id);
  pool = await s.next();
  assert.deepEqual(pool[0].terms.cityAccess.bonusCityIds, []);
  for (const slot of HQ_SLOTS) {
    const t = catalog.templates[slot], d = pool[slot];
    assert.equal(d.terms.route.originCityId, 'tr-65-van');
    assert.ok(d.terms.route.distance >= t.minKm && d.terms.route.distance <= t.maxKm || d.terms.route.distance < t.minKm,
      `slot ${slot}: ${d.terms.route.distance} km (band or nearest-open fallback)`);
  }
});

const SHORT_NEIGHBOUR_HQS = ['tr-15-burdur', 'tr-32-isparta', 'tr-35-izmir', 'tr-41-kocaeli', 'tr-54-sakarya'];
test('81 HQs (fresh player, 3 pools each): 5 open offers per refresh, 3 from the HQ everywhere, guarantee met, no HQ slot out of band, floors', async () => {
  const rows = await simulateHeadquarters({ epochs: 3 });
  assert.equal(rows.length, 81);
  for (const r of rows) {
    assert.deepEqual(weakReasons(r), [], r.hq);
    assert.equal(r.minOffers, 5, r.hq);
    // §8a v3 (22 Dec): a free neighbour the HQ cannot reach (drive time under the minimum delivery time) moves to a variety
    // slot, so every HQ keeps 3 HQ jobs; only these five HQs have a guarantee job that does not leave from the HQ.
    assert.equal(r.minHq, 3, r.hq);
    assert.equal(r.guaranteeFromElsewhere.length > 0, SHORT_NEIGHBOUR_HQS.includes(r.hq), r.hq);
    // Floors from the 24-pool run (docs/backend/teklif-merkez-simulasyonu.md): weakest offer 348 LGC (Bolu–Düzce), weakest refresh 8,590 LGC.
    assert.ok(r.minEarn >= 300 * 100, `${r.hq}: weakest offer ${r.minEarn / 100} LGC`);
    assert.ok(r.minPool >= 7000 * 100, `${r.hq}: weakest refresh ${r.minPool / 100} LGC`);
    assert.ok(r.maxHqKm >= 400, `${r.hq}: a long HQ job exists`);
  }
});
