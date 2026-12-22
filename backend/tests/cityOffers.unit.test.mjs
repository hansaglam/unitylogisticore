// CITY_UNLOCK_CONTRACT §8 (Ş6): offers only between open cities, the nearest-open fallback, the pinned cityAccess, and
// legacy offers untouched. Pure tests on the real road network, then the REAL command code on the in-memory Firestore over
// the real dev world (lc_dev_contract_v9).
import test from 'node:test';
import assert from 'node:assert/strict';
import { Timestamp } from 'firebase-admin/firestore';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { FakeFirestore } from './fakeFirestore.mjs';

Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
const R = await import('../functions/lib/roadNetworkModel.js');
const { validateCityAccess } = await import('../functions/lib/roadContractModel.js');
const { freeNeighbourCityIds } = await import('../functions/lib/cityUnlockModel.js');
const C = await import('../functions/lib/cities.js');
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand } = await import('../functions/lib/company.js');
const { initializeCompanyEconomyCommand } = await import('../functions/lib/economy.js');
const { provisionCompanyStarterFleetCommand } = await import('../functions/lib/fleet.js');
const { repinCompanyLogisticsCatalogCommand } = await import('../functions/lib/repinCatalog.js');
const F = await import('../functions/lib/facility.js');
const { generateCompanyContractOffersCommand, DEV_CONTRACT_V4_POOL } = await import('../functions/lib/devContract.js');
const { acceptContractCommand } = await import('../functions/lib/contracts.js');

const network = R.trRoadNetwork(), all = () => true;
const km = (a, b) => R.pathByKind(network, a, b, 'shortest').distanceKm;
const TS = Timestamp.fromMillis(1_800_000_000_000);
const openOf = hq => C.openCityIds(C.validateCityState({ schemaVersion: 1, rulesVersion: 'city_unlock_v1', headquartersCityId: hq,
  freeNeighbourCityIds: freeNeighbourCityIds(network, hq), unlockedCityIds: [], selectedAt: TS, updatedAt: TS }));

test('open pairs: both ends open, in band, same weights as the unrestricted candidates', () => {
  const open = openOf('tr-50-nevsehir');
  const got = R.openRouteCandidates(network, 'any', 100, 400, open, all);
  assert.ok(got.length > 0);
  const full = R.routeCandidates(network, 'any', 100, 400).filter(c => open.has(c.originCityId) && open.has(c.destinationCityId));
  assert.deepEqual(got, full, 'exactly the unrestricted band, filtered to open cities');
  for (const c of got) { const k = km(c.originCityId, c.destinationCityId); assert.ok(k >= 100 && k <= 400); }
  // A specific open origin keeps its own pairs only.
  for (const c of R.openRouteCandidates(network, 'tr-50-nevsehir', 100, 400, open, all)) assert.equal(c.originCityId, 'tr-50-nevsehir');
});

test('fallback (decision 3): no open destination in the band -> each origin goes to its nearest open city', () => {
  const open = openOf('tr-50-nevsehir');
  // Nothing open is 1..5 km from anything.
  const got = R.openRouteCandidates(network, 'tr-50-nevsehir', 1, 5, open, all);
  const nearest = [...open].filter(id => id !== 'tr-50-nevsehir').sort((a, b) => km('tr-50-nevsehir', a) - km('tr-50-nevsehir', b) || (a < b ? -1 : 1))[0];
  assert.deepEqual(got.map(c => [c.originCityId, c.destinationCityId]), [['tr-50-nevsehir', nearest]]);
  // "any": one fallback pair per open origin, every one to that origin's nearest open city.
  const any = R.openRouteCandidates(network, 'any', 1, 5, open, all);
  assert.equal(any.length, open.size);
  // The filter is honoured: refusing the nearest moves to the next nearest.
  const next = R.openRouteCandidates(network, 'tr-50-nevsehir', 1, 5, open, c => c.destinationCityId !== nearest);
  assert.notEqual(next[0].destinationCityId, nearest);
  assert.ok(km('tr-50-nevsehir', next[0].destinationCityId) >= km('tr-50-nevsehir', nearest));
  // A closed specific origin starts from the open city nearest to it.
  const closed = R.openRouteCandidates(network, 'tr-04-agri', 100, 400, open, all);
  assert.ok(closed.length > 0 && closed.every(c => open.has(c.originCityId) && open.has(c.destinationCityId)));
  // Without an open set pickRoute is unchanged (legacy).
  for (let slot = 0; slot < 3; slot++) {
    const a = R.pickRoute(network, 'any', 100, 400, 'co_x', 7, slot), b = R.pickRoute(network, 'any', 100, 400, 'co_x', 7, slot, undefined, undefined);
    assert.deepEqual(a, b);
  }
});

test('cityAccess pin: sorted unique tr ids containing both ends; anything else fails closed', () => {
  const route = { originCityId: 'tr-06-ankara', destinationCityId: 'tr-34-istanbul' };
  const ok = { rulesVersion: 'city_unlock_v1', openCityIds: ['tr-06-ankara', 'tr-34-istanbul'] };
  assert.deepEqual(validateCityAccess(ok, route), ok);
  for (const bad of [{ ...ok, rulesVersion: 'x' }, { ...ok, openCityIds: ['tr-34-istanbul', 'tr-06-ankara'] }, { ...ok, openCityIds: ['tr-06-ankara'] },
    { ...ok, openCityIds: ['tr-06-ankara', 'tr-06-ankara', 'tr-34-istanbul'] }, { ...ok, openCityIds: ['tr-06-ankara', 'tr-35-izmir'] },
    { ...ok, openCityIds: ['ankara', 'tr-34-istanbul'] }, { ...ok, extra: 1 }]) {
    assert.throws(() => validateCityAccess(bad, route), e => e.details?.code === 'FAILED_PRECONDITION', JSON.stringify(bad));
  }
});

// ---- Flow over the real dev world ----------------------------------------------------------------------------------------------
const EPOCH = DEV_CONTRACT_V4_POOL.epochDurationMs;
const clock = { now: Date.parse('2027-01-11T06:00:00Z') }, tick = () => clock.now;
const db = new FakeFirestore(() => clock.now);
for (const { path, data } of devWorldDocuments()) db.seed(path, data);
const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
let companies = 0;
async function company() {
  const uid = `cityoffers_${++companies}`, auth = { uid };
  await initializeIdentity(db, auth, { protocolVersion: 1 });
  await createCompanyCommand(db, auth, req('company', { name: `City Offers ${companies}` }));
  await initializeCompanyEconomyCommand(db, auth, req('economy'));
  await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
  await repinCompanyLogisticsCatalogCommand(db, auth, req('repin'));
  await F.provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);
  const cid = companyIdForUid(uid);
  let n = 0;
  const x = { auth, cid, key: p => `${p}_${++n}`, terms: id => db.get(`v2Companies/${cid}/contracts/${id}`).terms };
  x.pool = async () => {
    clock.now = (Math.floor(clock.now / EPOCH) + 1) * EPOCH + 1000;
    return (await generateCompanyContractOffersCommand(db, auth, req(x.key('offers')), tick)).result.contractIds;
  };
  x.accept = id => acceptContractCommand(db, auth, req(x.key('accept'), { contractId: id }), tick);
  return x;
}

test('with an HQ: every new road offer runs between open cities and pins them; accept works after a later unlock', async () => {
  const x = await company();
  await C.selectHeadquartersCommand(db, x.auth, req('hq', { cityId: 'tr-65-van' }));
  const open = C.openCityIds(C.validateCityState(db.get(`v2Companies/${x.cid}/state/cities`)));
  const expected = [...open].sort();
  let seen = 0;
  for (let i = 0; i < 6; i++) for (const id of await x.pool()) {
    const t = x.terms(id);
    if (!t.routing) continue;
    seen++;
    // §8a (22 Dec, option B): new pools pin cityAccess v2 (HQ and the pending new cities; no delivery yet, so both free neighbours).
    assert.deepEqual(t.cityAccess, { rulesVersion: 'city_unlock_v3', openCityIds: expected, headquartersCityId: 'tr-65-van',
      bonusCityIds: freeNeighbourCityIds(network, 'tr-65-van') });
    assert.ok(open.has(t.route.originCityId) && open.has(t.route.destinationCityId), `${t.route.originCityId} -> ${t.route.destinationCityId}`);
  }
  assert.ok(seen >= 6, `road offers seen: ${seen}`);
  // Unlock a city between offer and accept: the pinned terms still regenerate byte for byte.
  const ids = await x.pool(), road = ids.find(id => x.terms(id).routing);
  db.seed(`v2Companies/${x.cid}/state/cities`, { ...db.get(`v2Companies/${x.cid}/state/cities`), unlockedCityIds: ['tr-49-mus'] });
  assert.equal((await x.accept(road)).result.status, 'accepted');
  // The next pool pins the bigger set.
  const later = (await x.pool()).map(x.terms).find(t => t.routing);
  assert.ok(later.cityAccess.openCityIds.includes('tr-49-mus'));
});

test('without an HQ (legacy): no cityAccess, offers exactly as before; an offer made before the HQ still accepts after it', async () => {
  const x = await company();
  const ids = await x.pool();
  for (const id of ids) assert.equal('cityAccess' in x.terms(id), false);
  const before = ids.find(id => x.terms(id).routing);
  await C.selectHeadquartersCommand(db, x.auth, req('hq', { cityId: 'tr-65-van' }));
  assert.equal((await x.accept(before)).result.status, 'accepted', 'decision 4: legacy offer finishes untouched');
  // Its next pool runs under the new rules.
  assert.ok((await x.pool()).map(x.terms).filter(t => t.routing).every(t => t.cityAccess));
});
