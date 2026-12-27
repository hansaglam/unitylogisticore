// ROAD_MOMENTS_CONTRACT road_moments_v2: which deliveries get a moment (pace, kinds, limits), what an answer costs and gives, how its
// time moves the arrival, and the REAL command code on the in-memory Firestore over the real dev world: startDelivery writes the
// moment, getMyDeliveries shows it, resolveRoadMoment answers it once, rerouteDelivery and claimDeliveryReward still agree with it.
import test from 'node:test';
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { FakeFirestore } from './fakeFirestore.mjs';

Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
const M = await import('../functions/lib/roadMomentsModel.js');
const CR = await import('../functions/lib/roadMomentCrowd.js');
const RP = await import('../functions/lib/routePlanModel.js');
const { trRoadNetwork } = await import('../functions/lib/roadNetworkModel.js');
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand } = await import('../functions/lib/company.js');
const { initializeCompanyEconomyCommand, readMyEconomyState } = await import('../functions/lib/economy.js');
const { provisionCompanyStarterFleetCommand } = await import('../functions/lib/fleet.js');
const { repinCompanyLogisticsCatalogCommand } = await import('../functions/lib/repinCatalog.js');
const { provisionCompanyStarterFacilityCommand } = await import('../functions/lib/facility.js');
const { generateCompanyContractOffersCommand, DEV_CONTRACT_V4_POOL } = await import('../functions/lib/devContract.js');
const { acceptContractCommand } = await import('../functions/lib/contracts.js');
const DV = await import('../functions/lib/deliveries.js');

const R = M.ROAD_MOMENT_RULES, network = trRoadNetwork(), MS = 800, H = 3600000, DAY = 24 * H, MAX = 253402300799999, EPOCH = DEV_CONTRACT_V4_POOL.epochDurationMs;
const code = c => e => { assert.equal(e?.details?.code, c, `${e?.details?.code ?? e} !== ${c}`); return true; };
const id = s => createHash('sha256').update(s).digest('hex');
const MONDAY = Date.UTC(2027, 5, 7, 7), SATURDAY = Date.UTC(2027, 5, 12, 12);
const path = (a, b) => RP.distinctPaths(network, a, b)[0];
const LONG = path('tr-06-ankara', 'tr-61-trabzon'), HOP = path('tr-06-ankara', 'tr-18-cankiri');
const plan = (pace, key, over = {}) => M.planRoadMoment({ companyId: 'co', deliveryId: id(key), startedAtMs: MONDAY, network, route: LONG, msPerDriveMinute: MS, pace, ...over });

// ---- Pure: pace, kinds --------------------------------------------------------------------------------------------------

const ANSWERS = [['stranded_car', ['help', 'tow']], ['convoy', ['join', 'overtake']], ['flat_tire', ['change', 'roadside']], ['extra_parcel', ['take', 'squeeze']],
  ['shortcut', ['shortcut', 'toll']], ['rest_stop', ['tea', 'coffee']], ['loose_load', ['tie', 'risk']], ['cheap_fuel', ['queue', 'haggle']]];
test('rules: eight kinds with two answers each; every answer gives something and costs something (owner, 27 Dec)', () => {
  assert.deepEqual(R.types.map(t => [t.type, t.choices.map(c => c.choiceId)]), ANSWERS);
  for (const t of R.types) for (const c of t.choices) {
    const o = c.otherwise ?? c;
    for (const e of [c, o]) assert.ok(Math.abs(e.extraMs) <= 45000 && Math.abs(e.payBps) <= 1200 && c.xp <= 9, c.choiceId);
    assert.equal(c.luckPct !== undefined, c.otherwise !== undefined); assert.ok(c.luckPct === undefined || c.xp === 0); assert.ok(c.luckPct === undefined || (c.luckPct >= 50 && c.luckPct <= 70));
    assert.ok(c.extraMs < 0 || c.payBps > 0 || c.xp > 0, `${c.choiceId} gives something`);
    assert.ok(c.extraMs > 0 || c.payBps < 0 || o.extraMs > 0 || o.payBps < 0, `${c.choiceId} costs something`);
    // The other outcome is never the better one.
    assert.ok(o.extraMs >= c.extraMs && o.payBps <= c.payBps, c.choiceId);
  }
});

test('no answer is the right one for everybody: whoever has time does best with one, whoever never stops with the other', () => {
  // LGC: a job of 3,000; 25 for an XP; a truck that is never idle earns about 9.7 a second.
  const value = (c, second) => { const p = (c.luckPct ?? 100) / 100, o = c.otherwise ?? c;
    return (p * M.momentPay(300000, c.payBps) + (1 - p) * M.momentPay(300000, o.payBps)) / 100 + c.xp * 25 - second * (p * c.extraMs + (1 - p) * o.extraMs) / 1000; };
  for (const t of R.types) {
    const [slow, fast] = t.choices;
    assert.ok(value(slow, 0) > value(fast, 0), `${t.type}: ${slow.choiceId} with time to spare`); assert.ok(value(fast, 9.7) > value(slow, 9.7), `${t.type}: ${fast.choiceId} in a hurry`);
    assert.ok(Math.max(value(slow, 0), value(fast, 0)) > 0 && Math.max(value(slow, 9.7), value(fast, 9.7)) > 0, `${t.type} is worth answering`);
  }
});

test('pace: never on the first delivery nor on two in a row, at the latest on the fourth, never a kind of the last three', () => {
  let pace = M.NEW_PACE, since = 0, last = [], count = 0;
  for (let i = 0; i < 3000; i++) {
    const r = plan(pace, `p${i}`, { startedAtMs: MONDAY + Math.floor(i / 12) * DAY + (i % 12) * 40 * 60000 });
    since++;
    if (r.moment) { assert.ok(since >= 2, `${i}`); assert.ok(!last.includes(r.moment.type)); last = [r.moment.type, ...last].slice(0, 3); assert.deepEqual(r.pace.recent, last); since = 0; count++; } else assert.ok(since <= 3, `${i} ${since}`);
    pace = r.pace;
  }
  assert.ok(count / 3000 > 0.3 && count / 3000 < 0.42, `${count / 3000}`);
});

test('a day has at most eight; the next Turkish day starts again', () => {
  const full = { dayKey: '2027-06-07', today: R.dailyLimit, sinceLast: 9, recent: [] };
  assert.equal(plan(full, 'x').moment, null);
  const night = Date.UTC(2027, 5, 7, 20, 59), after = Date.UTC(2027, 5, 7, 21, 0);
  assert.equal(plan(full, 'x', { startedAtMs: night }).moment, null);
  const r = plan(full, 'x', { startedAtMs: after });
  assert.ok(r.moment); assert.equal(r.pace.today, 1); assert.equal(r.pace.dayKey, '2027-06-08');
});

test('kinds fit the road and the day: weddings on state roads at the weekend, a shortcut off the motorway, a parcel needs a town on the way, a short hop has none', () => {
  const due = { ...M.NEW_PACE, sinceLast: 9 }, kinds = at => { const seen = new Set(); for (let i = 0; i < 400; i++) { const m = plan(due, `k${i}`, { startedAtMs: at }).moment; if (m) seen.add(m.type); } return seen; };
  assert.deepEqual([...kinds(MONDAY)].sort(), ['cheap_fuel', 'extra_parcel', 'flat_tire', 'loose_load', 'rest_stop', 'shortcut', 'stranded_car']);
  const motorways = { ...network, edges: network.edges.map(e => ({ ...e, roadClass: 'motorway' })) };
  for (let i = 0; i < 300; i++) assert.ok(!['shortcut', 'convoy'].includes(plan(due, `m${i}`, { startedAtMs: SATURDAY, network: motorways }).moment.type));
  assert.ok(kinds(SATURDAY).has('convoy'));
  for (const [t, ok] of [[Date.UTC(2027, 5, 11, 13, 59), false], [Date.UTC(2027, 5, 11, 14), true], [Date.UTC(2027, 5, 12, 6, 59), false], [Date.UTC(2027, 5, 12, 7), true],
    [Date.UTC(2027, 5, 13, 19, 59), true], [Date.UTC(2027, 5, 13, 20), false], [MONDAY, false]]) assert.equal(M.weddingTime(t), ok, new Date(t).toISOString());
  for (let i = 0; i < 50; i++) assert.equal(plan(due, `h${i}`, { route: HOP }).moment, null);
  assert.equal(plan(due, 'h', { route: HOP }).pace.sinceLast, 10, 'the wait goes on');
});

test('there is always at least a minute to answer, and it opens after the start', () => {
  const due = { ...M.NEW_PACE, sinceLast: 9 }, times = [MONDAY];
  for (const e of LONG.edgeIds) times.push(times.at(-1) + network.edges.find(x => x.id === e).driveMinutes * MS);
  for (let i = 0; i < 300; i++) { const m = plan(due, `w${i}`).moment; assert.ok(m.opensAtMs > MONDAY && M.closesAtMs(times) - m.opensAtMs >= R.minWindowMs); }
});

test('pay: a share of the job rounded to ten LGC, at least 100 LGC, a fee is negative', () => {
  assert.equal(M.momentPay(1000000, 800), 80000); assert.equal(M.momentPay(1234567, 800), 98000);
  assert.equal(M.momentPay(10000, 800), 10000); assert.equal(M.momentPay(1000000, -400), -40000); assert.equal(M.momentPay(1000000, 0), 0);
});

test('a chance holds as often as it says, and the same delivery always goes the same way', () => {
  for (const [t, answer] of [['convoy', 'overtake'], ['extra_parcel', 'squeeze'], ['shortcut', 'shortcut'], ['loose_load', 'risk'], ['cheap_fuel', 'haggle']]) {
    const c = M.choiceOf(t, answer); let ok = 0;
    for (let i = 0; i < 2000; i++) { const a = M.luckHolds('co', id(`l${i}`), c); assert.equal(M.luckHolds('co', id(`l${i}`), c), a); if (a) ok++; }
    assert.ok(Math.abs(ok / 20 - c.luckPct) < 5, `${answer} ${ok}`);
  }
});

test('the most an answer can cost counts both ways it can go', () => {
  assert.equal(M.worstPay(1000000, M.choiceOf('extra_parcel', 'squeeze')), -60000); assert.equal(M.worstPay(1000000, M.choiceOf('stranded_car', 'tow')), -20000);
  assert.equal(M.worstPay(1000000, M.choiceOf('stranded_car', 'help')), 0); assert.equal(M.worstPay(1000000, M.choiceOf('cheap_fuel', 'haggle')), 0);
});

// ---- Pure: time on the road ----------------------------------------------------------------------------------------------

const legs = [{ routeId: 'x', fromNodeIndex: 0, startedAtMs: MONDAY }];
const drive = halt => RP.schedule(network, LONG.nodeIds, LONG.edgeIds, legs, MS, MONDAY - 1, 'road_events_v5', halt); // no events: only the halt moves it

test('lost time goes on the next road only: nothing the truck already drove moves', () => {
  const plain = drive(null), at = Math.floor((plain.nodeTimes[1] + plain.nodeTimes[2]) / 2), late = drive({ atMs: at, extraMs: 30000 });
  assert.deepEqual(late.nodeTimes.slice(0, 3), plain.nodeTimes.slice(0, 3));
  assert.deepEqual(late.nodeTimes.slice(3), plain.nodeTimes.slice(3).map(t => t + 30000));
});

test('made up time is spread so that no road takes less than half its drive', () => {
  const plain = drive(null), at = plain.nodeTimes[1] + 1, fast = drive({ atMs: at, extraMs: -200000 });
  let saved = 0;
  for (let i = 0; i < LONG.edgeIds.length; i++) {
    const base = plain.nodeTimes[i + 1] - plain.nodeTimes[i], now = fast.nodeTimes[i + 1] - fast.nodeTimes[i];
    assert.ok(now * 2 >= base, `${i}`); saved += base - now;
  }
  assert.ok(saved > 0 && saved <= 200000);
  assert.equal(plain.arrival - drive({ atMs: at, extraMs: -25000 }).arrival, 25000);
});

test('stored moments fail closed: unknown kind or answer, another amount, time or XP than the rules give', () => {
  const pins = { companyId: 'co', deliveryId: id('v'), startedAtMs: MONDAY, jobPayMinor: 1000000 };
  const good = { policy: 'road_moments_v2', type: 'stranded_car', opensAtMs: MONDAY + 60000, answer: { choiceId: 'help', answeredAtMs: MONDAY + 90000, extraMs: 30000, rewardMinor: 80000, rewardXp: 3 } };
  assert.deepEqual(M.validateRoadMoment(structuredClone(good), pins), good);
  assert.equal(M.validateRoadMoment(undefined, pins), null);
  const bad = [m => { m.type = 'ufo'; }, m => { m.policy = 'road_moments_v1'; }, m => { m.opensAtMs = MONDAY; }, m => { m.extra = 1; }, m => { m.answer.choiceId = 'take'; },
    m => { m.answer.rewardMinor = 90000; }, m => { m.answer.rewardXp = 4; }, m => { m.answer.extraMs = 0; }, m => { m.answer.answeredAtMs = MONDAY + 59999; }, m => { m.answer.lucky = true; }];
  for (const change of bad) { const m = structuredClone(good); change(m); assert.throws(() => M.validateRoadMoment(m, pins), code('FAILED_PRECONDITION'), String(change)); }
  // An answer with a chance in it keeps how it went, and only that way is believed.
  const c = M.choiceOf('extra_parcel', 'squeeze'), lucky = M.luckHolds('co', id('v'), c);
  const risky = { policy: 'road_moments_v2', type: 'extra_parcel', opensAtMs: MONDAY + 60000, answer: { choiceId: 'squeeze', answeredAtMs: MONDAY + 90000, extraMs: 0, rewardMinor: lucky ? 100000 : -60000, rewardXp: 0, lucky } };
  assert.deepEqual(M.validateRoadMoment(structuredClone(risky), pins), risky);
  for (const change of [m => { m.answer.lucky = !lucky; }, m => { delete m.answer.lucky; }, m => { m.answer.rewardMinor = lucky ? -60000 : 100000; }]) {
    const m = structuredClone(risky); change(m); assert.throws(() => M.validateRoadMoment(m, pins), code('FAILED_PRECONDITION'), String(change)); }
  assert.throws(() => M.validatePace({ schemaVersion: 1, policy: 'road_moments_v2', dayKey: '2027-06-07', today: 0, sinceLast: 0, recent: ['convoy', 'convoy'] }), code('FAILED_PRECONDITION'));
});

test('payload: exactly {deliveryId, choiceId}', () => {
  assert.deepEqual(M.roadMomentPayload({ deliveryId: id('a'), choiceId: 'help' }), { deliveryId: id('a'), choiceId: 'help' });
  for (const p of [{}, { deliveryId: id('a') }, { deliveryId: id('a'), choiceId: 'help', rewardMinor: 5 }, { deliveryId: id('a'), choiceId: 7 }, { deliveryId: 'a/b', choiceId: 'help' }, null])
    assert.throws(() => M.roadMomentPayload(p), code('INVALID_ARGUMENT'));
});

// ---- The real commands ---------------------------------------------------------------------------------------------------

const clock = { now: Date.parse('2027-06-12T09:00:00Z') }, tick = () => clock.now;
const db = new FakeFirestore(() => clock.now);
for (const { path: p, data } of devWorldDocuments()) db.seed(p, data);
const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
let companies = 0;
async function company() {
  const uid = `moment_${++companies}`, auth = { uid }; let n = 0;
  await initializeIdentity(db, auth, { protocolVersion: 1 });
  await createCompanyCommand(db, auth, req('company', { name: `Road Moment ${companies}` }));
  await initializeCompanyEconomyCommand(db, auth, req('economy')); await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
  await repinCompanyLogisticsCatalogCommand(db, auth, req('repin')); await provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);
  const x = { auth, cid: companyIdForUid(uid), key: p => `${p}_${++n}` };
  x.raw = d => db.get(`v2Companies/${x.cid}/deliveries/${d}`);
  x.item = async d => (await DV.readMyDeliveries(db, auth, { protocolVersion: 1 }, tick)).result.items.find(i => i.deliveryId === d);
  x.balance = async () => Number((await readMyEconomyState(db, auth, { protocolVersion: 1 })).result.balance);
  x.answer = async (deliveryId, choiceId, key) => (await DV.resolveRoadMomentCommand(db, auth, req(key ?? x.key('answer'), { deliveryId, choiceId }), tick)).result;
  /** Accepts and starts the first dry offer long enough for a moment; `pace` forces the company's pace first. */
  x.start = async (pace, ways = 1) => {
    for (let i = 0; i < 40; i++) {
      clock.now = (Math.floor(clock.now / EPOCH) + 1) * EPOCH + 1000;
      const pool = (await generateCompanyContractOffersCommand(db, auth, req(x.key('offers')), tick)).result;
      for (const c of pool.contractIds) {
        const t = db.get(`v2Companies/${x.cid}/contracts/${c}`).terms, o = t.routeChoice.options[0];
        if (t.coldChain || o.edgeIds.length < 4 || o.durationMs < 240000 || t.routeChoice.options.length < ways) continue;
        await acceptContractCommand(db, auth, req(x.key('accept'), { contractId: c }), tick);
        if (pace) db.seed(`v2Companies/${x.cid}/roadMoments/pace`, M.paceDocument(pace));
        const asset = kind => t.candidateAssets.find(a => a.kind === kind).assetId;
        const s = (await DV.startDeliveryCommand(db, auth, req(x.key('start'), { contractId: c, truckId: asset('truck'), driverId: asset('driver'),
          ...(t.candidateAssets.some(a => a.kind === 'trailer') ? { trailerId: asset('trailer') } : {}) }), tick)).result;
        return { id: s.deliveryId, t, startedAt: clock.now };
      }
    }
    assert.fail('no long dry offer');
  };
  x.finish = async d => {
    for (;;) { const i = await x.item(d); if (i.arrivalReady) break; clock.now = Math.max(clock.now + 1, Date.parse(i.expectedArrivalAt)); }
    return (await DV.claimDeliveryRewardCommand(db, auth, req(x.key('claim'), { deliveryId: d }), tick)).result;
  };
  return x;
}
/** Pace that makes a moment certain and leaves only `type` when the others are ruled out by hand afterwards. */
const DUE = { dayKey: '2027-06-01', today: 0, sinceLast: 5, recent: ['convoy'] };
/** Rewrites the waiting moment's kind (as if the hash had picked it): the commands must handle every kind. */
function become(x, d, type) { const raw = x.raw(d); db.seed(`v2Companies/${x.cid}/deliveries/${d}`, { ...raw, roadMoment: { ...raw.roadMoment, type } }); }

test('the first delivery has no moment; one that is due is written at the start, shown before it opens and refused until then', async () => {
  const x = await company(), first = await x.start();
  assert.equal(x.raw(first.id).roadMoment, undefined); assert.ok(!Object.hasOwn(await x.item(first.id), 'roadMoment'));
  assert.equal(db.get(`v2Companies/${x.cid}/roadMoments/pace`).sinceLast, 1);
  await assert.rejects(x.answer(first.id, 'help'), code('MOMENT_NOT_ACTIVE'));
  await x.finish(first.id);
  const d = await x.start(DUE), m = (await x.item(d.id)).roadMoment;
  assert.ok(Date.parse(m.opensAt) > d.startedAt && Date.parse(m.closesAt) > Date.parse(m.opensAt)); assert.equal(m.choices.length, 2); assert.equal(m.scale, 2);
  await assert.rejects(x.answer(d.id, m.choices[0].choiceId), code('MOMENT_NOT_ACTIVE'));
  clock.now = Date.parse(m.opensAt);
  await assert.rejects(x.answer(d.id, 'nothing'), code('INVALID_ARGUMENT'));
  // Nobody answers: nothing changes, the job pays its own pay.
  clock.now = Date.parse((await x.item(d.id)).roadMoment.closesAt);
  assert.ok(!Object.hasOwn(await x.item(d.id), 'roadMoment'));
  await assert.rejects(x.answer(d.id, m.choices[0].choiceId), code('MOMENT_NOT_ACTIVE'));
  await x.finish(d.id);
  assert.ok(!Object.hasOwn(await x.item(d.id), 'roadMoment'));
});

for (const [type, choiceId] of ANSWERS.flatMap(([t, both]) => both.map(c => [t, c]))) test(`${type} / ${choiceId}: the answer gives exactly what the card said, once`, async () => {
  const x = await company(), d = await x.start(DUE); become(x, d.id, type);
  clock.now = Date.parse((await x.item(d.id)).roadMoment.opensAt) + 1000;
  const before = await x.item(d.id), said = before.roadMoment.choices.find(c => c.choiceId === choiceId), money = await x.balance();
  if (type === 'extra_parcel' && before.roadMoment.cityId) assert.match(before.roadMoment.cityId, /^tr-\d{2}-/);
  const r = await x.answer(d.id, choiceId, 'same'), extra = r.lucky === false ? said.otherwiseMs : said.extraMs, minor = r.lucky === false ? said.otherwiseMinor : said.rewardMinor;
  assert.equal(r.lucky === undefined, said.luckPct === undefined); assert.equal(r.extraMs, extra); assert.equal(r.rewardMinor, minor); assert.equal(r.rewardXp, said.rewardXp);
  assert.equal(await x.balance(), money + Number(minor)); assert.equal(r.balance, String(money + Number(minor)));
  assert.equal(Date.parse(r.expectedArrivalAt), Date.parse(before.expectedArrivalAt) + extra);
  const after = await x.item(d.id);
  assert.equal(after.expectedArrivalAt, r.expectedArrivalAt); assert.equal(after.roadMoment.answer.choiceId, choiceId); assert.ok(!Object.hasOwn(after.roadMoment, 'choices'));
  assert.equal(after.plan.passedNodeIndex, before.plan.passedNodeIndex); assert.equal(after.plan.nodeTimes[before.plan.passedNodeIndex + 1], before.plan.nodeTimes[before.plan.passedNodeIndex + 1]);
  // The same tap again gives the same receipt; another tap or another answer gives nothing.
  assert.deepEqual(await x.answer(d.id, choiceId, 'same'), r);
  for (const c of before.roadMoment.choices) await assert.rejects(x.answer(d.id, c.choiceId), code('MOMENT_ALREADY_RESOLVED'));
  assert.equal(await x.balance(), money + Number(minor));
  const ledger = [...db.docs.keys()].filter(k => k.startsWith(`v2Companies/${x.cid}/claims/roadmoment_`));
  assert.equal(ledger.length, minor === '0' && said.rewardXp === 0 ? 0 : 1);
  const claimed = await x.finish(d.id);
  assert.equal(claimed.reward, String(d.t.reward)); assert.ok(clock.now >= Date.parse(r.expectedArrivalAt));
  assert.equal((await x.item(d.id)).roadMoment.answer.extraMs, extra, 'the diary keeps it');
});

test('a fee the company cannot pay is refused and changes nothing', async () => {
  const x = await company(), d = await x.start(DUE); become(x, d.id, 'flat_tire');
  clock.now = Date.parse((await x.item(d.id)).roadMoment.opensAt) + 1000;
  const p = `v2Companies/${x.cid}/state/finance`, finance = [...db.docs.keys()].find(k => k.startsWith(`v2Companies/${x.cid}/`) && db.get(k).balance !== undefined && db.get(k).currency) ?? p;
  db.seed(finance, { ...db.get(finance), balance: 5 });
  const before = x.raw(d.id);
  await assert.rejects(x.answer(d.id, 'roadside'), code('INSUFFICIENT_FUNDS'));
  assert.deepEqual(x.raw(d.id), before);
  assert.equal((await x.answer(d.id, 'change')).balance, String(5 + Number(M.momentPay(d.t.reward, 400))));
  // A risk the company could not pay for is refused whichever way it would have gone.
  for (let i = 0, seen = new Set(); seen.size < 2; i++) {
    assert.ok(i < 20); const y = await company(), e = await y.start(DUE); become(y, e.id, 'extra_parcel'); seen.add(M.luckHolds(y.cid, e.id, M.choiceOf('extra_parcel', 'squeeze')));
    clock.now = Date.parse((await y.item(e.id)).roadMoment.opensAt) + 1000;
    const f = [...db.docs.keys()].find(k => k.startsWith(`v2Companies/${y.cid}/`) && db.get(k).balance !== undefined && db.get(k).currency);
    db.seed(f, { ...db.get(f), balance: 5 });
    await assert.rejects(y.answer(e.id, 'squeeze'), code('INSUFFICIENT_FUNDS'));
  }
});

test('answer then reroute, and reroute then answer: every read and the claim still agree', async () => {
  let answeredFirst = 0, reroutedFirst = 0;
  for (let i = 0; i < 14 && (answeredFirst < 2 || reroutedFirst < 2); i++) {
    const x = await company(), d = await x.start(DUE, 2); become(x, d.id, 'stranded_car');
    const reroute = async () => { const o = (await x.item(d.id)).plan.rerouteOptions[0]; if (!o) return false;
      const r = (await DV.rerouteDeliveryCommand(db, x.auth, req(x.key('reroute'), { deliveryId: d.id, routeId: o.routeId }), tick)).result;
      assert.equal(r.expectedArrivalAt, o.expectedArrivalAt); assert.equal((await x.item(d.id)).expectedArrivalAt, o.expectedArrivalAt); return true; };
    clock.now = Date.parse((await x.item(d.id)).roadMoment.opensAt) + 1000;
    if (answeredFirst <= reroutedFirst) {
      await x.answer(d.id, 'help'); assert.deepEqual((await x.item(d.id)).plan.rerouteOptions, [], 'not in the same instant');
      clock.now += 500; if (await reroute()) answeredFirst++;
    } else if (await reroute()) {
      const m = (await x.item(d.id)).roadMoment; clock.now += 500;
      if (m) { const was = Date.parse((await x.item(d.id)).expectedArrivalAt), r = await x.answer(d.id, 'help'); assert.equal(Date.parse(r.expectedArrivalAt), was + 30000); reroutedFirst++; }
    }
    assert.equal((await x.finish(d.id)).status, 'completed');
  }
  assert.ok(answeredFirst >= 2 && reroutedFirst >= 2, `${answeredFirst} ${reroutedFirst}`);
});

// ---- What the other drivers chose (§5a) ----------------------------------------------------------------------------------

test('shares: whole percents that add up to 100, nothing below fifty answers, never 0 for an answer somebody gave', () => {
  const pct = (help, tow) => CR.crowdShares('stranded_car', { help, tow })?.map(x => x.pct) ?? null;
  assert.equal(CR.CROWD_RULES.minAnswers, 50);
  assert.equal(pct(0, 0), null); assert.equal(pct(30, 19), null); assert.deepEqual(pct(30, 20), [60, 40]); assert.deepEqual(pct(1, 2 * 100), [1, 99]);
  assert.deepEqual(pct(1, 99999), [1, 99]); assert.deepEqual(pct(99999, 1), [99, 1]); assert.deepEqual(pct(50, 0), [100, 0]); assert.deepEqual(pct(0, 50), [0, 100]);
  assert.deepEqual(CR.crowdShares('convoy', { join: 10, overtake: 50 }), [{ choiceId: 'join', pct: 17 }, { choiceId: 'overtake', pct: 83 }]);
  for (const t of R.types) assert.equal(t.choices.length, 2, `${t.type}: a third answer needs its own rounding`);
});

const crowdDocs = type => [0, 1, 2, 3, 4].map(i => `v2RoadMomentCrowd/road_moments_v2_${type}_${i}`);
const counted = type => crowdDocs(type).reduce((sum, p) => { for (const [k, n] of Object.entries(db.get(p)?.counts ?? {})) sum[k] = (sum[k] ?? 0) + n; return sum; }, {});
const clearCrowd = type => { for (const p of crowdDocs(type)) db.docs.delete(p); clock.now += CR.CROWD_RULES.cacheMs; };
/** A new company whose truck waits with `type`. */
async function waiting(type) {
  const x = await company(), d = await x.start(DUE); become(x, d.id, type);
  clock.now = Date.parse((await x.item(d.id)).roadMoment.opensAt) + 1000;
  return { x, id: d.id };
}

test('an answer is counted once, without the player; its reply has no shares while there are few', async () => {
  clearCrowd('rest_stop');
  const { x, id: d } = await waiting('rest_stop'), r = await x.answer(d, 'tea', 'same');
  assert.ok(!Object.hasOwn(r, 'crowd')); assert.deepEqual(counted('rest_stop'), { tea: 1 });
  assert.deepEqual(await x.answer(d, 'tea', 'same'), r); await assert.rejects(x.answer(d, 'coffee'), code('MOMENT_ALREADY_RESOLVED'));
  assert.deepEqual(counted('rest_stop'), { tea: 1 }, 'neither the same tap nor a refused one counts');
  const written = crowdDocs('rest_stop').filter(p => db.get(p));
  assert.equal(written.length, 1); assert.deepEqual(db.get(written[0]), { schemaVersion: 1, policy: 'road_moments_v2', type: 'rest_stop', counts: { tea: 1 } });
});

test('with enough answers the reply says how all drivers chose, the own answer included; the receipt does not keep it', async () => {
  clearCrowd('cheap_fuel');
  const seed = (i, queue, haggle) => db.seed(crowdDocs('cheap_fuel')[i], { schemaVersion: 1, policy: 'road_moments_v2', type: 'cheap_fuel', counts: { queue, haggle } });
  seed(0, 10, 5); seed(1, 20, 4); seed(4, 5, 5);
  // The fiftieth answer.
  const { x, id: d } = await waiting('cheap_fuel'), r = await x.answer(d, 'haggle', 'same');
  assert.deepEqual(r.crowd, [{ choiceId: 'queue', pct: 70 }, { choiceId: 'haggle', pct: 30 }]);
  const receipt = db.get(`v2Players/${x.auth.uid}/commands/same`);
  assert.equal(receipt.result.choiceId, 'haggle'); assert.ok(!Object.hasOwn(receipt.result, 'crowd'));
  assert.ok(!Object.hasOwn((await x.item(d)).roadMoment.answer, 'crowd'));
});

test('counts are read at most once in ten minutes, and the own answer still shows', async () => {
  clearCrowd('loose_load');
  const seed = (tie, risk) => db.seed(crowdDocs('loose_load')[2], { schemaVersion: 1, policy: 'road_moments_v2', type: 'loose_load', counts: { tie, risk } });
  seed(60, 0); const now = Date.UTC(2027, 7, 1), at = ms => () => now + ms, said = (choiceId, ms) => CR.crowdAfter(db, { type: 'loose_load', choiceId, answeredAt: new Date(now + ms).toISOString() }, at(ms));
  assert.deepEqual((await said('tie', 0)).map(x => x.pct), [100, 0]);
  seed(60, 60);
  assert.deepEqual((await said('risk', 1000)).map(x => x.pct), [98, 2], 'the first to choose it is not told nobody did');
  assert.deepEqual((await said('tie', CR.CROWD_RULES.cacheMs)).map(x => x.pct), [50, 50]);
});

test('counts that cannot be read never fail the answer', async () => {
  clearCrowd('flat_tire');
  for (const bad of [{ schemaVersion: 1, policy: 'road_moments_v2', type: 'flat_tire', counts: { change: 100, other: 4 } }, { schemaVersion: 1, policy: 'road_moments_v2', type: 'convoy', counts: {} },
    { schemaVersion: 1, policy: 'road_moments_v2', type: 'flat_tire', counts: { change: -5 } }]) {
    clearCrowd('flat_tire'); for (const p of crowdDocs('flat_tire')) db.seed(p, bad);
    const { x, id: d } = await waiting('flat_tire'), r = await x.answer(d, 'change');
    assert.equal(r.choiceId, 'change'); assert.ok(!Object.hasOwn(r, 'crowd')); assert.equal((await x.item(d)).roadMoment.answer.choiceId, 'change');
  }
});
