// CITY_UNLOCK_CONTRACT §9 (Ş7): the first-delivery bonus. Rules on a seeded company (two cities, chaining, pins, corrupt
// claims), then the REAL claimDeliveryReward on the in-memory Firestore over the real dev world: once per city, a separate
// ledger line, free neighbours yes, HQ no, legacy deliveries no; getMyCityState reports what was paid.
import test from 'node:test';
import assert from 'node:assert/strict';
import { Timestamp } from 'firebase-admin/firestore';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { FakeFirestore } from './fakeFirestore.mjs';

Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
const R = await import('../functions/lib/roadNetworkModel.js');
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

const { startDeliveryCommand, claimDeliveryRewardCommand, readMyDeliveries } = await import('../functions/lib/deliveries.js');
const { readMyFleetState } = await import('../functions/lib/logisticsReads.js');
const { readFoundation } = await import('../functions/lib/company.js');
const { operationId } = await import('../functions/lib/economy.js');
const { cityTerms } = await import('../functions/lib/cityUnlockModel.js');
const network = R.trRoadNetwork();
const TS = Timestamp.fromMillis(1_800_000_000_000);
// ---- Flow over the real dev world ----------------------------------------------------------------------------------------------
const EPOCH = DEV_CONTRACT_V4_POOL.epochDurationMs;
const clock = { now: Date.parse('2027-01-11T06:00:00Z') }, tick = () => clock.now;
const db = new FakeFirestore(() => clock.now);
for (const { path, data } of devWorldDocuments()) db.seed(path, data);
const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
let companies = 0;
async function company() {
  const uid = `citybonus_${++companies}`, auth = { uid };
  await initializeIdentity(db, auth, { protocolVersion: 1 });
  await createCompanyCommand(db, auth, req('company', { name: `City Bonus ${companies}` }));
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
  x.item = async id => (await readMyDeliveries(db, auth, { protocolVersion: 1 }, tick)).result.items.find(i => i.deliveryId === id);
  /** Accept, start and claim one contract; returns the claim result. */
  x.deliver = async id => {
    await x.accept(id);
    const t = x.terms(id), asset = kind => t.candidateAssets.find(a => a.kind === kind)?.assetId;
    const started = await startDeliveryCommand(db, auth, req(x.key('start'), { contractId: id, truckId: asset('truck'), driverId: asset('driver'),
      ...(asset('trailer') ? { trailerId: asset('trailer') } : {}) }), tick);
    const deliveryId = started.result.deliveryId;
    for (;;) { const d = await x.item(deliveryId); if (d.arrivalReady) break; clock.now = Math.max(clock.now + 1, Date.parse(d.expectedArrivalAt)); }
    return (await claimDeliveryRewardCommand(db, auth, req(x.key('claim'), { deliveryId }), tick)).result;
  };
  /** The next pool's first road offer whose route matches `want` (origin, destination). */
  x.offerWhere = async (label, want) => {
    for (let i = 0; i < 60; i++) for (const id of await x.pool()) {
      const t = x.terms(id);
      if (t.routing && want(t.route.originCityId, t.route.destinationCityId)) return id;
    }
    assert.fail(`no offer: ${label}`);
  };
  x.ledger = () => [...db.docs.entries()].filter(([p]) => p.startsWith(`v2Companies/${cid}/ledger/`)).map(([, d]) => d);
  x.balance = () => db.get(`v2Companies/${cid}/state/finance`).balance;
  return x;
}


const bonusOf = id => cityTerms(network, id).firstDeliveryBonusMinor;
const VAN_FREE = freeNeighbourCityIds(network, 'tr-65-van'); // Bitlis, Hakkari

test('destination: a free neighbour pays 25% (rounded to 50) once, as its own ledger line; the HQ as destination never does', async () => {
  const x = await company();
  const plates = async () => (await readMyFleetState(db, x.auth, { protocolVersion: 1 })).result.items.flatMap(i => i.plate ?? []);
  assert.deepEqual(await plates(), ['06 LX 001'], 'before a headquarters');
  await C.selectHeadquartersCommand(db, x.auth, req('hq', { cityId: 'tr-65-van' }));
  assert.deepEqual(await plates(), ['65 LX 001'], 'the truck carries its headquarters province');
  const truck = (await readMyFleetState(db, x.auth, { protocolVersion: 1 })).result.items.find(i => i.kind === 'truck');
  assert.deepEqual([truck.plateText, truck.plateCountry], ['65 LC 01', 'TR'], 'what the game writes on it (2 Jan)');
  assert.equal(db.get(`v2Companies/${x.cid}/assets/starter_truck`).plate, '06 LX 001', 'the document does not change');
  const free = VAN_FREE[0];
  const id = await x.offerWhere(`into ${free}`, (o, d) => d === free && !VAN_FREE.includes(o));
  const ledgerBefore = x.ledger().length, before = x.balance(), xp = () => db.get(`v2Companies/${x.cid}/state/progression`).xp, xpBefore = xp();
  const first = await x.deliver(id);
  assert.ok(first.xpGained > 0); assert.deepEqual(first.cityVisit, { cityId: free, xp: C.CITY_VISIT_V1.xp }, 'the first time here: the company now knows the city');
  assert.equal(first.xpGained + first.cityVisit.xp, xp() - xpBefore, 'the XP of this delivery, not the total; the city has its own'); assert.equal(first.xp, xp());
  assert.deepEqual(first.cityBonuses, [{ cityId: free, bonus: String(bonusOf(free)), operationId: operationId(x.cid, `city_bonus_${free}`) }]);
  const lines = x.ledger().slice(ledgerBefore);
  const bonusLine = lines.find(l => l.reason === 'city_first_delivery_bonus');
  assert.equal(bonusLine.delta, bonusOf(free)); assert.equal(bonusLine.source, `city_bonus_${free}`);
  const deliveryLine = lines.find(l => l.reason === 'delivery_net_reward');
  assert.equal(bonusLine.balanceAfter, deliveryLine.balanceAfter + bonusOf(free), 'chained on the paid balance');
  assert.equal(String(x.balance()), first.balance); assert.equal(x.balance(), before + deliveryLine.delta + bonusOf(free));
  // Second delivery to the same city: no bonus.
  const again = await x.deliver(await x.offerWhere(`into ${free} again`, (o, d) => d === free && !VAN_FREE.includes(o)));
  assert.equal('cityBonuses' in again, false); assert.equal('cityVisit' in again, false, 'a city is new once');
  assert.equal(x.ledger().filter(l => l.reason === 'city_first_delivery_bonus').length, 1);
  // The read: paid true for that city, false for the other neighbour, null for the HQ and start cities.
  const read = (await C.readMyCityState(db, x.auth, { protocolVersion: 1 })).result.cities, row = c => read.find(r => r.cityId === c);
  assert.equal(row(free).firstDeliveryBonusPaid, true); assert.equal(row(VAN_FREE[1]).firstDeliveryBonusPaid, false);
  assert.equal(row('tr-65-van').firstDeliveryBonusPaid, null); assert.equal(row('tr-06-ankara').firstDeliveryBonusPaid, null);
  // The HQ as the destination pays none, even from the still-unpaid free neighbour (origin never counts).
  const hqDest = await x.deliver(await x.offerWhere('into the HQ from the other free neighbour', (o, d) => d === 'tr-65-van' && o === VAN_FREE[1]));
  assert.equal('cityBonuses' in hqDest, false); assert.equal('cityVisit' in hqDest, false, 'the own city is never new');
  assert.equal(x.ledger().filter(l => l.reason === 'city_first_delivery_bonus').length, 1);
});

test('origin only (owner decision a): leaving a new city pays nothing; the first delivery INTO it later pays once', async () => {
  const x = await company();
  await C.selectHeadquartersCommand(db, x.auth, req('hq', { cityId: 'tr-65-van' }));
  const free = VAN_FREE[1];
  const out = await x.deliver(await x.offerWhere(`out of ${free}`, (o, d) => o === free && !VAN_FREE.includes(d)));
  assert.equal('cityBonuses' in out, false, 'origin is not paid');
  assert.equal(x.ledger().filter(l => l.reason === 'city_first_delivery_bonus').length, 0);
  const read = (await C.readMyCityState(db, x.auth, { protocolVersion: 1 })).result.cities;
  assert.equal(read.find(r => r.cityId === free).firstDeliveryBonusPaid, false, 'still unpaid after leaving it');
  const into = await x.deliver(await x.offerWhere(`into ${free}`, (o, d) => d === free && !VAN_FREE.includes(o)));
  assert.deepEqual(into.cityBonuses, [{ cityId: free, bonus: String(bonusOf(free)), operationId: operationId(x.cid, `city_bonus_${free}`) }]);
  const twice = await x.deliver(await x.offerWhere(`into ${free} again`, (o, d) => d === free && !VAN_FREE.includes(o)));
  assert.equal('cityBonuses' in twice, false);
  assert.equal(x.ledger().filter(l => l.reason === 'city_first_delivery_bonus').length, 1);
});

test('legacy delivery (offer made before the HQ) gets no bonus even into a free neighbour', async () => {
  const x = await company();
  // Find, before the HQ, a pool offer that ends in a future free neighbour of its HQ.
  let legacy = null, hq = null;
  for (let i = 0; i < 40 && !legacy; i++) for (const id of await x.pool()) {
    const t = x.terms(id);
    if (!t.routing) continue;
    // Choose an HQ whose free neighbour is this offer's destination and which is not a start city.
    const cand = network.cities.map(c => c.id).find(h => h !== t.route.destinationCityId && freeNeighbourCityIds(network, h).includes(t.route.destinationCityId) &&
      !cityTerms(network, t.route.destinationCityId).start);
    if (cand) { legacy = id; hq = cand; break; }
  }
  assert.ok(legacy, 'a legacy offer into a non-start city');
  await C.selectHeadquartersCommand(db, x.auth, req('hq', { cityId: hq }));
  const result = await x.deliver(legacy);
  assert.equal('cityBonuses' in result, false);
  assert.equal(x.ledger().filter(l => l.reason === 'city_first_delivery_bonus').length, 0);
});

// ---- Rules on a seeded company --------------------------------------------------------------------------------------------------
test('prepare: only the destination is paid (owner decision a); HQ destination none; a city unlocked after the offer does not; a half-written claim fails closed', async () => {
  const x = await company();
  await C.selectHeadquartersCommand(db, x.auth, req('hq', { cityId: 'tr-65-van' }));
  const citiesPath = `v2Companies/${x.cid}/state/cities`;
  db.seed(citiesPath, { ...db.get(citiesPath), unlockedCityIds: ['tr-49-mus'] });
  const run = (route, openCityIds) => db.runTransaction(async tx => {
    const state = await readFoundation(tx, db, x.auth.uid);
    const prepared = await C.prepareCityFirstDeliveryBonus(tx, state, { route, cityAccess: { rulesVersion: 'city_unlock_v1', openCityIds } });
    return prepared.apply({ balance: String(state.economy.balance), xp: state.economy.xp });
  });
  const before = x.balance();
  // Both ends qualify (free neighbour -> bought city): one line, the destination's.
  const both = await run({ originCityId: 'tr-13-bitlis', destinationCityId: 'tr-49-mus' }, ['tr-13-bitlis', 'tr-49-mus', 'tr-65-van']);
  assert.deepEqual(both.bonuses.map(b => b.cityId), ['tr-49-mus']);
  assert.equal(Number(both.balance), before + bonusOf('tr-49-mus'));
  assert.equal(x.balance(), Number(both.balance));
  assert.equal(db.get(`v2Companies/${x.cid}/claims/city_bonus_tr-13-bitlis`), undefined, 'the origin is not claimed');
  // Origin-only new city (into the HQ, into a start city): nothing.
  for (const destinationCityId of ['tr-65-van', 'tr-21-diyarbakir']) {
    assert.deepEqual((await run({ originCityId: 'tr-13-bitlis', destinationCityId }, ['tr-13-bitlis', 'tr-21-diyarbakir', 'tr-65-van'])).bonuses, [], destinationCityId);
  }
  assert.equal(x.balance(), Number(both.balance));
  // Into the free neighbour: paid once, then never again.
  assert.deepEqual((await run({ originCityId: 'tr-65-van', destinationCityId: 'tr-13-bitlis' }, ['tr-13-bitlis', 'tr-65-van'])).bonuses.map(b => b.cityId), ['tr-13-bitlis']);
  assert.deepEqual((await run({ originCityId: 'tr-49-mus', destinationCityId: 'tr-13-bitlis' }, ['tr-13-bitlis', 'tr-49-mus', 'tr-65-van'])).bonuses, []);
  // Hakkari is a free neighbour, but the pin says it was not open at offer time: nothing.
  const pinned = await run({ originCityId: 'tr-65-van', destinationCityId: 'tr-30-hakkari' }, ['tr-34-istanbul', 'tr-65-van']);
  assert.deepEqual(pinned.bonuses, []);
  // Rounding: Muş ring/price per the economy table, 25% rounded to 50 LGC.
  assert.equal(bonusOf('tr-49-mus') % 5000, 0);
  // A claim without its ledger line (or the reverse) is corrupt.
  db.docs.delete(`v2Companies/${x.cid}/ledger/${operationId(x.cid, 'city_bonus_tr-13-bitlis')}`);
  await assert.rejects(run({ originCityId: 'tr-65-van', destinationCityId: 'tr-13-bitlis' }, ['tr-13-bitlis', 'tr-65-van']),
    e => e.details?.code === 'FAILED_PRECONDITION');
});

test('first visit (§9a): a start city too, XP only, one ledger line, and the level is the one after it', async () => {
  const x = await company();
  await C.selectHeadquartersCommand(db, x.auth, req('hq', { cityId: 'tr-65-van' }));
  const start = ['tr-06-ankara', 'tr-34-istanbul', 'tr-35-izmir'];
  const id = await x.offerWhere('into a start city', (o, d) => start.includes(R.canonicalCityId(d)));
  const city = R.canonicalCityId(x.terms(id).route.destinationCityId), path = `v2Companies/${x.cid}/state/progression`;
  const before = db.get(path).xp, done = await x.deliver(id), after = db.get(path);
  assert.deepEqual(done.cityVisit, { cityId: city, xp: 15 }); assert.equal('cityBonuses' in done, false, 'no LGC bonus for a start city');
  assert.equal(after.xp, before + done.xpGained + 15); assert.equal(done.xp, after.xp); assert.equal(done.level, after.level);
  const lines = x.ledger().filter(l => l.reason === 'city_first_visit');
  assert.equal(lines.length, 1); assert.equal(lines[0].delta, 0); assert.equal(lines[0].source, `city_first_visit_${city}`);
  assert.equal(String(lines[0].balanceAfter), done.balance, 'the balance does not move');
});
