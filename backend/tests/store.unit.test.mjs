// STORE_PURCHASE_CONTRACT: the catalogue, the Altın book, and the buy / spend / refund flows against the in-memory
// Firestore, plus the proof that the pretend store is refused outside the local emulator. Every flow ends with the
// book-keeping check of store.fixtures.mjs. No Java/emulator.
import test from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { Timestamp } from 'firebase-admin/firestore';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { FakeFirestore } from './fakeFirestore.mjs';
import { checkBooks } from './store.fixtures.mjs';

const LOCAL = { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' };
Object.assign(process.env, LOCAL);
const { validateConfig, configHash, levelFor } = await import('../functions/lib/economyModel.js');
const { CommandError } = await import('../functions/lib/commands.js');
const { companyIdForUid, readFoundation, readMyCompanyState } = await import('../functions/lib/company.js');
const { readMyEconomyState } = await import('../functions/lib/economy.js');
const C = await import('../functions/lib/cities.js');
const G = await import('../functions/lib/goldModel.js');
const M = await import('../functions/lib/storeModel.js');
const { purchasedLgcMinor } = await import('../functions/lib/storeState.js');
const { closedStore, storeGateway } = await import('../functions/lib/storeGateway.js');
const Fake = await import('../functions/lib/storeFake.js');
const S = await import('../functions/lib/store.js');
const { cityTerms, cityTermsTable, freeNeighbourCityIds } = await import('../functions/lib/cityUnlockModel.js');
const { trRoadNetwork } = await import('../functions/lib/roadNetworkModel.js');
const { LIVE_CALLABLES, LIVE_CLOSED_CALLABLES } = await import('../functions/lib/liveCallables.js');

const network = trRoadNetwork(), R = M.STORE_CATALOG_V1, DAY = 86400000, T0 = 1_800_000_000_000;
const [EGE, KARADENIZ, ANADOLU] = R.packs, [KUCUK, ORTA, BUYUK] = R.goldProducts;
const priceOf = id => cityTerms(network, id).priceMinor, worth = ids => ids.reduce((sum, id) => sum + priceOf(id), 0);
const code = c => e => e.details?.code === c;
const read = { protocolVersion: 1 };
const economyDoc = {
  schemaVersion: 1, version: 'synthetic_economy_v1', approval: 'synthetic_emulator_only', currency: 'LGC', scale: 2,
  maxBalance: 100000000000, startingBalance: 1500000, maxXp: 1000000, initialXp: 0,
  thresholds: [0, 100, 250, 500, 850, 1300, 1900, 2600, 3500, 4600], rulesVersion: 'synthetic_v1',
};
const economy = validateConfig(economyDoc, economyDoc.version);

/** One database, one pretend store (a plain map behind the real interface) and any number of players. */
function world() {
  const at = { now: T0 }, db = new FakeFirestore(() => at.now), rows = new Map(), asked = [], silent = new Set();
  let down = false, n = 0;
  const gateway = {
    async verify(store, evidence) { if (down) throw Error('no network'); const row = rows.get(evidence); if (!row || row.store !== store) throw new CommandError('STORE_EVIDENCE_INVALID'); return { ...row }; },
    async state(store, id) { asked.push(id); if (down || silent.has(id)) throw Error('no network'); const row = [...rows.values()].find(r => r.transactionId === id && r.store === store); return { state: row.state, refundMilli: row.refundMilli }; },
  };
  return {
    at, db, asked, silent, gateway, down: v => { down = v; },
    /** A payment in the pretend store; returns its number. */
    pay: (productId, change = {}) => { const id = change.transactionId ?? `10000000000${++n}`; rows.set(`ev_${id}`, { store: 'apple', transactionId: id, productId, quantity: 1, environment: 'fake', state: 'purchased', refundMilli: 0, ...change }); return id; },
    refund: (id, refundMilli = 100000) => { const row = rows.get(`ev_${id}`); row.state = refundMilli === 100000 ? 'refunded' : 'purchased'; row.refundMilli = refundMilli; },
    approve: id => { rows.get(`ev_${id}`).state = 'purchased'; },
    record: (id, store = 'apple') => db.get(`v2StorePurchases/${M.purchaseKey(store, id)}`),
    player(uid, { hq = 'tr-06-ankara', unlocked = [], balance = 1500000, level = 1, gold = 0 } = {}) {
      const co = companyIdForUid(uid), root = `v2Companies/${co}`, ts = Timestamp.fromMillis(T0), auth = { uid };
      db.seed(`v2Players/${uid}`, { schemaVersion: 1, authUid: uid, identityStatus: 'active', createdAt: ts, companyId: co });
      db.seed(root, { schemaVersion: 1, ownerUid: uid, name: 'Synthetic Pack', bootstrapStatus: 'economy_ready', createdAt: ts });
      db.seed(`v2WorldConfig/${economy.version}`, economyDoc);
      const common = { schemaVersion: 1, configVersion: economy.version, configHash: configHash(economy), updatedAt: ts };
      const xp = economyDoc.thresholds[level - 1];
      db.seed(`${root}/state/finance`, { ...common, balance, currency: 'LGC', scale: 2 });
      db.seed(`${root}/state/progression`, { ...common, xp, level: levelFor(xp, economy), rulesVersion: economy.rulesVersion });
      if (hq) db.seed(`${root}/state/cities`, { schemaVersion: 1, rulesVersion: 'city_unlock_v1', headquartersCityId: hq,
        freeNeighbourCityIds: freeNeighbourCityIds(network, hq), unlockedCityIds: unlocked, selectedAt: ts, updatedAt: ts });
      if (gold) { // the founder's gift, the way initialize writes it
        db.seed(`${root}/state/gold`, { schemaVersion: 1, rulesVersion: R.version, balance: gold, received: gold, takenBack: 0, openedCities: [], entries: 0, updatedAt: ts });
        db.seed(`${root}/goldLedger/f`, { schemaVersion: 1, operationId: 'f', reason: 'gold_founder', delta: gold, balanceAfter: gold, source: 'founder_v2', rulesVersion: R.version, committedAt: ts });
        db.seed(`${root}/goldClaims/founder_v2`, { schemaVersion: 1, source: 'founder_v2', operationId: 'f', committedAt: ts });
      }
      let k = 0;
      const under = name => [...db.docs.entries()].filter(([p]) => p.startsWith(`${root}/${name}/`)).map(([p, d]) => [p.split('/').at(-1), d]);
      const p = {
        uid, co, root, auth,
        claim: async (id, key = `k${++k}`, store = 'apple') => { const out = (await S.claimStorePurchaseCommand(db, auth, { protocolVersion: 1, idempotencyKey: key, payload: { store, evidence: `ev_${id}` } }, gateway, () => at.now)).result; p.check(`claim ${id}`); return out; },
        store: async () => { const out = (await S.readMyStore(db, auth, read, gateway, () => at.now)).result; p.check('store read'); return out; },
        pack: async def => (await p.store()).packs.find(x => x.packId === def.packId),
        unlock: async (cityId, payWith) => { const out = (await C.unlockCityCommand(db, auth, { protocolVersion: 1, idempotencyKey: `u${++k}`, payload: { cityId, ...(payWith ? { payWith } : {}) } })).result; p.check(`open ${cityId}`); return out; },
        open: async () => new Set((await C.readMyCityState(db, auth, read)).result.cities.filter(c => c.open).map(c => c.cityId)),
        badge: async () => (await readMyCompanyState(db, auth, read)).result.packBadge,
        balance: () => db.get(`${root}/state/finance`).balance,
        gold: () => db.get(`${root}/state/gold`),
        goldBalance: () => db.get(`${root}/state/gold`)?.balance ?? 0,
        goldCities: () => (db.get(`${root}/state/gold`)?.openedCities ?? []).map(c => c.cityId),
        spendTo: v => db.seed(`${root}/state/finance`, { ...db.get(`${root}/state/finance`), balance: v }),
        doc: () => db.get(`${root}/state/store`),
        ledger: () => under('ledger').map(([, d]) => [d.reason, d.delta]),
        goldLedger: () => under('goldLedger').map(([, d]) => [d.reason, d.delta]),
        owed: async () => (await p.store()).refunds.map(r => [r.owedLgc, r.owedGold]),
        check: label => checkBooks({ gold: p.gold(), goldRows: under('goldLedger').map(([, d]) => d), goldClaims: under('goldClaims').map(([, d]) => d), lgcRows: under('ledger').map(([, d]) => d),
          store: p.doc(), purchases: under('storePurchases'), record: key => db.get(`v2StorePurchases/${key}`) }, `${uid}, ${label}`),
      };
      return p;
    },
  };
}
/** Cities nobody starts with, no pack holds and that are not next to the headquarters used here. */
const LONELY = ['tr-04-agri', 'tr-76-igdir', 'tr-36-kars', 'tr-75-ardahan', 'tr-30-hakkari', 'tr-73-sirnak', 'tr-13-bitlis', 'tr-49-mus'];

test('catalogue: three packs without a shared city, three Altın products that divide by the city price; no real-money price anywhere', async () => {
  assert.deepEqual(R.packs.map(p => [p.packId, p.productId, p.cityIds.length, p.baseMinor, p.gold, p.badgeId, p.featured]), [
    ['ege_hatti_v1', 'ege_hatti_pack', 5, 2000000, 0, null, false],
    ['karadeniz_hatti_v1', 'karadeniz_hatti_pack', 6, 2500000, 20, null, true],
    ['anadolu_hatti_v1', 'anadolu_hatti_pack', 10, 3000000, 0, 'anatolian_line', false]]);
  assert.deepEqual(R.goldProducts.map(p => [p.productId, p.gold]), [['altin_kucuk', 20], ['altin_orta', 50], ['altin_buyuk', 130]]);
  assert.equal(R.cityGoldPrice, 10); assert.ok(R.goldProducts.every(p => p.gold % R.cityGoldPrice === 0), 'no Altın is left over');
  const all = R.packs.flatMap(p => p.cityIds); assert.equal(new Set(all).size, 21); assert.deepEqual(R.packs.map(p => worth(p.cityIds)), [4960000, 7440000, 15500000]);
  // Owner decision 2 (25 Dec): the price is the store's; it is in no source file and in no contract.
  const src = '../functions/src/', files = ['storeModel.ts', 'storeState.ts', 'store.ts', 'storeFake.ts', 'storeGateway.ts', 'goldModel.ts', 'gold.ts'].map(f => src + f);
  for (const file of [...files, '../../docs/api-contracts/STORE_PURCHASE_CONTRACT.md']) {
    assert.doesNotMatch(await readFile(new URL(file, import.meta.url), 'utf8'), /\d{2,3}[,.]99|499|\bTRY\b|₺|\d\s?TL\b/, file);
  }
});

test('what a pack brings: a closed city opens, an open one is paid at its price, one opened with Altın gives the Altın back', () => {
  const none = M.planPack(ANADOLU, new Set(), new Set()), all = M.planPack(ANADOLU, new Set(ANADOLU.cityIds), new Set());
  assert.deepEqual([none.opened.length, none.credited.length, none.creditMinor], [10, 0, 0]);
  assert.deepEqual([all.opened.length, all.credited.length, all.creditMinor], [0, 10, 15500000]);
  const [a, b] = ANADOLU.cityIds, mixed = M.planPack(ANADOLU, new Set([a, b]), new Set([b]));
  assert.deepEqual([mixed.credited, mixed.goldReturned, mixed.opened.includes(b), mixed.opened.includes(a), mixed.creditMinor], [[a], [b], true, false, priceOf(a)]);
});

test('deduction: old debts first, never below zero, what is left stays owed', () => {
  assert.deepEqual(M.planDeduction(100, []), { settled: [], deduction: 0, net: 100 });
  assert.deepEqual(M.planDeduction(100, [{ key: 'a', owed: 30 }, { key: 'b', owed: 50 }]), { settled: [{ key: 'a', amount: 30 }, { key: 'b', amount: 50 }], deduction: 80, net: 20 });
  assert.deepEqual(M.planDeduction(100, [{ key: 'a', owed: 70 }, { key: 'b', owed: 50 }]), { settled: [{ key: 'a', amount: 70 }, { key: 'b', amount: 30 }], deduction: 100, net: 0 });
});

test('account token: a stable UUID that carries neither the UID nor the company id', () => {
  const co = companyIdForUid('someone'), token = M.accountTokenFor(co);
  assert.match(token, /^[a-f0-9]{8}-[a-f0-9]{4}-5[a-f0-9]{3}-[89ab][a-f0-9]{3}-[a-f0-9]{12}$/);
  assert.equal(token, M.accountTokenFor(co)); assert.notEqual(token, M.accountTokenFor(companyIdForUid('other')));
  assert.ok(!co.includes(token.slice(0, 8)));
});

test('Altın book: income, cities and refunds keep the rule; the last opened city closes first; a broken wallet is refused', () => {
  const book = G.openGoldBook(G.NO_GOLD);
  book.income('gold_purchase', 50); for (const id of LONELY.slice(0, 4)) book.openCity(id, 10);
  assert.deepEqual([book.state.balance, book.state.openedCities.length], [10, 4]);
  assert.throws(() => book.openCity(LONELY[0], 10), code('FAILED_PRECONDITION'), 'not twice');
  // 25 owed, 10 in the wallet: two cities, and the 5 left over stay.
  assert.deepEqual(book.refund(25), { taken: 25, closedCityIds: [LONELY[3], LONELY[2]] });
  assert.deepEqual([book.state.balance, book.state.openedCities.map(c => c.cityId)], [5, LONELY.slice(0, 2)]);
  assert.deepEqual(book.refund(100), { taken: 25, closedCityIds: [LONELY[1], LONELY[0]] }, 'never more than there is');
  assert.equal(book.state.balance, 0); assert.deepEqual(book.refund(0), { taken: 0, closedCityIds: [] });
  assert.throws(() => book.openCity(LONELY[0], 10), code('FAILED_PRECONDITION')); assert.throws(() => book.income('gold_purchase', -1), code('FAILED_PRECONDITION'));
  assert.equal(new Set(book.rows.map(r => r.source)).size, book.rows.length, 'every row its own source');
  const ts = Timestamp.fromMillis(T0), good = { schemaVersion: 1, rulesVersion: R.version, balance: 40, received: 50, takenBack: 0, openedCities: [{ cityId: LONELY[0], paidGold: 10 }], entries: 2, updatedAt: ts };
  assert.equal(G.validateGold(good).balance, 40);
  for (const bad of [{ balance: 41 }, { balance: 50 }, { received: 60 }, { takenBack: 10 }, { balance: -1 }, { balance: 39.5, received: 49.5 }, { openedCities: [] }, { extra: 1 }, { rulesVersion: 'x' },
    { openedCities: [{ cityId: LONELY[0], paidGold: 10 }, { cityId: LONELY[0], paidGold: 10 }], received: 60 }, { openedCities: [{ cityId: LONELY[0], paidGold: 0 }], received: 40 }]) {
    assert.throws(() => G.validateGold({ ...good, ...bad }), code('FAILED_PRECONDITION'), JSON.stringify(bad));
  }
});

test('before paying: what each city brings; an open city is paid at its price; the claim gives exactly that', async () => {
  const w = world(), p = w.player('istanbul', { hq: 'tr-34-istanbul' });
  const shop = await p.store(), before = shop.packs[2];
  assert.deepEqual([shop.rulesVersion, shop.headquartersRequired, shop.goldBalance, shop.cityGoldPrice, shop.refunds], ['store_catalog_v1', false, 0, 10, []]);
  assert.deepEqual(shop.packs.map(x => [x.packId, x.featured, x.badgeId, x.status, x.cityIds.length]), R.packs.map(x => [x.packId, x.featured, x.badgeId, 'available', x.cityIds.length]));
  assert.deepEqual(before.offer.cities[0], { cityId: 'tr-41-kocaeli', outcome: 'credit', credit: '930000', goldReturn: null });
  assert.ok(before.offer.cities.slice(1).every(c => c.outcome === 'open' && c.credit === null));
  assert.deepEqual({ ...before.offer, cities: 0 }, { cities: 0, openCityCount: 9, baseLgc: '3000000', cityCreditLgc: '930000', deductionLgc: '0', totalLgc: '3930000', gold: 0, goldReturn: 0, deductionGold: 0, totalGold: 0 });
  assert.equal(await p.badge(), undefined);
  const open = await p.open(), id = w.pay(ANADOLU.productId), out = await p.claim(id);
  assert.deepEqual([out.outcome, out.productId, out.packId, out.badgeId, out.lgc, out.gold], ['granted', ANADOLU.productId, ANADOLU.packId, 'anatolian_line', before.offer.totalLgc, 0]);
  assert.equal(out.balance, String(1500000 + 3930000)); assert.equal(p.balance(), 1500000 + 3930000); assert.equal(out.openCityCount, open.size + 9);
  assert.deepEqual(p.ledger(), [['store_pack', 3000000], ['store_pack_city', 930000]]); assert.deepEqual(p.goldLedger(), []);
  const after = await p.open(); for (const c of ANADOLU.cityIds) assert.ok(after.has(c), c);
  assert.deepEqual(await p.badge(), { badgeId: 'anatolian_line', grantedAt: out.grantedAt });
  const owned = await p.pack(ANADOLU);
  assert.equal(owned.status, 'owned'); assert.equal('offer' in owned, false);
  assert.deepEqual(owned.owned, { grantedAt: out.grantedAt, restored: false, openedCityIds: out.openedCityIds, creditedCityIds: ['tr-41-kocaeli'], lgc: '3930000', gold: 0 });
  await assert.rejects(p.unlock('tr-42-konya'), code('CITY_ALREADY_OPEN')); await assert.rejects(p.unlock('tr-42-konya', 'gold'), code('CITY_ALREADY_OPEN'));
});

test('all three packs in one company: each once, 21 cities, Karadeniz brings 20 Altın, only Anadolu brings the badge', async () => {
  const w = world(), p = w.player('all'), start = (await p.open()).size;
  for (const [i, def] of [EGE, KARADENIZ, ANADOLU].entries()) {
    const out = await p.claim(w.pay(def.productId)); assert.deepEqual([out.outcome, out.lgc, out.gold, out.badgeId], ['granted', String(def.baseMinor), def.gold, def.badgeId]);
    assert.equal((await p.badge())?.badgeId, i === 2 ? 'anatolian_line' : undefined);
    assert.deepEqual((await p.store()).packs.map(x => x.status), R.packs.map((_, j) => j <= i ? 'owned' : 'available'));
  }
  assert.equal((await p.open()).size, start + 21); assert.equal(p.goldBalance(), 20); assert.equal(p.balance(), 1500000 + 7500000);
  assert.deepEqual(p.goldLedger(), [['gold_pack', 20]]);
  // One refunded: only its own cities and money go.
  const ege = p.doc().packs[EGE.packId].purchaseKey; w.refund('100000000001'); w.at.now += DAY;
  assert.deepEqual((await p.store()).packs.map(x => x.status), ['refunded', 'owned', 'owned']); assert.equal((await p.open()).size, start + 16);
  assert.equal(p.balance(), 1500000 + 5500000); assert.ok(p.doc().packs[EGE.packId].closedAt); assert.equal(p.doc().packs[EGE.packId].purchaseKey, ege);
});

test('all ten cities already open: no city opens, 185,000 LGC and the badge; a refund leaves the player\'s own cities', async () => {
  const w = world(), p = w.player('full', { unlocked: [...ANADOLU.cityIds] }), { offer } = await p.pack(ANADOLU);
  assert.deepEqual([offer.openCityCount, offer.totalLgc], [0, '18500000']); assert.ok(offer.cities.every(c => c.outcome === 'credit'));
  const id = w.pay(ANADOLU.productId), out = await p.claim(id);
  assert.deepEqual([out.openedCityIds, out.creditedCityIds, out.lgc], [[], [...ANADOLU.cityIds], '18500000']);
  assert.equal(p.balance(), 1500000 + 18500000); assert.ok(await p.badge());
  w.refund(id); w.at.now += DAY; assert.equal((await p.pack(ANADOLU)).status, 'refunded');
  assert.equal(p.balance(), 1500000); const open = await p.open(); for (const c of ANADOLU.cityIds) assert.ok(open.has(c), c);
});

test('the same purchase again: another key, the same key and a lost answer give nothing twice, neither LGC nor Altın', async () => {
  for (const product of [KARADENIZ, KUCUK]) {
    const w = world(), p = w.player('again'), id = w.pay(product.productId), first = await p.claim(id, 'one'), rows = [p.ledger().length, p.goldLedger().length];
    const again = await p.claim(id, 'two');
    assert.deepEqual({ ...again, outcome: 'granted' }, first); assert.equal(again.outcome, 'already_applied');
    assert.deepEqual(await p.claim(id, 'one'), first, 'the receipt');
    assert.equal(p.goldBalance(), 20); assert.deepEqual([p.ledger().length, p.goldLedger().length], rows);
  }
});

test('refused evidence writes nothing: forged, unknown product, two of a pack, pending, refunded, no answer, no headquarters, bad payload', async () => {
  const w = world(), p = w.player('refused'), untouched = () => { assert.equal(p.balance(), 1500000); assert.equal(p.doc(), undefined); assert.equal(p.gold(), undefined); assert.equal(p.ledger().length, 0); };
  await assert.rejects(p.claim('nobody_paid_this'), code('STORE_EVIDENCE_INVALID')); untouched();
  await assert.rejects(p.claim(w.pay('gold_100')), code('STORE_EVIDENCE_INVALID')); untouched();
  await assert.rejects(p.claim(w.pay(EGE.productId, { quantity: 2 })), code('STORE_EVIDENCE_INVALID')); untouched();
  for (const quantity of [0, 11, 1.5]) await assert.rejects(p.claim(w.pay(KUCUK.productId, { quantity })), code('STORE_EVIDENCE_INVALID'), String(quantity));
  for (const product of [EGE, KUCUK]) {
    await assert.rejects(p.claim(w.pay(product.productId, { state: 'refunded', refundMilli: 100000 })), code('STORE_PURCHASE_REFUNDED')); untouched();
    const late = w.pay(product.productId, { state: 'pending' });
    await assert.rejects(p.claim(late), code('STORE_PURCHASE_PENDING')); untouched();
    w.down(true); await assert.rejects(p.claim(late), code('STORE_UNAVAILABLE')); untouched(); w.down(false);
    w.approve(late); assert.equal((await p.claim(late)).outcome, 'granted', 'approved later'); w.db.docs.delete(`${p.root}/state/store`);
    for (const path of [...w.db.docs.keys()]) if (path.startsWith(`${p.root}/`) && /\/(ledger|claims|goldLedger|goldClaims|storePurchases)\/|state\/gold$/.test(path)) w.db.docs.delete(path);
    p.spendTo(1500000);
    const homeless = w.player(`homeless_${product.productId}`, { hq: null }), shop = await homeless.store();
    assert.equal(shop.headquartersRequired, true); assert.ok(shop.packs.every(x => !('offer' in x)));
    await assert.rejects(homeless.claim(w.pay(product.productId)), code('HEADQUARTERS_REQUIRED')); assert.equal(homeless.doc(), undefined);
  }
  for (const payload of [{}, { store: 'apple' }, { store: 'steam', evidence: 'x' }, { store: 'apple', evidence: '' }, { store: 'apple', evidence: 'a b' },
    { store: 'apple', evidence: 'x'.repeat(7001) }, { store: 'apple', evidence: 'x', lgc: '1' }, { store: 'apple', evidence: 'x', gold: 130 }, { store: 'apple', evidence: 'x', productId: 'altin_buyuk' }, { store: 'apple', evidence: 7 }]) {
    await assert.rejects(S.claimStorePurchaseCommand(w.db, p.auth, { protocolVersion: 1, idempotencyKey: 'bad', payload }, w.gateway), code('INVALID_ARGUMENT'), JSON.stringify(payload).slice(0, 60));
  }
  await assert.rejects(S.claimStorePurchaseCommand(w.db, undefined, { protocolVersion: 1, idempotencyKey: 'bad', payload: { store: 'apple', evidence: 'x' } }, w.gateway), code('UNAUTHENTICATED'));
});

test('Altın products: again and again, times the quantity the store names; Altın of one purchase goes to one company only', async () => {
  const w = world(), p = w.player('buyer'), first = w.pay(KUCUK.productId), out = await p.claim(first);
  assert.deepEqual(out, { outcome: 'granted', productId: 'altin_kucuk', packId: null, badgeId: null, grantedAt: out.grantedAt, openedCityIds: [], creditedCityIds: [], goldReturnedCityIds: [],
    lgc: '0', deductionLgc: '0', balance: '1500000', currency: 'LGC', scale: 2, gold: 20, deductionGold: 0, goldReturn: 0, totalGold: 20, goldBalance: 20, openCityCount: out.openCityCount });
  assert.equal((await p.claim(w.pay(KUCUK.productId))).goldBalance, 40); assert.equal((await p.claim(w.pay(ORTA.productId))).goldBalance, 90);
  assert.equal((await p.claim(w.pay(BUYUK.productId, { quantity: 3 }))).gold, 390); assert.equal(p.goldBalance(), 480); assert.equal(p.ledger().length, 0, 'no LGC');
  const other = w.player('other'); await assert.rejects(other.claim(first), code('STORE_PURCHASE_USED')); assert.equal(other.gold(), undefined);
  assert.equal((await readMyEconomyState(w.db, p.auth, read)).result.gold, 480); assert.equal((await readMyEconomyState(w.db, other.auth, read)).result.gold, 0);
});

test('a city for 10 Altın: no level needed, no LGC moves; LGC opening stays as it was', async () => {
  const w = world(), p = w.player('opener', { gold: 20 }), [agri, igdir, kars] = LONELY, state = await C.readMyCityState(w.db, p.auth, read);
  assert.equal(state.result.cityGoldPrice, 10); assert.ok(cityTerms(network, agri).requiredLevel > 1);
  await assert.rejects(p.unlock(agri), code('LEVEL_TOO_LOW'));
  const out = await p.unlock(agri, 'gold');
  assert.deepEqual(out, { cityId: agri, payWith: 'gold', goldPrice: 10, goldBalance: 10, operationId: out.operationId, openCityCount: state.result.openCityCount + 1 }); assert.match(out.operationId, /^[a-f0-9]{64}$/);
  assert.equal(p.balance(), 1500000); assert.deepEqual(p.ledger(), []); assert.ok((await p.open()).has(agri));
  assert.deepEqual(w.db.get(`${p.root}/state/cities`).unlockedCityIds, [], 'the city document is not touched');
  await assert.rejects(p.unlock(agri, 'gold'), code('CITY_ALREADY_OPEN')); await assert.rejects(p.unlock(agri), code('CITY_ALREADY_OPEN'));
  await p.unlock(igdir, 'gold'); await assert.rejects(p.unlock(kars, 'gold'), code('INSUFFICIENT_GOLD')); assert.equal(p.goldBalance(), 0);
  for (const [city, expected] of [['tr-34-istanbul', 'CITY_ALREADY_OPEN'], ['tr-06-ankara', 'CITY_ALREADY_OPEN'], ['tr-71-kirikkale', 'CITY_ALREADY_OPEN'], ['tr-99-nowhere', 'CITY_NOT_FOUND']]) await assert.rejects(p.unlock(city, 'gold'), code(expected), city);
  await assert.rejects(w.player('homeless', { hq: null, gold: 50 }).unlock(agri, 'gold'), code('HEADQUARTERS_REQUIRED'));
  for (const payload of [{ cityId: agri, payWith: 'usd' }, { cityId: agri, payWith: null }, { cityId: agri, payWith: 'gold', goldPrice: 1 }, { payWith: 'gold' }]) {
    await assert.rejects(C.unlockCityCommand(w.db, p.auth, { protocolVersion: 1, idempotencyKey: 'bad', payload }), code('INVALID_ARGUMENT'), JSON.stringify(payload));
  }
  await assert.rejects(C.selectHeadquartersCommand(w.db, p.auth, { protocolVersion: 1, idempotencyKey: 'hq', payload: { cityId: agri, payWith: 'gold' } }), code('INVALID_ARGUMENT'));
  // The same request again answers from the receipt, it does not pay twice.
  const q = w.player('replay', { gold: 50 }), send = () => C.unlockCityCommand(w.db, q.auth, { protocolVersion: 1, idempotencyKey: 'once', payload: { cityId: agri, payWith: 'gold' } });
  assert.deepEqual(await send(), await send()); assert.equal(q.goldBalance(), 40);
});

test('opened with Altın first, then the pack: 10 Altın come back, not LGC, and the city belongs to the pack', async () => {
  const w = world(), p = w.player('gold_then_pack', { gold: 30 }), [zonguldak, sinop] = ['tr-67-zonguldak', 'tr-57-sinop'];
  await p.unlock(zonguldak, 'gold'); await p.unlock(LONELY[0], 'gold'); await p.unlock(sinop, 'gold');
  const { offer } = await p.pack(KARADENIZ), row = id => offer.cities.find(c => c.cityId === id);
  assert.deepEqual(row(zonguldak), { cityId: zonguldak, outcome: 'gold_return', credit: null, goldReturn: 10 }); assert.equal(row('tr-28-giresun').outcome, 'open');
  assert.deepEqual([offer.openCityCount, offer.cityCreditLgc, offer.totalLgc, offer.gold, offer.goldReturn, offer.totalGold], [4, '0', '2500000', 20, 20, 40]);
  const id = w.pay(KARADENIZ.productId), open = (await p.open()).size, out = await p.claim(id);
  assert.deepEqual([out.lgc, out.gold, out.goldReturn, out.goldBalance, out.goldReturnedCityIds.toSorted(), out.creditedCityIds], ['2500000', 20, 20, 40, [sinop, zonguldak], []]);
  assert.deepEqual([out.openedCityIds.length, out.openCityCount], [6, open + 4]); assert.deepEqual(p.goldCities(), [LONELY[0]]);
  assert.deepEqual(p.goldLedger().slice(-3), [['gold_city_return', 10], ['gold_city_return', 10], ['gold_pack', 20]]);
  // A refund closes them with the pack; the Altın that came back is the player's own.
  w.refund(id); w.at.now += DAY; await p.store(); const now = await p.open();
  assert.ok(!now.has(zonguldak) && !now.has(sinop) && now.has(LONELY[0])); assert.equal(p.goldBalance(), 20);
});

test('Altın refunded: the wallet first, then the cities opened last, one by one; what is left over stays; no debt', async () => {
  const w = world(), p = w.player('gold_refund', { gold: 50 }), id = w.pay(BUYUK.productId); await p.claim(id);
  for (const city of LONELY) await p.unlock(city, 'gold');
  assert.equal(p.goldBalance(), 100); w.asked.length = 0; w.refund(id);
  assert.deepEqual((await p.store()).refunds, [], 'not asked before a day has passed'); assert.equal(w.asked.length, 0); w.at.now += DAY;
  const shop = await p.store(); // 130 owed, 100 there: three cities
  assert.deepEqual(shop.refunds, [{ productId: 'altin_buyuk', refundedAt: new Date(w.at.now).toISOString(), full: true, takenLgc: '0', owedLgc: '0', takenGold: 130, owedGold: 0, closedCityIds: LONELY.slice(-3).toReversed() }]);
  assert.deepEqual([shop.goldBalance, p.goldCities()], [0, LONELY.slice(0, 5)]); const open = await p.open();
  assert.ok(LONELY.slice(0, 5).every(c => open.has(c)) && LONELY.slice(5).every(c => !open.has(c)));
  assert.deepEqual(p.doc().debtKeys, []); const rows = p.goldLedger().length; w.at.now += DAY; await p.store(); assert.equal(p.goldLedger().length, rows, 'taken once');
  await assert.rejects(p.claim(id), code('STORE_PURCHASE_REFUNDED'));
  // A closed city can be opened again, with either money.
  await p.claim(w.pay(KUCUK.productId)); await p.unlock(LONELY[7], 'gold'); assert.ok((await p.open()).has(LONELY[7]));
});

test('buy, spend, refund, buy again: Altın never leaves a free city or a free Altın behind', async () => {
  const w = world(), p = w.player('gold_loop'); let last;
  for (let round = 1; round <= 4; round++) {
    last = w.pay(ORTA.productId); const out = await p.claim(last); assert.deepEqual([out.gold, out.deductionGold, out.goldBalance], [50, 0, 50], `round ${round}`);
    for (const city of LONELY.slice(0, 5)) await p.unlock(city, 'gold');
    w.refund(last); w.at.now += DAY; const shop = await p.store(); assert.equal(shop.goldBalance, 0); assert.deepEqual(p.goldCities(), []);
    assert.ok(LONELY.every(c => !w.db.get(`${p.root}/state/cities`).unlockedCityIds.includes(c)));
  }
  assert.equal((await p.store()).refunds.length, 4);
});

test('several purchases refunded on the same day, Altın and packs together', async () => {
  const w = world(), p = w.player('many', { gold: 50 }), ids = [KUCUK, ORTA, KARADENIZ, ANADOLU, KUCUK].map(x => w.pay(x.productId));
  for (const id of ids) await p.claim(id);
  for (const city of LONELY) await p.unlock(city, 'gold');
  assert.equal(p.goldBalance(), 50 + 20 + 50 + 20 + 20 - 80); p.spendTo(4000000);
  for (const id of [ids[1], ids[2], ids[3], ids[4]]) w.refund(id); w.at.now += DAY;
  const shop = await p.store();
  // Left of the Altın: the founder's 50 and the first 20. 70 = seven cities, one of the eight closes.
  assert.deepEqual([shop.goldBalance, p.goldCities().length], [0, 7]); assert.deepEqual(shop.packs.map(x => x.status), ['available', 'refunded', 'refunded']);
  assert.equal(p.balance(), 0); assert.equal(await p.badge(), undefined); assert.equal(shop.refunds.length, 4);
  const owed = shop.refunds.reduce((sum, r) => sum + Number(r.owedLgc), 0); assert.equal(owed, 5500000 - 4000000); assert.equal(p.doc().purchasedMinor, owed);
  // The debt is shown before the next purchase and taken from it.
  assert.deepEqual([shop.packs[0].offer.deductionLgc, shop.packs[0].offer.totalLgc], ['1500000', '500000']);
  assert.deepEqual((await p.claim(w.pay(EGE.productId))).lgc, '500000'); assert.deepEqual(p.doc().debtKeys, []);
});

test('part of the money refunded: the same part of the LGC and Altın, rounded for the player; cities and badge stay', async () => {
  const w = world(), p = w.player('part', { hq: 'tr-34-istanbul' }), pack = w.pay(KARADENIZ.productId), badge = w.pay(ANADOLU.productId), gold = w.pay(ORTA.productId);
  for (const id of [pack, badge, gold]) await p.claim(id);
  const open = (await p.open()).size, before = p.balance(); w.refund(pack, 33333); w.refund(badge, 50000); w.refund(gold, 33333); w.at.now += DAY;
  const shop = await p.store();
  assert.deepEqual(shop.packs.slice(1).map(x => x.status), ['owned', 'owned']); assert.equal((await p.open()).size, open); assert.ok(await p.badge());
  assert.equal(before - p.balance(), Math.floor(2500000 * 0.33333) + 3930000 / 2); assert.equal(p.goldBalance(), 70 - 6 - 16); assert.ok(shop.refunds.every(r => !r.full && r.closedCityIds.length === 0));
  // Later the rest goes back too: now the pack closes and only the rest is taken.
  w.refund(pack); w.at.now += DAY; assert.equal((await p.pack(KARADENIZ)).status, 'refunded'); assert.equal(p.goldBalance(), 70 - 20 - 16);
  assert.equal(before - p.balance(), 2500000 + 3930000 / 2);
});

test('part refunded before the game heard of the purchase: it is still processed, with that part left out', async () => {
  const w = world(), p = w.player('early'), gold = await p.claim(w.pay(ORTA.productId, { refundMilli: 50000 })), pack = await p.claim(w.pay(KARADENIZ.productId, { refundMilli: 25000 }));
  assert.deepEqual([gold.gold, gold.goldBalance], [25, 25]); assert.deepEqual([pack.gold, pack.lgc, pack.openedCityIds.length], [15, '1875000', 6]);
  w.at.now += DAY; const rows = p.goldLedger().length; await p.store(); assert.equal(p.goldLedger().length, rows, 'nothing more is due');
});

test('LGC refund: asked at most once a day; cities close, badge goes, LGC back as far as the wallet reaches, the rest is owed', async () => {
  const w = world(), p = w.player('refund', { hq: 'tr-34-istanbul' }), id = w.pay(ANADOLU.productId);
  await p.claim(id); w.asked.length = 0; w.refund(id);
  assert.equal((await p.pack(ANADOLU)).status, 'owned'); w.at.now += DAY - 1; assert.equal((await p.pack(ANADOLU)).status, 'owned'); assert.equal(w.asked.length, 0);
  p.spendTo(1000000); w.at.now += 1;
  w.down(true); assert.equal((await p.pack(ANADOLU)).status, 'owned', 'a store that does not answer changes nothing'); w.down(false); assert.equal((await p.pack(ANADOLU)).status, 'owned', 'and is asked again after an hour'); w.at.now += 60 * 60 * 1000;
  const { packs, refunds } = await p.store();
  assert.equal(packs[2].status, 'refunded'); assert.deepEqual([refunds[0].takenLgc, refunds[0].owedLgc, refunds[0].closedCityIds.length], ['1000000', '2930000', 9]);
  assert.equal(p.balance(), 0); assert.equal(await p.badge(), undefined); assert.equal(p.doc().purchasedMinor, 2930000);
  const open = await p.open(); assert.ok(open.has('tr-41-kocaeli'), 'the free neighbour is the player\'s own'); assert.ok(!open.has('tr-42-konya'));
  // What is owed waits for the next purchase; it is never taken from what the player earns later.
  const asked = w.asked.length; p.spendTo(900000); await p.store(); assert.equal(w.asked.length, asked); w.at.now += DAY; await p.store(); assert.equal(p.balance(), 900000);
  assert.deepEqual(p.ledger(), [['store_pack', 3000000], ['store_pack_city', 930000], ['store_pack_refund', -1000000]]);
});

test('one silent answer: the purchases the store did answer for are settled, the silent one is asked again an hour later, not on every call', async () => {
  const w = world(), p = w.player('silent'), [a, b] = [w.pay(KUCUK.productId), w.pay(KUCUK.productId)]; await p.claim(a); await p.claim(b);
  w.refund(a); w.refund(b); w.silent.add(b); w.at.now += DAY; assert.equal((await p.store()).goldBalance, 20);
  const once = w.asked.length; await p.store(); w.at.now += 59 * 60 * 1000; await p.store(); assert.equal(w.asked.length, once, 'a silent store is left alone for an hour');
  w.silent.clear(); w.at.now += 60 * 1000; assert.equal((await p.store()).goldBalance, 0, 'not a day later'); const asked = w.asked.length; await p.store(); assert.equal(w.asked.length, asked);
});

test('buy, spend, refund, buy again: the unpaid LGC is shown before paying and taken; the loop never gives LGC twice', async () => {
  const w = world(), p = w.player('loop'); let last = w.pay(ANADOLU.productId);
  const flow = () => p.ledger().reduce((sum, [, delta]) => sum + delta, 0), given = 3000000;
  await p.claim(last); assert.equal(flow(), given);
  for (const round of [2, 3, 4]) {
    p.spendTo(0); w.refund(last); w.at.now += DAY;
    const { packs, refunds } = await p.store(), offer = packs[2].offer;
    assert.deepEqual([refunds.at(-1).owedLgc, offer.deductionLgc, offer.totalLgc], ['3000000', '3000000', '0'], `round ${round}`);
    last = w.pay(ANADOLU.productId); const out = await p.claim(last);
    assert.deepEqual([out.outcome, out.lgc, out.deductionLgc], ['granted', '0', '3000000']); assert.deepEqual((await p.store()).refunds, [], 'the settled notice is gone');
    assert.equal(p.balance(), 0); assert.equal(flow(), given, 'nothing new'); assert.ok((await p.open()).has('tr-42-konya'), 'the cities do come back');
  }
  // Part spent: only that part is held back.
  p.spendTo(1200000); w.refund(last); w.at.now += DAY;
  const half = await p.store(); assert.deepEqual([half.refunds[0].takenLgc, half.refunds[0].owedLgc, half.packs[2].offer.totalLgc], ['1200000', '1800000', '1200000']);
  assert.equal((await p.claim(w.pay(ANADOLU.productId))).balance, '1200000'); assert.equal(flow(), given); assert.equal(p.doc().purchasedMinor, 3000000);
});

test('LGC debt is taken only from LGC and Altın debt only from Altın; an Altın purchase leaves the LGC debt alone', async () => {
  const w = world(), p = w.player('units', { hq: 'tr-34-istanbul' }), id = w.pay(ANADOLU.productId); await p.claim(id); p.spendTo(0); w.refund(id); w.at.now += DAY;
  const shop = await p.store(); assert.deepEqual(shop.goldProducts.map(g => [g.deductionGold, g.totalGold, g.status]), [[0, 20, 'available'], [0, 50, 'available'], [0, 130, 'available']]);
  const out = await p.claim(w.pay(KUCUK.productId)); assert.deepEqual([out.gold, out.deductionLgc, p.goldBalance()], [20, '0', 20]); assert.deepEqual(await p.owed(), [['3930000', 0]]);
  // Altın debt cannot come up while Altın only opens cities; the rule is written for the day it can. Here one is made by hand.
  const q = w.player('gold_debt'), old = w.pay(ORTA.productId); await q.claim(old); const key = M.purchaseKey('apple', old), record = w.record(old), wallet = q.gold();
  w.db.seed(`v2StorePurchases/${key}`, { ...record, refundMilli: 100000, refundChangedAt: Timestamp.fromMillis(T0), goldReturned: 20 });
  w.db.seed(`${q.root}/state/gold`, { ...wallet, balance: 0, takenBack: 20, openedCities: [{ cityId: LONELY[0], paidGold: 30 }] }); // 30 gone into something that cannot be undone
  w.db.seed(`${q.root}/goldLedger/x`, { reason: 'gold_refund', delta: -20, source: 'x' }); w.db.seed(`${q.root}/goldClaims/x`, { source: 'x' });
  w.db.seed(`${q.root}/goldLedger/y`, { reason: 'gold_city_unlock', delta: -30, source: 'y' }); w.db.seed(`${q.root}/goldClaims/y`, { source: 'y' });
  w.db.seed(`${q.root}/state/store`, { ...q.doc(), debtKeys: [key] });
  assert.deepEqual((await q.store()).goldProducts.map(g => [g.deductionGold, g.totalGold]), [[20, 0], [30, 20], [30, 100]]);
  assert.deepEqual([(await q.claim(w.pay(KUCUK.productId))).gold, q.doc().debtKeys.length], [0, 1]);
  const paid = await q.claim(w.pay(ORTA.productId)); assert.deepEqual([paid.gold, paid.deductionGold, paid.goldBalance, q.doc().debtKeys], [40, 10, 40, []]);
});

test('refund and buy again on the same day: the old purchase is asked about at once, not tomorrow', async () => {
  const w = world(), p = w.player('sameday'), first = w.pay(ANADOLU.productId); await p.claim(first); p.spendTo(0); w.refund(first);
  const out = await p.claim(w.pay(ANADOLU.productId)); assert.deepEqual([out.outcome, out.lgc, out.deductionLgc], ['granted', '0', '3000000']);
  // Two real purchases at once (two stores): the second is refused and stays unprocessed.
  const other = w.pay(ANADOLU.productId, { store: 'google' });
  await assert.rejects(p.claim(other, 'g', 'google'), code('STORE_PACK_ALREADY_OWNED')); assert.equal(w.record(other, 'google'), undefined);
});

test('a refund the store takes back: exactly the taken LGC and Altın return; a pack city bought meanwhile is paid', async () => {
  const w = world(), p = w.player('reversed', { level: 10 }), id = w.pay(KARADENIZ.productId), gold = w.pay(KUCUK.productId), sinop = 'tr-57-sinop', ordu = 'tr-52-ordu';
  await p.claim(id); await p.claim(gold); for (const city of LONELY.slice(0, 3)) await p.unlock(city, 'gold'); p.spendTo(2000000);
  w.refund(id); w.refund(gold); w.at.now += DAY; await p.store(); assert.deepEqual([p.balance(), p.goldBalance(), p.goldCities()], [0, 0, []]);
  p.spendTo(5000000); await p.unlock(sinop); const paid = priceOf(sinop); await p.claim(w.pay(KUCUK.productId)); await p.unlock(ordu, 'gold');
  w.refund(id, 0); w.refund(gold, 0); w.at.now += DAY; const shop = await p.store(), owned = shop.packs[1];
  assert.equal(owned.status, 'owned'); assert.equal(p.balance(), 5000000 - paid + 2000000 + paid); assert.deepEqual(shop.refunds, []);
  assert.ok(owned.owned.creditedCityIds.includes(sinop) && !owned.owned.openedCityIds.includes(sinop) && owned.owned.openedCityIds.includes(ordu));
  assert.deepEqual([p.goldBalance(), p.goldCities()], [60, []], '20 of the pack, 20 + 20 bought, Ordu\'s 10 back; the closed cities do not open by themselves');
  assert.deepEqual([w.record(id).lgcReturnedMinor, w.record(id).lgcMinor, w.record(id).goldReturned], [0, 2500000 + paid, 0]);
});

test('refunded, bought again, and then the first refund is taken back: both are paid for, the pack opens once', async () => {
  const w = world(), p = w.player('both'), [a, b] = [w.pay(KARADENIZ.productId), w.pay(KARADENIZ.productId)];
  await p.claim(a); w.refund(a); w.at.now += DAY; await p.store(); await p.claim(b); assert.equal(p.balance(), 1500000 + 2500000);
  w.refund(a, 0); w.at.now += DAY; assert.equal((await p.pack(KARADENIZ)).status, 'owned'); assert.equal(p.balance(), 1500000 + 5000000); assert.equal(p.goldBalance(), 40);
  assert.equal((await p.claim(a)).outcome, 'already_applied');
  // Now the second goes back: the first one still holds the pack open.
  w.refund(b); w.at.now += DAY; const { packs, refunds } = await p.store(); assert.equal(packs[1].status, 'owned'); assert.deepEqual(refunds.map(r => r.closedCityIds), [[]]);
  assert.ok((await p.open()).has('tr-57-sinop')); assert.equal(p.balance(), 1500000 + 2500000); assert.equal(p.goldBalance(), 20);
  w.refund(a); w.at.now += DAY; assert.equal((await p.pack(KARADENIZ)).status, 'refunded'); assert.deepEqual([p.balance(), p.goldBalance()], [1500000, 0]);
});

test('restore: cities and badge to a new company, never LGC or Altın; three times; a refund closes every company', async () => {
  const w = world(), first = w.player('first'), id = w.pay(ANADOLU.productId); await first.claim(id);
  const others = ['second', 'third', 'fourth'].map(uid => w.player(uid, { hq: 'tr-34-istanbul' }));
  for (const p of others) {
    const out = await p.claim(id);
    assert.deepEqual([out.outcome, out.lgc, out.creditedCityIds], ['restored', '0', []]); assert.equal(p.balance(), 1500000); assert.equal(p.ledger().length, 0);
    assert.ok((await p.open()).has('tr-65-van')); assert.ok(await p.badge()); assert.equal((await p.pack(ANADOLU)).owned.restored, true);
  }
  await assert.rejects(w.player('fifth').claim(id), code('STORE_RESTORE_LIMIT')); assert.equal(w.record(id).restoreCount, 3);
  // One company hears of the refund; the others are closed at that moment, before they do anything.
  w.refund(id); w.at.now += DAY; assert.equal((await others[0].pack(ANADOLU)).status, 'refunded');
  for (const p of [first, ...others]) { assert.ok(!(await p.open()).has('tr-65-van'), p.uid); assert.equal(await p.badge(), undefined, p.uid); }
  assert.equal(others[0].balance(), 1500000, 'a restored company gives no LGC back'); assert.equal(first.balance(), 4500000, 'not here yet');
  assert.equal((await first.store()).refunds[0].takenLgc, '3000000'); assert.equal(first.balance(), 1500000);
  // Karadeniz' 20 Altın do not come again; a pack city the new company had opened with its own Altın gives that Altın back.
  const sea = w.pay(KARADENIZ.productId); await first.claim(sea); const next = w.player('next', { gold: 50 }); await next.unlock('tr-57-sinop', 'gold');
  const out = await next.claim(sea); assert.deepEqual([out.outcome, out.gold, out.goldReturn, out.goldBalance], ['restored', 0, 10, 50]);
});

test('no city left to open: Altın is not sold and the reason is given; a paid purchase is processed all the same', async () => {
  const w = world(), locked = [...cityTermsTable(network).values()].filter(t => !t.start && t.cityId !== 'tr-06-ankara' && !freeNeighbourCityIds(network, 'tr-06-ankara').includes(t.cityId)).map(t => t.cityId);
  const status = async p => { const s = await p.store(); return [s.lockedCityCount, ...new Set(s.goldProducts.map(g => g.status))]; };
  assert.deepEqual(await status(w.player('fresh')), [71, 'available']);
  const full = w.player('all_open', { unlocked: locked }); assert.deepEqual(await status(full), [0, 'nothing_to_open']);
  assert.equal((await full.claim(w.pay(BUYUK.productId))).goldBalance, 130, 'paid for: never refused');
  const three = locked.slice(3); assert.deepEqual(await status(w.player('enough', { unlocked: three, gold: 30 })), [3, 'gold_covers_all']); assert.deepEqual(await status(w.player('short', { unlocked: three, gold: 29 })), [3, 'available']);
  const late = w.player('late', { unlocked: three, gold: 30 }); assert.equal((await late.claim(w.pay(KUCUK.productId))).goldBalance, 50);
});

test('an old answer of the store does not undo a newer one', async () => {
  const w = world(), a = w.player('old_answer'), b = w.player('new_answer'), id = w.pay(ANADOLU.productId); await a.claim(id); await b.claim(id); w.at.now += DAY;
  const slow = { ...w.gateway, state: async () => { const answer = { state: 'purchased', refundMilli: 0 }; w.at.now += 1000; w.refund(id); await b.store(); return answer; } };
  await S.readMyStore(w.db, a.auth, read, slow, () => w.at.now);
  assert.equal(w.record(id).refundMilli, 100000); assert.equal(await a.badge(), undefined); a.check('after the old answer');
});

test('first delivery and offers: cities opened with Altın and by packs are pending new cities, and stop with a refund', async () => {
  const w = world(), p = w.player('offers', { unlocked: ['tr-40-kirsehir'], gold: 10 }), id = w.pay(ANADOLU.productId); await p.claim(id); await p.unlock(LONELY[0], 'gold');
  const access = epoch => w.db.runTransaction(async tx => { const state = await readFoundation(tx, w.db, p.uid); return C.offerCityAccess(tx, state, await C.readCityState(tx, state), epoch); });
  const seen = []; for (let epoch = 0; epoch < 14; epoch++) seen.push(...(await access(epoch)).bonusCityIds);
  assert.deepEqual([...new Set(seen)], [...freeNeighbourCityIds(network, 'tr-06-ankara'), 'tr-40-kirsehir', LONELY[0], ...ANADOLU.cityIds], 'in this order');
  const bonus = destinationCityId => w.db.runTransaction(async tx => { const state = await readFoundation(tx, w.db, p.uid);
    return (await C.prepareCityFirstDeliveryBonus(tx, state, { route: { originCityId: 'tr-06-ankara', destinationCityId }, cityAccess: pinned })).apply({ balance: String(state.economy.balance), xp: state.economy.xp }).bonuses; });
  const pinned = await access(0);
  for (const city of ['tr-65-van', LONELY[0]]) { assert.deepEqual((await bonus(city)).map(b => b.bonus), [String(cityTerms(network, city).firstDeliveryBonusMinor)]); assert.deepEqual(await bonus(city), [], 'once'); }
  w.refund(id); w.at.now += DAY; await p.store();
  assert.deepEqual(await bonus('tr-42-konya'), [], 'no bonus into a closed city'); assert.ok(!(await access(0)).openCityIds.includes('tr-42-konya'));
});

test('score: bought LGC is held out to the last unit, Altın was never in it', async () => {
  const w = world(), p = w.player('score', { hq: 'tr-34-istanbul' }), held = () => w.db.runTransaction(async tx => purchasedLgcMinor(tx, await readFoundation(tx, w.db, p.uid)));
  assert.equal(await held(), 0); await p.claim(w.pay(BUYUK.productId)); assert.equal(await held(), 0); assert.equal(p.balance(), 1500000);
  const id = w.pay(ANADOLU.productId); await p.claim(id); await p.claim(w.pay(EGE.productId)); assert.equal(p.balance() - await held(), 1500000);
  w.refund(id, 50000); w.at.now += DAY; await p.store(); assert.equal(p.balance() - await held(), 1500000);
});

test('stored documents are strict: a changed one stops the read instead of being repaired', async () => {
  const w = world(), p = w.player('strict'), id = w.pay(KARADENIZ.productId); await p.claim(id);
  const key = M.purchaseKey('apple', id), recordPath = `v2StorePurchases/${key}`, record = w.record(id), pack = p.doc(), entry = pack.packs[KARADENIZ.packId], minePath = `${p.root}/storePurchases/${key}`, mine = w.db.get(minePath);
  assert.deepEqual(Object.keys(record).sort(), ['createdAt', 'environment', 'goldAmount', 'goldReturned', 'lgcMinor', 'lgcReturnedMinor', 'productId', 'quantity', 'refundChangedAt', 'refundMilli', 'restoreCount', 'rulesVersion', 'schemaVersion', 'store', 'updatedAt']);
  const text = JSON.stringify([recordPath, record]);
  for (const secret of [id, p.uid, p.co, 'Synthetic Pack']) assert.ok(!text.includes(secret), 'the record names nobody and not the transaction number');
  const refused = async (path, good, bad, run) => { for (const change of bad) { w.db.seed(path, { ...good, ...change }); await assert.rejects(run(), code('FAILED_PRECONDITION'), JSON.stringify(change)); } w.db.seed(path, good); await run(); };
  const with_ = change => ({ packs: { [KARADENIZ.packId]: { ...entry, ...change } } });
  await refused(`${p.root}/state/store`, pack, [{ extra: 1 }, { purchasedMinor: -1 }, { debtKeys: ['x'] }, { refunds: [{}] }, { packs: { other: entry } }, with_({ openedCityIds: ['tr-34-istanbul'] }), with_({ purchaseKey: 'x' }), with_({ closedAt: 1 }), with_({ more: 1 })], p.open);
  await refused(recordPath, record, [{ lgcReturnedMinor: record.lgcMinor + 1 }, { goldReturned: 21 }, { restoreCount: 4 }, { uid: p.uid }, { environment: 'test' }, { productId: 'other' }, { quantity: 2 }, { refundMilli: 100001 }], p.open);
  await refused(minePath, mine, [{ storeRef: '100000000009' }, { granted: 1 }, { extra: 1 }, { creditedCityIds: ['tr-34-istanbul'] }, { productId: EGE.productId }], () => S.readMyStore(w.db, p.auth, read, w.gateway, () => w.at.now));
  const gold = p.gold(); await refused(`${p.root}/state/gold`, gold, [{ balance: 21 }, { received: 21 }, { openedCities: [{ cityId: 'tr-34-istanbul', paidGold: 10 }], balance: 10 }], p.open);
  // A city that is open twice over (own LGC and Altın) is a broken book, not a gift.
  w.db.seed(`${p.root}/state/cities`, { ...w.db.get(`${p.root}/state/cities`), unlockedCityIds: [LONELY[0]] }); w.db.seed(`${p.root}/state/gold`, { ...gold, balance: 10, openedCities: [{ cityId: LONELY[0], paidGold: 10 }] });
  await assert.rejects(p.open(), code('FAILED_PRECONDITION'));
});

test('LIVE: the pretend store is refused outside the local emulator, three times over, and both commands stay closed', async () => {
  const live = [{}, { GCLOUD_PROJECT: 'some-live-project', K_SERVICE: 'claimstorepurchase' }, { ...LOCAL, GCLOUD_PROJECT: 'some-live-project' }, { ...LOCAL, FUNCTIONS_EMULATOR: undefined },
    { ...LOCAL, FIRESTORE_EMULATOR_HOST: undefined }, { ...LOCAL, FIRESTORE_EMULATOR_HOST: '10.0.0.5:8080' }, { ...LOCAL, GOOGLE_APPLICATION_CREDENTIALS: 'key.json' }];
  const db = new FakeFirestore(), bought = await Fake.fakeStoreBuy(db, { productId: KUCUK.productId });
  // 1. The door: no environment but the complete emulator one leads to the pretend store.
  assert.equal((await storeGateway(db, LOCAL).verify('apple', bought.evidence)).transactionId, bought.transactionId);
  for (const env of live) {
    const gateway = storeGateway(db, env); assert.equal(gateway, closedStore, JSON.stringify(env));
    await assert.rejects(gateway.verify('apple', bought.evidence), code('STORE_UNAVAILABLE')); await assert.rejects(gateway.state('apple', bought.transactionId), code('STORE_UNAVAILABLE'));
  }
  // 2. The pretend store itself, even one that was made earlier inside the emulator.
  const w = world(), p = w.player('live'), id = w.pay(KUCUK.productId); await p.claim(id); const record = w.record(id), inside = Fake.fakeStore(db);
  const saved = { ...process.env };
  try {
    for (const env of live) {
      for (const key of Object.keys(LOCAL)) delete process.env[key];
      for (const [key, value] of Object.entries(env)) if (value !== undefined) process.env[key] = value;
      for (const run of [() => Fake.fakeStore(db), () => Fake.fakeStoreBuy(db, { productId: KUCUK.productId }), () => Fake.fakeStoreSet(db, 'apple', bought.transactionId, 'purchased'), () => inside.verify('apple', bought.evidence), () => inside.state('apple', bought.transactionId)]) {
        await assert.rejects(async () => run(), /Local isolation/, JSON.stringify(env));
      }
      // 3. A record it left behind counts for nothing.
      assert.throws(() => M.validatePurchase(record), code('FAILED_PRECONDITION'));
      for (const key of Object.keys(env)) delete process.env[key];
    }
  } finally { Object.assign(process.env, saved); }
  assert.equal(M.validatePurchase(record).environment, 'fake');
  assert.equal(M.validatePurchase({ ...record, environment: 'production' }, {}).environment, 'production', 'a real one is not refused for its environment');
  for (const name of ['getMyStore', 'claimStorePurchase']) { assert.ok(!LIVE_CALLABLES.includes(name)); assert.ok(LIVE_CLOSED_CALLABLES[name].length > 0); }
  // Only the door knows the pretend store.
  const { readdir } = await import('node:fs/promises'), src = new URL('../functions/src/', import.meta.url), users = [];
  for (const file of await readdir(src)) if (/from "\.\/storeFake"/.test(await readFile(new URL(file, src), 'utf8'))) users.push(file);
  assert.deepEqual(users, ['storeGateway.ts']);
});

test('pretend store: evidence must match its book letter by letter', async () => {
  const db = new FakeFirestore(), store = Fake.fakeStore(db), { evidence, transactionId } = await Fake.fakeStoreBuy(db, { productId: KUCUK.productId, quantity: 2 });
  const other = await Fake.fakeStoreBuy(db, { productId: KUCUK.productId, appId: 'com.someone.else' });
  const flipped = evidence.slice(0, -1) + (evidence.endsWith('0') ? '1' : '0');
  for (const bad of [flipped, evidence.replace('fake.', 'real.'), evidence.toUpperCase(), 'x', other.evidence, evidence.replace(transactionId, '123456789012')]) {
    await assert.rejects(store.verify('apple', bad), code('STORE_EVIDENCE_INVALID'), bad);
  }
  await assert.rejects(store.verify('google', evidence), code('STORE_EVIDENCE_INVALID'));
  assert.deepEqual(await store.verify('apple', evidence), { store: 'apple', transactionId, productId: 'altin_kucuk', quantity: 2, environment: 'fake', state: 'purchased', refundMilli: 0 });
  await Fake.fakeStoreSet(db, 'apple', transactionId, 'purchased', 50000); assert.deepEqual(await store.state('apple', transactionId), { state: 'purchased', refundMilli: 50000 });
  await Fake.fakeStoreSet(db, 'apple', transactionId, 'refunded'); assert.deepEqual(await store.state('apple', transactionId), { state: 'refunded', refundMilli: 100000 });
});
