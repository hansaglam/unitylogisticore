// DAILY_QUESTS_CONTRACT "İ10 eki": quest types road {kind: avoid_event | reroute_event | winter_pass} and facility, the winter-only
// selection of winter_pass (v1/v2 selection and rules hashes byte-identical), the lc_dev_daily_quests_v3 catalog, the pure quest facts,
// and the progress hooks with the REAL command code on the in-memory Firestore over the real dev world: startDelivery (avoid_event),
// rerouteDelivery (reroute_event), claimDeliveryReward (winter_pass, on the final route) and resolveFacilityMoment (facility; a replay
// or a failed command moves nothing). "Event" means every road event except clear_road.
import test from 'node:test';
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { Timestamp } from 'firebase-admin/firestore';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { FakeFirestore } from './fakeFirestore.mjs';

Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
const M = await import('../functions/lib/dailyQuestsModel.js');
const D = await import('../functions/lib/dailyQuests.js');
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { devDailyQuestRulesDocument } = await import('../functions/lib/devDailyQuests.js');
const { validateConfig } = await import('../functions/lib/economyModel.js');
const { trRoadNetwork } = await import('../functions/lib/roadNetworkModel.js');
const { activeEventAt } = await import('../functions/lib/roadEventsModel.js');
const RP = await import('../functions/lib/routePlanModel.js');
const { initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand } = await import('../functions/lib/company.js');
const { initializeCompanyEconomyCommand } = await import('../functions/lib/economy.js');
const { provisionCompanyStarterFleetCommand } = await import('../functions/lib/fleet.js');
const { repinCompanyLogisticsCatalogCommand } = await import('../functions/lib/repinCatalog.js');
const F = await import('../functions/lib/facility.js');
const FM = await import('../functions/lib/facilityMoments.js');
const { generateCompanyContractOffersCommand, DEV_CONTRACT_V4_POOL } = await import('../functions/lib/devContract.js');
const { acceptContractCommand } = await import('../functions/lib/contracts.js');
const { startDeliveryCommand, claimDeliveryRewardCommand, readMyDeliveries, rerouteDeliveryCommand } = await import('../functions/lib/deliveries.js');

const MIN = 60000, H = 3600000, DAY = 86400000, EPOCH = DEV_CONTRACT_V4_POOL.epochDurationMs;
const world = devWorldDocuments(), byPath = Object.fromEntries(world.map(d => [d.path, d.data]));
const economy = validateConfig(byPath['v2WorldConfig/lc_dev_economy_v1'], 'lc_dev_economy_v1');
const network = trRoadNetwork(), edgeOf = id => network.edges.find(e => e.id === id);
const V3 = 'lc_dev_daily_quests_v3', V3_PATH = `v2DailyQuestRules/${V3}`, V4 = 'lc_dev_daily_quests_v4', V4_PATH = `v2DailyQuestRules/${V4}`;
const code = c => e => { assert.equal(e?.details?.code, c, `${e?.details?.code ?? e} !== ${c}`); return true; };
const rulesOf = (doc, version) => M.validateDailyQuestRules(structuredClone(doc), version, economy);
const POLICY = 'road_events_v5';
/** An event that is not a clear road, active at t on edge (independent of the code under test). */
const blocking = (edge, t) => { const e = activeEventAt(network.version, edge, t, POLICY); return e && e.type !== 'clear_road' ? e : null; };

// ---- Pure: catalog, types, selection ----------------------------------------------------------------------------------------

test('lc_dev_daily_quests_v3 = v2 + four quests (facility, avoid, reroute, winter); same login table and economy pin', () => {
  assert.equal(D.LOCAL_DEV_DAILY_QUEST_RULES_V3, V3);
  assert.deepEqual(D.DEV_DAILY_QUEST_RULES_VERSIONS, [V3, D.LOCAL_DEV_DAILY_QUEST_RULES_V2, D.LOCAL_DEV_DAILY_QUEST_RULES_VERSION]);
  const v2 = devDailyQuestRulesDocument(economy, D.LOCAL_DEV_DAILY_QUEST_RULES_V2), v3 = devDailyQuestRulesDocument(economy, V3);
  assert.deepEqual(byPath[V3_PATH], v3);
  assert.equal(v3.version, V3);
  const { quests: q2, version: _a, ...rest2 } = v2, { quests: q3, version: _b, ...rest3 } = v3;
  assert.deepEqual(rest3, rest2);
  assert.deepEqual(q3.slice(0, q2.length), q2);
  assert.deepEqual(q3.slice(q2.length), [
    { questId: 'dq_easy_facility_3', type: 'facility', difficulty: 'easy', requiredLevel: 1, target: 3, rewardMinor: 50000, rewardXp: 10, params: {} },
    { questId: 'dq_medium_road_avoid_1', type: 'road', difficulty: 'medium', requiredLevel: 1, target: 1, rewardMinor: 150000, rewardXp: 20, params: { kind: 'avoid_event' } },
    { questId: 'dq_medium_road_reroute_1', type: 'road', difficulty: 'medium', requiredLevel: 1, target: 1, rewardMinor: 150000, rewardXp: 20, params: { kind: 'reroute_event' } },
    { questId: 'dq_hard_road_winter_1', type: 'road', difficulty: 'hard', requiredLevel: 1, target: 1, rewardMinor: 300000, rewardXp: 40, params: { kind: 'winter_pass' } },
  ]);
  rulesOf(v3, V3);
});

test('types: road params are exactly {kind} of the three kinds, facility params are {}; anything else fails closed', () => {
  assert.deepEqual(M.QUEST_TYPES, ['delivery', 'city', 'build', 'staff', 'fleet', 'road', 'facility']);
  const v3 = devDailyQuestRulesDocument(economy, V3), at = id => v3.quests.findIndex(q => q.questId === id);
  for (const [id, params] of [['dq_medium_road_avoid_1', { kind: 'fly' }], ['dq_medium_road_avoid_1', {}], ['dq_medium_road_avoid_1', { kind: 'avoid_event', x: 1 }],
    ['dq_medium_road_avoid_1', { kind: 7 }], ['dq_easy_facility_3', { kind: 'avoid_event' }]]) {
    const bad = structuredClone(v3); bad.quests[at(id)].params = params;
    assert.throws(() => rulesOf(bad, V3), code('FAILED_PRECONDITION'), JSON.stringify(params));
  }
});

test('v1 and v2 rules hashes and selections are byte-identical to before İ10', () => {
  const hashes = { lc_dev_daily_quests_v1: '3f56218d32b00683da2e8793ea89c372edc2bee2600a6f56b67863b9e3f9a198',
    lc_dev_daily_quests_v2: 'ca4daf367e1e6110d0518a844ec90ac7bff4b8001d537e1d54f53b4e3a8e2f7d' };
  const selections = { lc_dev_daily_quests_v1: 'f8ce2f615963663d43f89175d433956a113f12431ad95d9cfb038ebac523c6f0',
    lc_dev_daily_quests_v2: 'aa8f41ed7e78cc82b051cf28f37088ee9bc3d15a8d343737f30a797614c1b7bc' };
  for (const v of Object.keys(hashes)) {
    const rules = rulesOf(devDailyQuestRulesDocument(economy, v), v);
    assert.equal(M.dailyRulesHash(rules), hashes[v], v);
    const h = createHash('sha256');
    for (let d = 0; d < 400; d++) {
      const dayKey = new Date(Date.parse('2026-06-01T00:00:00Z') + d * DAY).toISOString().slice(0, 10);
      for (const cid of ['co_a', 'co_b', 'co_c']) for (const level of [1, 2, 3, 10])
        h.update(`${cid}|${dayKey}|${level}|${M.selectQuests(rules, cid, dayKey, level).map(q => q.questId).join(',')}\n`);
    }
    assert.equal(h.digest('hex'), selections[v], v);
  }
});

test('winter day: the day starts (Turkish time) in December–March', () => {
  for (const [dayKey, winter] of [['2026-11-30', false], ['2026-12-01', true], ['2027-01-15', true], ['2027-03-31', true], ['2027-04-01', false], ['2027-07-10', false]])
    assert.equal(M.isWinterDay(dayKey), winter, dayKey);
});

test('winter_pass is selected only on winter days; the stored day is re-checked with the same filter', () => {
  const rules = rulesOf(devDailyQuestRulesDocument(economy, V3), V3);
  const days = (from, n) => Array.from({ length: n }, (_, i) => new Date(Date.parse(from) + i * DAY).toISOString().slice(0, 10));
  const companies = Array.from({ length: 30 }, (_, i) => `co_w${i}`);
  const hard = (dayKey, cid) => M.selectQuests(rules, cid, dayKey, 3).find(q => q.difficulty === 'hard').questId;
  for (const d of days('2027-05-01', 120)) for (const cid of companies) assert.notEqual(hard(d, cid), 'dq_hard_road_winter_1', `${d} ${cid}`);
  let winterHit = null;
  for (const d of days('2027-01-01', 30)) for (const cid of companies) if (!winterHit && hard(d, cid) === 'dq_hard_road_winter_1') winterHit = { d, cid };
  assert.ok(winterHit, 'winter_pass is picked on some winter day');
  // A stored winter selection relabelled to a summer day fails closed.
  const day = M.freshDay(rules, winterHit.cid, winterHit.d, 3);
  const raw = { schemaVersion: 1, companyId: winterHit.cid, dayKey: '2027-07-10', rulesVersion: V3, rulesHash: M.dailyRulesHash(rules), level: 3,
    slots: day.slots, createdAt: new Timestamp(1, 0), updatedAt: new Timestamp(1, 0) };
  assert.throws(() => M.validateDayDoc(raw, winterHit.cid, '2027-07-10', rules), code('FAILED_PRECONDITION'));
});

test('progress: a road quest moves only on its own kind; facility on facility; capped at target', () => {
  const rules = rulesOf(devDailyQuestRulesDocument(economy, V3), V3), q = id => rules.quests.find(x => x.questId === id);
  for (const [id, kind] of [['dq_medium_road_avoid_1', 'avoid_event'], ['dq_medium_road_reroute_1', 'reroute_event'], ['dq_hard_road_winter_1', 'winter_pass']]) {
    for (const other of ['avoid_event', 'reroute_event', 'winter_pass']) assert.equal(M.questMatches(q(id), { kind: 'road', roadKind: other }), other === kind, `${id} ${other}`);
    assert.equal(M.questMatches(q(id), { kind: 'facility' }), false);
    assert.equal(M.questMatches(q(id), { kind: 'delivery', distanceKm: 900, originCityId: 'istanbul', destinationCityId: 'ankara' }), false);
  }
  assert.equal(M.questMatches(q('dq_easy_facility_3'), { kind: 'facility' }), true);
  assert.equal(M.questMatches(q('dq_easy_facility_3'), { kind: 'road', roadKind: 'avoid_event' }), false);
  assert.equal(M.questMatches(q('dq_easy_deliver_2'), { kind: 'facility' }), false);
});

// ---- Pure: quest facts on the real network -----------------------------------------------------------------------------------

/** Edges with a blocking event, a clear road, and none, at one hour (searched on the real network under road_events_v5). */
function sampleEdges() {
  for (let t = Date.parse('2027-01-10T00:30:00Z'); t < Date.parse('2027-03-01T00:00:00Z'); t += H) {
    let block = null, clear = null, quiet = null;
    for (const edge of network.edges) {
      const e = activeEventAt(network.version, edge, t, POLICY);
      if (!e) quiet ??= edge; else if (e.type === 'clear_road') clear ??= edge; else block ??= edge;
    }
    if (block && clear && quiet) return { t, block: block.id, clear: clear.id, quiet: quiet.id };
  }
  assert.fail('no hour with a blocking event, a clear road and a quiet edge');
}

test('facts: events exclude clear roads; avoid needs a clean chosen route and another option with an event', () => {
  const { t, block, clear, quiet } = sampleEdges();
  assert.deepEqual([...RP.eventEdgesAt(network, [block, clear, quiet], t, POLICY)], [block]);
  const opts = (...edgeSets) => edgeSets.map((edgeIds, i) => ({ routeId: `r${i}`, edgeIds }));
  assert.equal(RP.startAvoidsEvent(network, opts([quiet], [block]), 'r0', t, POLICY), true);
  assert.equal(RP.startAvoidsEvent(network, opts([quiet], [block]), 'r1', t, POLICY), false, 'the chosen route has the event');
  assert.equal(RP.startAvoidsEvent(network, opts([quiet], [clear]), 'r0', t, POLICY), false, 'a clear road is not an event');
  assert.equal(RP.startAvoidsEvent(network, opts([quiet], [quiet]), 'r0', t, POLICY), false, 'no option has an event');
  assert.equal(RP.startAvoidsEvent(network, opts([clear], [block]), 'r0', t, POLICY), true, 'a clear road on the chosen route is fine');
});

test('facts: a reroute counts when the old not-entered road has an event and the new road avoids every such edge', () => {
  const { t, block, clear, quiet } = sampleEdges();
  assert.equal(RP.rerouteAvoidsEvent(network, [quiet, block], [quiet], t, POLICY), true);
  assert.equal(RP.rerouteAvoidsEvent(network, [quiet, block], [quiet, block], t, POLICY), false, 'the new road keeps the event edge');
  assert.equal(RP.rerouteAvoidsEvent(network, [quiet, clear], [quiet], t, POLICY), false, 'a clear road is not an event');
  assert.equal(RP.rerouteAvoidsEvent(network, [], [quiet], t, POLICY), false, 'nothing ahead');
  // Not entered = entry time after now, from the current leg's start node.
  const route = { edgeIds: ['a', 'b', 'c', 'd'], legs: [{ routeId: 'x', fromNodeIndex: 0, startedAtMs: 0 }, { routeId: 'y', fromNodeIndex: 1, startedAtMs: 50 }] };
  const known = { nodeTimes: [0, 40, 100, 200, 300], delays: [], arrival: 300 };
  assert.deepEqual(RP.notEnteredEdges(route, known, 100), ['d']);
  assert.deepEqual(RP.notEnteredEdges(route, known, 99), ['c', 'd']);
  assert.deepEqual(RP.notEnteredEdges(route, known, 39), ['b', 'c', 'd'], 'edges before the current leg are never counted');
  assert.deepEqual(RP.notEnteredEdges(route, known, 300), []);
});

test('facts: winter_pass = the final route has a mountain pass and the delivery started in winter (Turkish time)', () => {
  const leg = startedAtMs => [{ routeId: 'x', fromNodeIndex: 0, startedAtMs }];
  assert.equal(RP.winterPassDelivery({ facts: { mountainPass: true }, legs: leg(Date.parse('2027-01-10T10:00:00Z')) }, POLICY), true);
  assert.equal(RP.winterPassDelivery({ facts: { mountainPass: false }, legs: leg(Date.parse('2027-01-10T10:00:00Z')) }, POLICY), false);
  assert.equal(RP.winterPassDelivery({ facts: { mountainPass: true }, legs: leg(Date.parse('2027-07-10T10:00:00Z')) }, POLICY), false);
  // 30 Nov 21:30Z is 1 December in Turkey.
  assert.equal(RP.winterPassDelivery({ facts: { mountainPass: true }, legs: leg(Date.parse('2026-11-30T21:30:00Z')) }, POLICY), true);
  assert.equal(RP.winterPassDelivery({ facts: { mountainPass: true }, legs: leg(Date.parse('2026-11-30T20:30:00Z')) }, POLICY), false);
});

// ---- Commands on the in-memory Firestore ------------------------------------------------------------------------------------

/** Synthetic v4 rules (the active version): one quest per slot, so the selection is fixed (all days used are winter days). */
function syntheticRules(easy, medium, hard) {
  const base = devDailyQuestRulesDocument(economy, V4), find = id => structuredClone(base.quests.find(q => q.questId === id));
  return { ...base, quests: [easy, medium, hard].map(x => (typeof x === 'string' ? find(x) : x)) };
}
const REROUTE_2 = { questId: 'dq_hard_road_reroute_2', type: 'road', difficulty: 'hard', requiredLevel: 1, target: 2, rewardMinor: 300000, rewardXp: 40,
  params: { kind: 'reroute_event' } };
const RULES_A = syntheticRules('dq_easy_facility_3', 'dq_medium_road_avoid_1', REROUTE_2);
const RULES_B = syntheticRules('dq_easy_facility_3', 'dq_medium_road_reroute_1', 'dq_hard_road_winter_1');

const db = new FakeFirestore(() => clock.now);
const clock = { now: Date.parse('2027-01-11T06:00:00Z') };
for (const { path, data } of world) db.seed(path, data);
const tick = () => clock.now;
let companies = 0;
const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });

/** A fresh company under the given rules (the rules are swapped only before a company opens its first day). */
async function company(rules) {
  db.seed(V4_PATH, rules); db.docs.delete('v2DailyQuestRules/lc_dev_daily_quests_v5');
  const uid = `roadq_${++companies}`, auth = { uid };
  await initializeIdentity(db, auth, { protocolVersion: 1 });
  await createCompanyCommand(db, auth, req('company', { name: `Road Quest Company ${companies}` }));
  await initializeCompanyEconomyCommand(db, auth, req('economy'));
  await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
  await repinCompanyLogisticsCatalogCommand(db, auth, req('repin'));
  await F.provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);
  let n = 0;
  const x = { auth, key: p => `${p}_${++n}`,
    progress: async slot => (await D.readMyDailyState(db, auth, { protocolVersion: 1 }, tick)).result.quests.find(q => q.slot === slot).progress,
    item: async id => (await readMyDeliveries(db, auth, { protocolVersion: 1 }, tick)).result.items.find(i => i.deliveryId === id) };
  x.cid = companyIdForUid(uid);
  x.terms = id => db.get(`v2Companies/${x.cid}/contracts/${id}`).terms;
  x.start = async (id, routeId) => {
    const t = x.terms(id), asset = kind => t.candidateAssets.find(a => a.kind === kind)?.assetId;
    const payload = { contractId: id, truckId: asset('truck'), driverId: asset('driver'), ...(asset('trailer') ? { trailerId: asset('trailer') } : {}), routeId };
    return (await startDeliveryCommand(db, auth, req(x.key('start'), payload), tick)).result.deliveryId;
  };
  x.finish = async id => {
    for (;;) { const d = await x.item(id); if (d.arrivalReady) break; clock.now = Math.max(clock.now + 1, Date.parse(d.expectedArrivalAt)); }
    return (await claimDeliveryRewardCommand(db, auth, req(x.key('claim'), { deliveryId: id }), tick)).result;
  };
  /** Offers of the next pools until `pick(terms)` returns a value; accepts that contract. */
  x.find = async pick => {
    for (let i = 0; i < 12; i++) {
      clock.now = (Math.floor(clock.now / EPOCH) + 1) * EPOCH + 1000;
      const pool = (await generateCompanyContractOffersCommand(db, auth, req(x.key('offers')), tick)).result;
      for (const id of pool.contractIds) {
        const t = x.terms(id);
        if (t.configVersion !== 'lc_dev_contract_v12' || !t.routeChoice) continue;
        const found = pick(t);
        if (found) { await acceptContractCommand(db, auth, req(x.key('accept'), { contractId: id }), tick); return { id, t, ...found }; }
      }
    }
    assert.fail('no matching offer');
  };
  return x;
}
/** First time from `from` (10-minute steps, 20 days) when option `o` has an event on its road and another option has none. */
function avoidTime(t, from) {
  const evented = (o, s) => o.edgeIds.some(id => blocking(edgeOf(id), s));
  for (let s = from; s < from + 20 * DAY; s += 10 * MIN) {
    const bad = t.routeChoice.options.find(o => evented(o, s)), clean = t.routeChoice.options.find(o => !evented(o, s));
    if (bad && clean) return { s, bad, clean };
  }
  return null;
}

test('facility: a paid moment moves facility progress once; replay, ALREADY_RESOLVED and NOT_ACTIVE move nothing', async () => {
  const x = await company(RULES_A);
  const open = async () => {
    for (let i = 0; i < 60; i++, clock.now += MIN) {
      const [m] = (await FM.readMyFacilityMoments(db, x.auth, { protocolVersion: 1 }, tick)).result.moments; if (m) return m;
    }
    assert.fail('no open moment');
  };
  assert.equal(await x.progress('easy'), 0);
  const m = await open();
  const first = await FM.resolveFacilityMomentCommand(db, x.auth, req('m1', { momentId: m.momentId }), tick);
  assert.equal(await x.progress('easy'), 1);
  assert.deepEqual(await FM.resolveFacilityMomentCommand(db, x.auth, req('m1', { momentId: m.momentId }), tick), first);
  assert.equal(await x.progress('easy'), 1, 'idempotent replay');
  await assert.rejects(FM.resolveFacilityMomentCommand(db, x.auth, req('m1b', { momentId: m.momentId }), tick), code('MOMENT_ALREADY_RESOLVED'));
  await assert.rejects(FM.resolveFacilityMomentCommand(db, x.auth, req('m_future', { momentId: `fm-${Math.floor(clock.now / (20 * MIN)) + 5}` }), tick),
    code('MOMENT_NOT_ACTIVE'));
  assert.equal(await x.progress('easy'), 1, 'failed commands');
  clock.now += 20 * MIN;
  const m2 = await open();
  await FM.resolveFacilityMomentCommand(db, x.auth, req('m2', { momentId: m2.momentId }), tick);
  assert.equal(await x.progress('easy'), 2);
});

test('avoid_event: starting the clean route while another option has an event moves it; starting the evented route does not', async () => {
  const x = await company(RULES_A);
  const first = await x.find(t => (t.routeChoice.options.length > 1 ? avoidTime(t, clock.now) : null));
  clock.now = first.s;
  const bad = await x.start(first.id, first.bad.routeId);
  assert.equal(await x.progress('medium'), 0, 'started on the evented route');
  await x.finish(bad);
  const second = await x.find(t => (t.routeChoice.options.length > 1 ? avoidTime(t, clock.now) : null));
  clock.now = second.s;
  assert.ok(M.isWinterDay(M.dayWindow(clock.now).dayKey));
  assert.equal(await x.progress('medium'), 0);
  await x.start(second.id, second.clean.routeId);
  assert.equal(await x.progress('medium'), 1);
});

test('reroute_event: a reroute around an event ahead moves it; a failed reroute moves nothing', async () => {
  const x = await company(RULES_A);
  // An option with an event on an edge it has not entered one second after the start, and another option that avoids that edge.
  let start = null;
  const picked = await x.find(t => {
    const [o, ...others] = t.routeChoice.options;
    if (!others.length) return null;
    for (let s0 = clock.now; s0 < clock.now + 20 * DAY; s0 += 10 * MIN) {
      const route = RP.currentRoute(t.routeChoice, RP.firstLeg(o.routeId, s0), network);
      const known = RP.schedule(network, route.nodeIds, route.edgeIds, route.legs, t.routeChoice.msPerDriveMinute, s0 + 1000, t.routeChoice.eventPolicy);
      const ahead = RP.notEnteredEdges(route, known, s0 + 1000).filter(id => blocking(edgeOf(id), s0 + 1000));
      if (ahead.length && others.some(x2 => !ahead.some(id => x2.edgeIds.includes(id)))) { start = { s0, ahead }; return { o }; }
    }
    return null;
  });
  clock.now = start.s0;
  const id = await x.start(picked.id, picked.o.routeId);
  clock.now += 1000;
  const r1 = await x.item(id);
  const around = r1.plan.rerouteOptions.find(o => !start.ahead.some(e => o.edgeIds.includes(e)));
  assert.ok(around, 'a reroute option avoids every event edge ahead');
  assert.equal(await x.progress('hard'), 0);
  await rerouteDeliveryCommand(db, x.auth, req('reroute_1', { deliveryId: id, routeId: around.routeId }), tick);
  assert.equal(await x.progress('hard'), 1);
  // The second reroute counts only if the road it leaves has an event ahead that the new road avoids (independent check).
  clock.now += 1000;
  const r2 = await x.item(id), next = r2.plan.rerouteOptions[0];
  assert.ok(next);
  const times = r2.plan.nodeTimes.map(Date.parse);
  const delivery = db.get(`v2Companies/${x.cid}/deliveries/${id}`);
  const route = RP.currentRoute(picked.t.routeChoice, delivery.plan, network);
  const notEntered = route.edgeIds.filter((_, i) => i >= route.legs.at(-1).fromNodeIndex && times[i] > clock.now);
  const evented = notEntered.filter(e => blocking(edgeOf(e), clock.now));
  const counts = evented.length > 0 && !evented.some(e => next.edgeIds.includes(e));
  await rerouteDeliveryCommand(db, x.auth, req('reroute_2', { deliveryId: id, routeId: next.routeId }), tick);
  assert.equal(await x.progress('hard'), counts ? 2 : 1);
  const after = await x.progress('hard');
  clock.now += 1000;
  await assert.rejects(rerouteDeliveryCommand(db, x.auth, req('reroute_3', { deliveryId: id, routeId: next.routeId }), tick), code('REROUTE_LIMIT_REACHED'));
  assert.equal(await x.progress('hard'), after, 'a failed reroute');
});

test('winter_pass: a winter delivery whose final route crosses a pass moves it at the reward claim, not at the start', async () => {
  const x = await company(RULES_B);
  const pass = await x.find(t => {
    const o = t.routeChoice.options.find(p => p.mountainPass);
    return o ? { o } : null;
  });
  assert.ok(M.isWinterDay(M.dayWindow(clock.now).dayKey));
  const id = await x.start(pass.id, pass.o.routeId);
  assert.equal(await x.progress('hard'), 0, 'not at the start');
  await x.finish(id);
  assert.ok(M.isWinterDay(M.dayWindow(clock.now).dayKey));
  assert.equal(await x.progress('hard'), 1);
});

test('winter_pass: a winter delivery started over a pass and rerouted to a road without one does not move it', async () => {
  const x = await company(RULES_B);
  // A pass option, and a reroute one second after its start onto a road without a mountain pass edge.
  const pass = await x.find(t => {
    const o = t.routeChoice.options.find(p => p.mountainPass);
    return o && t.routeChoice.options.some(p => !p.mountainPass) ? { o } : null;
  });
  const id = await x.start(pass.id, pass.o.routeId);
  clock.now += 1000;
  const noPass = (await x.item(id)).plan.rerouteOptions.find(o => !o.edgeIds.some(e => edgeOf(e).mountainPass));
  assert.ok(noPass, 'a reroute without a pass');
  await rerouteDeliveryCommand(db, x.auth, req('to_no_pass', { deliveryId: id, routeId: noPass.routeId }), tick);
  const final = RP.currentRoute(pass.t.routeChoice, db.get(`v2Companies/${x.cid}/deliveries/${id}`).plan, network);
  assert.equal(final.facts.mountainPass, false);
  await x.finish(id);
  assert.ok(M.isWinterDay(M.dayWindow(clock.now).dayKey));
  assert.equal(await x.progress('hard'), 0);
});
