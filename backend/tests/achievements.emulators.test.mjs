// ACHIEVEMENT_CONTRACT achievements_v1 against the real Firestore, Auth and Functions emulators: every badge comes from state the
// server already keeps (score document, trucks, cities, facility, login claims), the read writes nothing, a broken document is
// refused, and the callable takes no field but the protocol version.
import test from 'node:test';
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { Timestamp } from 'firebase-admin/firestore';
import { assertLocalEnvironment, LOCAL_PROJECT } from '../functions/lib/localEnvironment.js';
assertLocalEnvironment(process.env);
const { createLocalFirestore, initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand } = await import('../functions/lib/company.js');
const { runEconomyCommand } = await import('../functions/lib/economy.js');
const { selectHeadquartersCommand, unlockCityCommand } = await import('../functions/lib/cities.js');
const { readMyAchievements } = await import('../functions/lib/achievements.js');
const M = await import('../functions/lib/companyScoreModel.js');

const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
const read = { protocolVersion: 1 };
const code = c => e => { assert.equal(e?.details?.code, c, `${e?.details?.code ?? e} !== ${c}`); return true; };
const endpoint = name => `http://127.0.0.1:5001/${LOCAL_PROJECT}/us-central1/${name}`;
async function post(url, data, token) {
  const r = await fetch(url, { method: 'POST', redirect: 'error', signal: AbortSignal.timeout(60000), body: JSON.stringify(data),
    headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: `Bearer ${token}` } : {}) } });
  return { status: r.status, body: await r.json() };
}

test('achievements on the emulators', { timeout: 120000 }, async t => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore(), version = `synthetic_ach_${randomUUID()}`;
  let token, uid, cid;
  try {
    const signed = await post('http://127.0.0.1:9099/identitytoolkit.googleapis.com/v1/accounts:signUp?key=synthetic-key', { returnSecureToken: true });
    assert.equal(signed.status, 200);
    uid = signed.body.localId; token = signed.body.idToken; cid = companyIdForUid(uid);
    const auth = { uid }, root = db.doc(`v2Companies/${cid}`), economy = { scale: 2, startingBalance: 5000000 };
    await db.doc(`v2WorldConfig/${version}`).set({ schemaVersion: 1, version, approval: 'synthetic_emulator_only', currency: 'LGC', scale: 2, maxBalance: 100000000,
      startingBalance: economy.startingBalance, maxXp: 1000, initialXp: 7, thresholds: [0, 1, 2, 3, 4, 5, 6, 7], rulesVersion: 'synthetic_v1' });
    const result = async () => (await readMyAchievements(db, auth, read)).result;
    const row = async id => (await result()).achievements.find(a => a.achievementId === id);
    /** Every document of the company with its content, to prove that a read changes nothing. */
    const everything = async () => {
      const out = {};
      for (const c of await root.listCollections()) for (const d of (await c.get()).docs) out[d.ref.path] = `${d.updateTime.toMillis()}`;
      return out;
    };
    await initializeIdentity(db, auth, read);

    await t.test('before a company, and before its economy: not ready, no list', async () => {
      assert.deepEqual(await result(), { hasCompany: false, achievementsReady: false });
      await createCompanyCommand(db, auth, req('create', { name: 'Synthetic Badges Co' }));
      assert.deepEqual(await result(), { hasCompany: true, achievementsReady: false });
    });

    await t.test('a new company: twelve rows, none earned, no document written by reading', async () => {
      await runEconomyCommand(db, auth, req('economy'), { kind: 'initialize', id: version });
      await selectHeadquartersCommand(db, auth, req('hq', { cityId: 'tr-06-ankara' }));
      const before = await everything(), r = await result();
      assert.equal(r.policy, 'achievements_v1'); assert.equal(r.achievements.length, 12); assert.equal(r.earned, 0);
      assert.ok(r.achievements.every(a => !a.earned && a.progress < a.target));
      assert.equal(r.achievements.find(a => a.achievementId === 'region_full').region.length > 0, true);
      assert.equal(r.achievements.find(a => a.achievementId === 'cities_all').progress, 10);
      assert.equal(r.achievements.find(a => a.achievementId === 'ramps_5').progress, 0, 'no facility yet');
      assert.deepEqual(await everything(), before);
    });

    await t.test('opening a city earns the first city badge', async () => {
      await unlockCityCommand(db, auth, req('open', { cityId: 'tr-40-kirsehir' }));
      assert.deepEqual(await row('first_city'), { achievementId: 'first_city', progress: 1, target: 1, earned: true });
      assert.equal((await row('cities_all')).progress, 11);
      assert.equal((await result()).earned, 1);
    });

    await t.test('deliveries and login claims are counted from their own documents, for a player who was there before', async () => {
      let score = M.emptyScore(economy);
      for (let i = 0; i < 26; i++) score = M.applyScoreEvent(score, { reason: 'delivery', nowMs: Date.now(), level: 8, deliveryPoints: 10 }, economy).next;
      const at = Timestamp.now();
      await root.collection('state').doc('companyScore').set({ schemaVersion: 1, companyId: cid, scoreVersion: M.SCORE_VERSION, rulesHash: M.SCORE_RULES_HASH, ...score, updatedAt: at });
      await root.collection('state').doc('loginStreak').set({ schemaVersion: 1, companyId: cid, lastDayKey: '2026-12-25', streakDay: 2, claims: 30, updatedAt: at });
      const r = await result(), of = id => r.achievements.find(a => a.achievementId === id);
      assert.equal(of('first_delivery').earned, true); assert.equal(of('deliveries_25').earned, true);
      assert.deepEqual(of('deliveries_100'), { achievementId: 'deliveries_100', progress: 26, target: 100, earned: false });
      assert.equal(of('days_30').earned, true, 'claims in all, not the streak');
      assert.equal(r.earned, 4);
    });

    await t.test('a broken score document is refused, never guessed', async () => {
      const ref = root.collection('state').doc('companyScore'), good = (await ref.get()).data();
      await ref.set({ ...good, total: good.total + 1 });
      await assert.rejects(readMyAchievements(db, auth, read), code('FAILED_PRECONDITION'));
      await ref.set(good);
    });

    await t.test('the callable: signed in only, and no other field', async () => {
      const r = await post(endpoint('getMyAchievements'), { data: read }, token);
      assert.equal(r.status, 200, JSON.stringify(r.body)); assert.equal(r.body.result.result.earned, 4);
      assert.equal((await post(endpoint('getMyAchievements'), { data: read })).status, 401);
      assert.equal((await post(endpoint('getMyAchievements'), { data: { ...read, companyId: cid } }, token)).status, 400);
    });
  } finally {
    if (token) await post('http://127.0.0.1:9099/identitytoolkit.googleapis.com/v1/accounts:delete?key=synthetic-key', { idToken: token });
    if (cid) await db.recursiveDelete(db.doc(`v2Companies/${cid}`));
    if (uid) await db.recursiveDelete(db.doc(`v2Players/${uid}`));
    await db.doc(`v2WorldConfig/${version}`).delete();
    await db.terminate();
    if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
