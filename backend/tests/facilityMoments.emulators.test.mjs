// FACILITY_MOMENTS_CONTRACT facility_moments_v2 against the real Firestore/Auth/Functions emulators (run by npm run test:emulators):
// the read follows the server's facility and staff state, a moment pays once (same key → same receipt, other key →
// MOMENT_ALREADY_RESOLVED), an expired moment is MOMENT_NOT_ACTIVE, the 7th resolution of a Turkish day is MOMENT_DAILY_LIMIT
// (the read then gives moments:[]), a failed command leaves the balance alone, and the day turns at 21:00Z.
// Catalog versions are random per run, so nothing collides with the seeded lc_dev_* documents or other test files.
import test from 'node:test';
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { assertLocalEnvironment, LOCAL_PROJECT } from '../functions/lib/localEnvironment.js';
assertLocalEnvironment(process.env);
const { createLocalFirestore, initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand } = await import('../functions/lib/company.js');
const { runEconomyCommand, operationId } = await import('../functions/lib/economy.js');
const { validateConfig } = await import('../functions/lib/economyModel.js');
const { fixedRampCount, validateFacilityCatalog } = await import('../functions/lib/facilityModel.js');
const { validateStaffCatalog } = await import('../functions/lib/staffModel.js');
const { devFacilityCatalogDocument, devOfflineRulesDocument } = await import('../functions/lib/devFacilityCatalog.js');
const { devStaffCatalogDocument } = await import('../functions/lib/devStaffCatalog.js');
const { dayWindow } = await import('../functions/lib/dailyQuestsModel.js');
const F = await import('../functions/lib/facility.js');
const S = await import('../functions/lib/staff.js');
const FM = await import('../functions/lib/facilityMoments.js');
const { momentDto, momentsAt } = await import('../functions/lib/facilityMomentsModel.js');

const MIN = 60000;
const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
const code = c => e => { assert.equal(e?.details?.code, c, `${e?.details?.code ?? e} !== ${c}`); return true; };
async function post(url, data, token) {
  const r = await fetch(url, { method: 'POST', redirect: 'error', headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: `Bearer ${token}` } : {}) },
    body: JSON.stringify(data), signal: AbortSignal.timeout(20000) });
  return { status: r.status, body: await r.json() };
}
const endpoint = name => `http://127.0.0.1:5001/${LOCAL_PROJECT}/us-central1/${name}`;

test('facility moments on the emulators', { timeout: 300000 }, async t => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore(), catalogs = [];
  let token, uid, cid;
  try {
    const signed = await post('http://127.0.0.1:9099/identitytoolkit.googleapis.com/v1/accounts:signUp?key=synthetic-key', { returnSecureToken: true });
    assert.equal(signed.status, 200);
    uid = signed.body.localId; token = signed.body.idToken; cid = companyIdForUid(uid);
    const auth = { uid }, root = db.doc(`v2Companies/${cid}`), suffix = randomUUID().slice(0, 8);
    const V = { economy: `synthetic_fm_eco_${suffix}`, facility: `synthetic_fm_fac_${suffix}`, staff: `synthetic_fm_staff_${suffix}`, rules: `synthetic_fm_offline_${suffix}` };
    // Level 10 from the start so a forklift operator can be hired; 1,000,000 LGC.
    const economyDoc = { schemaVersion: 1, version: V.economy, approval: 'synthetic_emulator_only', currency: 'LGC', scale: 2,
      maxBalance: 100000000000, startingBalance: 100000000, maxXp: 1000000, initialXp: 4600,
      thresholds: [0, 100, 250, 500, 850, 1300, 1900, 2600, 3500, 4600], rulesVersion: 'synthetic_v1' };
    const economy = validateConfig(economyDoc, V.economy);
    const facilityDoc = { ...devFacilityCatalogDocument(economy), version: V.facility };
    const facility = validateFacilityCatalog(facilityDoc, V.facility, economy);
    const staffDoc = { ...devStaffCatalogDocument(economy, facility), version: V.staff };
    const staff = validateStaffCatalog(staffDoc, V.staff, economy, facility);
    const rulesDoc = { ...devOfflineRulesDocument(economy, facility, staff), version: V.rules };
    for (const [path, data] of [[`v2WorldConfig/${V.economy}`, economyDoc], [`v2FacilityCatalog/${V.facility}`, facilityDoc],
      [`v2StaffCatalog/${V.staff}`, staffDoc], [`v2OfflineEarningsRules/${V.rules}`, rulesDoc]]) {
      catalogs.push(db.doc(path)); await db.doc(path).set(data);
    }
    await initializeIdentity(db, auth, { protocolVersion: 1 });
    await createCompanyCommand(db, auth, req('create', { name: 'Synthetic Moments Co' }));
    await runEconomyCommand(db, auth, req('init'), { kind: 'initialize', id: V.economy });

    // Server time is the injected clock: one hour into the current Turkish day, so the daily steps stay on one day.
    let now = dayWindow(Date.now()).startsAt + 60 * MIN;
    const clock = () => now;
    const day = () => dayWindow(now).dayKey;
    const balance = async () => (await root.collection('state').doc('finance').get()).data().balance;
    const xp = async () => (await root.collection('state').doc('progression').get()).data().xp;
    const counter = async (dayKey = day()) => (await root.collection('facilityMoments').doc(dayKey).get()).data();
    const read = async () => (await FM.readMyFacilityMoments(db, auth, { protocolVersion: 1 }, clock)).result;
    const resolve = (key, momentId) => FM.resolveFacilityMomentCommand(db, auth, req(key, { momentId }), clock);
    const ledger = async momentId => (await root.collection('ledger').where('source', '==', `moment_${momentId}`).get()).docs.map(d => d.data());
    let state = { loadingDocks: fixedRampCount(facility), forkliftOperators: 0, staff: 0 };
    const expected = () => momentsAt(cid, state, now).map(momentDto);
    // The first unpaid moment the read shows, moving the clock a minute at a time when none is active.
    const nextOpen = async () => {
      for (let i = 0; i < 60; i++, now += MIN) { const [m] = (await read()).moments; if (m) return m; }
      assert.fail('no open moment within an hour');
    };

    await t.test('before the facility is provisioned: the read has no moments and the command is FACILITY_NOT_READY', async () => {
      const r = await read();
      assert.deepEqual(r, { policy: 'facility_moments_v2', dayKey: day(), resolvedToday: 0, dailyLimit: 6, moments: [] });
      await assert.rejects(resolve('early', `fm-${Math.floor(now / (20 * MIN))}`), code('FACILITY_NOT_READY'));
    });

    await F.provisionStarterFacility(db, auth, req('prov'), V.facility, V.rules, clock);

    await t.test('the read follows the server state (claimed ramps, forklift operators, staff) and writes nothing', async () => {
      assert.equal(state.loadingDocks, 2);
      const r = await read();
      assert.deepEqual(Object.keys(r).sort(), ['dailyLimit', 'dayKey', 'moments', 'policy', 'resolvedToday']);
      assert.equal(r.policy, 'facility_moments_v2'); assert.equal(r.dayKey, day()); assert.equal(r.resolvedToday, 0); assert.equal(r.dailyLimit, 6);
      assert.deepEqual(r.moments, expected());
      assert.ok(r.moments.every(m => m.type === 'truck_at_gate' || m.type === 'door_stuck'));
      assert.equal(await counter(), undefined);
      const seq = (await root.collection('staff').doc('state').get()).data()?.staffSeq ?? 0;
      await S.hireStaffCommand(db, auth, req('hire_forklift', { role: 'forklift_operator', level: 1, staffSeq: seq }), clock);
      state = { ...state, forkliftOperators: 1, staff: 1 };
      assert.deepEqual((await read()).moments, expected());
    });

    let paid;
    await t.test('same key twice: one ledger record and the same receipt; another key: MOMENT_ALREADY_RESOLVED, balance unchanged', async () => {
      const m = await nextOpen();
      const before = await balance(), xpBefore = await xp();
      const first = await resolve('resolve_1', m.momentId);
      assert.deepEqual(await resolve('resolve_1', m.momentId), first);
      assert.deepEqual(Object.keys(first.result).sort(), ['balance', 'currency', 'level', 'momentId', 'resolvedToday', 'rewardMinor', 'rewardXp', 'scale',
        'status', 'type', 'xp']);
      assert.equal(first.result.momentId, m.momentId); assert.equal(first.result.status, 'resolved'); assert.equal(first.result.type, m.type);
      assert.equal(first.result.currency, 'LGC'); assert.equal(first.result.scale, 2);
      assert.equal(first.result.rewardMinor, m.rewardMinor); assert.equal(first.result.rewardXp, m.rewardXp); assert.equal(first.result.resolvedToday, 1);
      assert.equal(await balance(), before + Number(m.rewardMinor)); assert.equal(first.result.balance, String(before + Number(m.rewardMinor)));
      assert.equal(await xp(), xpBefore + m.rewardXp); assert.equal(first.result.xp, xpBefore + m.rewardXp);
      const entries = await ledger(m.momentId);
      assert.equal(entries.length, 1);
      assert.equal(entries[0].reason, 'facility_moment'); assert.equal(entries[0].delta, Number(m.rewardMinor));
      assert.equal(entries[0].operationId, operationId(cid, `moment_${m.momentId}`));
      assert.ok((await root.collection('claims').doc(`moment_${m.momentId}`).get()).exists);
      assert.deepEqual(await counter(), { schemaVersion: 1, resolvedIds: [m.momentId], count: 1 });
      await assert.rejects(resolve('resolve_2', m.momentId), code('MOMENT_ALREADY_RESOLVED'));
      assert.equal(await balance(), before + Number(m.rewardMinor));
      assert.equal((await ledger(m.momentId)).length, 1);
      const after = await read();
      assert.equal(after.resolvedToday, 1);
      assert.ok(after.moments.every(x => x.momentId !== m.momentId));
      paid = m;
    });

    await t.test('an expired or not yet started moment is MOMENT_NOT_ACTIVE; balance and counter unchanged', async () => {
      const target = await nextOpen(), before = await balance(), saved = now;
      now = Math.max(Date.parse(target.endsAt), Date.parse(paid.endsAt));
      // A paid moment is ALREADY_RESOLVED even after it ended (the claim check comes first).
      await assert.rejects(resolve('late_paid', paid.momentId), code('MOMENT_ALREADY_RESOLVED'));
      await assert.rejects(resolve('late', target.momentId), code('MOMENT_NOT_ACTIVE'));
      const future = `fm-${Math.floor(now / (20 * MIN)) + 5}`;
      await assert.rejects(resolve('future', future), code('MOMENT_NOT_ACTIVE'));
      assert.equal(await balance(), before);
      assert.equal((await counter(day())).count, 1);
      assert.equal((await ledger(target.momentId)).length, 0);
      now = saved;
    });

    await t.test('six paid moments a day: then the read gives moments:[] and the 7th is MOMENT_DAILY_LIMIT, balance unchanged', async () => {
      const dayKey = day();
      let resolved = 1, step = 0;
      while (resolved < 6) {
        now += 20 * MIN; step++;
        assert.equal(day(), dayKey, 'still the same Turkish day');
        const r = await read();
        if (r.moments.length === 0) continue;
        const res = await resolve(`limit_${step}`, r.moments[0].momentId);
        assert.equal(res.result.resolvedToday, ++resolved);
      }
      const full = await read();
      assert.equal(full.resolvedToday, 6); assert.deepEqual(full.moments, []);
      const stored = await counter();
      assert.equal(stored.count, 6); assert.equal(stored.resolvedIds.length, 6);
      let seventh = momentsAt(cid, state, now).find(m => !stored.resolvedIds.includes(m.momentId));
      while (!seventh) { now += 20 * MIN; seventh = momentsAt(cid, state, now).find(m => !stored.resolvedIds.includes(m.momentId)); }
      assert.equal(day(), dayKey);
      const before = await balance();
      // Its own key: the loop above uses limit_<step> and can take 7+ steps (the schedule depends on the company), so
      // 'limit_7' could replay an earlier request with another payload (IDEMPOTENCY_CONFLICT).
      await assert.rejects(resolve('limit_over', seventh.momentId), code('MOMENT_DAILY_LIMIT'));
      assert.equal(await balance(), before);
      assert.deepEqual(await counter(), stored);
      assert.equal((await ledger(seventh.momentId)).length, 0);
    });

    await t.test('the Turkish day turns at 21:00Z: the count starts again, and a moment paid yesterday stays hidden', async () => {
      // Next day, a moment that is active a few minutes before its 21:00Z boundary and still active after it.
      const nextDay = dayWindow(now).endsAt, boundary = nextDay + 86400000;
      now = nextDay + 60 * MIN;
      const fresh = await read();
      assert.equal(fresh.resolvedToday, 0); assert.equal(fresh.dayKey, dayWindow(nextDay).dayKey);
      let crossing;
      for (now = boundary - 25 * MIN; now < boundary; now += MIN) {
        crossing = momentsAt(cid, state, now).find(m => m.endsAt > boundary);
        if (crossing) break;
      }
      assert.ok(crossing, 'a moment across the boundary');
      const before = await read();
      assert.equal(before.dayKey, dayWindow(nextDay).dayKey);
      await resolve('crossing', crossing.momentId);
      now = boundary;
      const after = await read();
      assert.equal(after.dayKey, dayWindow(boundary).dayKey); assert.notEqual(after.dayKey, before.dayKey);
      assert.equal(after.resolvedToday, 0);
      assert.ok(momentsAt(cid, state, now).some(m => m.momentId === crossing.momentId), 'still active by the schedule');
      assert.ok(after.moments.every(m => m.momentId !== crossing.momentId), 'hidden: paid yesterday');
      await assert.rejects(resolve('crossing_again', crossing.momentId), code('MOMENT_ALREADY_RESOLVED'));
      assert.deepEqual(await counter(dayWindow(nextDay).dayKey), { schemaVersion: 1, resolvedIds: [crossing.momentId], count: 1 });
      assert.equal(await counter(dayWindow(boundary).dayKey), undefined);
    });

    await t.test('callables over HTTP: authenticated read works; unauthenticated, extra fields and bad ids are refused', async () => {
      const r = await post(endpoint('getMyFacilityMoments'), { data: { protocolVersion: 1 } }, token);
      assert.equal(r.status, 200, JSON.stringify(r.body));
      assert.equal(r.body.result.protocolVersion, 1); assert.equal(r.body.result.result.policy, 'facility_moments_v2');
      assert.equal((await post(endpoint('getMyFacilityMoments'), { data: { protocolVersion: 1 } })).status, 401);
      assert.equal((await post(endpoint('getMyFacilityMoments'), { data: { protocolVersion: 1, uid: 'other' } }, token)).status, 400);
      const bad = await post(endpoint('resolveFacilityMoment'), { data: req('http_bad', { momentId: 'moment-1' }) }, token);
      assert.equal(bad.status, 400); assert.equal(bad.body.error.details.code, 'INVALID_ARGUMENT');
      const extra = await post(endpoint('resolveFacilityMoment'), { data: req('http_extra', { momentId: 'fm-1', rewardMinor: '99999' }) }, token);
      assert.equal(extra.status, 400);
    });
  } finally {
    if (token) await post('http://127.0.0.1:9099/identitytoolkit.googleapis.com/v1/accounts:delete?key=synthetic-key', { idToken: token });
    if (cid) await db.recursiveDelete(db.doc(`v2Companies/${cid}`));
    if (uid) await db.recursiveDelete(db.doc(`v2Players/${uid}`));
    for (const ref of catalogs) await ref.delete();
    await db.terminate();
    if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
