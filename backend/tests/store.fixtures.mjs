// STORE_PURCHASE_CONTRACT §2, §5: the book-keeping check every store and Altın trial ends with. Plain data in, assertions
// out, so the in-memory tests and the emulator tests use the same one. It knows nothing of how the server got there.
import assert from 'node:assert/strict';

export const GOLD_IN = ['gold_purchase', 'gold_pack', 'gold_founder', 'gold_login'];
export const GOLD_BACK = ['gold_refund', 'gold_deduction'];
export const GOLD_CITY = ['gold_city_unlock', 'gold_city_return'];
const total = (rows, reasons) => rows.filter(r => !reasons || reasons.includes(r.reason)).reduce((sum, r) => sum + r.delta, 0);

/** gold: state/gold or undefined. goldRows/goldClaims, lgcRows: the ledgers. store: state/store or undefined.
 * purchases: storePurchases rows as [key, data]. record: key => the v2StorePurchases document. */
export function checkBooks({ gold, goldRows, goldClaims, lgcRows, store, purchases, record }, label = '') {
  const g = gold ?? { balance: 0, received: 0, takenBack: 0, openedCities: [] };
  const inCities = g.openedCities.reduce((sum, c) => sum + c.paidGold, 0), came = total(goldRows, GOLD_IN), back = 0 - total(goldRows, GOLD_BACK);
  // The owner's rule (25 Dec): balance + spent on cities = came in - taken back.
  assert.equal(g.balance + inCities, came - back, `${label}: balance + cities = in - back`);
  assert.ok(Number.isInteger(g.balance) && g.balance >= 0, `${label}: never below zero`);
  assert.deepEqual([g.balance, inCities, g.received, g.takenBack], [total(goldRows), 0 - total(goldRows, GOLD_CITY), came, back], `${label}: the wallet says what the ledger says`);
  assert.deepEqual(goldRows.filter(r => ![...GOLD_IN, ...GOLD_BACK, ...GOLD_CITY].includes(r.reason)), [], `${label}: no unknown reason`);
  assert.deepEqual(goldRows.map(r => r.source).sort(), goldClaims.map(c => c.source).sort(), `${label}: one claim per row`);
  // The store's side: what each purchase gave and gave back is what the ledgers moved.
  const records = purchases.filter(([, p]) => p.granted).map(([key]) => record(key)), sum = field => records.reduce((s, r) => s + r[field], 0);
  assert.equal(total(goldRows, ['gold_purchase', 'gold_pack']), sum('goldAmount'), `${label}: Gold given`);
  assert.equal(back, sum('goldReturned'), `${label}: Gold taken back`);
  const storeRows = lgcRows.filter(r => r.reason.startsWith('store_pack'));
  assert.equal(total(storeRows), sum('lgcMinor') - sum('lgcReturnedMinor'), `${label}: LGC given - taken back`);
  assert.equal(store?.purchasedMinor ?? 0, total(storeRows), `${label}: LGC kept out of the score`);
  for (const r of records) assert.ok(r.lgcReturnedMinor <= r.lgcMinor && r.goldReturned <= r.goldAmount, `${label}: never more back than given`);
}
