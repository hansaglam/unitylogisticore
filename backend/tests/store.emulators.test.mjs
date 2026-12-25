// STORE_PURCHASE_CONTRACT against the real Auth, Firestore and Functions emulators with the pretend store: the same purchase
// twice and at the same moment, a purchase broken off, spend and refund loops, cities opened with Altın before a pack,
// several refunds at once, account deletion, the founder's and the login Altın asked for again. Every trial ends with the
// book-keeping check: balance + Altın spent on cities = Altın that came in - Altın taken back.
import test from 'node:test';
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { Timestamp } from 'firebase-admin/firestore';
import { assertLocalEnvironment, LOCAL_PROJECT } from '../functions/lib/localEnvironment.js';
assertLocalEnvironment(process.env);
const { createLocalFirestore, initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand, readMyCompanyState } = await import('../functions/lib/company.js');
const { readMyEconomyState, runEconomyCommand } = await import('../functions/lib/economy.js');
const { provisionStarterFleet } = await import('../functions/lib/fleet.js');
const { generateContractOffers, acceptContractCommand } = await import('../functions/lib/contracts.js');
const { startDeliveryCommand, claimDeliveryRewardCommand } = await import('../functions/lib/deliveries.js');
const { unlockCityCommand } = await import('../functions/lib/cities.js');
const { freeNeighbourCityIds } = await import('../functions/lib/cityUnlockModel.js');
const { trRoadNetwork } = await import('../functions/lib/roadNetworkModel.js');
const { claimLoginRewardCommand, LOCAL_DEV_DAILY_QUEST_RULES_V4 } = await import('../functions/lib/dailyQuests.js');
const { dayWindow, previousDayKey } = await import('../functions/lib/dailyQuestsModel.js');
const { devDailyQuestRulesDocument } = await import('../functions/lib/devDailyQuests.js');
const { fakeStoreBuy, fakeStoreSet } = await import('../functions/lib/storeFake.js');
const { storeGateway } = await import('../functions/lib/storeGateway.js');
const { claimStorePurchaseCommand, readMyStore } = await import('../functions/lib/store.js');
const { purchaseKey, STORE_CATALOG_V1 } = await import('../functions/lib/storeModel.js');
const { configHash, validateConfig } = await import('../functions/lib/economyModel.js');
const { digest } = await import('../functions/lib/logisticsModel.js');
const { settlementFixtures } = await import('./settlement.fixtures.mjs');
const { candidates } = await import('./contracts.fixtures.mjs');
const { checkBooks } = await import('./store.fixtures.mjs');

const AUTH = 'http://127.0.0.1:9099/identitytoolkit.googleapis.com/v1', fn = name => `http://127.0.0.1:5001/${LOCAL_PROJECT}/us-central1/${name}`;
const read = { protocolVersion: 1 }, req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
const DAY = 86400000, code = c => e => e.details?.code === c;
const [EGE, KARADENIZ, ANADOLU] = STORE_CATALOG_V1.packs.map(p => p.productId);
const LONELY = ['tr-04-agri', 'tr-76-igdir', 'tr-36-kars', 'tr-75-ardahan', 'tr-30-hakkari', 'tr-73-sirnak', 'tr-13-bitlis', 'tr-49-mus'];
async function post(url, data, token) {
  const r = await fetch(url, { method: 'POST', redirect: 'error', signal: AbortSignal.timeout(60000), body: JSON.stringify(data),
    headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: `Bearer ${token}` } : {}) } });
  return { status: r.status, body: await r.json() };
}

/** The synthetic delivery catalogue with a wallet of the game's size. */
function storeFixtures(version) {
  const f = settlementFixtures(version); Object.assign(f.economy, { currency: 'LGC', startingBalance: 1500000, maxBalance: 100000000000 });
  const economyHash = configHash(validateConfig(f.economy, version));
  Object.assign(f.costCatalog, { economyHash, currency: 'LGC', maxCost: f.economy.maxBalance });
  Object.assign(f.config, { economyHash, costCatalogHash: digest(f.costCatalog) });
  Object.assign(f.rules, { economyHash, contractConfigHash: digest(f.config) });
  return f;
}

test('store on the emulators', { timeout: 240000, concurrency: 3 }, async t => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore(), cleanup = [], undo = [], network = trRoadNetwork(), version = `store_${randomUUID()}`, f = storeFixtures(version);
  const founderSetting = db.doc('v2WorldConfig/founder_reward'), founderFrom = change => (cleanup.push(founderSetting), founderSetting.set({ schemaVersion: 2, cutoffAt: Timestamp.fromMillis(Date.now() + 3600000), amount: 1500000, gold: 50, currency: 'LGC', scale: 2, ...change }));
  const buy = async (productId, options) => { const b = await fakeStoreBuy(db, { productId, ...options }); b.key = purchaseKey(b.store, b.transactionId);
    b.record = db.doc(`v2StorePurchases/${b.key}`); cleanup.push(b.record, db.doc(`v2FakeStore/${b.store}_${b.transactionId}`)); return b; };
  const refund = (b, milli) => fakeStoreSet(db, b.store, b.transactionId, milli === undefined ? 'refunded' : 'purchased', milli);
  async function player({ hq = 'tr-06-ankara', signedIn = false, founder = false } = {}) {
    const signed = signedIn ? (await post(`${AUTH}/accounts:signUp?key=synthetic-key`, { returnSecureToken: true })).body : null;
    const uid = signed?.localId ?? `store_${randomUUID().replaceAll('-', '')}`, auth = { uid }, root = db.doc(`v2Companies/${companyIdForUid(uid)}`);
    cleanup.push(root, db.doc(`v2Players/${uid}`), db.doc(`users/${uid}`));
    if (founder) await db.doc(`users/${uid}`).set({ money: 1 });
    await initializeIdentity(db, auth, read); await createCompanyCommand(db, auth, req('company', { name: 'Paket Lojistik' }));
    const start = key => runEconomyCommand(db, auth, req(key), { kind: 'initialize', id: version });
    if (!founder) await start('economy');
    // The city state selectHeadquarters writes, without its offer pool (this test makes its own contracts).
    if (hq) await root.collection('state').doc('cities').create({ schemaVersion: 1, rulesVersion: 'city_unlock_v1', headquartersCityId: hq,
      freeNeighbourCityIds: freeNeighbourCityIds(network, hq), unlockedCityIds: [], selectedAt: Timestamp.now(), updatedAt: Timestamp.now() });
    const all = async name => (await root.collection(name).get()).docs, state = async name => (await root.collection('state').doc(name).get()).data();
    const p = { uid, auth, root, start, token: signed?.idToken, state,
      claim: async (b, key = randomUUID()) => (await claimStorePurchaseCommand(db, auth, req(key, { store: b.store, evidence: b.evidence }))).result,
      open: async (cityId, key = randomUUID(), payWith = 'gold') => (await unlockCityCommand(db, auth, req(key, { cityId, payWith }))).result,
      /** days: how much later the player looks; the refund check runs once a day. */
      store: async (days = 0) => (await readMyStore(db, auth, read, storeGateway(db), () => Date.now() + days * DAY)).result,
      company: async () => (await readMyCompanyState(db, auth, read)).result, gold: async () => (await readMyEconomyState(db, auth, read)).result.gold,
      balance: async () => (await state('finance')).balance, spendTo: balance => root.collection('state').doc('finance').update({ balance }),
      rows: async () => (await all('ledger')).map(d => d.data()).filter(r => r.reason.startsWith('store_pack')),
      goldRows: async () => (await all('goldLedger')).map(d => d.data()),
      cities: async () => ((await state('gold'))?.openedCities ?? []).map(c => c.cityId),
      check: async label => {
        const [purchases, goldRows, goldClaims, ledger, gold, store] = await Promise.all([all('storePurchases'), all('goldLedger'), all('goldClaims'), all('ledger'), state('gold'), state('store')]);
        const records = new Map(await Promise.all(purchases.map(async d => [d.id, (await db.doc(`v2StorePurchases/${d.id}`).get()).data()])));
        checkBooks({ gold, store, goldRows: goldRows.map(d => d.data()), goldClaims: goldClaims.map(d => d.data()), lgcRows: ledger.map(d => d.data()), purchases: purchases.map(d => [d.id, d.data()]), record: key => records.get(key) }, label);
      } };
    return p;
  }
  const won = out => out.filter(o => o.status === 'fulfilled').map(o => o.value), lost = out => out.filter(o => o.status === 'rejected').map(o => o.reason.details?.code);
  try {
    for (const [collection, value] of Object.entries({ v2WorldConfig: f.economy, v2LogisticsCatalog: f.logistics, v2OperatingCostCatalog: f.costCatalog, v2ContractCatalog: f.config, v2DeliveryRules: f.rules })) {
      const ref = db.collection(collection).doc(version); cleanup.push(ref); await ref.set(value);
    }
    // Three groups that share no company and no purchase run side by side; inside a group one trial follows the other.
    const claims = async () => {
    await t.test('one purchase, eight requests at once: LGC and Altın once, every answer the same', async () => {
      for (const [productId, lgc, gold] of [[KARADENIZ, 2500000, 20], ['altin_orta', 0, 50]]) {
        const p = await player(), b = await buy(productId), start = await p.balance(), out = await Promise.all(Array.from({ length: 8 }, () => p.claim(b)));
        assert.equal(out.filter(o => o.outcome === 'granted').length, 1); assert.equal(out.filter(o => o.outcome === 'already_applied').length, 7);
        assert.equal(new Set(out.map(o => JSON.stringify({ ...o, outcome: 0 }))).size, 1);
        assert.equal(await p.balance(), start + lgc); assert.equal(await p.gold(), gold); assert.equal((await p.goldRows()).length, 1); assert.equal((await b.record.get()).data().restoreCount, 0);
        await p.check(`eight at once, ${productId}`);
      }
    });
    await t.test('two different purchases at once: both are counted', async () => {
      const p = await player(), out = await Promise.all((await Promise.all([buy('altin_kucuk'), buy('altin_orta'), buy('altin_buyuk'), buy(EGE), buy(ANADOLU)])).map(b => p.claim(b)));
      assert.ok(out.every(o => o.outcome === 'granted')); assert.equal(await p.gold(), 200); assert.equal(await p.balance(), 1500000 + 5000000); await p.check('five at once');
    });
    await t.test('one purchase, two companies at once: a pack pays one and only opens the other; Altın goes to one alone', async () => {
      const pair = [await player(), await player()], b = await buy(ANADOLU), out = await Promise.all(pair.map(p => p.claim(b)));
      assert.deepEqual(out.map(o => o.outcome).sort(), ['granted', 'restored']); assert.equal((await b.record.get()).data().restoreCount, 1);
      assert.equal((await Promise.all(pair.map(p => p.rows()))).flat().length, 1);
      for (const p of pair) assert.equal((await p.company()).packBadge.badgeId, 'anatolian_line');
      const g = await buy('altin_buyuk'), gold = await Promise.allSettled(pair.map(p => p.claim(g)));
      assert.equal(won(gold).length, 1); assert.deepEqual(lost(gold), ['STORE_PURCHASE_USED']); assert.deepEqual((await Promise.all(pair.map(p => p.gold()))).sort((x, y) => x - y), [0, 130]);
      for (const p of pair) await p.check('two companies');
    });
    await t.test('broken off in the middle: nothing half done is left, and the same evidence finishes the job', async () => {
      for (const productId of [KARADENIZ, 'altin_kucuk']) {
        const p = await player(), b = await buy(productId), start = await p.balance();
        const broken = new Proxy(db, { get(target, key) {
          if (key === 'runTransaction') return (cb, options) => target.runTransaction(async tx => { const out = await cb(tx); if (options?.readOnly) return out; throw Error('controlled break'); }, options);
          const v = target[key]; return typeof v === 'function' ? v.bind(target) : v; } });
        await assert.rejects(claimStorePurchaseCommand(broken, p.auth, req('broken', { store: b.store, evidence: b.evidence }), storeGateway(db)), code('INTERNAL'));
        assert.equal(await p.balance(), start); assert.equal(await p.gold(), 0); assert.deepEqual(await p.rows(), []); assert.equal((await b.record.get()).exists, false); assert.equal(await p.state('store'), undefined);
        assert.equal((await p.claim(b, 'broken')).outcome, 'granted', 'the same key works'); assert.equal((await p.claim(b)).outcome, 'already_applied');
        assert.equal(await p.gold(), 20); await p.check(`broken off, ${productId}`);
      }
    });
    await t.test('over HTTP: forged evidence, another app or product and extra fields are refused; the real one is finished after a break', async () => {
      const p = await player({ hq: null, signedIn: true }), b = await buy(ANADOLU, { state: 'pending' });
      const claim = (payload, key = randomUUID()) => post(fn('claimStorePurchase'), { data: req(key, payload) }, p.token);
      const refused = async (payload, expected) => { const r = await claim(payload); assert.equal(r.body.error?.details?.code, expected, JSON.stringify(r.body)); };
      await refused({ store: 'apple', evidence: b.evidence.slice(0, -4) + '0000' }, 'STORE_EVIDENCE_INVALID');
      await refused({ store: 'google', evidence: b.evidence }, 'STORE_EVIDENCE_INVALID');
      await refused({ store: 'apple', evidence: (await buy(ANADOLU, { appId: 'com.someone.else' })).evidence }, 'STORE_EVIDENCE_INVALID');
      await refused({ store: 'apple', evidence: (await buy('gold_100')).evidence }, 'STORE_EVIDENCE_INVALID');
      await refused({ store: 'apple', evidence: b.evidence, gold: 999 }, 'INVALID_ARGUMENT');
      const good = { store: 'apple', evidence: b.evidence };
      assert.equal((await post(fn('claimStorePurchase'), { data: req('x', good) })).body.error.details.code, 'UNAUTHENTICATED');
      await refused(good, 'STORE_PURCHASE_PENDING');
      await fakeStoreSet(db, 'apple', b.transactionId, 'purchased'); await refused(good, 'HEADQUARTERS_REQUIRED');
      assert.equal((await b.record.get()).exists, false); assert.equal(await p.state('store'), undefined);
      await p.root.collection('state').doc('cities').create({ schemaVersion: 1, rulesVersion: 'city_unlock_v1', headquartersCityId: 'tr-34-istanbul',
        freeNeighbourCityIds: freeNeighbourCityIds(network, 'tr-34-istanbul'), unlockedCityIds: [], selectedAt: Timestamp.now(), updatedAt: Timestamp.now() });
      const shown = async () => (await post(fn('getMyStore'), { data: read }, p.token)).body.result.result, card = (await shown()).packs[2];
      assert.deepEqual([card.status, card.offer.openCityCount, card.offer.totalLgc], ['available', 9, '3930000']);
      // The answer is lost and the phone sends the same evidence again with a new key.
      const first = (await claim(good)).body.result.result, second = (await claim(good)).body.result.result;
      assert.deepEqual([first.outcome, first.lgc, second.outcome], ['granted', '3930000', 'already_applied']); assert.equal(second.balance, first.balance);
      assert.equal((await shown()).packs[2].status, 'owned');
      // Altın and a city for it, over HTTP too.
      assert.equal((await claim({ store: 'apple', evidence: (await buy('altin_kucuk')).evidence })).body.result.result.goldBalance, 20);
      const unlocked = await post(fn('unlockCity'), { data: req('city', { cityId: LONELY[0], payWith: 'gold' }) }, p.token); assert.equal(unlocked.body.result.result.goldBalance, 10, JSON.stringify(unlocked.body));
      const cities = (await post(fn('getMyCityState'), { data: read }, p.token)).body.result.result; assert.equal(cities.cityGoldPrice, 10);
      for (const id of [LONELY[0], ...STORE_CATALOG_V1.packs[2].cityIds]) assert.equal(cities.cities.find(c => c.cityId === id).open, true, id);
      assert.equal((await post(fn('getMyEconomyState'), { data: read }, p.token)).body.result.result.gold, 10); await p.check('over HTTP');
    });
    await t.test('Altın for one city, five requests at once: one city opens, for ten Altın', async () => {
      const p = await player(); await p.claim(await buy('altin_kucuk')); await p.open(LONELY[0]);
      const out = await Promise.allSettled(LONELY.slice(1, 6).map(city => p.open(city)));
      assert.equal(won(out).length, 1); assert.ok(lost(out).every(c => c === 'INSUFFICIENT_GOLD'), String(lost(out))); assert.equal(await p.gold(), 0); assert.equal((await p.cities()).length, 2);
      const same = await player(); await same.claim(await buy('altin_kucuk')); const twice = await Promise.allSettled([1, 2, 3].map(() => same.open(LONELY[0])));
      assert.equal(won(twice).length, 1); assert.deepEqual([...new Set(lost(twice))], ['CITY_ALREADY_OPEN']); assert.equal(await same.gold(), 10);
      await p.check('five cities at once'); await same.check('one city three times');
    });
    };
    const refunds = async () => {
    await t.test('buy, spend, refund, buy again: nothing is left for free, neither Altın cities nor LGC', async () => {
      const p = await player();
      for (let day = 1; day <= 3; day++) {
        const b = await buy('altin_orta'); await p.claim(b); for (const city of LONELY.slice(0, 5)) await p.open(city);
        assert.equal(await p.gold(), 0); await refund(b); const shop = await p.store(day * 2);
        assert.deepEqual([shop.goldBalance, await p.cities(), shop.refunds.at(-1).takenGold, shop.refunds.at(-1).closedCityIds.length], [0, [], 50, 5]); await p.check(`Altın round ${day}`);
        await assert.rejects(p.claim(b), code('STORE_PURCHASE_REFUNDED'));
      }
      const q = await player(); let last = await buy(ANADOLU); await q.claim(last);
      for (let day = 1; day <= 3; day++) {
        await q.spendTo(0); await refund(last); const shop = await q.store(day * 2); assert.deepEqual([shop.packs[2].status, shop.packs[2].offer.deductionLgc, shop.packs[2].offer.totalLgc], ['refunded', '3000000', '0']);
        assert.equal((await q.company()).packBadge, undefined); await q.check(`LGC round ${day}, refunded`);
        last = await buy(ANADOLU); assert.equal((await q.claim(last)).lgc, '0'); assert.equal(await q.balance(), 0); await q.check(`LGC round ${day}, bought again`);
      }
      assert.equal((await q.rows()).reduce((sum, r) => sum + r.delta, 0), 3000000);
    });
    await t.test('opened with Altın, then bought in a pack: ten Altın back, no LGC; the refund closes it with the pack', async () => {
      const p = await player(); await p.claim(await buy('altin_kucuk')); await p.open('tr-67-zonguldak'); await p.open(LONELY[0]); assert.equal(await p.gold(), 0);
      const b = await buy(KARADENIZ), out = await p.claim(b); assert.deepEqual([out.lgc, out.gold, out.goldReturn, out.goldBalance, out.goldReturnedCityIds], ['2500000', 20, 10, 30, ['tr-67-zonguldak']]);
      assert.deepEqual(await p.cities(), [LONELY[0]]); await p.check('pack after Altın'); await refund(b); const shop = await p.store(2);
      assert.deepEqual([shop.goldBalance, await p.cities(), await p.balance()], [10, [LONELY[0]], 1500000]); await p.check('pack after Altın, refunded');
    });
    await t.test('several refunds at once, whole and in part, with eight reads at the same moment: each is taken once', async () => {
      const p = await player(), bought = []; for (const productId of ['altin_kucuk', 'altin_orta', KARADENIZ, ANADOLU, 'altin_kucuk']) { bought.push(await buy(productId)); await p.claim(bought.at(-1)); }
      for (const city of LONELY) await p.open(city);
      assert.equal(await p.gold(), 110 - 80); await Promise.all([refund(bought[1]), refund(bought[2]), refund(bought[3], 50000), refund(bought[4])]);
      const views = await Promise.all(Array.from({ length: 8 }, () => p.store(2))); assert.equal(new Set(views.map(v => JSON.stringify([v.goldBalance, v.refunds.map(r => [r.takenLgc, r.takenGold, r.closedCityIds])]))).size, 1);
      // 90 Altın back of 110: 20 stay, two of the eight cities. LGC: all of Karadeniz, half of Anadolu.
      assert.deepEqual([await p.gold(), await p.cities()], [0, LONELY.slice(0, 2)]); assert.equal(await p.balance(), 1500000 + 1500000);
      assert.deepEqual(views[0].packs.map(x => x.status), ['available', 'refunded', 'owned']); assert.equal((await p.company()).packBadge.badgeId, 'anatolian_line'); await p.check('several refunds');
      // The store takes one of them back; again eight look at once.
      await fakeStoreSet(db, 'apple', bought[2].transactionId, 'purchased'); await Promise.all(Array.from({ length: 8 }, () => p.store(4)));
      assert.deepEqual([await p.gold(), await p.balance(), (await p.store(4)).packs[1].status], [20, 1500000 + 1500000 + 2500000, 'owned']); await p.check('refund taken back');
    });
    await t.test('a claim while refunds are being settled: no Altın and no city is counted twice', async () => {
      const p = await player(), first = await buy('altin_buyuk'); await p.claim(first); for (const city of LONELY) await p.open(city);
      await refund(first); const next = await buy('altin_orta'), out = await Promise.allSettled([p.store(2), p.claim(next), p.store(2), p.open('tr-62-tunceli'), p.store(2)]);
      assert.ok(lost(out).every(c => ['INSUFFICIENT_GOLD', 'RETRY_LATER'].includes(c)), String(lost(out))); await p.store(4); await p.check('claim beside refunds');
      assert.equal(await p.gold() + 10 * (await p.cities()).length, 50);
    });
    await t.test('account deleted, new account: the record stays without a name in it; packs come back, LGC and Altın do not', async () => {
      const old = await player({ signedIn: true }), b = await buy(KARADENIZ), g = await buy('altin_orta'); await old.claim(b); await old.claim(g); await old.open(LONELY[0]); await old.check('before deletion');
      const r = await post(fn('deleteMyAccount'), { data: { ...read, confirmation: 'DELETE_MY_ACCOUNT' } }, old.token); assert.equal(r.status, 200, JSON.stringify(r.body));
      assert.deepEqual(await old.root.listCollections(), []);
      for (const x of [b, g]) {
        const kept = await x.record.get(), text = JSON.stringify([x.record.path, kept.data()]);
        assert.equal(kept.exists, true); for (const secret of [old.uid, companyIdForUid(old.uid), x.transactionId, x.evidence, 'Paket']) assert.ok(!text.includes(secret));
      }
      const fresh = await player(), start = await fresh.balance(), out = await fresh.claim(b);
      assert.deepEqual([out.outcome, out.lgc, out.gold, out.openedCityIds.length], ['restored', '0', 0, 6]); assert.equal(await fresh.balance(), start); assert.equal(await fresh.gold(), 0);
      await assert.rejects(fresh.claim(g), code('STORE_PURCHASE_USED')); assert.deepEqual(await fresh.rows(), []); assert.deepEqual(await fresh.goldRows(), []); await fresh.check('after deletion');
    });
    };
    const rewards = async () => {
    await t.test('founder: 50 Altın with the LGC, once; asked for again and eight at once give nothing more', async () => {
      await founderFrom(); const p = await player({ founder: true }), out = await Promise.allSettled(Array.from({ length: 8 }, (_, i) => p.start(`race_${i}`)));
      assert.equal(won(out).length, 1); assert.equal(won(out)[0].result.balance, '3000000'); await assert.rejects(p.start('later'));
      assert.equal(await p.gold(), 50); assert.deepEqual((await p.goldRows()).map(r => [r.reason, r.source, r.delta, r.balanceAfter]), [['gold_founder', 'founder_v2', 50, 50]]);
      const { founder } = await p.company(); assert.deepEqual({ ...founder, grantedAt: 0 }, { grantedAt: 0, amountMinor: '1500000', currency: 'LGC', scale: 2, gold: 50 }); await p.check('founder');
      // It buys five cities, and a refund of something else takes the last ones first and never more than was bought.
      const b = await buy('altin_kucuk'); await p.claim(b); for (const city of LONELY.slice(0, 7)) await p.open(city);
      await assert.rejects(p.start('spent')); await refund(b); await p.store(2); assert.deepEqual([await p.gold(), await p.cities()], [0, LONELY.slice(0, 5)]); await p.check('founder, spent and refunded');
      // Nobody else gets it.
      const plain = await player(); assert.equal(await plain.gold(), 0); assert.equal('founder' in await plain.company(), false); assert.deepEqual(await plain.goldRows(), []);
    });
    await t.test('founder setting: a wrong Altın stops the old player before anything is written; the older form gives none', async () => {
      for (const change of [{ gold: 0 }, { gold: 1.5 }, { gold: '50' }, { gold: -1 }, { schemaVersion: 1 }]) {
        await founderFrom(change); const p = await player({ founder: true }); await assert.rejects(p.start('economy'), JSON.stringify(change));
        assert.equal(await p.state('gold'), undefined); assert.equal((await p.root.collection('ledger').get()).size, 0);
        await founderFrom(); assert.equal((await p.start('economy')).result.balance, '3000000', 'put right: the same request goes through'); assert.equal(await p.gold(), 50);
      }
      await founderSetting.set({ schemaVersion: 1, cutoffAt: Timestamp.fromMillis(Date.now() + 3600000), amount: 1500000, currency: 'LGC', scale: 2 });
      const p = await player({ founder: true }); await p.start('economy'); assert.equal(await p.gold(), 0); assert.equal('gold' in (await p.company()).founder, false); await p.check('older form'); await founderSetting.delete();
    });
    await t.test('login day 7: 5 Altın beside the LGC, once, also when six ask at the same moment', async () => {
      const rules = db.doc(`v2DailyQuestRules/${LOCAL_DEV_DAILY_QUEST_RULES_V4}`), saved = (await rules.get()).data(); undo.push(() => saved ? rules.set(saved) : rules.delete()); await rules.set(devDailyQuestRulesDocument(validateConfig(f.economy, version), LOCAL_DEV_DAILY_QUEST_RULES_V4));
      const p = await player(), now = Date.now(), clock = () => now, { dayKey } = dayWindow(now);
      await p.root.collection('state').doc('loginStreak').set({ schemaVersion: 1, companyId: p.root.id, lastDayKey: previousDayKey(dayKey), streakDay: 6, claims: 6, updatedAt: Timestamp.now() });
      const out = await Promise.allSettled(Array.from({ length: 6 }, (_, i) => claimLoginRewardCommand(db, p.auth, req(`login_${i}`, { dayKey }), clock)));
      assert.equal(won(out).length, 1); assert.deepEqual([...new Set(lost(out))], ['LOGIN_REWARD_CLAIMED']); const { result } = won(out)[0];
      assert.deepEqual([result.streakDay, result.rewardMinor, result.altin, result.goldBalance], [7, '1000000', 5, 5]); assert.equal(await p.gold(), 5); assert.equal(await p.balance(), 2500000);
      assert.deepEqual((await p.goldRows()).map(r => [r.reason, r.source, r.delta]), [['gold_login', `login_reward_${dayKey}`, 5]]); await p.check('login day 7');
    });
    /** One delivery from offer to arrival; the clock runs an hour behind, so the real clock of the callables is past the arrival. */
    async function deliver(p) {
      await provisionStarterFleet(db, p.auth, req('starter'), version);
      let now = Math.floor(Date.now() / 600000) * 600000 - 3600000 + 1000; const clock = () => now;
      const offers = await generateContractOffers(db, p.auth, req('g'), { configVersion: version, epoch: Math.floor(now / 600000), assets: candidates }, clock);
      const contractId = offers.result.contractIds[0]; await acceptContractCommand(db, p.auth, req('a', { contractId }), clock);
      const started = (await startDeliveryCommand(db, p.auth, req('s', { contractId, truckId: 'starter_truck', driverId: 'starter_driver' }), clock)).result;
      now = Date.parse(started.expectedArrivalAt); return { deliveryId: started.deliveryId, clock };
    }
    const scoreOf = async p => { const s = await p.state('companyScore'); return [s.total, s.components, s.inputs.peakNetWorth]; };
    let plainScore, plainPay;
    await t.test('the first delivery scores the same with and without bought LGC and Altın', async () => {
      const scores = [], pays = [];
      for (const rich of [false, true]) {
        const p = await player({ hq: 'tr-34-istanbul' }); if (rich) for (const productId of [ANADOLU, EGE, KARADENIZ, 'altin_buyuk']) await p.claim(await buy(productId));
        const d = await deliver(p), before = await p.balance();
        const paid = (await claimDeliveryRewardCommand(db, p.auth, req('c', { deliveryId: d.deliveryId }), d.clock)).result;
        scores.push(await scoreOf(p)); pays.push(Number(paid.balance) - before); if (rich) assert.equal(before, 1500000 + 3930000 + 2000000 + 2500000, 'the money itself is there'); await p.check('scored');
      }
      assert.deepEqual(scores[1], scores[0]); assert.equal(pays[1], pays[0]); [plainScore, plainPay] = [scores[0], pays[0]];
    });
    await t.test('a client that never opens the store still loses refunded purchases at its next delivery pay, and gains no points', async () => {
      const p = await player({ signedIn: true, hq: 'tr-34-istanbul' }), b = await buy(ANADOLU), g = await buy('altin_kucuk'); await p.claim(b); await p.claim(g); await p.open(LONELY[0]);
      const d = await deliver(p), before = await p.balance();
      await p.root.collection('state').doc('store').update({ refundCheckedAt: Timestamp.fromMillis(Date.now() - DAY) }); await refund(b); await refund(g);
      const r = await post(fn('claimDeliveryReward'), { data: req('c', { deliveryId: d.deliveryId }) }, p.token); assert.equal(r.status, 200, JSON.stringify(r.body));
      assert.equal(Number(r.body.result.result.balance), before - 3930000 + plainPay); assert.equal((await p.company()).packBadge, undefined); assert.deepEqual([await p.gold(), await p.cities()], [0, []]);
      assert.deepEqual((await p.rows()).map(x => x.reason).sort(), ['store_pack', 'store_pack_city', 'store_pack_refund']); assert.deepEqual(await scoreOf(p), plainScore); await p.check('at the delivery pay');
    });
    };
    await Promise.all([claims(), refunds(), rewards()]);
  } finally {
    for (const back of undo) await back(); for (const ref of cleanup) await db.recursiveDelete(ref);
    await db.terminate(); if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
