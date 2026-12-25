// CONTRACT_CONTRACT "Tır sayısıyla büyüyen havuz eki" (25 Dec, owner decision): lc_dev_contract_v11 = v10 with offer_pool_v1. 5 jobs for
// one truck, 2 more for each further truck, no route twice in a list, the last lists' routes drawn less often, a new truck's
// jobs added to the open list at once. REAL commands on the in-memory Firestore.
import test from 'node:test';
import assert from 'node:assert/strict';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { FakeFirestore } from './fakeFirestore.mjs';

Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
const { devWorldDocuments, DEV_ROAD_JOBS_V11 } = await import('../functions/lib/devWorld.js');
const { roadEventPolicyHash } = await import('../functions/lib/roadEventsModel.js');
const { initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand } = await import('../functions/lib/company.js');
const { initializeCompanyEconomyCommand } = await import('../functions/lib/economy.js');
const { provisionCompanyStarterFleetCommand, STARTER_TRUCK } = await import('../functions/lib/fleet.js');
const { provisionCompanyStarterFacilityCommand } = await import('../functions/lib/facility.js');
const { selectHeadquartersCommand } = await import('../functions/lib/cities.js');
const { readMyContracts, acceptContractCommand } = await import('../functions/lib/contracts.js');
const { extendOffersForNewTruck } = await import('../functions/lib/offerRefresh.js');
const { offerCount, recentRoutes, validateOfferHistory, withPool } = await import('../functions/lib/offerPoolModel.js');
const { validateAnyContractConfig } = await import('../functions/lib/contractModel.js');
const { validateConfig } = await import('../functions/lib/economyModel.js');
const { digest, validateCatalog } = await import('../functions/lib/logisticsModel.js');

const docs = devWorldDocuments(), world = Object.fromEntries(docs.map(d => [d.path, d.data])), code = c => e => e.details?.code === c;
const economy = validateConfig(world['v2WorldConfig/lc_dev_economy_v1'], 'lc_dev_economy_v1');
const logistics = validateCatalog(world['v2LogisticsCatalog/lc_dev_fleet_v2'], 'lc_dev_fleet_v2');
const v10Doc = world['v2ContractCatalog/lc_dev_contract_v10'], v11Doc = world['v2ContractCatalog/lc_dev_contract_v11'];
const config = d => validateAnyContractConfig(d, 'lc_dev_contract_v11', logistics, economy);
const EPOCH = 1200000, req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });

async function company(uid, { hq = 'tr-06-ankara', trucks = 1 } = {}) {
  const clock = { now: Math.ceil(Date.parse('2027-01-11T06:00:00Z') / EPOCH) * EPOCH + 60000 }, tick = () => clock.now;
  const db = new FakeFirestore(tick), auth = { uid }, root = `v2Companies/${companyIdForUid(uid)}`;
  for (const { path, data } of docs) db.seed(path, data);
  await initializeIdentity(db, auth, { protocolVersion: 1 });
  await createCompanyCommand(db, auth, req('company', { name: 'Growing Pool' }));
  await initializeCompanyEconomyCommand(db, auth, req('economy'));
  await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
  await provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);
  await selectHeadquartersCommand(db, auth, req('hq', { cityId: hq }), tick);
  // The new-city bonus jobs repeat by design until they are delivered (CITY_UNLOCK_CONTRACT §8a): taken as delivered here.
  for (const id of db.get(`${root}/state/cities`).freeNeighbourCityIds) db.seed(`${root}/claims/city_bonus_${id}`, { x: 1 });
  const s = { db, auth, clock, tick, root, epoch: () => Math.floor(clock.now / EPOCH),
    addTruck: n => db.seed(`${root}/assets/extra_truck_${n}`, { ...db.get(`${root}/assets/${STARTER_TRUCK}`), assetId: `extra_truck_${n}` }),
    next: () => { clock.now = (Math.floor(clock.now / EPOCH) + 1) * EPOCH + 60000; },
    open: async () => (await readMyContracts(db, auth, { protocolVersion: 1 }, tick)).result.items.filter(i => i.status === 'offered' && !i.expired),
    pool: epoch => [...db.docs].filter(([p, d]) => p.startsWith(`${root}/contracts/`) && d.epoch === epoch).map(([, d]) => d).sort((a, b) => a.slot - b.slot),
    marker: () => db.get(`${root}/contractPools/epoch_${s.epoch()}`) };
  for (let n = 2; n <= trucks; n++) s.addTruck(n);
  return s;
}
const routes = pool => pool.map(c => c.terms.route.id);

test('catalog: v10 documents are byte-identical; slots 0–4 of v11 are the v10 slots; extra slots keep their tier\'s pay', () => {
  assert.equal(digest(v10Doc), 'a16b206d438341e22887ed17bcc58eb93caf2dab775f2040dcb9692f7e3262b4');
  assert.equal(digest(world['v2DeliveryRules/lc_dev_contract_v10']), '1b820a70ee30ffc1bf4b42a423f4baf9feac5cf9d6f732350f636fdececa6801');
  assert.deepEqual(v11Doc.offerPool, { policy: 'offer_pool_v1', baseOffers: 5, offersPerExtraTruck: 2, recentPools: 3, freshWeight: 6 });
  const bare = t => ({ ...t, id: undefined });
  assert.deepEqual(v11Doc.templates.slice(0, 5).map(bare), v10Doc.templates.map(bare));
  assert.deepEqual(v11Doc.templates.slice(0, 5).map(t => t.id), v10Doc.templates.map(t => t.id.replace(/_v10$/, '_v11')));
  const rest = d => ({ ...d, version: 0, templates: 0, offerPool: 0, maxOffers: 0, maxAcceptedPerEpoch: 0 });
  // The one other difference: ten kinds of road events (ROUTE_CHOICE_CONTRACT "Olay çeşitleri eki").
  const roadNetwork = { ...v10Doc.roadNetwork, eventPolicy: 'road_events_v4', eventPolicyHash: roadEventPolicyHash('road_events_v4') };
  assert.deepEqual(rest(v11Doc), rest({ ...v10Doc, roadNetwork })); assert.equal(v11Doc.maxOffers, 11); assert.equal(v11Doc.templates.length, 11);
  const pay = t => [t.rewardPerUnitPerKmMilli, t.xpBase, t.xpPer100Km, t.quantity], known = new Set(v10Doc.templates.map(t => pay(t).join()));
  for (const t of v11Doc.templates) assert.ok(known.has(pay(t).join()), t.id);
  // Every size: at least half of the jobs leave the HQ, a quarter to a half are cold.
  for (const n of [5, 7, 9, 11]) {
    const jobs = DEV_ROAD_JOBS_V11.slice(0, n);
    assert.ok(jobs.filter(j => j.originCityId !== 'any').length * 2 >= n, `HQ share ${n}`);
    const cold = jobs.filter(j => j.coldChain).length / n; assert.ok(cold >= 0.25 && cold <= 0.5, `cold ${n}`);
  }
});

test('offerCount: 5, 7, 9, 11 and never more; a catalog without offerPool is not touched', () => {
  assert.deepEqual([0, 1, 2, 3, 4, 5, 20].map(n => offerCount(config(v11Doc), n)), [5, 5, 7, 9, 11, 11, 11]);
  assert.equal(offerCount({ templates: Array(5) }, 4), 5);
});

test('a malformed offerPool is refused', () => {
  const bad = (label, change) => { const d = structuredClone(v11Doc); change(d); assert.throws(() => config(d), code('FAILED_PRECONDITION'), label); };
  bad('policy', d => { d.offerPool.policy = 'offer_pool_v9'; }); bad('extra field', d => { d.offerPool.x = 1; });
  bad('no base', d => { d.offerPool.baseOffers = 0; }); bad('base over max', d => { d.offerPool.baseOffers = 12; });
  bad('fewer templates than maxOffers', d => { d.templates.pop(); }); bad('accepts below offers', d => { d.maxAcceptedPerEpoch = 5; });
  bad('eleven slots without offerPool', d => { delete d.offerPool; });
});

test('history: newest list first, this epoch and later ones left out, only the last pools kept', () => {
  let h = [];
  for (let e = 1; e <= 5; e++) h = withPool(h, e, [`rt-06-0${e}-shortest`, 'rt-06-34-shortest'], 3);
  assert.deepEqual(h.map(p => p.epoch), [3, 4, 5]);
  assert.deepEqual(recentRoutes(h, 5, 3), [{ routeIds: ['rt-06-04-shortest', 'rt-06-34-shortest'] }, { routeIds: ['rt-06-03-shortest', 'rt-06-34-shortest'] }]);
  assert.throws(() => validateOfferHistory({ schemaVersion: 1, companyId: 'other', pools: [] }, 'mine'), code('FAILED_PRECONDITION'));
});

for (const [trucks, size] of [[1, 5], [2, 7], [4, 11]]) test(`${trucks} truck(s): ${size} jobs in every pool, no route twice, all of them can be accepted`, async () => {
  const s = await company(`growing-${trucks}`, { trucks });
  let repeats = 0, seen = 0;
  for (let i = 0; i < 10; i++) {
    s.next();
    assert.equal((await s.open()).length, size);
    const pool = s.pool(s.epoch());
    assert.equal(new Set(routes(pool)).size, size, 'a route twice in one list');
    assert.equal(s.marker().maxAcceptedPerEpoch, size);
    const before = new Set(routes(s.pool(s.epoch() - 1)));
    repeats += routes(pool).filter(id => before.has(id)).length; seen += size;
  }
  assert.ok(repeats / seen < (trucks === 1 ? 0.35 : 0.65), `repeats ${repeats}/${seen}`);
  for (const [i, job] of (await s.open()).entries())
    await acceptContractCommand(s.db, s.auth, req(`accept_${i}`, { contractId: job.contractId }), s.tick);
  assert.equal(s.marker().acceptedCount, size); assert.equal((await s.open()).length, 0);
});

test('two companies with the same HQ do not get the same list', async () => {
  const [a, b] = [await company('growing-a'), await company('growing-b')];
  for (let i = 0; i < 4; i++) { a.next(); b.next(); await a.open(); await b.open(); assert.notDeepEqual(routes(a.pool(a.epoch())), routes(b.pool(b.epoch()))); }
});

test('a new truck adds two jobs to the open list at once, once, with the list\'s own end', async () => {
  const s = await company('growing-buy');
  s.next(); await s.open();
  const before = s.pool(s.epoch());
  await acceptContractCommand(s.db, s.auth, req('first', { contractId: before[0].contractId }), s.tick);
  s.clock.now += 300000;
  await extendOffersForNewTruck(s.db, s.auth.uid, s.tick);
  assert.equal(s.pool(s.epoch()).length, 5, 'no truck bought, nothing added');
  s.addTruck(2);
  await extendOffersForNewTruck(s.db, s.auth.uid, s.tick); await extendOffersForNewTruck(s.db, s.auth.uid, s.tick);
  const pool = s.pool(s.epoch());
  assert.equal(pool.length, 7); assert.equal(new Set(routes(pool)).size, 7);
  assert.deepEqual(pool.slice(0, 5).map(c => c.termsHash), before.map(c => c.termsHash), 'the published jobs do not change');
  assert.ok(pool.every(c => c.expiresAt.isEqual(before[0].expiresAt)));
  assert.equal(s.marker().maxAcceptedPerEpoch, 7); assert.equal(s.marker().acceptedCount, 1);
  const open = await s.open(); assert.equal(open.length, 6);
  for (const [i, job] of open.entries()) await acceptContractCommand(s.db, s.auth, req(`rest_${i}`, { contractId: job.contractId }), s.tick);
  s.next(); assert.equal((await s.open()).length, 7);
});

test('few open cities far from everything: the list is still full', async () => {
  const s = await company('growing-far', { hq: 'tr-30-hakkari', trucks: 4 });
  for (let i = 0; i < 6; i++) { s.next(); assert.equal((await s.open()).length, 11); }
});

test('nextOffersAt: the end of the open list, null before the HQ, absent from a paged read', async () => {
  const s = await company('growing-next');
  const read = data => readMyContracts(s.db, s.auth, { protocolVersion: 1, ...data }, s.tick).then(r => r.result);
  s.next(); assert.equal((await read()).nextOffersAt, new Date((s.epoch() + 1) * EPOCH).toISOString());
  s.clock.now = (s.epoch() + 2) * EPOCH - 60000; // built one minute before the end: this list lasts one epoch longer
  assert.equal((await read()).nextOffersAt, new Date((s.epoch() + 2) * EPOCH).toISOString());
  s.clock.now += 120000; assert.equal((await read()).nextOffersAt, new Date((s.epoch() + 1) * EPOCH).toISOString());
  assert.equal(Object.hasOwn(await read({ limit: 5 }), 'nextOffersAt'), false);
  s.db.docs.delete(`${s.root}/state/cities`); s.next();
  assert.equal((await read()).nextOffersAt, null);
});
