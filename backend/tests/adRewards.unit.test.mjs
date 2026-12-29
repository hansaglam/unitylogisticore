// AD_REWARD_CONTRACT: the rules, Google's signed message, the three places and their limits, the half-price city and what a pack
// pays for it, against the in-memory Firestore. The pretend ad network signs with a key made for the run. No Java/emulator.
import test from 'node:test';
import assert from 'node:assert/strict';
import { generateKeyPairSync, sign } from 'node:crypto';
import { Timestamp } from 'firebase-admin/firestore';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { FakeFirestore } from './fakeFirestore.mjs';

const LOCAL = { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' };
Object.assign(process.env, LOCAL);
const { validateConfig, configHash } = await import('../functions/lib/economyModel.js');
const { companyIdForUid } = await import('../functions/lib/company.js');
const { operationId } = await import('../functions/lib/economy.js');
const { offlineSourceId } = await import('../functions/lib/offlineEarnings.js');
const { dayWindow } = await import('../functions/lib/dailyQuestsModel.js');
const C = await import('../functions/lib/cities.js');
const { cityTerms, freeNeighbourCityIds } = await import('../functions/lib/cityUnlockModel.js');
const { trRoadNetwork } = await import('../functions/lib/roadNetworkModel.js');
const M = await import('../functions/lib/adRewardsModel.js');
const { adLgcMinor, adRewardIdsOf } = await import('../functions/lib/adRewardsState.js');
const A = await import('../functions/lib/adRewards.js');
const { fakeAdMessage, fakeAds, FAKE_AD_UNIT } = await import('../functions/lib/adFake.js');
const { adGateway, closedAds, openLiveAds } = await import('../functions/lib/adGateway.js');
const { AD_KEYS_URL, googleAds } = await import('../functions/lib/adGoogle.js');
const { planPack, STORE_CATALOG_V1 } = await import('../functions/lib/storeModel.js');
const { parseArguments } = await import('../scripts/fake-ad.mjs');

const network = trRoadNetwork(), RULES = M.AD_REWARD_RULES_V1, DAY = 86400000, HOUR = 3600000, T0 = Date.parse('2026-12-29T09:00:00.000Z');
const code = c => e => e.details?.code === c, read = { protocolVersion: 1 };
const CITY = 'tr-04-agri', OTHER = 'tr-76-igdir', FULL = cityTerms(network, CITY).priceMinor;
const economyDoc = { schemaVersion: 1, version: 'synthetic_economy_v1', approval: 'synthetic_emulator_only', currency: 'LGC', scale: 2, maxBalance: 100000000000, startingBalance: 1500000,
  maxXp: 1000000, initialXp: 0, thresholds: [0, 100, 250, 500, 850, 1300, 1900, 2600, 3500, 4600], rulesVersion: 'synthetic_v1' };
const economy = validateConfig(economyDoc, economyDoc.version);
const { privateKey, publicKey } = generateKeyPairSync('ec', { namedCurve: 'prime256v1' }), PEM = publicKey.export({ type: 'spki', format: 'pem' }).toString();
const message = (id, options) => fakeAdMessage(privateKey, '77', id, options);

function world() {
  const at = { now: T0 }, db = new FakeFirestore(() => at.now), clock = () => at.now; let n = 0;
  const gateway = { units: [FAKE_AD_UNIT], key: async id => id === '77' ? PEM : null };
  const player = (uid, { balance = 5000000, level = 10 } = {}) => {
    const co = companyIdForUid(uid), root = `v2Companies/${co}`, ts = Timestamp.fromMillis(T0), auth = { uid };
    db.seed(`v2Players/${uid}`, { schemaVersion: 1, authUid: uid, identityStatus: 'active', createdAt: ts, companyId: co });
    db.seed(root, { schemaVersion: 1, ownerUid: uid, name: 'Synthetic Ads', bootstrapStatus: 'economy_ready', createdAt: ts });
    db.seed(`v2WorldConfig/${economy.version}`, economyDoc);
    const common = { schemaVersion: 1, configVersion: economy.version, configHash: configHash(economy), updatedAt: ts };
    db.seed(`${root}/state/finance`, { ...common, balance, currency: 'LGC', scale: 2 });
    db.seed(`${root}/state/progression`, { ...common, xp: economyDoc.thresholds[level - 1], level, rulesVersion: economy.rulesVersion });
    db.seed(`${root}/state/cities`, { schemaVersion: 1, rulesVersion: 'city_unlock_v1', headquartersCityId: 'tr-06-ankara',
      freeNeighbourCityIds: freeNeighbourCityIds(network, 'tr-06-ankara'), unlockedCityIds: [], selectedAt: ts, updatedAt: ts });
    const row = (source, delta) => db.seed(`${root}/ledger/${operationId(co, source)}`, { schemaVersion: 1, operationId: operationId(co, source), reason: 'seeded', delta, balanceAfter: balance,
      currency: 'LGC', scale: 2, source, configVersion: economy.version, rulesVersion: economy.rulesVersion, committedAt: Timestamp.fromMillis(at.now) });
    const call = (fn, payload, key = `k${++n}`) => fn(db, auth, { protocolVersion: 1, idempotencyKey: key, payload }, clock).then(r => r.result);
    const p = { uid, co, root, auth,
      loginPaid: (delta = 100000) => row(`login_reward_${dayWindow(at.now).dayKey}`, delta),
      offlinePaid: (seq, delta) => { row(offlineSourceId(co, seq), delta); db.seed(`${root}/state/offlineEarnings`, { claimSeq: seq + 1 }); },
      ads: async () => (await A.readMyAdRewards(db, auth, read, clock)).result,
      place: async name => (await p.ads()).places.find(x => x.placement === name),
      begin: (placement, cityId, key) => call(A.beginAdRewardCommand, { placement, ...(cityId ? { cityId } : {}) }, key),
      claim: (adRewardId, key) => call(A.claimAdRewardCommand, { adRewardId }, key),
      unlock: (cityId, adRewardId, key) => call(C.unlockCityCommand, { cityId, ...(adRewardId ? { adRewardId } : {}) }, key),
      watch: async (...args) => { const { adRewardId } = await p.begin(...args); assert.equal(await receive(message(adRewardId)), 200); return adRewardId; },
      balance: () => db.get(`${root}/state/finance`).balance, state: () => db.get(`${root}/state/adRewards`),
      reasons: () => [...db.docs].filter(([k]) => k.startsWith(`${root}/ledger/`)).map(([, d]) => [d.reason, d.delta]).filter(([r]) => r !== 'seeded') };
    return p;
  };
  const receive = (query, method = 'GET', door = gateway) => A.receiveAdMessage(db, method, query, door, clock);
  return { at, db, player, receive, gateway, session: id => db.get(`v2AdRewards/${id}`) };
}

test('rules: three places, half price, at most 10,000 LGC for the time away; requests are strict', () => {
  assert.deepEqual(M.AD_PLACEMENTS, ['city_half_price', 'login_double', 'offline_double']);
  assert.deepEqual([RULES.version, RULES.cityPriceBps, RULES.offlineMaxMinor, RULES.offlineWindowMs, RULES.keepMs], ['ad_rewards_v1', 5000, 1000000, HOUR, 7 * DAY]);
  assert.deepEqual([M.cityAdPrice(620000), M.cityAdPrice(3)], [310000, 1]);
  assert.deepEqual(M.beginAdPayload({ placement: 'login_double' }), { placement: 'login_double' });
  assert.deepEqual(M.beginAdPayload({ cityId: CITY, placement: 'city_half_price' }), { placement: 'city_half_price', cityId: CITY });
  for (const bad of [null, [], {}, { placement: 'interstitial' }, { placement: 'city_half_price' }, { placement: 'login_double', cityId: CITY }, { placement: 'city_half_price', cityId: 'x' },
    { placement: 'login_double', amount: '5' }]) assert.throws(() => M.beginAdPayload(bad), code('INVALID_ARGUMENT'), JSON.stringify(bad));
  for (const bad of [null, {}, { adRewardId: 'A'.repeat(32) }, { adRewardId: 'a'.repeat(31) }, { adRewardId: 'a'.repeat(32), amount: 1 }]) assert.throws(() => M.claimAdPayload(bad), code('INVALID_ARGUMENT'));
  const ids = new Set(Array.from({ length: 200 }, M.newAdRewardId)); assert.equal(ids.size, 200); assert.ok([...ids].every(M.isAdRewardId));
  assert.deepEqual(parseArguments(['a'.repeat(32)]), { adRewardId: 'a'.repeat(32) });
  for (const bad of [[], ['x'], ['a'.repeat(32), 'more']]) assert.throws(() => parseArguments(bad), /usage/);
});

test("Google's message: only the exact text its key signed counts, and every name once", () => {
  const id = 'b'.repeat(32), good = message(id), values = text => { const m = M.parseAdMessage(text); return m && M.verifiedAdValues(m, PEM); };
  assert.deepEqual([values(good).get('custom_data'), values(good).get('ad_unit')], [id, FAKE_AD_UNIT]);
  assert.equal(values(good.replace(id, 'c'.repeat(32))), null, 'another number under the same signature');
  assert.equal(values(good.replace('reward_amount=1', 'reward_amount=9')), null);
  assert.equal(values(message(id, { extra: `&ad_unit=${FAKE_AD_UNIT}` })), null, 'a name twice, even when it was signed');
  assert.equal(values(message(id, { extra: '&user_id=a%20b' })).get('user_id'), 'a%20b', 'signed as it was sent');
  assert.equal(values(message(id, { extra: '&user_id=a%20b', decoded: true })).get('user_id'), 'a b', 'signed without its percent signs');
  assert.equal(values(message(id, { extra: `&user_id=a%26ad_unit=1`, decoded: true })), null, 'a hidden second name');
  for (const bad of ['', 'x', good.replace('&signature=', '&sig='), `${good}&ad_unit=1`, `${good}${'0'.repeat(4096)}`, good.replace('&key_id=77', ''), `${good}\n`]) assert.equal(M.parseAdMessage(bad), null, bad.slice(0, 40));
  const other = generateKeyPairSync('ec', { namedCurve: 'prime256v1' }).publicKey.export({ type: 'spki', format: 'pem' }).toString();
  assert.equal(M.verifiedAdValues(M.parseAdMessage(good), other), null);
  const rsa = generateKeyPairSync('rsa', { modulusLength: 2048 }), text = `ad_unit=${FAKE_AD_UNIT}&custom_data=${id}`;
  const byRsa = `${text}&signature=${sign('sha256', Buffer.from(text), rsa.privateKey).toString('base64url')}&key_id=77`;
  assert.equal(M.verifiedAdValues(M.parseAdMessage(byRsa), rsa.publicKey.export({ type: 'spki', format: 'pem' }).toString()), null, 'another kind of key');
  assert.equal(M.verifiedAdValues(M.parseAdMessage(good), 'not a key'), null);
});

test('the address: a wrong message never reaches the database, a foreign unit rewards nobody', async () => {
  const w = world(), p = w.player('u1'); p.loginPaid();
  const { adRewardId } = await p.begin('login_double'), open = () => w.session(adRewardId).status, untouched = { runTransaction() { throw Error('the database was asked'); } };
  const ask = (query, door = w.gateway) => A.receiveAdMessage(untouched, 'GET', query, door, () => w.at.now);
  assert.equal(await A.receiveAdMessage(untouched, 'POST', message(adRewardId), w.gateway), 405);
  assert.equal(await ask('hello'), 400);
  assert.equal(await ask(message(adRewardId).replace('reward_amount=1', 'reward_amount=2')), 403);
  assert.equal(await ask(message(adRewardId).replace('key_id=77', 'key_id=78')), 403);
  assert.equal(await ask(message(adRewardId), closedAds), 503);
  assert.equal(await ask(message(adRewardId, { adUnit: '9999999999' })), 200, 'somebody else\'s ad');
  assert.equal(await ask(message('not-a-number')), 200);
  assert.equal(await ask(message(adRewardId)), 503, 'the database is down: Google asks again');
  assert.equal(await w.receive(message('d'.repeat(32))), 200, 'nobody has this number');
  assert.equal(open(), 'open');
  assert.equal(await w.receive(message(adRewardId)), 200); assert.equal(open(), 'watched');
  const first = w.session(adRewardId).watchedAt.toMillis(); w.at.now += 5000;
  assert.equal(await w.receive(message(adRewardId)), 200); assert.equal(w.session(adRewardId).watchedAt.toMillis(), first, 'the same message again changes nothing');
});

test('login: the ad pays the LGC of today\'s reward once, and only after the network said so', async () => {
  const w = world(), p = w.player('u1');
  await assert.rejects(p.begin('login_double'), code('AD_REWARD_NOT_AVAILABLE'));
  assert.equal((await p.place('login_double')).offer, null);
  p.loginPaid(100000);
  assert.deepEqual(await p.place('login_double'), { placement: 'login_double', remainingToday: 1, priceBps: null, offer: { amount: '100000' }, session: null });
  const before = p.balance(), begun = await p.begin('login_double', undefined, 'same');
  assert.deepEqual(begun, { placement: 'login_double', adRewardId: begun.adRewardId, status: 'open', amount: '100000', currency: 'LGC', scale: 2 });
  assert.deepEqual(await p.begin('login_double', undefined, 'same'), begun, 'the same request again');
  assert.equal((await p.begin('login_double')).adRewardId, begun.adRewardId, 'an unwatched number is used again');
  await assert.rejects(p.claim(begun.adRewardId), code('AD_REWARD_PENDING'));
  assert.equal(p.balance(), before, 'the phone saying so is worth nothing');
  await w.receive(message(begun.adRewardId));
  assert.deepEqual((await p.place('login_double')).session, { adRewardId: begun.adRewardId, status: 'watched', amount: '100000' });
  assert.equal((await p.begin('login_double')).status, 'watched', 'nobody watches twice');
  const paid = await p.claim(begun.adRewardId, 'c1');
  assert.deepEqual([paid.placement, paid.amount, paid.balance], ['login_double', '100000', String(before + 100000)]);
  assert.deepEqual(await p.claim(begun.adRewardId, 'c1'), paid, 'the receipt, not a second payment');
  await assert.rejects(p.claim(begun.adRewardId), code('AD_REWARD_NOT_FOUND'));
  assert.equal(w.session(begun.adRewardId), undefined); assert.equal(p.balance(), before + 100000);
  assert.deepEqual(p.reasons(), [['login_reward_ad', 100000]]);
  assert.deepEqual(await p.place('login_double'), { placement: 'login_double', remainingToday: 0, priceBps: null, offer: null, session: null });
  await assert.rejects(p.begin('login_double'), code('AD_REWARD_LIMIT_REACHED'));
  w.at.now += DAY; await assert.rejects(p.begin('login_double'), code('AD_REWARD_NOT_AVAILABLE'), 'tomorrow, before the reward is collected');
  p.loginPaid(150000); assert.equal((await p.begin('login_double')).amount, '150000');
});

test('time away: at most 10,000 LGC, for an hour, once per collection and once a day', async () => {
  const w = world(), p = w.player('u1');
  p.offlinePaid(0, 2500000); assert.deepEqual((await p.place('offline_double')).offer, { amount: '1000000' });
  w.at.now += HOUR; assert.equal((await p.place('offline_double')).offer, null, 'an hour later');
  p.offlinePaid(1, 40000); const id = await p.watch('offline_double'), before = p.balance();
  p.offlinePaid(2, 900000); // another collection meanwhile does not change what the ad was started for
  assert.equal((await p.claim(id)).amount, '40000'); assert.equal(p.balance(), before + 40000);
  await assert.rejects(p.begin('offline_double'), code('AD_REWARD_LIMIT_REACHED'));
  w.at.now += DAY; p.offlinePaid(3, 0); assert.equal((await p.place('offline_double')).offer, null, 'nothing was collected');
  p.offlinePaid(4, 60000); await p.claim(await p.watch('offline_double'));
  assert.deepEqual(p.reasons(), [['offline_earnings_ad', 40000], ['offline_earnings_ad', 60000]]);
  assert.equal(p.state().earnedMinor, 100000);
  assert.equal(await w.db.runTransaction(tx => adLgcMinor(tx, { companyRef: w.db.collection('v2Companies').doc(p.co), companyId: p.co })), 100000, 'kept out of the Company Score');
});

test('a number: seven days, one company, the day it was started', async () => {
  const w = world(), p = w.player('u1'), other = w.player('u2'); p.loginPaid(); other.loginPaid();
  const id = await p.watch('login_double');
  await assert.rejects(other.claim(id), code('AD_REWARD_NOT_FOUND'));
  w.at.now += 7 * DAY - 1; assert.equal((await p.place('login_double')).session.status, 'watched');
  w.at.now += 1; assert.equal((await p.place('login_double')).session, null);
  await assert.rejects(p.claim(id), code('AD_REWARD_NOT_FOUND'));
  p.loginPaid(); const late = await p.begin('login_double'); assert.notEqual(late.adRewardId, id);
  w.at.now += 7 * DAY; assert.equal(await w.receive(message(late.adRewardId)), 200); assert.equal(w.session(late.adRewardId).status, 'open', 'too late');
  // Watched before midnight, collected after it: yesterday's right is used, today's stays.
  p.loginPaid(); const night = await p.watch('login_double'); w.at.now += DAY; p.loginPaid(120000);
  assert.equal((await p.claim(night)).amount, '100000'); assert.equal((await p.place('login_double')).remainingToday, 1);
  assert.equal((await p.begin('login_double')).amount, '120000');
  assert.deepEqual(adRewardIdsOf(p.state()).length, 1); assert.deepEqual([adRewardIdsOf(undefined), adRewardIdsOf({ places: 5 })], [[], []]);
});

test('city: half the price once a day, for any city the player may open; a refusal costs nothing', async () => {
  const w = world(), p = w.player('u1', { balance: FULL }), half = FULL / 2;
  await assert.rejects(p.begin('city_half_price', 'tr-06-ankara'), code('CITY_ALREADY_OPEN'));
  await assert.rejects(w.player('low', { level: 1 }).begin('city_half_price', CITY), code('LEVEL_TOO_LOW'));
  await assert.rejects(w.player('poor', { balance: half - 1 }).begin('city_half_price', CITY), code('INSUFFICIENT_FUNDS'));
  assert.equal((await C.readMyCityState(w.db, p.auth, read)).result.cities.find(c => c.cityId === CITY).adPrice, String(half));
  assert.deepEqual(await p.place('city_half_price'), { placement: 'city_half_price', remainingToday: 1, priceBps: 5000, offer: null, session: null });
  const { adRewardId, amount } = await p.begin('city_half_price', OTHER); assert.equal(amount, null);
  await assert.rejects(p.unlock(CITY, adRewardId), code('AD_REWARD_PENDING'));
  await w.receive(message(adRewardId));
  await assert.rejects(p.claim(adRewardId), code('AD_REWARD_NOT_AVAILABLE'));
  await assert.rejects(p.unlock('tr-06-ankara', adRewardId), code('CITY_ALREADY_OPEN')); assert.equal(w.session(adRewardId).status, 'watched');
  const opened = await p.unlock(CITY, adRewardId, 'u1');
  assert.deepEqual([opened.cityId, opened.price, opened.listPrice, opened.balance], [CITY, String(half), String(FULL), String(FULL - half)]);
  assert.deepEqual(await p.unlock(CITY, adRewardId, 'u1'), opened);
  assert.deepEqual(w.db.get(`${p.root}/state/cities`).adCities, [{ cityId: CITY, paidMinor: half }]);
  assert.deepEqual(p.reasons(), [['city_unlock', -half]]); assert.equal(p.state().earnedMinor, 0);
  await assert.rejects(p.unlock(OTHER, adRewardId), code('AD_REWARD_NOT_FOUND'));
  await assert.rejects(p.begin('city_half_price', OTHER), code('AD_REWARD_LIMIT_REACHED'));
  // A login number opens no city, and the money must still be there.
  p.loginPaid(); await assert.rejects(p.unlock(OTHER, await p.watch('login_double')), code('AD_REWARD_NOT_FOUND'));
  w.at.now += DAY; const poor = w.player('late', { balance: half }), ready = await poor.watch('city_half_price', CITY);
  w.db.seed(`${poor.root}/state/finance`, { ...w.db.get(`${poor.root}/state/finance`), balance: half - 1 });
  await assert.rejects(poor.unlock(CITY, ready), code('INSUFFICIENT_FUNDS')); assert.equal(w.session(ready).status, 'watched');
  for (const bad of [{ cityId: CITY, adRewardId: 'x' }, { cityId: CITY, adRewardId: ready, payWith: 'gold' }, { cityId: CITY, adRewardId: null }]) {
    await assert.rejects(C.unlockCityCommand(w.db, p.auth, { protocolVersion: 1, idempotencyKey: 'bad', payload: bad }), code('INVALID_ARGUMENT'));
  }
  // Without an ad nothing changed: the full price, no new field in the answer.
  const plain = w.player('plain', { balance: FULL }), bought = await plain.unlock(CITY);
  assert.deepEqual([bought.price, 'listPrice' in bought, bought.balance, 'adCities' in w.db.get(`${plain.root}/state/cities`)], [String(FULL), false, '0', false]);
});

test('a pack pays for an open city what was paid for it, not its full price', () => {
  const pack = STORE_CATALOG_V1.packs[0], [a, b] = pack.cityIds, price = id => cityTerms(network, id).priceMinor;
  assert.equal(planPack(pack, new Set([a, b]), new Set()).creditMinor, price(a) + price(b));
  assert.equal(planPack(pack, new Set([a, b]), new Set(), new Map([[a, price(a) / 2]])).creditMinor, price(a) / 2 + price(b));
});

test('the stored city state: an ad city is an open one, paid for, and for less', () => {
  const ts = Timestamp.fromMillis(T0), base = { schemaVersion: 1, rulesVersion: 'city_unlock_v1', headquartersCityId: 'tr-06-ankara', freeNeighbourCityIds: freeNeighbourCityIds(network, 'tr-06-ankara'),
    unlockedCityIds: [CITY], selectedAt: ts, updatedAt: ts };
  assert.equal('adCities' in C.validateCityState(base), false);
  assert.deepEqual(C.validateCityState({ ...base, adCities: [{ cityId: CITY, paidMinor: 5 }] }).adCities, [{ cityId: CITY, paidMinor: 5 }]);
  for (const adCities of [null, [{ cityId: OTHER, paidMinor: 5 }], [{ cityId: CITY, paidMinor: 0 }], [{ cityId: CITY, paidMinor: FULL }], [{ cityId: CITY }], [{ cityId: CITY, paidMinor: 5 }, { cityId: CITY, paidMinor: 5 }]]) {
    assert.throws(() => C.validateCityState({ ...base, adCities }), undefined, JSON.stringify(adCities));
  }
});

test("Google's keys: read once a day, an unknown number asks again at most once a minute", async () => {
  let now = T0, asked = 0, answer = { status: 200, body: JSON.stringify({ keys: [{ keyId: 77, pem: PEM, base64: '' }] }) };
  const door = googleAds(['1234567890'], { now: () => now, fetch: async (url, init) => { asked++; assert.equal(url, AD_KEYS_URL); assert.equal(init.redirect, 'error'); return { status: answer.status, text: async () => answer.body }; } });
  assert.deepEqual(await Promise.all([door.key('77'), door.key('77')]), [PEM, PEM]); assert.equal(asked, 1);
  assert.equal(await door.key('78'), null); assert.equal(asked, 1); now += 60001;
  assert.equal(await door.key('78'), null); assert.equal(asked, 2);
  answer = { status: 500, body: '' }; assert.equal(await door.key('77'), PEM, 'the kept copy still counts'); now += DAY;
  await assert.rejects(door.key('77')); for (const body of ['{}', '{"keys":[]}', '<html>']) { answer = { status: 200, body }; await assert.rejects(door.key('77')); }
});

test('the door: the pretend network only on the local emulator, the real one only in live', async () => {
  const db = new FakeFirestore(); assert.deepEqual(adGateway(db).units, [FAKE_AD_UNIT]);
  assert.equal(adGateway(db, { GCLOUD_PROJECT: 'some-live-project' }), closedAds); assert.equal(adGateway(db, {}), closedAds);
  await assert.rejects(closedAds.key('1')); assert.throws(() => openLiveAds(closedAds), /Live isolation/);
  const flag = process.env.FUNCTIONS_EMULATOR; delete process.env.FUNCTIONS_EMULATOR;
  try { assert.throws(() => fakeAds(db)); } finally { process.env.FUNCTIONS_EMULATOR = flag; }
});
