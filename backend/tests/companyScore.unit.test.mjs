// COMPANY_SCORE_CONTRACT: pure formula, week boundary, strict stored state, and the transaction helper on the in-memory
// Firestore (writes, uniqueness, weekly accumulation, read DTO). No emulator needed.
import test from 'node:test';
import assert from 'node:assert/strict';
import { Timestamp } from 'firebase-admin/firestore';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { FakeFirestore } from './fakeFirestore.mjs';

Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
const M = await import('../functions/lib/companyScoreModel.js');
const { prepareCompanyScore, readCompanyScore, deliveryScoreDelta, scoreRef } = await import('../functions/lib/companyScore.js');
const { operationId } = await import('../functions/lib/economy.js');

const ECO = { scale: 2, startingBalance: 1500000 }; // 15000.00 LGC
const WED = Date.parse('2026-12-09T12:00:00Z'); // week 2026-W50 (Mon 7 Dec 00:00 UTC+3 = Sun 6 Dec 21:00Z)

test('isqrt and sqrtMilli are exact floors', () => {
  for (const n of [0, 1, 2, 3, 4, 15, 16, 17, 99, 100, 101, 2 ** 52, Number.MAX_SAFE_INTEGER]) {
    const r = M.isqrt(n);
    assert.ok(BigInt(r) * BigInt(r) <= BigInt(n) && BigInt(r + 1) * BigInt(r + 1) > BigInt(n), String(n));
  }
  assert.equal(M.sqrtMilli(2), 1414); assert.equal(M.sqrtMilli(385), 19621);
  assert.throws(() => M.isqrt(-1)); assert.throws(() => M.isqrt(1.5));
});

test('delivery points: sqrt distance x cargo difficulty x status, capped per delivery', () => {
  assert.deepEqual([385, 453].map(d => M.deliveryPoints(d, false, 'road_freight')), [490, 532]);
  assert.deepEqual([491, 542].map(d => M.deliveryPoints(d, true, 'road_freight')), [720, 756]);
  assert.equal(M.cargoClass(false, 'road_freight'), 'general');
  assert.equal(M.cargoClass(false, 'electronics'), 'electronics');
  assert.equal(M.cargoClass(true, 'heavy_haul'), 'heavy'); // the higher of cold 1.3 and heavy 1.5
  assert.equal(M.cargoClass(true, 'electronics'), 'cold');
  assert.equal(M.deliveryPoints(400, false, 'electronics'), 600);
  assert.equal(M.deliveryPoints(400, false, 'heavy'), 750);
  assert.equal(M.deliveryPoints(400, false, 'road_freight', false), 300); // late 0.6
  assert.equal(M.deliveryPoints(1, false, 'road_freight'), 25);
  assert.equal(M.deliveryPoints(Number.MAX_SAFE_INTEGER, true, 'heavy'), 2500);
  assert.throws(() => M.deliveryPoints(-5, false, 'road_freight'));
});

test('progression, asset and finance curves; starter baseline is zero', () => {
  assert.deepEqual([1, 2, 3, 5, 10].map(M.progressionPoints), [0, 150, 270, 500, 1050]);
  assert.equal(M.progressionPoints(100000), 6000);
  assert.equal(M.assetPoints(0, 2), 0); assert.equal(M.assetPoints(1550000, 2), 995); assert.equal(M.assetPoints(4030000, 2), 1605);
  assert.equal(M.cashCurve(80000), 1979); assert.equal(M.cashCurve(80000 + 10000), 1979 + 200);
  const empty = M.emptyScore(ECO);
  assert.equal(empty.total, 0);
  assert.deepEqual(empty.components, { delivery: 0, progression: 0, assets: 0, finance: 0, reputation: 0, penalty: 0 });
});

test('week: Monday 00:00 UTC+3, ISO week key of the shifted instant', () => {
  const w = M.scoreWeek(WED);
  assert.deepEqual(w, { weekKey: '2026-W50', startsAt: Date.parse('2026-12-06T21:00:00Z'), endsAt: Date.parse('2026-12-13T21:00:00Z') });
  assert.equal(M.scoreWeek(Date.parse('2026-12-06T20:59:59.999Z')).weekKey, '2026-W49');
  assert.equal(M.scoreWeek(Date.parse('2026-12-06T21:00:00Z')).weekKey, '2026-W50');
  assert.equal(M.scoreWeek(Date.parse('2027-01-01T00:00:00Z')).weekKey, '2026-W53');
  assert.equal(M.scoreWeek(Date.parse('2027-01-03T21:00:00Z')).weekKey, '2027-W01');
});

test('events are monotonic; weekly resets on a new week; caps hold', () => {
  let s = M.emptyScore(ECO);
  const step = e => { const r = M.applyScoreEvent(s, e, ECO); s = r.next; return r; };
  const a = step({ reason: 'delivery', nowMs: WED, level: 1, deliveryPoints: 196, netWorth: 1500000 + 356500 });
  assert.equal(a.delta, 196 + 96); assert.equal(a.deliveryPoints, 196); assert.equal(s.weekly, 292); assert.equal(s.weekKey, '2026-W50');
  // Spending lowers the balance: finance keeps its peak, the facility value raises assets.
  const b = step({ reason: 'facility', nowMs: WED + 1, level: 1, facilityValue: 1550000 });
  assert.equal(b.delta, 995); assert.equal(s.components.finance, 96); assert.equal(s.weekly, 292 + 995); assert.equal(s.weekEvents, 2);
  // A delivery whose net worth (balance - debt) is below the peak changes nothing in finance.
  const c = step({ reason: 'delivery', nowMs: WED + 2, level: 2, deliveryPoints: 196, netWorth: 100 });
  assert.equal(c.delta, 196 + 150); assert.equal(s.inputs.peakNetWorth, 1856500);
  // Next week: weekly restarts from this event's delta, total keeps everything.
  const d = step({ reason: 'fleet', nowMs: WED + 7 * 86400000, level: 2, fleetValueDelta: 1550000 });
  assert.equal(s.weekKey, '2026-W51'); assert.equal(s.weekly, d.delta); assert.equal(s.weekEvents, 1); assert.equal(s.total, 292 + 995 + 346 + 995);
  // Delivery component cap.
  s = { ...s, inputs: { ...s.inputs, deliveryPoints: 149900 } }; s.components = M.components(s.inputs, ECO); s.total = M.totalOf(s.components);
  const e = step({ reason: 'delivery', nowMs: WED + 7 * 86400000, level: 2, deliveryPoints: 302 });
  assert.equal(e.deliveryPoints, 100); assert.equal(s.components.delivery, 150000);
  assert.throws(() => M.applyScoreEvent(s, { reason: 'delivery', nowMs: WED, level: 2, deliveryPoints: 1, netWorth: 0.5 }, ECO));
});

test('loan anti-abuse: net worth = balance - debt, so borrowing never raises finance', () => {
  const base = M.emptyScore(ECO), balance = 1500000 + 300000, loan = 4000000;
  const withoutLoan = M.applyScoreEvent(base, { reason: 'delivery', nowMs: WED, level: 1, deliveryPoints: 0, netWorth: balance }, ECO);
  const withLoan = M.applyScoreEvent(base, { reason: 'delivery', nowMs: WED, level: 1, deliveryPoints: 0, netWorth: balance + loan - loan }, ECO);
  assert.equal(withLoan.next.components.finance, withoutLoan.next.components.finance);
  const naive = M.applyScoreEvent(base, { reason: 'delivery', nowMs: WED, level: 1, deliveryPoints: 0, netWorth: balance + loan }, ECO);
  assert.ok(naive.next.components.finance > withLoan.next.components.finance); // what the debt subtraction prevents
});

function harness(nowMs = WED) {
  const clock = { now: nowMs }, db = new FakeFirestore(() => clock.now), companyId = 'co_synthetic_score';
  const state = { companyId, companyRef: db.collection('v2Companies').doc(companyId), economy: { config: { scale: 2, startingBalance: 1500000 } } };
  const run = (source, event) => db.runTransaction(async tx => (await prepareCompanyScore(tx, state, source)).apply({ nowMs: clock.now, ...event }));
  return { clock, db, state, companyId, run, root: `v2Companies/${companyId}` };
}

test('helper writes score, ledger and week documents; a source scores once', async () => {
  const h = harness();
  const r = await h.run('delivery_d1', { reason: 'delivery', level: 3, deliveryPoints: 490, netWorth: 1856500 });
  // scoreVersion 2: Ankara-Bursa 490 + level 3 progression 270 + finance 96.
  assert.deepEqual(r, { scoreVersion: 2, delta: 856, deliveryPoints: 490, total: 856, weekly: 856, weekKey: '2026-W50' });
  const score = h.db.get(`${h.root}/state/companyScore`);
  assert.equal(score.rulesHash, M.SCORE_RULES_HASH); assert.equal(score.total, 856); assert.equal(score.events, 1);
  assert.deepEqual(score.components, { delivery: 490, progression: 270, assets: 0, finance: 96, reputation: 0, penalty: 0 });
  const ledger = h.db.get(`${h.root}/scoreLedger/${operationId(h.companyId, 'delivery_d1')}`);
  assert.equal(ledger.delta, 856); assert.equal(ledger.reason, 'delivery'); assert.equal(ledger.totalAfter, 856);
  const week = h.db.get(`${h.root}/scoreWeeks/2026-W50`);
  assert.equal(week.weekly, 856); assert.equal(week.events, 1); assert.equal(week.weekStartsAt.toMillis(), Date.parse('2026-12-06T21:00:00Z'));
  // Same source again: rejected before any write.
  const before = JSON.stringify([...h.db.docs.entries()]);
  await assert.rejects(h.run('delivery_d1', { reason: 'delivery', level: 3, deliveryPoints: 490 }), e => e.details?.code === 'FAILED_PRECONDITION');
  assert.equal(JSON.stringify([...h.db.docs.entries()]), before);
  // Second event the same week accumulates; next week starts a new week document.
  await h.run('facility_complete_s1', { reason: 'facility', level: 3, facilityValue: 1550000 });
  assert.equal(h.db.get(`${h.root}/scoreWeeks/2026-W50`).weekly, 856 + 995);
  h.clock.now += 7 * 86400000;
  const n = await h.run('delivery_d2', { reason: 'delivery', level: 3, deliveryPoints: 532, netWorth: 0 });
  assert.equal(n.weekly, 532); assert.equal(n.weekKey, '2026-W51');
  assert.equal(h.db.get(`${h.root}/scoreWeeks/2026-W51`).weekly, 532);
  assert.equal(h.db.get(`${h.root}/scoreWeeks/2026-W50`).weekly, 1851); // history stays for v2.1
});

test('read DTO: zero for a new company, stale week reads 0 weekly, ledger delta per delivery, tamper fails closed', async () => {
  const h = harness();
  const read = () => h.db.runTransaction(tx => readCompanyScore(tx, h.state, h.clock.now), { readOnly: true });
  const empty = await read();
  assert.deepEqual(empty, { scoreVersion: 2, total: 0, weekly: 0, weekKey: '2026-W50', weekStartsAt: '2026-12-06T21:00:00.000Z',
    weekEndsAt: '2026-12-13T21:00:00.000Z', components: { delivery: 0, progression: 0, assets: 0, finance: 0, reputation: 0, penalty: 0 },
    deliveries: 0, leaderboard: 'deferred_v2_1' });
  await h.run('delivery_d1', { reason: 'delivery', level: 1, deliveryPoints: 196 });
  assert.equal((await read()).weekly, 196);
  assert.equal(await h.db.runTransaction(tx => deliveryScoreDelta(tx, h.state, 'd1')), 196);
  assert.equal(await h.db.runTransaction(tx => deliveryScoreDelta(tx, h.state, 'missing')), null);
  h.clock.now += 7 * 86400000;
  const stale = await read();
  assert.equal(stale.total, 196); assert.equal(stale.weekly, 0); assert.equal(stale.weekKey, '2026-W51');
  const path = `${h.root}/state/companyScore`, good = h.db.get(path);
  for (const bad of [{ ...good, total: 9999 }, { ...good, components: { ...good.components, delivery: 500 } }, { ...good, rulesHash: '0'.repeat(64) },
    { ...good, scoreVersion: 1 }, { ...good, companyId: 'co_other' }, { ...good, inputs: { ...good.inputs, peakNetWorth: 1 } }, { ...good, extra: 1 },
    { ...good, updatedAt: 'now' }, { ...good, weekly: good.total + 1 }]) {
    h.db.seed(path, bad);
    await assert.rejects(read(), e => e.details?.code === 'FAILED_PRECONDITION');
    await assert.rejects(h.run('delivery_x', { reason: 'delivery', level: 1, deliveryPoints: 1 }));
  }
  h.db.seed(path, good);
  assert.equal((await read()).total, 196);
  assert.equal(scoreRef(h.state).path, path);
  assert.ok(good.updatedAt instanceof Timestamp);
});
