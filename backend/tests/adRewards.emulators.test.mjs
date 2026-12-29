// AD_REWARD_CONTRACT against the real Auth, Firestore and Functions emulators with the pretend ad network: the address over HTTP, a
// login reward and a city through the callables, forged messages, the same claim at the same moment, two devices starting an ad at
// once, account deletion. Money is paid once and only for a signed message.
import test from 'node:test';
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { Timestamp } from 'firebase-admin/firestore';
import { assertLocalEnvironment, LOCAL_PROJECT } from '../functions/lib/localEnvironment.js';
assertLocalEnvironment(process.env);
const { createLocalFirestore } = await import('../functions/lib/identity.js');
const { companyIdForUid } = await import('../functions/lib/company.js');
const { configHash } = await import('../functions/lib/economyModel.js');
const { runEconomyCommand } = await import('../functions/lib/economy.js');
const { fakeAdNetwork, FAKE_AD_UNIT } = await import('../functions/lib/adFake.js');
const { cityTerms, freeNeighbourCityIds } = await import('../functions/lib/cityUnlockModel.js');
const { trRoadNetwork } = await import('../functions/lib/roadNetworkModel.js');
const { dayWindow } = await import('../functions/lib/dailyQuestsModel.js');
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { canonicalJson } = await import('../functions/lib/commands.js');
const { deleteMyAccountCommand } = await import('../functions/lib/account.js');

const AUTH = 'http://127.0.0.1:9099/identitytoolkit.googleapis.com/v1', fn = name => `http://127.0.0.1:5001/${LOCAL_PROJECT}/us-central1/${name}`;
const read = { protocolVersion: 1 }, CITY = 'tr-04-agri', network = trRoadNetwork();
async function post(url, data, token) {
  const r = await fetch(url, { method: 'POST', redirect: 'error', signal: AbortSignal.timeout(60000), body: JSON.stringify(data),
    headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: `Bearer ${token}` } : {}) } });
  return { status: r.status, body: await r.json() };
}

test('rewarded ads on the emulators', { timeout: 240000 }, async t => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore(), created = [], cleanup = [db.doc('v2FakeAds/keys')];
  try {
    const world = devWorldDocuments(), economy = world.find(d => d.path === 'v2WorldConfig/lc_dev_economy_v1').data;
    for (const { path, data } of world) {
      const ref = db.doc(path), current = (await ref.get()).data();
      if (current === undefined) { await ref.create(data); created.push(ref); } else assert.equal(canonicalJson(current, 65536), canonicalJson(data, 65536), path);
    }
    const ads = await fakeAdNetwork(db), tell = async (query, method = 'GET') => { const r = await fetch(`${fn('adRewardCallback')}?${query}`, { method, redirect: 'error', signal: AbortSignal.timeout(30000) }); return [r.status, await r.text()]; };
    const player = async name => {
      const signed = (await post(`${AUTH}/accounts:signUp?key=demo-key`, { returnSecureToken: true })).body, uid = signed.localId, auth = { uid }, cid = companyIdForUid(uid), root = db.doc(`v2Companies/${cid}`);
      cleanup.push(root, db.doc(`v2Players/${uid}`)); let n = 0;
      const call = async (callable, payload, key = `k_${n++}`) => (await post(fn(callable), { data: payload === undefined ? read : { protocolVersion: 1, idempotencyKey: key, payload } }, signed.idToken)).body;
      const ok = async (...args) => { const body = await call(...args); assert.ok(body.result, `${args[0]}: ${JSON.stringify(body)}`); return body.result.result; };
      await ok('ensurePlayerIdentity'); await ok('createCompany', { name }); await ok('initializeCompanyEconomy', {});
      await root.collection('entitlements').doc('rich').create({ schemaVersion: 1, approval: 'synthetic_emulator_only', ownerUid: uid, companyId: cid, configVersion: economy.version,
        configHash: configHash(economy), currency: 'LGC', scale: 2, delta: 20000000, xpDelta: economy.thresholds.at(-1), reason: 'synthetic_reward' });
      await runEconomyCommand(db, auth, { protocolVersion: 1, idempotencyKey: 'rich', payload: {} }, { kind: 'entitlement', id: 'rich' });
      const now = Timestamp.now();
      await root.collection('state').doc('cities').set({ schemaVersion: 1, rulesVersion: 'city_unlock_v1', headquartersCityId: 'tr-06-ankara', freeNeighbourCityIds: freeNeighbourCityIds(network, 'tr-06-ankara'),
        unlockedCityIds: [], selectedAt: now, updatedAt: now });
      return { uid, auth, root, call, ok, code: async (...args) => (await call(...args)).error?.details?.code,
        place: async placement => (await ok('getMyAdRewards')).places.find(p => p.placement === placement),
        balance: async () => (await root.collection('state').doc('finance').get()).data().balance,
        rows: async reason => (await root.collection('ledger').where('reason', '==', reason).get()).size };
    };
    const [me, other, gone] = await Promise.all([player('Ad Login'), player('Ad City'), player('Ad Gone')]);

    await t.test('login: nothing before the signed message, once after it, whoever asks and however often', async () => {
      assert.equal(await me.code('beginAdReward', { placement: 'login_double' }), 'AD_REWARD_NOT_AVAILABLE');
      const { dayKey } = dayWindow(Date.now()), start = await me.balance(); await me.ok('claimLoginReward', { dayKey });
      const { amount } = (await me.place('login_double')).offer; assert.equal(Number(amount), await me.balance() - start, 'exactly what the reward paid');
      const starts = (await Promise.all([1, 2, 3].map(() => me.call('beginAdReward', { placement: 'login_double' })))).map(b => b.result?.result.adRewardId).filter(Boolean);
      assert.equal(new Set(starts).size, 1, 'two devices at once share one number'); const adRewardId = starts[0], before = await me.balance();
      assert.deepEqual(await tell(ads.watched(adRewardId, { adUnit: '9999999999' })), [200, '']);
      assert.deepEqual(await tell(ads.watched(adRewardId).replace('reward_amount=1', 'reward_amount=5')), [403, '']);
      assert.deepEqual(await tell('hello'), [400, '']); assert.equal((await tell(ads.watched(adRewardId), 'POST'))[0], 405);
      assert.equal(await me.code('claimAdReward', { adRewardId }), 'AD_REWARD_PENDING');
      assert.deepEqual(await tell(ads.watched(adRewardId)), [200, '']);
      assert.equal((await me.place('login_double')).session.status, 'watched');
      assert.equal(await other.code('claimAdReward', { adRewardId }), 'AD_REWARD_NOT_FOUND');
      const claims = await Promise.all([1, 2, 3, 4].map(() => me.call('claimAdReward', { adRewardId })));
      assert.equal(claims.filter(b => b.result).length, 1, JSON.stringify(claims));
      assert.equal(await me.balance(), before + Number(amount)); assert.equal(await me.rows('login_reward_ad'), 1);
      assert.deepEqual(await tell(ads.watched(adRewardId)), [200, '']); assert.equal(await me.balance(), before + Number(amount), 'the message again');
      assert.equal(await me.code('beginAdReward', { placement: 'login_double' }), 'AD_REWARD_LIMIT_REACHED');
    });

    await t.test('city: an encoded message, half the price, one city for one ad', async () => {
      const full = cityTerms(network, CITY).priceMinor, before = await other.balance();
      assert.equal((await other.ok('getMyCityState')).cities.find(c => c.cityId === CITY).adPrice, String(full / 2));
      const { adRewardId } = await other.ok('beginAdReward', { placement: 'city_half_price', cityId: CITY });
      assert.deepEqual(await tell(ads.watched(adRewardId, { extra: '&reward_note=a%20b', decoded: true })), [200, '']);
      const both = await Promise.all([CITY, 'tr-76-igdir'].map(cityId => other.call('unlockCity', { cityId, adRewardId })));
      assert.equal(both.filter(b => b.result).length, 1, JSON.stringify(both));
      const opened = both.find(b => b.result).result.result, list = cityTerms(network, opened.cityId).priceMinor;
      assert.deepEqual([opened.price, opened.listPrice], [String(list / 2), String(list)]); assert.equal(await other.balance(), before - list / 2);
      assert.equal(await other.rows('city_unlock'), 1);
    });

    await t.test('a deleted account leaves no number behind', async () => {
      const { adRewardId } = await gone.ok('beginAdReward', { placement: 'city_half_price', cityId: CITY }), ref = db.doc(`v2AdRewards/${adRewardId}`);
      assert.ok((await ref.get()).exists);
      await deleteMyAccountCommand(db, gone.auth, { protocolVersion: 1, confirmation: 'DELETE_MY_ACCOUNT' }, async () => {});
      assert.ok(!(await ref.get()).exists); assert.deepEqual(await tell(ads.watched(adRewardId)), [200, '']); assert.ok(!(await ref.get()).exists);
    });
    assert.equal(FAKE_AD_UNIT.length, 10);
  } finally {
    for (const ref of cleanup) await db.recursiveDelete(ref);
    await Promise.all(created.map(ref => ref.delete()));
    await db.terminate();
    if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
