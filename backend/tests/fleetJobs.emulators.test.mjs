// CONTRACT_CONTRACT "Her tır işe çıkabilir" (23 Dec) on the real Firestore emulator with the real dev world: any owned, free
// truck and driver take a job, two at once; new pools come while every truck is out; each reward is paid once.
import test from 'node:test';
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { assertLocalEnvironment } from '../functions/lib/localEnvironment.js';
assertLocalEnvironment(process.env);
const { createLocalFirestore, initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand } = await import('../functions/lib/company.js');
const { initializeCompanyEconomyCommand, runEconomyCommand } = await import('../functions/lib/economy.js');
const { configHash } = await import('../functions/lib/economyModel.js');
const { provisionCompanyStarterFleetCommand } = await import('../functions/lib/fleet.js');
const { provisionCompanyStarterFacilityCommand } = await import('../functions/lib/facility.js');
const { selectHeadquartersCommand } = await import('../functions/lib/cities.js');
const { acquisitionCommand } = await import('../functions/lib/commerce.js');
const { refreshMyAcquisitionOffersCommand } = await import('../functions/lib/acquisitionOffers.js');
const { acceptContractCommand, readMyContracts } = await import('../functions/lib/contracts.js');
const { claimDeliveryRewardCommand, readMyDeliveries, startDeliveryCommand } = await import('../functions/lib/deliveries.js');
const { DEV_CONTRACT_V4_POOL } = await import('../functions/lib/devContractIds.js');
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { canonicalJson } = await import('../functions/lib/commands.js');

const EPOCH = DEV_CONTRACT_V4_POOL.epochDurationMs;
const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
const code = c => e => e.details?.code === c;

test('fleet jobs: every owned free truck and driver can take a job', { timeout: 240000 }, async t => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore(), created = [], cleanup = [];
  // Two seconds into the next epoch; later moments are reached by moving the trusted clock.
  const clock = { now: (Math.floor(Date.now() / EPOCH) + 1) * EPOCH + 2000 }, tick = () => clock.now;
  try {
    const world = devWorldDocuments(), economy = world.find(d => d.path === 'v2WorldConfig/lc_dev_economy_v1').data;
    for (const { path, data } of world) {
      const ref = db.doc(path), current = (await ref.get()).data();
      if (current === undefined) { await ref.create(data); created.push(ref); }
      else assert.equal(canonicalJson(current, 65536), canonicalJson(data, 65536), path);
    }
    const player = async name => {
      const uid = `fleetjobs_${randomUUID().replaceAll('-', '')}`, auth = { uid }, cid = companyIdForUid(uid), root = db.doc(`v2Companies/${cid}`);
      cleanup.push(root, db.doc(`v2Players/${uid}`)); let n = 0;
      const key = () => `k_${n++}`;
      await initializeIdentity(db, auth, { protocolVersion: 1 });
      await createCompanyCommand(db, auth, req('company', { name }));
      await initializeCompanyEconomyCommand(db, auth, req('economy'));
      await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
      await provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);
      await selectHeadquartersCommand(db, auth, req('hq', { cityId: 'tr-06-ankara' }), tick);
      // Published at level 1, like a player's: from level 2 the shop waits for the gift truck (FLEET_CONTRACT "İkinci tır hediyesi").
      const offers = (await refreshMyAcquisitionOffersCommand(db, auth, req(key()), tick)).result.offers;
      await root.collection('entitlements').doc('rich').create({ schemaVersion: 1, approval: 'synthetic_emulator_only', ownerUid: uid,
        companyId: cid, configVersion: economy.version, configHash: configHash(economy), currency: 'LGC', scale: 2, delta: 20000000, xpDelta: economy.thresholds[2], reason: 'synthetic_reward' });
      await runEconomyCommand(db, auth, req('rich'), { kind: 'entitlement', id: 'rich' });
      const buy = kind => acquisitionCommand(db, auth, req(key(), { offerId: offers.find(o => o.kind === kind).offerId }), kind, tick).then(r => r.result);
      const jobs = async () => (await readMyContracts(db, auth, { protocolVersion: 1 }, tick)).result.items;
      return { uid, auth, cid, root, buy, jobs, open: async () => (await jobs()).filter(j => j.status === 'offered' && !j.expired),
        accept: job => acceptContractCommand(db, auth, req(key(), { contractId: job.contractId }), tick).then(r => r.result),
        start: (job, truckId, driverId) => startDeliveryCommand(db, auth, req(key(), { contractId: job.contractId, truckId, driverId }), tick).then(r => r.result),
        claim: deliveryId => claimDeliveryRewardCommand(db, auth, req(key(), { deliveryId }), tick).then(r => r.result),
        deliveries: async () => (await readMyDeliveries(db, auth, { protocolVersion: 1 }, tick)).result.items,
        balance: async () => (await root.collection('state').doc('finance').get()).data().balance,
        ledger: async () => (await root.collection('ledger').get()).size };
    };
    const me = await player('Fleet Jobs'), other = await player('Other Fleet');
    const starter = ['starter_truck', 'starter_driver'];
    const bought = await me.buy('buyTruckWithDriver'), foreign = await other.buy('buyTruckWithDriver');
    let [a, b, c] = await me.open(), first, second;
    const ids = job => job.eligibleAssets.map(x => x.assetId).sort();

    await t.test('the server lists every asset that can do a job; candidateAssets keeps its meaning', () => {
      assert.deepEqual(ids(a), [...starter, bought.truckId, bought.driverId].sort());
      assert.deepEqual(a.candidateAssets, [{ assetId: 'starter_driver', kind: 'driver' }, { assetId: 'starter_truck', kind: 'truck' }]);
    });
    await t.test('the second job is accepted and started with the bought truck while the starter truck is out', async () => {
      await me.accept(a); first = await me.start(a, ...starter);
      [b, c] = await me.open();
      assert.deepEqual(ids(b), [bought.truckId, bought.driverId].sort());
      assert.deepEqual((await me.jobs()).find(j => j.contractId === a.contractId).eligibleAssets, []);
      await me.accept(b);
    });
    await t.test('foreign, unbought, wrong-kind and busy assets are refused and change nothing', async () => {
      for (const [truck, driver, expected] of [
        [foreign.truckId, bought.driverId, 'CONTRACT_INELIGIBLE'], [bought.truckId, foreign.driverId, 'CONTRACT_INELIGIBLE'],
        ['never_bought', bought.driverId, 'CONTRACT_INELIGIBLE'], [bought.driverId, bought.truckId, 'CONTRACT_INELIGIBLE'],
        ['starter_truck', bought.driverId, 'EQUIPMENT_BUSY'], [bought.truckId, 'starter_driver', 'EQUIPMENT_BUSY']])
        await assert.rejects(me.start(b, truck, driver), code(expected), `${truck} ${driver}`);
      await assert.rejects(startDeliveryCommand(db, me.auth, req('trailer', { contractId: b.contractId, truckId: bought.truckId, driverId: bought.driverId, trailerId: 'starter_truck' }), tick), code('CONTRACT_INELIGIBLE'));
      await me.root.collection('assets').doc(bought.truckId).update({ status: 'out_of_service' });
      await assert.rejects(me.start(b, bought.truckId, bought.driverId), code('CONTRACT_INELIGIBLE'));
      await assert.rejects(me.accept(c), code('NO_AVAILABLE_TRUCK'));
      await me.root.collection('assets').doc(bought.truckId).update({ status: 'operational' });
      await me.root.collection('assets').doc(bought.driverId).update({ status: 'out_of_service' });
      await assert.rejects(me.accept(c), code('NO_AVAILABLE_DRIVER'));
      await me.root.collection('assets').doc(bought.driverId).update({ status: 'operational' });
      assert.equal((await me.deliveries()).length, 1);
      second = await me.start(b, bought.truckId, bought.driverId);
    });
    await t.test('with both trucks out the next epoch still brings a pool; accepting says why it cannot', async () => {
      const epochs = async () => (await me.root.collection('contractPools').get()).size, before = await epochs();
      clock.now += EPOCH;
      const open = await me.open();
      assert.equal(open.length, 7, 'two trucks: offer_pool_v1'); assert.equal(await epochs(), before + 1);
      for (const job of open) assert.deepEqual(job.eligibleAssets, []);
      await assert.rejects(me.accept(open[0]), code('NO_AVAILABLE_TRUCK'));
    });
    await t.test('a delivery whose vehicles do not match its assignment record is refused', async () => {
      const ref = me.root.collection('deliveries').doc(second.deliveryId), assets = (await ref.get()).data().assets;
      await ref.update({ assets: [{ assetId: 'starter_driver', kind: 'driver' }, { assetId: 'starter_truck', kind: 'truck' }] });
      await assert.rejects(me.deliveries()); await ref.update({ assets });
    });
    await t.test('both rewards are paid once; the second try changes nothing', async () => {
      const list = await me.deliveries();
      assert.deepEqual(list.find(d => d.deliveryId === second.deliveryId).assets.map(x => x.assetId).sort(), [bought.truckId, bought.driverId].sort());
      clock.now = Math.max(...list.map(d => Date.parse(d.expectedArrivalAt))) + 6 * 3600000;
      for (const { deliveryId } of [first, second]) {
        const balance = await me.balance(), ledger = await me.ledger();
        const tries = await Promise.allSettled([me.claim(deliveryId), me.claim(deliveryId)]);
        assert.equal(tries.filter(x => x.status === 'fulfilled').length, 1);
        const paid = tries.find(x => x.status === 'fulfilled').value, after = await me.balance();
        assert.equal(String(after), paid.balance); assert.ok(after > balance); assert.ok(await me.ledger() > ledger);
        const settled = await me.ledger();
        await assert.rejects(me.claim(deliveryId), code('DELIVERY_STATE_INVALID'));
        assert.equal(await me.balance(), after); assert.equal(await me.ledger(), settled);
      }
      const ref = me.root.collection('deliveries').doc(second.deliveryId), assets = (await ref.get()).data().assets;
      await ref.update({ assets: [{ assetId: 'starter_driver', kind: 'driver' }, { assetId: 'starter_truck', kind: 'truck' }] });
      await assert.rejects(me.deliveries(), undefined, 'a finished delivery is checked too'); await ref.update({ assets });
      assert.ok((await me.deliveries()).every(d => d.status === 'completed'));
    });
    await t.test('one truck on two jobs at once starts one; the other job then leaves with the other truck', async () => {
      const [d, e] = await me.open(); await me.accept(d); await me.accept(e);
      const race = await Promise.allSettled([me.start(d, bought.truckId, 'starter_driver'), me.start(e, bought.truckId, bought.driverId)]);
      assert.equal(race.filter(x => x.status === 'fulfilled').length, 1);
      const loser = race.findIndex(x => x.status === 'rejected'), left = [d, e][loser];
      const free = (await me.jobs()).find(j => j.contractId === left.contractId);
      assert.deepEqual(ids(free), ['starter_truck', loser === 0 ? 'starter_driver' : bought.driverId].sort());
      await me.start(left, free.eligibleAssets.find(x => x.kind === 'truck').assetId, free.eligibleAssets.find(x => x.kind === 'driver').assetId);
      assert.equal((await me.deliveries()).filter(x => x.status === 'active').length, 2);
    });
  } finally {
    for (const ref of cleanup) await db.recursiveDelete(ref);
    for (const ref of created) await ref.delete();
    await db.terminate(); if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
