// DAILY_QUESTS_CONTRACT v1: pure model (UTC+3 day, rules, deterministic selection, progress, streak) and the read + claim
// commands with the REAL command code on the in-memory Firestore over the real dev world (after the dev player seed).
import test from 'node:test';
import assert from 'node:assert/strict';
import { Timestamp } from 'firebase-admin/firestore';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { FakeFirestore } from './fakeFirestore.mjs';

Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
const M = await import('../functions/lib/dailyQuestsModel.js');
const D = await import('../functions/lib/dailyQuests.js');
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { devDailyQuestRulesDocument } = await import('../functions/lib/devDailyQuests.js');
const { validateConfig } = await import('../functions/lib/economyModel.js');
const { operationId } = await import('../functions/lib/economy.js');
const { runPlayerSeed, PLAYER_UID } = await import('../scripts/seed-emulator-player.mjs');

const world = devWorldDocuments(), byPath = Object.fromEntries(world.map(d => [d.path, d.data]));
const economy = validateConfig(byPath['v2WorldConfig/lc_dev_economy_v1'], 'lc_dev_economy_v1');
const rulesDoc = () => structuredClone(devDailyQuestRulesDocument(economy));
const RULES = M.validateDailyQuestRules(rulesDoc(), D.LOCAL_DEV_DAILY_QUEST_RULES_VERSION, economy);
/** İ6b: the active rules of the seeded dev world (quest XP 10 / 20 / 40). */
const rulesV2Doc = () => structuredClone(devDailyQuestRulesDocument(economy, D.LOCAL_DEV_DAILY_QUEST_RULES_V2));
const RULES_V2 = M.validateDailyQuestRules(rulesV2Doc(), D.LOCAL_DEV_DAILY_QUEST_RULES_V2, economy);
const V1_PATH = 'v2DailyQuestRules/lc_dev_daily_quests_v1', V2_PATH = 'v2DailyQuestRules/lc_dev_daily_quests_v2';
/** İ10: v2 + road and facility quests. */
const rulesV3Doc = () => structuredClone(devDailyQuestRulesDocument(economy, D.LOCAL_DEV_DAILY_QUEST_RULES_V3));
const RULES_V3 = M.validateDailyQuestRules(rulesV3Doc(), D.LOCAL_DEV_DAILY_QUEST_RULES_V3, economy);
const V3_PATH = 'v2DailyQuestRules/lc_dev_daily_quests_v3';
/** 25 Dec: the active rules of the seeded dev world (v3 + 5 Altın on login day 7, §3.3). */
const rulesV5Doc = () => structuredClone(devDailyQuestRulesDocument(economy, D.LOCAL_DEV_DAILY_QUEST_RULES_V5));
const RULES_V5 = M.validateDailyQuestRules(rulesV5Doc(), D.LOCAL_DEV_DAILY_QUEST_RULES_V5, economy);
const V4_PATH = 'v2DailyQuestRules/lc_dev_daily_quests_v4', V5_PATH = 'v2DailyQuestRules/lc_dev_daily_quests_v5';
const code = c => e => e.details?.code === c;

test('day: UTC+3 calendar day, boundary at 21:00Z, previous day across months and years', () => {
  assert.deepEqual(M.dayWindow(Date.parse('2026-12-11T12:00:00Z')),
    { dayKey: '2026-12-11', startsAt: Date.parse('2026-12-10T21:00:00Z'), endsAt: Date.parse('2026-12-11T21:00:00Z') });
  assert.equal(M.dayWindow(Date.parse('2026-12-11T20:59:59.999Z')).dayKey, '2026-12-11');
  assert.equal(M.dayWindow(Date.parse('2026-12-11T21:00:00Z')).dayKey, '2026-12-12');
  assert.equal(M.dayWindow(Date.parse('2026-12-31T21:00:00Z')).dayKey, '2027-01-01');
  assert.equal(M.previousDayKey('2027-01-01'), '2026-12-31'); assert.equal(M.previousDayKey('2028-03-01'), '2028-02-29');
  for (const bad of ['2026-13-01', '2026-02-30', '26-12-11', '2026-12-11T00', 20261211, null]) assert.equal(M.isDayKey(bad), false, String(bad));
});

test('rules: dev catalog validates; fixed UTC+3, grace 0, 7 LGC login days, every slot fillable at level 1', () => {
  assert.deepEqual(RULES.loginRewards.map(r => r.rewardMinor), [100000, 150000, 200000, 250000, 300000, 400000, 1000000]);
  assert.equal(RULES.loginRewards.reduce((a, r) => a + r.rewardMinor, 0), 2400000); // 24000 LGC a cycle
  assert.deepEqual(RULES.quests.filter(q => q.difficulty === 'easy').map(q => [q.rewardMinor, q.rewardXp])[0], [50000, 20]);
  assert.deepEqual(RULES.quests.filter(q => q.difficulty === 'medium').map(q => [q.rewardMinor, q.rewardXp])[0], [150000, 40]);
  assert.deepEqual(RULES.quests.filter(q => q.difficulty === 'hard').map(q => [q.rewardMinor, q.rewardXp])[0], [300000, 80]);
  // İ6b v2: the same quests, targets, levels, LGC and login table; only the quest XP is 10 / 20 / 40.
  const xpOf = { easy: 10, medium: 20, hard: 40 };
  assert.deepEqual(RULES_V2.quests.map(q => ({ ...q, rewardXp: undefined })), RULES.quests.map(q => ({ ...q, rewardXp: undefined })));
  assert.ok(RULES_V2.quests.every(q => q.rewardXp === xpOf[q.difficulty]));
  assert.deepEqual(RULES_V2.loginRewards, RULES.loginRewards);
  assert.deepEqual(byPath[V2_PATH], rulesV2Doc()); assert.deepEqual(byPath[V1_PATH], rulesDoc());
  const bad = [
    d => { d.dayOffsetMs = 0; }, d => { d.streakGraceDays = 1; }, d => { d.loginRewards.pop(); }, d => { d.loginRewards[6].altin = 1; },
    d => { d.loginRewards[0].rewardXp = 5; }, d => { d.loginRewards[1].day = 3; }, d => { d.economyHash = '0'.repeat(64); },
    d => { d.quests = d.quests.filter(q => q.difficulty !== 'hard' || q.requiredLevel > 1); }, d => { d.quests[1].questId = d.quests[0].questId; },
    d => { d.quests[0].params = {}; }, d => { d.quests[2].params = { cityId: 'istanbul', extra: 1 }; }, d => { d.quests[4].params = { x: 1 }; },
    d => { d.quests[0].type = 'trade'; }, d => { d.quests[0].target = 0; }, d => { d.quests[0].rewardMinor = -1; }, d => { d.slots = ['hard', 'easy', 'medium']; },
    d => { d.approval = 'production'; }, d => { d.extra = true; }, d => { d.firstBuildRewardMinor = 300000; },
  ];
  for (const mutate of bad) {
    const d = rulesDoc(); mutate(d);
    assert.throws(() => M.validateDailyQuestRules(d, D.LOCAL_DEV_DAILY_QUEST_RULES_VERSION, economy), code('FAILED_PRECONDITION'), mutate.toString());
  }
});

test('selection: deterministic per company/day/slot, level-gated pools, different days differ somewhere', () => {
  const a = M.selectQuests(RULES, 'co_a', '2026-12-11', 1);
  assert.deepEqual(a, M.selectQuests(RULES, 'co_a', '2026-12-11', 1));
  assert.deepEqual(a.map(q => q.difficulty), ['easy', 'medium', 'hard']);
  const seen = { 1: new Set(), 3: new Set() };
  for (let d = 1; d <= 28; d++) {
    const day = `2027-02-${String(d).padStart(2, '0')}`;
    for (const level of [1, 3]) for (const q of M.selectQuests(RULES, 'co_a', day, level)) { seen[level].add(q.questId); assert.ok(q.requiredLevel <= level); }
  }
  assert.ok(!seen[1].has('dq_medium_staff_1') && !seen[1].has('dq_medium_build_1') && !seen[1].has('dq_hard_fleet_1'));
  assert.equal(seen[3].size, RULES.quests.length); // every quest shows up at level 3 within four weeks
  assert.throws(() => M.selectQuests(RULES, 'co_a', '2026-12-11', 0.5));
});

test('§3.4 v5 = v4 with three different things to do every day, in every season and at every level; the older versions choose as before', () => {
  const v4 = M.validateDailyQuestRules(structuredClone(devDailyQuestRulesDocument(economy, D.LOCAL_DEV_DAILY_QUEST_RULES_V4)), D.LOCAL_DEV_DAILY_QUEST_RULES_V4, economy);
  const { variety, ...rest } = RULES_V5;
  assert.equal(variety, M.QUEST_VARIETY); assert.equal(RULES_V5.schemaVersion, 3); assert.deepEqual({ ...rest, version: v4.version, schemaVersion: 2 }, v4);
  assert.equal('variety' in v4, false);
  const seen = new Set(); let repeatedBefore = 0;
  for (let d = 0; d < 365; d++) {
    const day = new Date(Date.UTC(2027, 0, 1 + d)).toISOString().slice(0, 10);
    for (const level of [1, 2, 3, 9]) {
      const quests = M.selectQuests(RULES_V5, 'co_a', day, level);
      assert.deepEqual(quests.map(q => q.difficulty), ['easy', 'medium', 'hard']); assert.deepEqual(quests, M.selectQuests(RULES_V5, 'co_a', day, level));
      assert.equal(new Set(quests.map(M.questSubject)).size, 3, `${day} level ${level}: ${quests.map(q => q.questId)}`);
      for (const q of quests) { seen.add(q.questId); assert.ok(q.requiredLevel <= level); }
      if (new Set(M.selectQuests(v4, 'co_a', day, level).map(M.questSubject)).size < 3) repeatedBefore++;
    }
  }
  assert.equal(seen.size, RULES_V5.quests.length, 'nothing dropped out of the pools'); assert.ok(repeatedBefore > 0, 'what v5 is for');
  // Nothing else left: a slot rather repeats than stays empty.
  const narrow = rulesV5Doc(); narrow.quests = narrow.quests.filter(q => ['dq_easy_deliver_2', 'dq_medium_long_1', 'dq_hard_deliver_5'].includes(q.questId));
  assert.deepEqual(M.selectQuests(M.validateDailyQuestRules(narrow, narrow.version, economy), 'co_a', '2027-05-01', 1).map(q => q.questId), ['dq_easy_deliver_2', 'dq_medium_long_1', 'dq_hard_deliver_5']);
  for (const mutate of [d => { delete d.variety; }, d => { d.variety = 'none'; }, d => { d.schemaVersion = 2; }, d => { d.loginRewards[6].altin = 0; }]) {
    const d = rulesV5Doc(); mutate(d); assert.throws(() => M.validateDailyQuestRules(d, d.version, economy), code('FAILED_PRECONDITION'), mutate.toString());
  }
});

test('progress: delivery distance, city origin or destination, build/staff/fleet, capped at target, claimed untouched', () => {
  const q = id => RULES.quests.find(x => x.questId === id);
  const bursa = { kind: 'delivery', distanceKm: 385, originCityId: 'ankara', destinationCityId: 'bursa' };
  const istanbul = { kind: 'delivery', distanceKm: 453, originCityId: 'ankara', destinationCityId: 'istanbul' };
  const inbound = { kind: 'delivery', distanceKm: 453, originCityId: 'istanbul', destinationCityId: 'ankara' };
  assert.equal(M.questMatches(q('dq_easy_deliver_2'), bursa), true);
  assert.equal(M.questMatches(q('dq_medium_long_1'), bursa), false); assert.equal(M.questMatches(q('dq_medium_long_1'), istanbul), true);
  assert.equal(M.questMatches(q('dq_medium_city_istanbul'), bursa), false);
  assert.equal(M.questMatches(q('dq_medium_city_istanbul'), istanbul), true); assert.equal(M.questMatches(q('dq_medium_city_istanbul'), inbound), true);
  assert.equal(M.questMatches(q('dq_medium_build_1'), { kind: 'build' }), true); assert.equal(M.questMatches(q('dq_medium_build_1'), { kind: 'staff' }), false);
  assert.equal(M.questMatches(q('dq_medium_staff_1'), { kind: 'staff' }), true); assert.equal(M.questMatches(q('dq_hard_fleet_1'), { kind: 'fleet' }), true);
  const day = { level: 3, createdAt: null, slots: [{ slot: 'easy', questId: 'dq_easy_deliver_2', progress: 0, claimed: false },
    { slot: 'medium', questId: 'dq_medium_long_1', progress: 1, claimed: true }, { slot: 'hard', questId: 'dq_hard_long_2', progress: 0, claimed: false }] };
  let s = day;
  for (let i = 0; i < 3; i++) s = M.applyQuestEvent(RULES, s, istanbul);
  assert.deepEqual(s.slots.map(x => x.progress), [2, 1, 2]); assert.equal(s.slots[1].claimed, true);
  assert.deepEqual(M.applyQuestEvent(RULES, day, { kind: 'fleet' }), day);
});

test('streak: day 1 on first claim or after a gap, +1 after yesterday, day 7 wraps to 1; login view', () => {
  assert.equal(M.nextStreakDay(null, '2026-12-11'), 1);
  const at = (lastDayKey, streakDay) => ({ lastDayKey, streakDay, claims: 9 });
  assert.equal(M.nextStreakDay(at('2026-12-10', 1), '2026-12-11'), 2);
  assert.equal(M.nextStreakDay(at('2026-12-10', 6), '2026-12-11'), 7);
  assert.equal(M.nextStreakDay(at('2026-12-10', 7), '2026-12-11'), 1);
  assert.equal(M.nextStreakDay(at('2026-12-09', 5), '2026-12-11'), 1);
  const fresh = M.loginView(RULES, null, '2026-12-11');
  assert.deepEqual({ ...fresh, rewards: fresh.rewards.length }, { streakDay: 0, claimedToday: false, claimableToday: true, todayDay: 1,
    todayRewardMinor: '100000', rewards: 7, adDouble: { status: 'deferred' } });
  assert.deepEqual(M.loginView(RULES, at('2026-12-11', 3), '2026-12-11').todayDay, 3);
  const alive = M.loginView(RULES, at('2026-12-10', 3), '2026-12-11');
  assert.equal(alive.streakDay, 3); assert.equal(alive.todayDay, 4); assert.equal(alive.todayRewardMinor, '250000');
  assert.equal(M.loginView(RULES, at('2026-12-09', 3), '2026-12-11').streakDay, 0);
});

test('payloads: strict allowlists', () => {
  assert.deepEqual(M.loginPayload({ dayKey: '2026-12-11' }), { dayKey: '2026-12-11', adRewardId: null });
  assert.deepEqual(M.loginPayload({ dayKey: '2026-12-11', adRewardId: 'ad_1' }), { dayKey: '2026-12-11', adRewardId: 'ad_1' });
  assert.deepEqual(M.questPayload({ dayKey: '2026-12-11', slot: 'hard' }), { dayKey: '2026-12-11', slot: 'hard' });
  for (const p of [{}, { dayKey: '2026-12-32' }, { dayKey: '2026-12-11', streakDay: 7 }, { dayKey: '2026-12-11', rewardMinor: 1 }, null, []])
    assert.throws(() => M.loginPayload(p), code('INVALID_ARGUMENT'), JSON.stringify(p));
  for (const p of [{ dayKey: '2026-12-11' }, { dayKey: '2026-12-11', slot: 'legendary' }, { dayKey: '2026-12-11', slot: 'easy', progress: 2 }, { slot: 'easy' }])
    assert.throws(() => M.questPayload(p), code('INVALID_ARGUMENT'), JSON.stringify(p));
});

async function seeded(without = []) {
  const H = 3600000, clock = { now: Math.floor(1_800_000_000_000 / H) * H + 60000 };
  const db = new FakeFirestore(() => clock.now);
  for (const { path, data } of world) if (!without.includes(path)) db.seed(path, data);
  const deps = { log: () => {}, clock: () => clock.now, now: () => clock.now, sleep: async ms => { clock.now += ms; },
    read: async p => db.get(p), create: async (p, d) => db.seed(p, d) };
  const seed = await runPlayerSeed(db, deps);
  const auth = { uid: PLAYER_UID }, root = `v2Companies/${seed.companyId}`, c = () => clock.now;
  let n = 0;
  const req = (payload, key = `k${++n}`) => ({ protocolVersion: 1, idempotencyKey: key, payload });
  return { db, clock, seed, auth, root, cid: seed.companyId, req,
    read: async () => (await D.readMyDailyState(db, auth, { protocolVersion: 1 }, c)).result,
    login: (payload, key) => D.claimLoginRewardCommand(db, auth, req(payload, key), c),
    quest: (payload, key) => D.claimQuestRewardCommand(db, auth, req(payload, key), c),
    balance: () => db.get(`${root}/state/finance`).balance, xp: () => db.get(`${root}/state/progression`).xp };
}

test('read: today\'s quests from the seed commands (delivery, hire), level pinned, login claimable; read writes nothing', async () => {
  const x = await seeded(), state = await x.read();
  const window = M.dayWindow(x.clock.now);
  assert.equal(state.dayKey, window.dayKey); assert.equal(state.nextResetAt, new Date(window.endsAt).toISOString());
  assert.equal(state.rulesVersion, 'lc_dev_daily_quests_v5'); assert.equal(state.level, 3); assert.equal(state.currency, 'LGC'); assert.equal(state.scale, 2);
  // Expected progress = the model applied to the seed's progress events: its completed deliveries (one, or two when the first job's
  // net cannot pay for the worker and the ramp, İ3), then the worker hire.
  let expected = M.freshDay(RULES_V5, x.cid, state.dayKey, 3);
  for (const id of [x.seed.contracts.deliver, x.seed.contracts.cold]) {
    const c = x.db.get(`${x.root}/contracts/${id}`);
    if (c.status !== 'completed') continue;
    expected = M.applyQuestEvent(RULES_V5, expected, { kind: 'delivery', distanceKm: c.terms.route.distance, originCityId: c.terms.route.originCityId,
      destinationCityId: c.terms.route.destinationCityId });
  }
  expected = M.applyQuestEvent(RULES_V5, expected, { kind: 'staff' });
  assert.deepEqual(state.quests.map(q => [q.slot, q.questId, q.progress]), expected.slots.map(s => [s.slot, s.questId, s.progress]));
  for (const q of state.quests) {
    assert.equal(q.completed, q.progress >= q.target); assert.equal(q.claimable, q.completed && !q.claimed); assert.equal(typeof q.rewardMinor, 'string');
    assert.equal(Object.keys(q).sort().join(','), 'claimable,claimed,completed,difficulty,params,progress,questId,rewardMinor,rewardXp,slot,target,type');
  }
  assert.equal(state.login.claimableToday, true); assert.equal(state.login.rewards.length, 7);
  const before = x.db.commits; await x.read(); assert.equal(x.db.commits, before);
  const stored = x.db.get(`${x.root}/dailyQuests/${state.dayKey}`);
  assert.equal(stored.level, 3); assert.equal(stored.rulesVersion, 'lc_dev_daily_quests_v5'); assert.equal(stored.rulesHash, M.dailyRulesHash(RULES_V5)); assert.ok(stored.createdAt instanceof Timestamp);
});

test('login reward: 1000 LGC day 1, idempotent replay, one per day, stale day, ad deferred, streak and 7-day cycle', async () => {
  const x = await seeded(), { dayKey } = M.dayWindow(x.clock.now), start = x.balance(), xp = x.xp();
  await assert.rejects(x.login({ dayKey: M.previousDayKey(dayKey) }), code('QUEST_EXPIRED'));
  await assert.rejects(x.login({ dayKey, adRewardId: 'ad_1' }), code('AD_VERIFICATION_UNAVAILABLE'));
  const r = await x.login({ dayKey }, 'login_day1');
  assert.deepEqual({ ...r.result, operationId: undefined }, { dayKey, status: 'claimed', streakDay: 1, rewardMinor: '100000', rewardXp: 0, currency: 'LGC',
    scale: 2, balance: String(start + 100000), xp, level: 3, operationId: undefined, adDouble: { status: 'deferred' } });
  assert.equal(r.result.operationId, operationId(x.cid, `login_reward_${dayKey}`));
  assert.equal(x.db.get(`${x.root}/ledger/${r.result.operationId}`).reason, 'login_reward');
  assert.deepEqual(await x.login({ dayKey }, 'login_day1'), r); // receipt replay: same result, no second payout
  assert.equal(x.balance(), start + 100000);
  await assert.rejects(x.login({ dayKey }), code('LOGIN_REWARD_CLAIMED'));
  const after = await x.read(); assert.equal(after.login.claimedToday, true); assert.equal(after.login.claimableToday, false); assert.equal(after.login.streakDay, 1);
  // Days 2..7 then the cycle restarts at day 1; every day pays its table value.
  const paid = [];
  for (let d = 2; d <= 8; d++) {
    x.clock.now += M.DAY_MS;
    const out = await x.login({ dayKey: M.dayWindow(x.clock.now).dayKey });
    paid.push([out.result.streakDay, out.result.rewardMinor]);
  }
  assert.deepEqual(paid, [[2, '150000'], [3, '200000'], [4, '250000'], [5, '300000'], [6, '400000'], [7, '1000000'], [1, '100000']]);
  // A missed day breaks the streak back to day 1.
  x.clock.now += M.DAY_MS; await x.login({ dayKey: M.dayWindow(x.clock.now).dayKey });
  x.clock.now += 2 * M.DAY_MS;
  assert.equal((await x.read()).login.streakDay, 0);
  assert.equal((await x.login({ dayKey: M.dayWindow(x.clock.now).dayKey })).result.streakDay, 1);
  assert.equal(x.db.get(`${x.root}/state/loginStreak`).claims, 10);
  // A corrupt streak document fails closed.
  const path = `${x.root}/state/loginStreak`, good = x.db.get(path);
  for (const bad of [{ ...good, streakDay: 8 }, { ...good, lastDayKey: 'yesterday' }, { ...good, companyId: 'co_other' }, { ...good, extra: 1 }]) {
    x.db.seed(path, bad);
    await assert.rejects(x.read(), code('FAILED_PRECONDITION'));
  }
});

test('quest reward: not complete, claim once with reward and XP, pinned level, expires at the day boundary, tamper fails closed', async () => {
  const x = await seeded(), state = await x.read(), { dayKey } = state;
  const easy = state.quests.find(q => q.slot === 'easy');
  const open = state.quests.find(q => !q.completed);
  await assert.rejects(x.quest({ dayKey, slot: open.slot }), code('QUEST_NOT_COMPLETE'));
  // Two more Bursa-like deliveries are what the client would do; here the stored progress is set to the target directly.
  const path = `${x.root}/dailyQuests/${dayKey}`, stored = x.db.get(path);
  x.db.seed(path, { ...stored, slots: stored.slots.map(s => (s.slot === 'easy' ? { ...s, progress: easy.target } : s)) });
  const start = x.balance(), xp = x.xp();
  const r = await x.quest({ dayKey, slot: 'easy' }, 'quest_easy');
  assert.equal(r.result.questId, easy.questId); assert.equal(r.result.rewardMinor, '50000'); assert.equal(r.result.rewardXp, 10);
  assert.equal(r.result.balance, String(start + 50000)); assert.equal(r.result.xp, xp + 10);
  assert.equal(x.db.get(`${x.root}/ledger/${operationId(x.cid, `daily_quest_${dayKey}_easy`)}`).reason, 'daily_quest_reward');
  assert.deepEqual(await x.quest({ dayKey, slot: 'easy' }, 'quest_easy'), r);
  await assert.rejects(x.quest({ dayKey, slot: 'easy' }), code('QUEST_ALREADY_CLAIMED'));
  const read = await x.read();
  assert.equal(read.quests[0].claimed, true); assert.equal(read.quests[0].claimable, false); assert.equal(read.level, 3);
  assert.deepEqual(read.quests.map(q => q.questId), state.quests.map(q => q.questId));
  // Tampering with the stored day (progress above target, claimed without progress, another quest) fails closed.
  const good = x.db.get(path);
  for (const bad of [{ ...good, slots: good.slots.map((s, i) => (i === 2 ? { ...s, progress: 99 } : s)) },
    { ...good, slots: good.slots.map((s, i) => (i === 2 ? { ...s, progress: 0, claimed: true } : s)) },
    { ...good, slots: good.slots.map((s, i) => (i === 1 ? { ...s, questId: 'dq_hard_fleet_1' } : s)) }, { ...good, level: 1 }, { ...good, rulesHash: '0'.repeat(64) }]) {
    x.db.seed(path, bad);
    await assert.rejects(x.read(), code('FAILED_PRECONDITION'));
  }
  x.db.seed(path, good);
  // After 00:00 UTC+3 yesterday's completed quest can no longer be claimed; today's quests start at 0.
  x.clock.now = M.dayWindow(x.clock.now).endsAt;
  await assert.rejects(x.quest({ dayKey, slot: 'medium' }), code('QUEST_EXPIRED'));
  const next = await x.read();
  assert.notEqual(next.dayKey, dayKey); assert.ok(next.quests.every(q => q.progress === 0 && !q.claimed));
});

test('not ready: without rules (or rules for another economy) reads report dailyReady false, claims refuse, hooks write nothing', async () => {
  const x = await seeded(), { dayKey } = M.dayWindow(x.clock.now);
  // The seed opened today under v2; a missing day is what "not ready" is about, so move to tomorrow.
  x.clock.now += M.DAY_MS;
  const tomorrow = M.dayWindow(x.clock.now).dayKey;
  for (const variant of [undefined, 'other_economy']) {
    for (const [path, doc] of [[V1_PATH, rulesDoc], [V2_PATH, rulesV2Doc], [V3_PATH, rulesV3Doc], [V4_PATH, () => structuredClone(devDailyQuestRulesDocument(economy, D.LOCAL_DEV_DAILY_QUEST_RULES_V4))], [V5_PATH, rulesV5Doc]]) {
      if (variant === undefined) x.db.docs.delete(path); else x.db.seed(path, { ...doc(), economyVersion: variant });
    }
    assert.deepEqual(await x.read(), { hasCompany: true, economyReady: true, dailyReady: false });
    await assert.rejects(x.login({ dayKey: tomorrow }), code('DAILY_QUESTS_NOT_READY'));
    await assert.rejects(x.quest({ dayKey: tomorrow, slot: 'easy' }), code('DAILY_QUESTS_NOT_READY'));
    const prep = await x.db.runTransaction(async tx => {
      const { readFoundation } = await import('../functions/lib/company.js');
      return D.prepareDailyQuestProgress(tx, x.db, await readFoundation(tx, x.db, PLAYER_UID), x.clock.now);
    });
    assert.equal(prep.apply({ kind: 'staff' }), undefined);
  }
  assert.notEqual(dayKey, tomorrow);
  // Rules for this economy that drifted fail closed (the command stops rather than skipping progress): the active v2 ...
  x.db.seed(V2_PATH, { ...rulesV2Doc(), economyHash: '0'.repeat(64) });
  await assert.rejects(x.read(), code('FAILED_PRECONDITION'));
  // ... and the v1 fallback when v2 is not seeded.
  x.db.docs.delete(V2_PATH); x.db.seed(V1_PATH, { ...rulesDoc(), economyHash: '0'.repeat(64) });
  await assert.rejects(x.read(), code('FAILED_PRECONDITION'));
});

test('İ6b version switch: a day opened under v1 finishes under v1 (20 XP); the next day opens under v2 (10 XP); v1 is the fallback', async () => {
  // An emulator seeded before İ6b: only v1, so today opens under v1.
  const x = await seeded([V2_PATH, V3_PATH, V4_PATH, V5_PATH]), first = await x.read(), { dayKey } = first;
  assert.equal(first.rulesVersion, 'lc_dev_daily_quests_v1');
  assert.ok(first.quests.every(q => q.rewardXp === { easy: 20, medium: 40, hard: 80 }[q.slot]));
  const path = `${x.root}/dailyQuests/${dayKey}`;
  assert.equal(x.db.get(path).rulesVersion, 'lc_dev_daily_quests_v1');
  // The İ6b seed adds v2. Today keeps v1: read, progress and the quest claim.
  x.db.seed(V2_PATH, rulesV2Doc());
  const same = await x.read();
  assert.equal(same.rulesVersion, 'lc_dev_daily_quests_v1'); assert.deepEqual(same.quests, first.quests);
  const prep = await x.db.runTransaction(async tx => {
    const { readFoundation } = await import('../functions/lib/company.js');
    const p = await D.prepareDailyQuestProgress(tx, x.db, await readFoundation(tx, x.db, PLAYER_UID), x.clock.now);
    p.apply({ kind: 'staff' }); return p;
  });
  assert.ok(prep);
  const stored = x.db.get(path);
  assert.equal(stored.rulesVersion, 'lc_dev_daily_quests_v1'); assert.equal(stored.rulesHash, M.dailyRulesHash(RULES));
  const easy = first.quests.find(q => q.slot === 'easy');
  x.db.seed(path, { ...stored, slots: stored.slots.map(s => (s.slot === 'easy' ? { ...s, progress: easy.target } : s)) });
  const xp = x.xp(), claimed = await x.quest({ dayKey, slot: 'easy' });
  assert.equal(claimed.result.rewardXp, 20); assert.equal(claimed.result.xp, xp + 20);
  // The next day opens under v2.
  x.clock.now += M.DAY_MS;
  const next = await x.read();
  assert.equal(next.rulesVersion, 'lc_dev_daily_quests_v2');
  assert.ok(next.quests.every(q => q.rewardXp === { easy: 10, medium: 20, hard: 40 }[q.slot]));
  // A day pinned to an unknown, missing or other-economy version fails closed.
  const good = x.db.get(path);
  x.clock.now -= M.DAY_MS;
  for (const bad of [{ ...good, rulesVersion: 'lc_dev_daily_quests_v9' }, { ...good, rulesVersion: 'lc_dev_daily_quests_v2' }]) {
    x.db.seed(path, bad);
    await assert.rejects(x.read(), code('FAILED_PRECONDITION'));
  }
  x.db.seed(path, good); x.db.docs.delete(V1_PATH);
  await assert.rejects(x.read(), code('FAILED_PRECONDITION'));
});

test('build hook: the extra ramp completion claim advances build progress in the same transaction', async () => {
  const x = await seeded(), before = await x.read();
  x.clock.now += 4 * 60000; // past the 3 min ramp; same UTC+3 day
  assert.equal(M.dayWindow(x.clock.now).dayKey, before.dayKey);
  const deps = { log: () => {}, clock: () => x.clock.now, now: () => x.clock.now, sleep: async ms => { x.clock.now += ms; },
    read: async p => x.db.get(p), create: async (p, d) => x.db.seed(p, d) };
  const rerun = await runPlayerSeed(x.db, deps);
  assert.equal(rerun.statuses.devseed_complete_extra_ramp_1, 'run');
  const pinned = { level: before.level, createdAt: null, slots: before.quests.map(q => ({ slot: q.slot, questId: q.questId, progress: q.progress, claimed: q.claimed })) };
  const expected = M.applyQuestEvent(RULES_V5, pinned, { kind: 'build' });
  assert.deepEqual((await x.read()).quests.map(q => q.progress), expected.slots.map(s => s.progress));
  assert.equal(rerun.daily.level, 3); // the ramp's XP does not reshuffle today's quests
});
