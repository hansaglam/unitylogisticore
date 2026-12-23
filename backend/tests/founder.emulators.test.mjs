// ECONOMY_CONTRACT "Kurucu ödülü" against the real Firestore, Auth and Functions emulators: players of the old game start
// afresh and get one extra credit when their economy is set up; only the server's createTime counts; the old record is
// never written; the reward gives no points; account deletion removes everything.
import test from 'node:test';
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { Timestamp } from 'firebase-admin/firestore';
import { assertLocalEnvironment, LOCAL_PROJECT } from '../functions/lib/localEnvironment.js';
assertLocalEnvironment(process.env);
const { createLocalFirestore, initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand, readMyCompanyState } = await import('../functions/lib/company.js');
const { initializeCompanyEconomyCommand, readMyEconomyState, runEconomyCommand, operationId } = await import('../functions/lib/economy.js');
const { provisionStarterFleet } = await import('../functions/lib/fleet.js');
const { generateContractOffers, acceptContractCommand } = await import('../functions/lib/contracts.js');
const { startDeliveryCommand, claimDeliveryRewardCommand } = await import('../functions/lib/deliveries.js');
const { devEconomyDocument } = await import('../functions/lib/devWorld.js');
const { settlementFixtures } = await import('./settlement.fixtures.mjs');
const { candidates } = await import('./contracts.fixtures.mjs');

const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
const read = { protocolVersion: 1 };
const code = c => e => e.details?.code === c;
const HOUR = 3600000;
async function post(url, data, token) {
  const r = await fetch(url, { method: 'POST', redirect: 'error', signal: AbortSignal.timeout(60000), body: JSON.stringify(data),
    headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: `Bearer ${token}` } : {}) } });
  return { status: r.status, body: await r.json() };
}

test('founder reward: eligibility, one grant, no points, old record untouched, deletion', { timeout: 240000 }, async t => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore(), cleanup = [];
  const setting = db.doc('v2WorldConfig/founder_reward'), economyRef = db.doc('v2WorldConfig/lc_dev_economy_v1');
  const cutoff = (ms, change = {}) => setting.set({ schemaVersion: 1, cutoffAt: Timestamp.fromMillis(ms), amount: 1500000, currency: 'LGC', scale: 2, ...change });
  const seededEconomy = !(await economyRef.get()).exists;
  async function player(uid = `founder_${randomUUID().replaceAll('-', '')}`) {
    const auth = { uid }, cid = companyIdForUid(uid), root = db.doc(`v2Companies/${cid}`);
    const x = { uid, auth, cid, root, user: db.doc(`users/${uid}`), state: db.doc(`users/${uid}/serverState/current`) };
    cleanup.push(root, db.doc(`v2Players/${uid}`), x.user, db.doc(`v2MigrationRecords/${uid}`));
    x.create = () => createCompanyCommand(db, auth, req('company', { name: 'Kurucu Lojistik' }));
    x.init = (key = 'economy') => initializeCompanyEconomyCommand(db, auth, req(key));
    x.ledger = async () => (await root.collection('ledger').get()).docs.map(d => d.data());
    x.company = async () => (await readMyCompanyState(db, auth, read)).result;
    x.balance = async () => (await readMyEconomyState(db, auth, read)).result.balance;
    x.start = async () => { await x.create(); return (await x.init()).result; };
    await initializeIdentity(db, auth, read);
    return x;
  }
  const plain = async (x, label) => {
    assert.equal(await x.balance(), '1500000', label);
    assert.deepEqual((await x.ledger()).map(r => [r.reason, r.delta]), [['initialization', 1500000]], label);
    assert.equal((await x.root.collection('claims').doc('founder_v2').get()).exists, false, label);
    assert.equal('founder' in await x.company(), false, label);
  };
  try {
    if (seededEconomy) await economyRef.create(devEconomyDocument());
    await t.test('record from before the cutoff: 30 000 LGC, two rows, one claim, badge data; the record stays identical', async () => {
      for (const kind of ['users', 'serverState', 'both']) {
        const x = await player();
        if (kind !== 'serverState') await x.user.set({ money: 17, level: 2, migrationCompleted: true, nested: { cash: [1, 2] } });
        if (kind !== 'users') await x.state.set({ cash: 29, companyLevel: 3 });
        const before = await Promise.all([x.user.get(), x.state.get()]);
        await cutoff(Date.now() + HOUR);
        const result = await x.start();
        assert.equal(result.balance, '3000000', kind); assert.equal(result.xp, 0); assert.equal(result.level, 1);
        assert.equal(await x.balance(), '3000000');
        const rows = (await x.ledger()).sort((a, b) => a.balanceAfter - b.balanceAfter);
        assert.deepEqual(rows.map(r => [r.reason, r.source, r.delta, r.balanceAfter]),
          [['initialization', 'initialization', 1500000, 1500000], ['founder_reward', 'founder_v2', 1500000, 3000000]]);
        assert.equal((await x.root.collection('claims').doc('founder_v2').get()).data().operationId, operationId(x.cid, 'founder_v2'));
        const company = await x.company();
        assert.deepEqual(company.founder, { grantedAt: rows[1].committedAt.toDate().toISOString(), amountMinor: '1500000', currency: 'LGC', scale: 2 });
        assert.equal(company.companyScore.total, 0);
        const after = await Promise.all([x.user.get(), x.state.get()]);
        before.forEach((doc, i) => { assert.deepEqual(after[i].data(), doc.data()); assert.deepEqual(after[i].updateTime, doc.updateTime); assert.deepEqual(after[i].createTime, doc.createTime); });
      }
    });
    await t.test('record from after the cutoff, a forged date, delete and re-create, no record: 15 000 LGC and no badge', async () => {
      await cutoff(Date.now() - HOUR);
      const late = await player(); await late.user.set({ money: 1 }); await late.start(); await plain(late, 'after the cutoff');
      const forged = await player();
      await forged.user.set({ createdAt: Timestamp.fromMillis(1), createTime: '2020-01-01T00:00:00.000Z', created_at: 1 });
      await forged.start(); await plain(forged, 'forged date');
      const again = await player(); await again.user.set({ money: 1 });
      await new Promise(done => setTimeout(done, 50)); const between = Date.now(); await new Promise(done => setTimeout(done, 50));
      await again.user.delete(); await again.user.set({ money: 1 }); await cutoff(between);
      await again.start(); await plain(again, 'deleted and written again');
      await cutoff(Date.now() + HOUR);
      const fresh = await player(); await fresh.start(); await plain(fresh, 'no record');
    });
    await t.test('no cutoff setting: an old player still starts, with 15 000 LGC; a setting written later gives nothing', async () => {
      await setting.delete();
      const x = await player(); await x.user.set({ money: 1 }); await x.start(); await plain(x, 'no setting');
      await cutoff(Date.now() + HOUR);
      await assert.rejects(x.init('later')); await plain(x, 'setting came later');
    });
    await t.test('a wrong setting stops an old player before anything is written and no one else', async () => {
      for (const change of [{ amount: 0 }, { amount: 1.5 }, { currency: 'USD' }, { cutoffAt: '2026-12-31' }, { extra: true }]) {
        await cutoff(Date.now() + HOUR, change);
        const x = await player(); await x.user.set({ money: 1 }); await x.create();
        await assert.rejects(x.init(), JSON.stringify(change));
        assert.equal((await x.ledger()).length, 0); assert.equal((await x.company()).economyReady, false);
        const fresh = await player(); await fresh.start(); await plain(fresh, 'new player');
        await cutoff(Date.now() + HOUR);
        assert.equal((await x.init()).result.balance, '3000000', 'put right: the same request goes through');
      }
    });
    await t.test('half-migrated markers still stop, with an old record too', async () => {
      await cutoff(Date.now() + HOUR);
      const x = await player(); await x.user.set({ money: 1 });
      const record = db.doc(`v2MigrationRecords/${x.uid}`); await record.set({ status: 'pending' });
      await assert.rejects(x.create(), code('MIGRATION_REQUIRED')); await assert.rejects(x.company(), code('MIGRATION_REQUIRED'));
      await record.delete(); await x.create(); await record.set({ status: 'pending' });
      await assert.rejects(x.init(), code('MIGRATION_REQUIRED')); assert.equal((await x.ledger()).length, 0);
      await record.delete();
      await db.doc(`v2Players/${x.uid}`).update({ migrationPending: false });
      await assert.rejects(x.init(), code('MIGRATION_REQUIRED'));
    });
    await t.test('eight at once and the same key again: one reward', async () => {
      await cutoff(Date.now() + HOUR);
      const x = await player(); await x.user.set({ money: 1 }); await x.create();
      const results = await Promise.allSettled(Array.from({ length: 8 }, (_, i) => x.init(`race_${i}`)));
      assert.equal(results.filter(r => r.status === 'fulfilled').length, 1);
      const key = `race_${results.findIndex(r => r.status === 'fulfilled')}`;
      assert.deepEqual(await x.init(key), results.find(r => r.status === 'fulfilled').value);
      const same = await player(); await same.user.set({ money: 1 }); await same.create();
      const repeats = await Promise.allSettled(Array.from({ length: 8 }, () => same.init('same')));
      for (const r of repeats.filter(r => r.status === 'fulfilled')) assert.equal(r.value.result.balance, '3000000');
      assert.ok(repeats.some(r => r.status === 'fulfilled'));
      for (const p of [x, same]) {
        assert.equal(await p.balance(), '3000000');
        assert.equal((await p.ledger()).filter(r => r.reason === 'founder_reward').length, 1);
      }
    });
    await t.test('the first delivery scores the same with and without the reward', async () => {
      const version = `founder_${randomUUID()}`, f = settlementFixtures(version), scores = [], balances = [];
      for (const [collection, value] of Object.entries({ v2WorldConfig: f.economy, v2LogisticsCatalog: f.logistics, v2OperatingCostCatalog: f.costCatalog, v2ContractCatalog: f.config, v2DeliveryRules: f.rules })) {
        const ref = db.collection(collection).doc(version); cleanup.push(ref); await ref.set(value);
      }
      const amount = Math.floor((f.economy.maxBalance - f.economy.startingBalance) / 4);
      assert.ok(amount > 0);
      for (const founder of [false, true]) {
        await cutoff(Date.now() + HOUR, { amount, currency: f.economy.currency, scale: f.economy.scale });
        const x = await player(); if (founder) await x.user.set({ money: 1 });
        await x.create(); await runEconomyCommand(db, x.auth, req('economy'), { kind: 'initialize', id: version });
        await provisionStarterFleet(db, x.auth, req('starter'), version);
        let now = (Math.floor(Date.now() / 600000) + 1) * 600000 + 1000; const clock = () => now;
        const offers = await generateContractOffers(db, x.auth, req('g'), { configVersion: version, epoch: Math.floor(now / 600000), assets: candidates }, clock);
        const contractId = offers.result.contractIds[0];
        await acceptContractCommand(db, x.auth, req('a', { contractId }), clock);
        const started = await startDeliveryCommand(db, x.auth, req('s', { contractId, truckId: 'starter_truck', driverId: 'starter_driver' }), clock);
        now = Date.parse(started.result.expectedArrivalAt);
        const paid = (await claimDeliveryRewardCommand(db, x.auth, req('c', { deliveryId: started.result.deliveryId }), clock)).result;
        const stored = (await x.root.collection('state').doc('companyScore').get()).data();
        scores.push([stored.total, stored.components, stored.inputs.peakNetWorth]); balances.push(Number(paid.balance));
      }
      assert.equal(balances[1] - balances[0], amount, 'the money itself is there');
      assert.deepEqual(scores[1], scores[0]);
    });
    await t.test('deleteMyAccount over HTTP removes the reward, the company and the old record', async () => {
      await cutoff(Date.now() + HOUR);
      const signed = await post('http://127.0.0.1:9099/identitytoolkit.googleapis.com/v1/accounts:signUp?key=synthetic-key', { returnSecureToken: true });
      const x = await player(signed.body.localId); await x.user.set({ money: 1 }); await x.state.set({ cash: 1 });
      assert.equal((await x.start()).balance, '3000000');
      const url = name => `http://127.0.0.1:5001/${LOCAL_PROJECT}/us-central1/${name}`;
      const state = await post(url('getMyCompanyState'), { data: read }, signed.body.idToken);
      assert.equal(state.body.result.result.founder.amountMinor, '1500000');
      const r = await post(url('deleteMyAccount'), { data: { ...read, confirmation: 'DELETE_MY_ACCOUNT' } }, signed.body.idToken);
      assert.equal(r.status, 200, JSON.stringify(r.body));
      for (const ref of [x.root, x.user, x.state, db.doc(`v2Players/${x.uid}`)]) assert.equal((await ref.get()).exists, false, ref.path);
      assert.deepEqual(await x.root.listCollections(), []);
    });
  } finally {
    await setting.delete(); if (seededEconomy) await economyRef.delete();
    for (const ref of cleanup) await db.recursiveDelete(ref);
    await db.terminate();
    if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
