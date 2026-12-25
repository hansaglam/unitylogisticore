// seed-emulator-player: guards, password loading, pure picks, and the whole account flow with the REAL command code
// on the in-memory Firestore over the real dev world (devWorldDocuments). No emulator needed.
import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { FakeFirestore } from './fakeFirestore.mjs';
import {
  assertPlayerSeedEnvironment, assertCurrentFacility, loadPassword, stepStatus, chooseContracts, chooseTopUp, entitlementDocument, runPlayerSeed, KEYS,
  PLAYER_UID, PLAYER_EMAIL, PASSWORD_ENV, PASSWORD_FILE_ENV, COLD_TEMPLATE, DELIVER_TEMPLATE, LEGACY_TEMPLATES, NETWORK_V1_TEMPLATES, V4_TEMPLATES, V5_TEMPLATES, V6_TEMPLATES, V7_TEMPLATES, START_CITY_ID,
  seedHeadquarters, HQ_ENV, needsColdDelivery, FACILITY_SPEND_MINOR, waitForArrival, claimWhenArrived, ARRIVAL_MARGIN_MS,
} from '../scripts/seed-emulator-player.mjs';

const OK_ENV = { FIRESTORE_EMULATOR_HOST: '127.0.0.1:8080', FIREBASE_AUTH_EMULATOR_HOST: '127.0.0.1:9099' };

test('guard: exact local Auth and Firestore hosts, demo project only, no credentials, no arguments', () => {
  assert.doesNotThrow(() => assertPlayerSeedEnvironment(OK_ENV, []));
  assert.doesNotThrow(() => assertPlayerSeedEnvironment({ ...OK_ENV, GCLOUD_PROJECT: LOCAL_PROJECT }, []));
  assert.throws(() => assertPlayerSeedEnvironment(OK_ENV, ['--force']), /no arguments/);
  assert.throws(() => assertPlayerSeedEnvironment({ FIRESTORE_EMULATOR_HOST: '127.0.0.1:8080' }), /FIREBASE_AUTH_EMULATOR_HOST/);
  assert.throws(() => assertPlayerSeedEnvironment({ FIREBASE_AUTH_EMULATOR_HOST: '127.0.0.1:9099' }), /FIRESTORE_EMULATOR_HOST/);
  assert.throws(() => assertPlayerSeedEnvironment({ ...OK_ENV, FIRESTORE_EMULATOR_HOST: 'localhost:8080' }));
  assert.throws(() => assertPlayerSeedEnvironment({ ...OK_ENV, FIREBASE_AUTH_EMULATOR_HOST: '10.0.0.2:9099' }));
  assert.throws(() => assertPlayerSeedEnvironment({ ...OK_ENV, GOOGLE_CLOUD_PROJECT: 'logisticore-prod' }));
  assert.throws(() => assertPlayerSeedEnvironment({ ...OK_ENV, GOOGLE_APPLICATION_CREDENTIALS: '/tmp/sa.json' }));
  assert.throws(() => assertPlayerSeedEnvironment({ ...OK_ENV, FIREBASE_TOKEN: 'x' }));
  assert.throws(() => assertPlayerSeedEnvironment({ ...OK_ENV, FUNCTIONS_EMULATOR_HOST: '127.0.0.1:5002' }));
});

test('account constants match the Unity gate (EmulatorAuthTestGate, ClientEmulatorAuthCredentials)', () => {
  const gate = readFileSync(new URL('../../Assets/Game/Editor/EmulatorAuthTestGate.cs', import.meta.url), 'utf8');
  const protocol = readFileSync(new URL('../../Assets/Game/Backend/ClientProtocol.cs', import.meta.url), 'utf8');
  assert.ok(gate.includes(`ExpectedUid = "${PLAYER_UID}"`));
  assert.ok(protocol.includes(`Email = "${PLAYER_EMAIL}"`));
  assert.ok(protocol.includes(`PasswordEnvironmentVariable = "${PASSWORD_ENV}"`));
  assert.ok(protocol.includes(`FileEnvironmentVariable = "${PASSWORD_FILE_ENV}"`));
});

test('password: env first, else an absolute owner file outside the repo, at least 12 characters; never invented', () => {
  const files = { '/Users/owner/secrets/emu.txt': '  correct-horse-battery \n', '/Users/owner/short.txt': 'short' };
  // loadPassword resolves the path first; on Windows '/Users/x' becomes 'D:\Users\x'. Key the fake files the same way.
  const key = p => p.replace(/^[A-Za-z]:/, '').replaceAll('\\', '/');
  const read = p => files[key(p)], exists = p => key(p) in files, repo = '/Users/owner/LogistiCore-backend';
  assert.equal(loadPassword({ [PASSWORD_ENV]: 'twelve-chars-ok' }, read, exists, repo), 'twelve-chars-ok');
  assert.throws(() => loadPassword({ [PASSWORD_ENV]: 'short' }, read, exists, repo), /at least 12/);
  assert.equal(loadPassword({ [PASSWORD_FILE_ENV]: '/Users/owner/secrets/emu.txt' }, read, exists, repo), 'correct-horse-battery');
  assert.throws(() => loadPassword({}, read, exists, repo), /set LOGISTICORE_EMU_AUTH_PASSWORD or LOGISTICORE_EMU_AUTH_FILE/);
  assert.throws(() => loadPassword({ [PASSWORD_FILE_ENV]: 'secrets/emu.txt' }, read, exists, repo), /absolute path outside/);
  assert.throws(() => loadPassword({ [PASSWORD_FILE_ENV]: `${repo}/backend/.pw` }, read, exists, repo), /outside the repository/);
  assert.throws(() => loadPassword({ [PASSWORD_FILE_ENV]: '/Users/x/LogistiCore/pw.txt' }, read, exists, repo), /outside the repository/);
  assert.throws(() => loadPassword({ [PASSWORD_FILE_ENV]: '/Users/owner/missing.txt' }, read, exists, repo), /does not exist/);
  assert.throws(() => loadPassword({ [PASSWORD_FILE_ENV]: '/Users/owner/short.txt' }, read, exists, repo), /at least 12/);
});

test('pure picks: step status, contract choice, entitlement', () => {
  assert.equal(stepStatus(true, true), 'replay'); assert.equal(stepStatus(true, false), 'replay');
  assert.equal(stepStatus(false, true), 'exists'); assert.equal(stepStatus(false, false), 'run');
  const c = (templateId, originCityId, coldChain) => ({ contractId: templateId, terms: { templateId, route: { originCityId }, coldChain } });
  const pool = [c(DELIVER_TEMPLATE, START_CITY_ID, false), c(COLD_TEMPLATE, START_CITY_ID, true), c('other', 'tr-34-istanbul', false)];
  assert.deepEqual(chooseContracts(pool), { deliver: pool[0], cold: pool[1] });
  assert.throws(() => chooseContracts(pool.slice(1)), /seed:emulator/);
  assert.throws(() => chooseContracts([c(DELIVER_TEMPLATE, START_CITY_ID, true), pool[1]]), /delivery offer/);
  assert.throws(() => chooseContracts([c(DELIVER_TEMPLATE, 'ankara', false), pool[1]]), /delivery offer/);
  // An emulator seeded before İ2 replays its lc_dev_contract_v1 pool: the legacy templates (legacy city id) are accepted.
  const legacy = [c(LEGACY_TEMPLATES.deliver, 'ankara', false), c(LEGACY_TEMPLATES.cold, 'ankara', true)];
  assert.deepEqual(chooseContracts(legacy), { deliver: legacy[0], cold: legacy[1] });
  // An emulator seeded before İ6 replays its lc_dev_contract_v2/v3 pool: those templates are accepted too.
  const network = [c(NETWORK_V1_TEMPLATES.deliver, START_CITY_ID, false), c(NETWORK_V1_TEMPLATES.cold, START_CITY_ID, true)];
  assert.deepEqual(chooseContracts(network), { deliver: network[0], cold: network[1] });
  // An emulator seeded before İ6b replays its lc_dev_contract_v4 pool: those templates are accepted too.
  const v4 = [c(V4_TEMPLATES.deliver, START_CITY_ID, false), c(V4_TEMPLATES.cold, START_CITY_ID, true)];
  assert.deepEqual(chooseContracts(v4), { deliver: v4[0], cold: v4[1] });
  // An emulator seeded before FB8 replays its lc_dev_contract_v5 pool: those templates are accepted too.
  const v5 = [c(V5_TEMPLATES.deliver, START_CITY_ID, false), c(V5_TEMPLATES.cold, START_CITY_ID, true)];
  assert.deepEqual(chooseContracts(v5), { deliver: v5[0], cold: v5[1] });
  // An emulator seeded before FB11 replays its lc_dev_contract_v6 pool: those templates are accepted too.
  const v6 = [c(V6_TEMPLATES.deliver, START_CITY_ID, false), c(V6_TEMPLATES.cold, START_CITY_ID, true)];
  assert.deepEqual(chooseContracts(v6), { deliver: v6[0], cold: v6[1] });
  // An emulator seeded before FB12 replays its lc_dev_contract_v7 pool: those templates are accepted too.
  const v7 = [c(V7_TEMPLATES.deliver, START_CITY_ID, false), c(V7_TEMPLATES.cold, START_CITY_ID, true)];
  assert.deepEqual(chooseContracts(v7), { deliver: v7[0], cold: v7[1] });
  assert.deepEqual([DELIVER_TEMPLATE, COLD_TEMPLATE], ['lc_tr_job_near_ankara_v10', 'lc_tr_job_regional_ankara_cold_v10']);
  assert.doesNotThrow(() => assertCurrentFacility({ catalogVersion: 'lc_dev_facility_v4', facilityCityId: 'ankara' }, 'lc_dev_facility_v4'));
  // The day-5 emulator account (izmir, v3) cannot be migrated: the script stops and asks for an emulator restart.
  assert.throws(() => assertCurrentFacility({ catalogVersion: 'lc_dev_facility_v3', facilityCityId: 'izmir' }, 'lc_dev_facility_v4'), /restart the emulators/);
  assert.throws(() => assertCurrentFacility(undefined, 'lc_dev_facility_v4'), /missing/);
  const e = entitlementDocument('co', { version: 'v', currency: 'LGC', scale: 2, thresholds: [0, 100, 250] }, 'h');
  assert.equal(e.delta, 0); assert.equal(e.xpDelta, 250); assert.equal(e.reason, 'synthetic_reward'); assert.equal(e.ownerUid, PLAYER_UID);
  // İ3: the cold offer is delivered too only when the first job's pinned paid net cannot pay for the worker and the ramp.
  const job = (net, bonus) => ({ terms: { settlement: { netReward: net }, warehouse: { bonus } } });
  assert.equal(FACILITY_SPEND_MINOR, 1850000);
  assert.equal(needsColdDelivery(1500000, job(300000, 50000)), false); // exactly enough
  assert.equal(needsColdDelivery(1500000, job(300000, 49999)), true);
  assert.equal(needsColdDelivery(1500000, { terms: { settlement: { netReward: 349999 } } }), true); // no warehouse block (legacy)
});

test('arrival wait: follows the backend arrival a road event extends after the start, then stops when ready', async () => {
  const t0 = Date.parse('2026-12-12T01:31:31.428Z'), clock = { now: t0 }, stored = Date.parse('2026-12-12T01:35:36.228Z');
  const truth = stored + 36800; // the seen emulator case: road_works +46 drive min (36.8 s) applied after startDelivery
  // Backend view: before the event is known the shown arrival is the stored one; afterwards it is the extended one.
  const view = () => ({ status: 'active', arrivalReady: clock.now >= truth,
    expectedArrivalAt: new Date(clock.now < t0 + 52800 ? stored : truth).toISOString() });
  const lines = [], waits = [];
  const deps = { now: () => clock.now, sleep: async ms => { waits.push(ms); clock.now += ms; }, log: (...a) => lines.push(a.join(' ')), label: 'cold' };
  const rounds = await waitForArrival(async () => view(), deps);
  assert.equal(rounds, 3);
  assert.deepEqual(waits, [stored - t0 + ARRIVAL_MARGIN_MS, 36800]); // second wait: max(truth - now + margin, 1 s)
  assert.ok(clock.now >= truth);
  assert.ok(lines.every(l => l.startsWith('waiting cold')), lines.join('\n'));
  // Ready, completed or missing: no wait at all.
  for (const v of [{ status: 'active', arrivalReady: true, expectedArrivalAt: new Date(truth).toISOString() }, { status: 'completed' }, null]) {
    waits.length = 0; assert.equal(await waitForArrival(async () => v, deps), 1); assert.deepEqual(waits, []);
  }
});

test('arrival wait: capped by rounds and total wait; never a busy loop', async () => {
  const clock = { now: 60000 }, waits = [];
  const deps = { now: () => clock.now, sleep: async ms => { waits.push(ms); clock.now += ms; }, log: () => {}, label: 'x' };
  // A view that never becomes ready and keeps reporting a past arrival: each round waits the 1 s floor, then the round cap throws.
  await assert.rejects(waitForArrival(async () => ({ status: 'active', arrivalReady: false, expectedArrivalAt: new Date(0).toISOString() }),
    { ...deps, maxRounds: 4 }), /x: the delivery has not arrived/);
  assert.deepEqual(waits, [1000, 1000, 1000, 1000]);
  // An arrival beyond the total cap is refused before sleeping.
  waits.length = 0;
  await assert.rejects(waitForArrival(async () => ({ status: 'active', arrivalReady: false, expectedArrivalAt: new Date(clock.now + 3600000).toISOString() }),
    { ...deps, maxWaitMs: 60000 }), /has not arrived after 0 s/);
  assert.deepEqual(waits, []);
});

test('claim after arrival: DELIVERY_NOT_ARRIVED re-waits and claims again with a cap; other errors pass through', async () => {
  const notArrived = Object.assign(new Error('DELIVERY_NOT_ARRIVED'), { details: { code: 'DELIVERY_NOT_ARRIVED' } });
  let waits = 0, claims = 0;
  const result = await claimWhenArrived(async () => { if (++claims < 2) throw notArrived; return { result: 'ok' }; }, async () => { waits++; });
  assert.deepEqual([result.result, claims, waits], ['ok', 2, 2]);
  claims = 0; waits = 0;
  await assert.rejects(claimWhenArrived(async () => { claims++; throw notArrived; }, async () => { waits++; }, 3), /DELIVERY_NOT_ARRIVED/);
  assert.deepEqual([claims, waits], [3, 3]);
  claims = 0;
  const other = Object.assign(new Error('DELIVERY_STATE_INVALID'), { details: { code: 'DELIVERY_STATE_INVALID' } });
  await assert.rejects(claimWhenArrived(async () => { claims++; throw other; }, async () => {}), /DELIVERY_STATE_INVALID/);
  assert.equal(claims, 1);
});

test('flow on the real dev world: real commands, bonus on the delivery, rerun replays without charging twice', async () => {
  const saved = { ...process.env };
  Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
  try {
    const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
    const H = 3600000, clock = { now: Math.floor(1_800_000_000_000 / H) * H + 60000 };
    const db = new FakeFirestore(() => clock.now);
    for (const { path, data } of devWorldDocuments()) db.seed(path, data);
    const lines = [];
    const deps = { log: (...a) => lines.push(a.join(' ')), clock: () => clock.now, now: () => clock.now,
      sleep: async ms => { clock.now += ms; }, read: async p => db.get(p), create: async (p, d) => db.seed(p, d) };

    const first = await runPlayerSeed(db, deps);
    assert.ok(Object.values(first.statuses).every(s => s === 'run'), JSON.stringify(first.statuses));
    const root = `v2Companies/${first.companyId}`;
    // FB12: lc_dev_contract_v8 draws the same routes and pays the same as v7; only the cargo and its weight differ.
    // FB11 contract (lc_dev_contract_v7: İ6b pay 1.30 LGC/km, 20-minute pools, route_choice_v3, single-route jobs in every slot) for this
    // company/epoch: the near-Ankara slot picks Ankara–Eskişehir 241 km via Sivrihisar (one route, as in v6). Its paid net (2632.69 LGC incl.
    // 343.39 bonus) cannot pay worker + ramp, so the cold Ankara–Çorum (239 km, one route; 2378.46 LGC incl. 113.26 bonus) is delivered too.
    // (v6 drew Ankara–Niğde: its cold slot only took pairs with two meaningful routes.) 15000 + 2632.69 + 2378.46 - 3000 - 15500 = 1511.15 LGC.
    // XP 250 (entitlement) + 14 (10 + 241×2/100) + 14 (10 + 239×2/100).
    assert.equal(first.balance, 151115); assert.equal(first.xp, 278);
    assert.equal(first.companyScore, 1293); assert.equal(first.contracts.topUp, undefined);
    assert.ok(lines.some(l => l.includes('claim delivery') && l.includes('company score +730')), lines.join('\n'));
    const deliverTerms = db.get(`${root}/contracts/${first.contracts.deliver}`).terms;
    assert.equal(deliverTerms.configVersion, 'lc_dev_contract_v10'); assert.equal(deliverTerms.templateId, DELIVER_TEMPLATE);
    assert.equal(deliverTerms.route.id, 'rt-06-26-shortest'); assert.equal(deliverTerms.route.distance, 241);
    assert.deepEqual(deliverTerms.routing.nodeIds, ['tr-06-ankara', 'tr-j-sivrihisar', 'tr-26-eskisehir']);
    assert.deepEqual(deliverTerms.routeChoice.options.map(o => [o.routeId, o.distanceKm]), [['rt-06-26-shortest', 241]]);
    assert.equal(deliverTerms.routeChoice.minRouteOptions, 1);
    const coldTerms = db.get(`${root}/contracts/${first.contracts.cold}`).terms;
    assert.deepEqual(coldTerms.routeChoice.options.map(o => [o.routeId, o.distanceKm]), [['rt-06-19-shortest', 239]]);
    assert.equal(coldTerms.routeChoice.minRouteOptions, 1);
    // FB12: general cargo on the near job, cold-chain cargo on the cold job; weight in kg, whole 500 kg steps, within the 5,000 kg truck.
    assert.match(deliverTerms.cargo.id, /^lc_cargo_(general|textiles|machinery|building|furniture)_v1$/);
    assert.match(coldTerms.cargo.id, /^lc_cargo_(frozen_food|fresh_produce|dairy|pharma)_v1$/);
    for (const t of [deliverTerms, coldTerms]) { assert.equal(t.cargo.unit, 'kg'); assert.equal(t.quantity % 500, 0); assert.ok(t.quantity >= 500 && t.quantity <= 5000); }
    assert.equal(deliverTerms.warehouse.facilityCityId, 'tr-06-ankara');
    const delivery = db.get(`${root}/deliveries/${first.deliveryId}`);
    assert.equal(delivery.status, 'completed'); assert.equal(delivery.plan.legs[0].routeId, 'rt-06-26-shortest');
    const cold = db.get(`${root}/contracts/${first.contracts.cold}`);
    assert.equal(cold.status, 'completed'); assert.equal(cold.terms.coldChain, true); assert.equal(cold.terms.warehouse.bonusBps, 500);
    assert.ok(lines.some(l => l.includes('claim cold delivery') && l.includes('warehouse bonus 113.26 LGC (500 bps)')), lines.join('\n'));
    assert.equal(db.get(`${root}/contracts/${first.contracts.deliver}`).terms.warehouse.bonusBps, 1500);
    assert.equal(db.get(`${root}/provisioning/logisticsCatalogRepin`).toVersion, 'lc_dev_fleet_v2');
    assert.equal(db.get(`${root}/facility/state`).facilityCityId, 'ankara');
    assert.equal(db.get(`${root}/facility/state`).structures[0].status, 'under_construction');
    assert.equal(db.get(`${root}/staff/state`).employees.length, 1);
    assert.ok(lines.some(l => l.startsWith('pending') && l.includes('extra ramp #1')));
    assert.ok(lines.some(l => l.includes('claim delivery') && l.includes('warehouse bonus 343.39 LGC (1500 bps)')), lines.join('\n'));
    // DAILY_QUESTS_CONTRACT §10: the login reward is claimable. v4 (§3.3) draws other quests for this day than v3: the medium one is one
    // delivery of 450 km or more, which the seed's 241 km and 239 km jobs do not move.
    assert.equal(first.daily.dailyReady, true); assert.equal(first.daily.level, 3); assert.equal(first.daily.rulesVersion, 'lc_dev_daily_quests_v4');
    assert.equal(first.daily.login.claimableToday, true); assert.equal(first.daily.login.todayDay, 1); assert.equal(first.daily.login.todayRewardMinor, '100000');
    const medium = first.daily.quests.find(q => q.slot === 'medium');
    assert.equal(medium.type, 'delivery'); assert.equal(medium.progress, 0); assert.ok(!medium.completed && !medium.claimable);
    assert.ok(db.get(`${root}/dailyQuests/${first.daily.dayKey}`)); assert.equal(db.get(`${root}/state/loginStreak`), undefined);
    assert.ok(lines.some(l => l.startsWith('summary') && l.includes('login day 1 claimable')), lines.join('\n'));

    lines.length = 0;
    const second = await runPlayerSeed(db, deps);
    assert.ok(Object.values(second.statuses).every(s => s === 'replay'), JSON.stringify(second.statuses));
    assert.equal(second.balance, 151115); assert.equal(second.xp, 278); assert.equal(second.companyScore, 1293);
    assert.ok(!lines.some(l => l.startsWith('waiting')));

    clock.now += 4 * 60000; // past the 3 min build (extra ramp tier 1)
    const third = await runPlayerSeed(db, deps);
    assert.equal(third.statuses[KEYS.complete], 'run'); assert.equal(third.balance, 151115); assert.equal(third.xp, 308);
    assert.equal(third.companyScore, 1293 + 995); // + extra ramp #1 (15500 LGC) asset points
    assert.equal((await runPlayerSeed(db, deps)).statuses[KEYS.complete], 'replay');
  } finally {
    for (const key of Object.keys(process.env)) if (!(key in saved)) delete process.env[key];
    Object.assign(process.env, saved);
  }
});

test('flow regression: a road event extends the cold delivery after its start; the seed waits for the backend arrival and claims', async () => {
  const saved = { ...process.env };
  Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
  try {
    const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
    // The failing emulator run (12 Dec): a cold delivery starts with a known arrival, then a road event is applied on an edge entered
    // after the start, so the backend arrival moves and the seed must wait twice. İ10: the generator issues lc_dev_contract_v9
    // (road_events_v3, other rolls than v2), so the original Ankara–Kayseri start (00:40) no longer meets an event. This start does:
    // cold Ankara–Sinop arrives at 00:07:59.900 when started, then an event on a later edge moves it to 00:09:04.700. Road events
    // depend only on time.
    const clock = { now: Date.parse('2026-12-12T00:00:00Z') };
    const db = new FakeFirestore(() => clock.now);
    for (const { path, data } of devWorldDocuments()) db.seed(path, data);
    const lines = [];
    const deps = { log: (...a) => lines.push(a.join(' ')), clock: () => clock.now, now: () => clock.now,
      sleep: async ms => { clock.now += ms; }, read: async p => db.get(p), create: async (p, d) => db.seed(p, d) };
    const first = await runPlayerSeed(db, deps);
    assert.ok(Object.values(first.statuses).every(s => s === 'run'), JSON.stringify(first.statuses));
    const coldWaits = lines.filter(l => l.startsWith('waiting') && l.includes('cold delivery arrival'));
    assert.equal(coldWaits.length, 2, lines.join('\n'));
    assert.ok(coldWaits[0].includes('2026-12-12T00:07:59.900Z') && coldWaits[1].includes('2026-12-12T00:09:04.700Z'), coldWaits.join('\n'));
    assert.ok(lines.some(l => l.startsWith('done') && l.includes('start delivery tr-06-ankara-tr-57-sinop')), lines.join('\n'));
    const root = `v2Companies/${first.companyId}`;
    const cold = db.get(`${root}/contracts/${first.contracts.cold}`);
    assert.equal(cold.status, 'completed');
    lines.length = 0;
    const second = await runPlayerSeed(db, deps);
    assert.ok(Object.values(second.statuses).every(s => s === 'replay'), JSON.stringify(second.statuses));
    assert.equal(second.balance, first.balance); assert.ok(!lines.some(l => l.startsWith('waiting')));
  } finally {
    for (const key of Object.keys(process.env)) if (!(key in saved)) delete process.env[key];
    Object.assign(process.env, saved);
  }
});

test('FB11 top-up: when the near and the cold job are both short (single-route v7/v8 slots), a third Ankara job pays for worker + ramp', async () => {
  // Pure pick: null while two jobs are enough; else the best-paying other general-cargo offer from the start city.
  const offer = (contractId, paid, origin = START_CITY_ID, coldChain = false) =>
    ({ contractId, terms: { route: { originCityId: origin }, coldChain, settlement: { netReward: paid }, warehouse: { bonus: 0 } } });
  const d = offer('d', 200000), cl = offer('c', 130000, START_CITY_ID, true);
  const pool = [d, cl, offer('long', 380000), offer('other', 250000), offer('far', 900000, 'tr-34-istanbul'), offer('cold2', 900000, START_CITY_ID, true)];
  assert.equal(chooseTopUp(1500000, pool, offer('d2', 400000), cl), null);         // the near job alone is enough
  assert.equal(chooseTopUp(1500000, pool, d, offer('c2', 160000, START_CITY_ID, true)), null); // near + cold = 18,600 LGC
  assert.equal(chooseTopUp(1500000, pool, d, cl).contractId, 'long');
  assert.throws(() => chooseTopUp(1500000, [d, cl, offer('tiny', 10000)], d, cl), /cannot pay/);

  const saved = { ...process.env };
  Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
  try {
    const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
    // This epoch draws Ankara–Düzce (235 km, 2109.10 LGC) and the cold Ankara–Çankırı (132 km, 1311.03 LGC): 15000 + both < 18500, so the
    // long Ankara–Tokat job (3797.30 LGC) is delivered too: 15000 + 2109.10 + 1311.03 + 3797.30 - 18500 = 3717.43 LGC.
    const clock = { now: Date.parse('2026-12-12T03:40:00Z') };
    const db = new FakeFirestore(() => clock.now);
    for (const { path, data } of devWorldDocuments()) db.seed(path, data);
    const lines = [];
    const deps = { log: (...a) => lines.push(a.join(' ')), clock: () => clock.now, now: () => clock.now,
      sleep: async ms => { clock.now += ms; }, read: async p => db.get(p), create: async (p, d) => db.seed(p, d) };
    const first = await runPlayerSeed(db, deps);
    assert.ok(Object.values(first.statuses).every(s => s === 'run'), JSON.stringify(first.statuses));
    assert.equal(first.balance, 371743);
    const root = `v2Companies/${first.companyId}`;
    const top = db.get(`${root}/contracts/${first.contracts.topUp}`);
    assert.equal(top.status, 'completed'); assert.equal(top.terms.templateId, 'lc_tr_job_long_ankara_v10'); assert.equal(top.terms.coldChain, false);
    assert.ok(lines.some(l => l.startsWith('done') && l.includes('claim top-up delivery') && l.includes('net 3797.30 LGC')), lines.join('\n'));
    assert.equal(db.get(`${root}/staff/state`).employees.length, 1);
    // v4 (§3.3): this day's easy slot is deliver 3, complete and claimable after the three deliveries; the hard slot is deliver 5, 3 of 5.
    const easy = first.daily.quests.find(q => q.slot === 'easy'), hard = first.daily.quests.find(q => q.slot === 'hard');
    assert.equal(easy.type, 'delivery'); assert.equal(easy.progress, 3); assert.equal(easy.target, 3); assert.ok(easy.completed && easy.claimable);
    assert.equal(hard.questId, 'dq_hard_deliver_5'); assert.equal(hard.progress, 3); assert.ok(!hard.completed && !hard.claimable);
    lines.length = 0;
    const second = await runPlayerSeed(db, deps);
    assert.ok(Object.values(second.statuses).every(s => s === 'replay'), JSON.stringify(second.statuses));
    assert.equal(second.balance, first.balance); assert.ok(!lines.some(l => l.startsWith('waiting')));
  } finally {
    for (const key of Object.keys(process.env)) if (!(key in saved)) delete process.env[key];
    Object.assign(process.env, saved);
  }
});

test('optional HQ: LOGISTICORE_SEED_HQ unset or empty = no HQ (default unchanged); a tr-NN-ad id; anything else refuses', () => {
  assert.equal(HQ_ENV, 'LOGISTICORE_SEED_HQ');
  assert.equal(KEYS.headquarters, 'devseed_select_headquarters');
  assert.equal(seedHeadquarters({}), null);
  assert.equal(seedHeadquarters({ LOGISTICORE_SEED_HQ: '' }), null);
  assert.equal(seedHeadquarters({ LOGISTICORE_SEED_HQ: 'tr-42-konya' }), 'tr-42-konya');
  for (const bad of ['konya', 'tr-42-Konya', ' tr-42-konya', 'tr-4-konya', 'tr-42-konya/x', 'tr-42-k']) {
    assert.throws(() => seedHeadquarters({ LOGISTICORE_SEED_HQ: bad }), /LOGISTICORE_SEED_HQ/, bad);
  }
  assert.doesNotThrow(() => assertPlayerSeedEnvironment({ ...OK_ENV, LOGISTICORE_SEED_HQ: 'tr-42-konya' }, []));
});
