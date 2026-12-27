// DAILY_QUESTS_CONTRACT §3.3 (owner decision, 25 Dec): lc_dev_daily_quests_v4 = v3 + 5 Altın on login day 7, beside the LGC.
// Real command code on the in-memory Firestore over the dev world; v4 arrives during the first day, as on an emulator seeded before it.
import test from 'node:test';
import assert from 'node:assert/strict';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { FakeFirestore } from './fakeFirestore.mjs';
import { checkBooks } from './store.fixtures.mjs';

Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
const M = await import('../functions/lib/dailyQuestsModel.js');
const D = await import('../functions/lib/dailyQuests.js');
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { devDailyQuestRulesDocument } = await import('../functions/lib/devDailyQuests.js');
const { validateConfig } = await import('../functions/lib/economyModel.js');
const { runPlayerSeed, PLAYER_UID } = await import('../scripts/seed-emulator-player.mjs');

// v5 (§3.4) keeps the login table of v4 and only draws the quests differently; v4 itself is checked here.
const world = devWorldDocuments().filter(d => !d.path.endsWith("/lc_dev_daily_quests_v5")), economy = validateConfig(world.find(d => d.path === 'v2WorldConfig/lc_dev_economy_v1').data, 'lc_dev_economy_v1');
const V3 = D.LOCAL_DEV_DAILY_QUEST_RULES_V3, V4 = D.LOCAL_DEV_DAILY_QUEST_RULES_V4, V4_PATH = `v2DailyQuestRules/${V4}`;
const doc = version => structuredClone(devDailyQuestRulesDocument(economy, version)), rules = version => M.validateDailyQuestRules(doc(version), version, economy);
const code = c => e => e.details?.code === c;

test('v4 = v3 with 5 Altın on day 7; Altın on another day, none on day 7, too much, or under the old schema is refused', () => {
  assert.deepEqual(rules(V4).loginRewards.map(r => r.altin), [0, 0, 0, 0, 0, 0, 5]);
  const without = r => ({ ...r, version: 0, schemaVersion: 0, loginRewards: r.loginRewards.map(l => ({ ...l, altin: 0 })) });
  assert.deepEqual(without(rules(V4)), without(rules(V3))); assert.equal(rules(V4).schemaVersion, 2); assert.equal(rules(V3).schemaVersion, 1);
  assert.deepEqual(rules(D.LOCAL_DEV_DAILY_QUEST_RULES_V5).loginRewards, rules(V4).loginRewards);
  for (const mutate of [d => { d.loginRewards[0].altin = 5; }, d => { d.loginRewards[5].altin = 1; }, d => { d.loginRewards[6].altin = 0; }, d => { d.loginRewards[6].altin = 101; }, d => { d.loginRewards[6].altin = 2.5; },
    d => { d.loginRewards[6].altin = -5; }, d => { delete d.loginRewards[6].altin; }, d => { d.schemaVersion = 1; }, d => { d.schemaVersion = 3; }]) {
    const d = doc(V4); mutate(d); assert.throws(() => M.validateDailyQuestRules(d, V4, economy), code('FAILED_PRECONDITION'), mutate.toString());
  }
  const old = doc(V3); old.loginRewards[6].altin = 5; assert.throws(() => M.validateDailyQuestRules(old, V3, economy), code('FAILED_PRECONDITION'));
});

test('fifteen days in a row: 5 Altın on days 7 and 14, beside the LGC, each day once; the day opened under v3 keeps its quests', async () => {
  const H = 3600000, clock = { now: Math.floor(1_800_000_000_000 / H) * H + 60000 }, db = new FakeFirestore(() => clock.now);
  for (const { path, data } of world) if (path !== V4_PATH) db.seed(path, data);
  const seed = await runPlayerSeed(db, { log: () => {}, clock: () => clock.now, now: () => clock.now, sleep: async ms => { clock.now += ms; }, read: async p => db.get(p), create: async (p, d) => db.seed(p, d) });
  const auth = { uid: PLAYER_UID }, root = `v2Companies/${seed.companyId}`, c = () => clock.now, under = name => [...db.docs].filter(([p]) => p.startsWith(`${root}/${name}/`)).map(([, d]) => d);
  const view = async () => (await D.readMyDailyState(db, auth, { protocolVersion: 1 }, c)).result, before = await view();
  assert.equal(before.rulesVersion, V3); assert.equal(before.login.rewards[6].altin, 0);
  assert.deepEqual(world.find(d => d.path === V4_PATH).data, doc(V4), 'the dev world has v4'); db.seed(V4_PATH, doc(V4)); const after = await view(); assert.equal(after.rulesVersion, V3, 'today was opened under v3'); assert.deepEqual(after.quests, before.quests);
  assert.deepEqual(after.login.rewards.map(r => r.altin), [0, 0, 0, 0, 0, 0, 5]); assert.equal(after.login.rewards[6].rewardMinor, '1000000');
  let n = 0; const login = (key = `l${++n}`) => D.claimLoginRewardCommand(db, auth, { protocolVersion: 1, idempotencyKey: key, payload: { dayKey: M.dayWindow(clock.now).dayKey } }, c);
  for (let day = 1; day <= 15; day++) {
    const balance = db.get(`${root}/state/finance`).balance, gold = db.get(`${root}/state/gold`)?.balance ?? 0, out = await login(`day${day}`), seventh = day % 7 === 0;
    assert.equal(out.result.streakDay, (day - 1) % 7 + 1); assert.equal(db.get(`${root}/state/finance`).balance, balance + Number(out.result.rewardMinor));
    assert.deepEqual([out.result.altin, out.result.goldBalance], seventh ? [5, gold + 5] : [undefined, undefined], `day ${day}`); assert.equal('altin' in out.result, seventh);
    assert.deepEqual(await login(`day${day}`), out, 'the receipt'); await assert.rejects(login(), code('LOGIN_REWARD_CLAIMED'));
    checkBooks({ gold: db.get(`${root}/state/gold`), goldRows: under('goldLedger'), goldClaims: under('goldClaims'), lgcRows: under('ledger'), store: undefined, purchases: [], record: () => undefined }, `day ${day}`);
    clock.now += M.DAY_MS;
  }
  assert.deepEqual(under('goldLedger').map(r => [r.reason, r.delta, r.balanceAfter]), [['gold_login', 5, 5], ['gold_login', 5, 10]]);
  // The claim of a paid day outlives a rewritten streak: the same day never pays Altın twice.
  clock.now -= 2 * M.DAY_MS; const { dayKey } = M.dayWindow(clock.now); assert.ok(under('goldClaims').some(x => x.source === `login_reward_${dayKey}`));
  const streak = db.get(`${root}/state/loginStreak`); db.seed(`${root}/state/loginStreak`, { ...streak, lastDayKey: M.previousDayKey(dayKey), streakDay: 6 });
  for (const path of [...db.docs.keys()]) if (path.startsWith(`${root}/claims/login_reward_${dayKey}`)) db.docs.delete(path);
  for (const [path, d] of [...db.docs]) if (path.startsWith(`${root}/ledger/`) && d.source === `login_reward_${dayKey}`) db.docs.delete(path);
  await assert.rejects(login(), code('FAILED_PRECONDITION')); assert.equal(db.get(`${root}/state/gold`).balance, 10);
});

test('the player seed\'s real commands move the quests of the day: delivery and hire under v3, delivery and ramp under v4', async () => {
  // v4 draws other quests than v3 for the same day, so each command is checked on a day whose quests it can move.
  const play = async (start, without) => {
    const clock = { now: start }, db = new FakeFirestore(() => clock.now);
    for (const { path, data } of world) if (path !== without) db.seed(path, data);
    const deps = { log: () => {}, clock: () => clock.now, now: () => clock.now, sleep: async ms => { clock.now += ms; }, read: async p => db.get(p), create: async (p, d) => db.seed(p, d) };
    const quests = q => q.map(x => [x.questId, x.progress, x.claimable]), first = quests((await runPlayerSeed(db, deps)).daily.quests);
    clock.now += 4 * 60000; assert.equal((await runPlayerSeed(db, deps)).statuses.devseed_complete_extra_ramp_1, 'run');
    const view = (await D.readMyDailyState(db, { uid: PLAYER_UID }, { protocolVersion: 1 }, () => clock.now)).result; return { version: view.rulesVersion, first, later: quests(view.quests) };
  };
  const v3 = await play(Math.floor(1_800_000_000_000 / 3600000) * 3600000 + 60000, V4_PATH), v4 = await play(Date.parse('2026-12-12T03:40:00Z'));
  assert.equal(v3.version, V3); assert.deepEqual(v3.first, [['dq_easy_deliver_3', 2, false], ['dq_medium_staff_1', 1, true], ['dq_hard_fleet_1', 0, false]]); assert.deepEqual(v3.later, v3.first);
  assert.equal(v4.version, V4); assert.deepEqual(v4.first, [['dq_easy_deliver_3', 3, true], ['dq_medium_build_1', 0, false], ['dq_hard_deliver_5', 3, false]]);
  assert.deepEqual(v4.later, [['dq_easy_deliver_3', 3, true], ['dq_medium_build_1', 1, true], ['dq_hard_deliver_5', 3, false]], 'the finished ramp');
});
