// CITY_UNLOCK_CONTRACT §6 city state, §6b unlockCity, §7 getMyCityState (Ş4) against the in-memory Firestore.
// The city state is seeded the way Ş3's selectHeadquarters will write it. No Java/emulator.
import test from 'node:test';
import assert from 'node:assert/strict';
import { Timestamp } from 'firebase-admin/firestore';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { FakeFirestore } from './fakeFirestore.mjs';

Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
const { validateConfig, configHash, levelFor } = await import('../functions/lib/economyModel.js');
const { companyIdForUid } = await import('../functions/lib/company.js');
const { operationId } = await import('../functions/lib/economy.js');
const C = await import('../functions/lib/cities.js');
const { cityTerms, freeNeighbourCityIds } = await import('../functions/lib/cityUnlockModel.js');
const { trRoadNetwork } = await import('../functions/lib/roadNetworkModel.js');

const network = trRoadNetwork();
const UID = 'synthetic-city-player', CO = companyIdForUid(UID);
const economyDoc = {
  schemaVersion: 1, version: 'synthetic_economy_v1', approval: 'synthetic_emulator_only', currency: 'LGC', scale: 2,
  maxBalance: 100000000000, startingBalance: 1500000, maxXp: 1000000, initialXp: 0,
  thresholds: [0, 100, 250, 500, 850, 1300, 1900, 2600, 3500, 4600], rulesVersion: 'synthetic_v1',
};
const economy = validateConfig(economyDoc, economyDoc.version);
const XP_FOR_LEVEL = l => economyDoc.thresholds[l - 1];
const code = c => e => e.details?.code === c;
const ts = Timestamp.fromMillis(1_800_000_000_000);
const cityState = (hq, unlocked = []) => ({ schemaVersion: 1, rulesVersion: 'city_unlock_v1', headquartersCityId: hq,
  freeNeighbourCityIds: freeNeighbourCityIds(network, hq), unlockedCityIds: unlocked, selectedAt: ts, updatedAt: ts });

function setup({ level = 10, balance = 100000000, hq = 'tr-06-ankara', unlocked = [] } = {}) {
  const db = new FakeFirestore(() => 1_800_000_000_000);
  db.seed(`v2Players/${UID}`, { schemaVersion: 1, authUid: UID, identityStatus: 'active', createdAt: ts, companyId: CO });
  db.seed(`v2Companies/${CO}`, { schemaVersion: 1, ownerUid: UID, name: 'Synthetic Cities', bootstrapStatus: 'economy_ready', createdAt: ts });
  db.seed(`v2WorldConfig/${economy.version}`, economyDoc);
  const common = { schemaVersion: 1, configVersion: economy.version, configHash: configHash(economy), updatedAt: ts };
  const xp = XP_FOR_LEVEL(level);
  db.seed(`v2Companies/${CO}/state/finance`, { ...common, balance, currency: 'LGC', scale: 2 });
  db.seed(`v2Companies/${CO}/state/progression`, { ...common, xp, level: levelFor(xp, economy), rulesVersion: economy.rulesVersion });
  if (hq) db.seed(`v2Companies/${CO}/state/cities`, cityState(hq, unlocked));
  let n = 0;
  return {
    db,
    unlock: (cityId, key = `k${++n}`) => C.unlockCityCommand(db, { uid: UID }, { protocolVersion: 1, idempotencyKey: key, payload: { cityId } }),
    read: () => C.readMyCityState(db, { uid: UID }, { protocolVersion: 1 }),
    balance: () => db.get(`v2Companies/${CO}/state/finance`).balance,
    cities: () => db.get(`v2Companies/${CO}/state/cities`),
  };
}

test('city state: strict schema; free neighbours recomputed; unlocked cities must be purchasable', () => {
  assert.deepEqual(C.validateCityState(cityState('tr-06-ankara', ['tr-40-kirsehir'])),
    { headquartersCityId: 'tr-06-ankara', freeNeighbourCityIds: ['tr-71-kirikkale', 'tr-18-cankiri'], unlockedCityIds: ['tr-40-kirsehir'] });
  const ok = cityState('tr-06-ankara');
  const bad = [{ ...ok, schemaVersion: 2 }, { ...ok, rulesVersion: 'city_unlock_v2' }, { ...ok, headquartersCityId: 'tr-99-nowhere' },
    { ...ok, freeNeighbourCityIds: ['tr-18-cankiri', 'tr-71-kirikkale'] }, { ...ok, freeNeighbourCityIds: ['tr-71-kirikkale'] },
    { ...ok, unlockedCityIds: ['tr-34-istanbul'] }, { ...ok, unlockedCityIds: ['tr-06-ankara'] }, { ...ok, unlockedCityIds: ['tr-71-kirikkale'] },
    { ...ok, unlockedCityIds: ['tr-40-kirsehir', 'tr-40-kirsehir'] }, { ...ok, unlockedCityIds: [7] }, { ...ok, selectedAt: 'now' },
    { ...ok, extra: true }, undefined];
  for (const b of bad) assert.throws(() => C.validateCityState(b), code('FAILED_PRECONDITION'), JSON.stringify(b)?.slice(0, 80));
});

test('open cities: start cities only without an HQ; with one, HQ + free neighbours + unlocked', () => {
  assert.equal(C.openCityIds(null).size, 8);
  const s = C.validateCityState(cityState('tr-50-nevsehir', ['tr-58-sivas']));
  assert.deepEqual([...C.openCityIds(s)].filter(id => !cityTerms(network, id).start).sort(),
    ['tr-38-kayseri', 'tr-50-nevsehir', 'tr-58-sivas', 'tr-68-aksaray']);
});

test('blockers in contract order; start cities and the HQ are never purchasable', () => {
  const s = C.validateCityState(cityState('tr-04-agri'));
  assert.equal(C.unlockBlocker('tr-99-nowhere', s, 10, 1e9), 'CITY_NOT_FOUND');
  assert.equal(C.unlockBlocker('tr-34-istanbul', null, 10, 1e9), 'CITY_ALREADY_OPEN', 'a start city, even before an HQ');
  assert.equal(C.unlockBlocker('tr-40-kirsehir', null, 10, 1e9), 'HEADQUARTERS_REQUIRED');
  assert.equal(C.unlockBlocker('tr-04-agri', s, 10, 1e9), 'CITY_ALREADY_OPEN', 'the HQ (ring 4) is not for sale');
  assert.equal(C.unlockBlocker('tr-76-igdir', s, 10, 1e9), 'CITY_ALREADY_OPEN', 'a free neighbour');
  const kirsehir = cityTerms(network, 'tr-40-kirsehir');
  assert.equal(C.unlockBlocker('tr-40-kirsehir', s, kirsehir.requiredLevel - 1, 1e9), 'LEVEL_TOO_LOW');
  assert.equal(C.unlockBlocker('tr-40-kirsehir', s, kirsehir.requiredLevel, kirsehir.priceMinor - 1), 'INSUFFICIENT_FUNDS');
  assert.equal(C.unlockBlocker('tr-40-kirsehir', s, kirsehir.requiredLevel, kirsehir.priceMinor), null, 'exactly enough');
});

test('unlockCity: pays the price once, ledger city_unlock, permanent source, appends the city', async () => {
  const t = cityTerms(network, 'tr-40-kirsehir'); // ring 2: 12,400 LGC, level 4
  const s = setup({ level: 4, balance: t.priceMinor + 500 });
  const out = await s.unlock('tr-40-kirsehir', 'buy');
  assert.deepEqual(out.result, { cityId: 'tr-40-kirsehir', price: String(t.priceMinor), balance: '500', currency: 'LGC', scale: 2,
    operationId: operationId(CO, 'city_unlock_tr-40-kirsehir'), openCityCount: 11 }); // HQ Ankara is a start city: 8 + 2 free + 1
  assert.equal(s.balance(), 500);
  assert.deepEqual(s.cities().unlockedCityIds, ['tr-40-kirsehir']);
  const ledger = s.db.get(`v2Companies/${CO}/ledger/${out.result.operationId}`);
  assert.equal(ledger.reason, 'city_unlock'); assert.equal(ledger.delta, -t.priceMinor); assert.equal(ledger.source, 'city_unlock_tr-40-kirsehir');
  assert.ok(s.db.get(`v2Companies/${CO}/claims/city_unlock_tr-40-kirsehir`));
  // Same key, same city: the original result, no second payment.
  assert.deepEqual(await s.unlock('tr-40-kirsehir', 'buy'), out);
  assert.equal(s.balance(), 500);
  await assert.rejects(s.unlock('tr-58-sivas', 'buy'), code('IDEMPOTENCY_CONFLICT'));
  await assert.rejects(s.unlock('tr-40-kirsehir', 'again'), code('CITY_ALREADY_OPEN'));
  assert.equal(s.balance(), 500);
});

test('unlockCity: every refusal writes nothing (no money, no city, no receipt)', async () => {
  const cases = [
    [{ hq: null }, 'tr-40-kirsehir', 'HEADQUARTERS_REQUIRED'],
    [{}, 'tr-34-istanbul', 'CITY_ALREADY_OPEN'],
    [{}, 'tr-06-ankara', 'CITY_ALREADY_OPEN'],
    [{}, 'tr-71-kirikkale', 'CITY_ALREADY_OPEN'],
    [{ unlocked: ['tr-40-kirsehir'] }, 'tr-40-kirsehir', 'CITY_ALREADY_OPEN'],
    [{ level: 7 }, 'tr-04-agri', 'LEVEL_TOO_LOW'],
    [{ level: 1 }, 'tr-40-kirsehir', 'LEVEL_TOO_LOW'],
    [{ balance: cityTerms(network, 'tr-04-agri').priceMinor - 1 }, 'tr-04-agri', 'INSUFFICIENT_FUNDS'],
    [{}, 'tr-99-nowhere', 'CITY_NOT_FOUND'],
  ];
  for (const [opts, city, expected] of cases) {
    const s = setup(opts);
    const before = new Map(s.db.docs);
    await assert.rejects(s.unlock(city, 'x'), code(expected), `${city} ${expected}`);
    assert.deepEqual(new Map(s.db.docs), before, `${city}: nothing written`);
  }
  for (const payload of [{}, { cityId: 'ankara' }, { cityId: 'tr-6-ankara' }, { cityId: 7 }, { cityId: 'tr-40-kirsehir', price: 1 }]) {
    const s = setup();
    await assert.rejects(C.unlockCityCommand(s.db, { uid: UID }, { protocolVersion: 1, idempotencyKey: 'p', payload }), code('INVALID_ARGUMENT'));
  }
  await assert.rejects(C.unlockCityCommand(setup().db, undefined, { protocolVersion: 1, idempotencyKey: 'a', payload: { cityId: 'tr-40-kirsehir' } }),
    code('UNAUTHENTICATED'));
});

test('unlockCity: the level gate per ring (2/4/6/8) and ring 4 at level 8', async () => {
  for (const [city, level] of [['tr-71-kirikkale', 2], ['tr-40-kirsehir', 4], ['tr-74-bartin', 6], ['tr-76-igdir', 8]]) {
    const hq = city === 'tr-71-kirikkale' ? 'tr-34-istanbul' : 'tr-06-ankara';
    assert.equal(cityTerms(network, city).requiredLevel, level, city);
    await assert.rejects(setup({ hq, level: level - 1 }).unlock(city), code('LEVEL_TOO_LOW'), `${city} below`);
    const s = setup({ hq, level });
    assert.equal((await s.unlock(city)).result.cityId, city);
  }
});

test('getMyCityState: 81 cities, terms from the model; no HQ means the 8 start cities', async () => {
  const none = (await setup({ hq: null }).read()).result;
  assert.equal(none.headquartersCityId, null); assert.equal(none.openCityCount, 8); assert.equal(none.cities.length, 81);
  assert.deepEqual(none.cities.map(c => c.cityId), [...none.cities.map(c => c.cityId)].sort());
  assert.equal(none.rulesVersion, 'city_unlock_v1'); assert.equal(none.currency, 'LGC'); assert.equal(none.scale, 2);
  const s = setup({ hq: 'tr-50-nevsehir', unlocked: ['tr-58-sivas'] });
  const before = new Map(s.db.docs);
  const r = (await s.read()).result;
  assert.deepEqual(new Map(s.db.docs), before, 'read writes nothing');
  assert.equal(r.headquartersCityId, 'tr-50-nevsehir'); assert.equal(r.openCityCount, 12);
  const row = id => r.cities.find(c => c.cityId === id);
  assert.deepEqual(row('tr-06-ankara'), { cityId: 'tr-06-ankara', open: true, start: true, headquarters: false, freeNeighbour: false,
    ring: null, price: null, adPrice: null, requiredLevel: null, firstDeliveryBonus: null, firstDeliveryBonusPaid: null,
    typicalCargoIds: ['lc_cargo_machinery_v1', 'lc_cargo_pharma_v1'] });
  assert.equal(row('tr-50-nevsehir').headquarters, true); assert.equal(row('tr-50-nevsehir').open, true);
  assert.equal(row('tr-38-kayseri').freeNeighbour, true); assert.equal(row('tr-51-nigde').freeNeighbour, false);
  assert.equal(row('tr-58-sivas').open, true);
  const agri = cityTerms(network, 'tr-04-agri');
  assert.deepEqual(row('tr-04-agri'), { cityId: 'tr-04-agri', open: false, start: false, headquarters: false, freeNeighbour: false,
    ring: 4, price: String(agri.priceMinor), adPrice: String(agri.priceMinor / 2), requiredLevel: 8, firstDeliveryBonus: String(agri.firstDeliveryBonusMinor), firstDeliveryBonusPaid: false,
    typicalCargoIds: ['lc_cargo_general_v1', 'lc_cargo_dairy_v1'] });
  assert.equal(row('tr-50-nevsehir').firstDeliveryBonusPaid, null, 'the HQ is never paid');
  assert.equal(row('tr-38-kayseri').firstDeliveryBonusPaid, false, 'a free neighbour, not yet paid');
  assert.equal(r.cities.filter(c => c.open).length, 12);
  // Pending economy: no terms at all.
  const pending = setup({ hq: null });
  pending.db.seed(`v2Companies/${CO}`, { schemaVersion: 1, ownerUid: UID, name: 'Synthetic Cities', bootstrapStatus: 'foundation_pending_economy', createdAt: ts });
  pending.db.docs.delete(`v2Companies/${CO}/state/finance`); pending.db.docs.delete(`v2Companies/${CO}/state/progression`);
  assert.deepEqual((await pending.read()).result, { hasCompany: true, economyReady: false });
  // A corrupt city state fails closed; nothing is repaired.
  const corrupt = setup();
  corrupt.db.seed(`v2Companies/${CO}/state/cities`, { ...cityState('tr-06-ankara'), unlockedCityIds: ['tr-34-istanbul'] });
  await assert.rejects(corrupt.read(), code('FAILED_PRECONDITION'));
  await assert.rejects(C.readMyCityState(corrupt.db, { uid: UID }, { protocolVersion: 1, cityId: 'x' }), code('INVALID_ARGUMENT'));
});

test('legacyCityId: start cities back to their old dev id, every other id unchanged (Ş5 pinning)', async () => {
  const { legacyCityId, canonicalCityId } = await import('../functions/lib/roadNetworkModel.js');
  assert.equal(legacyCityId('tr-06-ankara'), 'ankara');
  assert.equal(legacyCityId('tr-50-nevsehir'), 'tr-50-nevsehir');
  assert.equal(legacyCityId('ankara'), 'ankara');
  for (const id of network.cities.map(c => c.id)) assert.equal(canonicalCityId(legacyCityId(id)), id, id);
  assert.equal(network.cities.filter(c => legacyCityId(c.id) !== c.id).length, 8);
});
