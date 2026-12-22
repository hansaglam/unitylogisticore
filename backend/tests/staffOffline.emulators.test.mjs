// STAFF_CONTRACT and OFFLINE_EARNINGS_CONTRACT on the real Firestore emulator with the real dev world: hire staff, let the
// trusted clock run, collect. Money is paid once, never twice, never past the time limit, never without staff.
import test from 'node:test';
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { assertLocalEnvironment } from '../functions/lib/localEnvironment.js';
assertLocalEnvironment(process.env);
const { createLocalFirestore, initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand } = await import('../functions/lib/company.js');
const { initializeCompanyEconomyCommand, runEconomyCommand } = await import('../functions/lib/economy.js');
const { configHash } = await import('../functions/lib/economyModel.js');
const { provisionCompanyStarterFacilityCommand } = await import('../functions/lib/facility.js');
const { fireStaffCommand, hireStaffCommand, readMyStaff, readStaffHiringOptions } = await import('../functions/lib/staff.js');
const { claimOfflineEarningsCommand, readMyOfflineEarnings } = await import('../functions/lib/offlineEarnings.js');
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { canonicalJson } = await import('../functions/lib/commands.js');

const HOUR = 3600000;
const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
const code = c => e => e.details?.code === c;

test('staff and offline earnings: paid once, up to the limit', { timeout: 240000 }, async t => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore(), created = [], cleanup = [], clock = { now: Date.now() }, tick = () => clock.now;
  try {
    const world = devWorldDocuments(), economy = world.find(d => d.path === 'v2WorldConfig/lc_dev_economy_v1').data;
    for (const { path, data } of world) {
      const ref = db.doc(path), current = (await ref.get()).data();
      if (current === undefined) { await ref.create(data); created.push(ref); }
      else assert.equal(canonicalJson(current, 65536), canonicalJson(data, 65536), path);
    }
    const player = async name => {
      const uid = `staffoff_${randomUUID().replaceAll('-', '')}`, auth = { uid }, cid = companyIdForUid(uid), root = db.doc(`v2Companies/${cid}`);
      cleanup.push(root, db.doc(`v2Players/${uid}`)); let n = 0;
      const key = () => `k_${n++}`, one = { protocolVersion: 1 };
      await initializeIdentity(db, auth, one);
      await createCompanyCommand(db, auth, req('company', { name }));
      await initializeCompanyEconomyCommand(db, auth, req('economy'));
      await provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);
      await root.collection('entitlements').doc('rich').create({ schemaVersion: 1, approval: 'synthetic_emulator_only', ownerUid: uid,
        companyId: cid, configVersion: economy.version, configHash: configHash(economy), currency: 'LGC', scale: 2, delta: 20000000,
        xpDelta: economy.thresholds.at(-1), reason: 'synthetic_reward' });
      await runEconomyCommand(db, auth, req('rich'), { kind: 'entitlement', id: 'rich' });
      const staff = async () => (await readMyStaff(db, auth, one, tick)).result;
      return { staff, options: async () => (await readStaffHiringOptions(db, auth, one, tick)).result,
        hire: async (role, k = key(), seq) => (await hireStaffCommand(db, auth, req(k, { role, level: 1, staffSeq: seq ?? (await staff()).staffSeq }), tick)).result,
        fire: async staffId => (await fireStaffCommand(db, auth, req(key(), { staffId, staffSeq: (await staff()).staffSeq }), tick)).result,
        offline: async () => (await readMyOfflineEarnings(db, auth, one, tick)).result,
        claim: (claimSeq, k = key()) => claimOfflineEarningsCommand(db, auth, req(k, { claimSeq }), tick).then(r => r.result),
        balance: async () => Number((await root.collection('state').doc('finance').get()).data().balance),
        ledger: async () => (await root.collection('ledger').get()).size };
    };
    const me = await player('Staff Offline'), alone = await player('No Staff');

    await t.test('hiring takes the server price once, also when the same command arrives twice', async () => {
      const before = await me.balance(), price = Number((await me.options()).roles.find(r => r.role === 'warehouse_worker').options[0].hirePrice);
      const seq = (await me.staff()).staffSeq, first = await me.hire('warehouse_worker', 'hire_1', seq), again = await me.hire('warehouse_worker', 'hire_1', seq);
      assert.deepEqual(again, first);
      assert.equal(await me.balance(), before - price);
      await assert.rejects(me.hire('forklift_operator', 'late', seq), code('STAFF_STALE'));
      await me.hire('forklift_operator');
      const now = await me.staff(); assert.equal(now.totalHired, 2); assert.equal(now.totals.offlineCapBonus, false);
      t.diagnostic(`hire: ${before} -> ${await me.balance()} (worker ${price}, operator ${before - price - await me.balance()})`);
    });

    await t.test('two hours: the claim pays the estimate once; two at the same time give one payment; a second try changes nothing', async () => {
      clock.now += 2 * HOUR;
      const state = await me.offline(), before = await me.balance(), rows = await me.ledger();
      assert.equal(state.claimable, true); assert.equal(state.capped, false);
      const both = await Promise.allSettled([me.claim(state.claimSeq, 'a'), me.claim(state.claimSeq, 'b')]);
      const paid = both.filter(r => r.status === 'fulfilled'), refused = both.filter(r => r.status === 'rejected');
      assert.equal(paid.length, 1); assert.equal(refused.length, 1); assert.equal(refused[0].reason.details.code, 'OFFLINE_EARNINGS_STALE');
      const amount = Number(paid[0].value.amount);
      assert.equal(paid[0].value.amount, state.estimate.claimableMinor); assert.ok(amount > 0);
      assert.equal(await me.balance(), before + amount); assert.equal(await me.ledger(), rows + 1);
      // The lost answer's second tap: same key, same payload.
      const key = both[0].status === 'fulfilled' ? 'a' : 'b';
      assert.equal((await me.claim(state.claimSeq, key)).amount, paid[0].value.amount);
      await assert.rejects(me.claim(state.claimSeq + 1), code('OFFLINE_EARNINGS_NOT_READY'));
      assert.equal(await me.balance(), before + amount); assert.equal(await me.ledger(), rows + 1);
      t.diagnostic(`2 h: ${before} -> ${before + amount} (+${amount})`);
    });

    await t.test('the time limit holds: nine hours pay as much as the limit; a manager doubles it', async () => {
      clock.now += 4 * HOUR; const four = (await me.offline()).estimate.claimableMinor;
      clock.now += 5 * HOUR; const nine = await me.offline(), before = await me.balance();
      assert.equal(nine.capMs, 4 * HOUR); assert.equal(nine.capped, true); assert.equal(nine.creditedMs, 4 * HOUR); assert.equal(nine.awayMs, 9 * HOUR);
      assert.equal(nine.estimate.claimableMinor, four);
      assert.equal((await me.claim(nine.claimSeq)).amount, four); assert.equal(await me.balance(), before + Number(four));
      t.diagnostic(`9 h, limit 4 h: ${before} -> ${await me.balance()} (+${four})`);
      await me.hire('warehouse_manager');
      assert.equal((await me.staff()).totals.offlineCapBonus, true);
      clock.now += 20 * HOUR; const long = await me.offline(); assert.equal(long.capMs, 8 * HOUR); assert.equal(long.creditedMs, 8 * HOUR);
    });

    await t.test('dismissing freezes what was earned; it is paid once and then nothing comes', async () => {
      const earned = (await me.offline()).estimate.claimableMinor;
      for (const e of (await me.staff()).employees) await me.fire(e.staffId);
      const state = await me.offline(), before = await me.balance();
      assert.equal((await me.staff()).totalHired, 0); assert.equal(state.rate.salaryPerHour, '0'); assert.equal(state.estimate.claimableMinor, earned);
      clock.now += HOUR;
      assert.equal((await me.claim((await me.offline()).claimSeq)).amount, earned); assert.equal(await me.balance(), before + Number(earned));
      clock.now += 5 * HOUR; assert.equal((await me.offline()).claimable, false);
    });

    await t.test('a player without staff gets nothing', async () => {
      const before = await alone.balance(), rows = await alone.ledger();
      clock.now += 6 * HOUR; const state = await alone.offline();
      assert.equal((await alone.staff()).totalHired, 0); assert.equal(state.claimable, false); assert.equal(state.estimate.claimableMinor, '0');
      await assert.rejects(alone.claim(state.claimSeq), code('OFFLINE_EARNINGS_NOT_READY'));
      assert.equal(await alone.balance(), before); assert.equal(await alone.ledger(), rows);
    });
  } finally {
    for (const ref of cleanup) await db.recursiveDelete(ref);
    for (const ref of created) await ref.delete();
    await db.terminate(); if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
