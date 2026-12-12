// seed-emulator-player: guards, password loading, pure picks, and the whole account flow with the REAL command code
// on the in-memory Firestore over the real dev world (devWorldDocuments). No emulator needed.
import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { FakeFirestore } from './fakeFirestore.mjs';
import {
  assertPlayerSeedEnvironment, assertCurrentFacility, loadPassword, stepStatus, chooseContracts, entitlementDocument, runPlayerSeed, KEYS,
  PLAYER_UID, PLAYER_EMAIL, PASSWORD_ENV, PASSWORD_FILE_ENV, COLD_TEMPLATE, DELIVER_TEMPLATE, LEGACY_TEMPLATES, NETWORK_V1_TEMPLATES, START_CITY_ID,
  needsColdDelivery, FACILITY_SPEND_MINOR,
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
    // İ6 contract (lc_dev_contract_v4, 20-minute pools) for this company/epoch: the near-Ankara slot picks Ankara–Eskişehir 241 km via
    // Sivrihisar, a pair with a single route (slot 0 allows it). Its paid net (3046.69 LGC incl. 397.39 bonus) cannot pay worker + ramp,
    // so the cold Ankara–Kocaeli (365 km, 2 routes; 3586.80 LGC incl. 170.80 bonus) is delivered too:
    // 15000 + 3046.69 + 3586.80 - 3000 - 15500 = 3133.49 LGC. XP 250 (entitlement) + 19 (12 + 241×3/100) + 22 (12 + 365×3/100).
    assert.equal(first.balance, 313349); assert.equal(first.xp, 291);
    assert.equal(first.companyScore, 1450);
    assert.ok(lines.some(l => l.includes('claim delivery') && l.includes('company score +741')), lines.join('\n'));
    const deliverTerms = db.get(`${root}/contracts/${first.contracts.deliver}`).terms;
    assert.equal(deliverTerms.configVersion, 'lc_dev_contract_v4');
    assert.equal(deliverTerms.route.id, 'rt-06-26-shortest'); assert.equal(deliverTerms.route.distance, 241);
    assert.deepEqual(deliverTerms.routing.nodeIds, ['tr-06-ankara', 'tr-j-sivrihisar', 'tr-26-eskisehir']);
    assert.deepEqual(deliverTerms.routeChoice.options.map(o => [o.routeId, o.distanceKm]), [['rt-06-26-shortest', 241]]);
    assert.equal(deliverTerms.routeChoice.minRouteOptions, 1);
    const coldTerms = db.get(`${root}/contracts/${first.contracts.cold}`).terms;
    assert.deepEqual(coldTerms.routeChoice.options.map(o => [o.routeId, o.distanceKm]), [['rt-06-41-shortest', 365], ['rt-06-41-nomotorway', 521]]);
    assert.equal(deliverTerms.warehouse.facilityCityId, 'tr-06-ankara');
    const delivery = db.get(`${root}/deliveries/${first.deliveryId}`);
    assert.equal(delivery.status, 'completed'); assert.equal(delivery.plan.legs[0].routeId, 'rt-06-26-shortest');
    const cold = db.get(`${root}/contracts/${first.contracts.cold}`);
    assert.equal(cold.status, 'completed'); assert.equal(cold.terms.coldChain, true); assert.equal(cold.terms.warehouse.bonusBps, 500);
    assert.ok(lines.some(l => l.includes('claim cold delivery') && l.includes('warehouse bonus 170.80 LGC (500 bps)')), lines.join('\n'));
    assert.equal(db.get(`${root}/contracts/${first.contracts.deliver}`).terms.warehouse.bonusBps, 1500);
    assert.equal(db.get(`${root}/provisioning/logisticsCatalogRepin`).toVersion, 'lc_dev_fleet_v2');
    assert.equal(db.get(`${root}/facility/state`).facilityCityId, 'ankara');
    assert.equal(db.get(`${root}/facility/state`).structures[0].status, 'under_construction');
    assert.equal(db.get(`${root}/staff/state`).employees.length, 1);
    assert.ok(lines.some(l => l.startsWith('pending') && l.includes('extra ramp #1')));
    assert.ok(lines.some(l => l.includes('claim delivery') && l.includes('warehouse bonus 397.39 LGC (1500 bps)')), lines.join('\n'));
    // DAILY_QUESTS_CONTRACT §10: the login reward is claimable; the easy delivery quest (deliver 2) is complete after two deliveries.
    assert.equal(first.daily.dailyReady, true); assert.equal(first.daily.level, 3);
    assert.equal(first.daily.login.claimableToday, true); assert.equal(first.daily.login.todayDay, 1); assert.equal(first.daily.login.todayRewardMinor, '100000');
    const easy = first.daily.quests.find(q => q.slot === 'easy');
    assert.equal(easy.type, 'delivery'); assert.equal(easy.progress, 2); assert.ok(easy.completed && easy.claimable);
    assert.ok(db.get(`${root}/dailyQuests/${first.daily.dayKey}`)); assert.equal(db.get(`${root}/state/loginStreak`), undefined);
    assert.ok(lines.some(l => l.startsWith('summary') && l.includes('login day 1 claimable')), lines.join('\n'));

    lines.length = 0;
    const second = await runPlayerSeed(db, deps);
    assert.ok(Object.values(second.statuses).every(s => s === 'replay'), JSON.stringify(second.statuses));
    assert.equal(second.balance, 313349); assert.equal(second.xp, 291); assert.equal(second.companyScore, 1450);
    assert.ok(!lines.some(l => l.startsWith('waiting')));

    clock.now += 4 * 60000; // past the 3 min build (extra ramp tier 1)
    const third = await runPlayerSeed(db, deps);
    assert.equal(third.statuses[KEYS.complete], 'run'); assert.equal(third.balance, 313349); assert.equal(third.xp, 321);
    assert.equal(third.companyScore, 1450 + 995); // + extra ramp #1 (15500 LGC) asset points
    assert.equal((await runPlayerSeed(db, deps)).statuses[KEYS.complete], 'replay');
  } finally {
    for (const key of Object.keys(process.env)) if (!(key in saved)) delete process.env[key];
    Object.assign(process.env, saved);
  }
});
