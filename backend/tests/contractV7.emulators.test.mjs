// FB11 (ROUTE_CHOICE_CONTRACT "FB11 eki") against the real Firestore emulator: a v6 contract (slot 1, two meaningful routes) accepted
// before the switch keeps its pinned options and minimum and is delivered and paid as pinned, while the dev generator issues
// lc_dev_contract_v7 pools in which any slot may offer a single route; a single-route job from slots 1–4 is accepted, delivered
// and paid with its pinned settlement (the shortest route earns no speed premium).
// FB12: the dev generator now issues lc_dev_contract_v8, so this test opens its v7 pools with the trusted plan naming v7.
import test from 'node:test';
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { assertLocalEnvironment } from '../functions/lib/localEnvironment.js';
assertLocalEnvironment(process.env);
const { createLocalFirestore, initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand } = await import('../functions/lib/company.js');
const { initializeCompanyEconomyCommand } = await import('../functions/lib/economy.js');
const { provisionCompanyStarterFleetCommand, STARTER_TRUCK, STARTER_DRIVER } = await import('../functions/lib/fleet.js');
const { repinCompanyLogisticsCatalogCommand } = await import('../functions/lib/repinCatalog.js');
const F = await import('../functions/lib/facility.js');
const { DEV_CONTRACT_V4_POOL } = await import('../functions/lib/devContract.js');
const { generateContractOffers, acceptContractCommand, readMyContracts } = await import('../functions/lib/contracts.js');
const { startDeliveryCommand, claimDeliveryRewardCommand, readMyDeliveries } = await import('../functions/lib/deliveries.js');
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { canonicalJson } = await import('../functions/lib/commands.js');

/** Every getMyContracts item (paged: after many pools the newest offers are past the first page). */
async function allContracts(db, auth, tick) {
  const items = [];
  for (let after; ;) {
    const page = (await readMyContracts(db, auth, { protocolVersion: 1, ...(after ? { after } : {}) }, tick)).result;
    // A later page may repeat an open job of the first one (CONTRACT_CONTRACT "Açık kayıtlar ilk sayfada").
    items.push(...page.items.filter(x => !items.some(y => y.contractId === x.contractId))); if (!page.nextCursor) return items; after = page.nextCursor;
  }
}
const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
const EPOCH = DEV_CONTRACT_V4_POOL.epochDurationMs;

test('FB11 on the emulator: v6 contract paid as pinned beside lc_dev_contract_v7 pools with single-route jobs in slots 1–4', { timeout: 300000 }, async () => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore(), created = [], cleanup = [];
  try {
    for (const { path, data } of devWorldDocuments()) {
      const ref = db.doc(path), current = (await ref.get()).data();
      if (current === undefined) { await ref.create(data); created.push(ref); }
      else assert.equal(canonicalJson(current, 65536), canonicalJson(data, 65536), path);
    }
    const uid = `fb11_${randomUUID().replaceAll('-', '')}`, auth = { uid }, cid = companyIdForUid(uid), root = db.doc(`v2Companies/${cid}`);
    cleanup.push(root, db.doc(`v2Players/${uid}`));
    const clock = { now: Math.floor(Date.now() / EPOCH) * EPOCH + 60000 }, tick = () => clock.now;
    await initializeIdentity(db, auth, { protocolVersion: 1 });
    await createCompanyCommand(db, auth, req('company', { name: 'Single Route Company' }));
    await initializeCompanyEconomyCommand(db, auth, req('economy'));
    await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
    await repinCompanyLogisticsCatalogCommand(db, auth, req('repin'));
    await F.provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);

    // A v6 pool (what an emulator seeded before FB11 holds): slot 1 has two meaningful routes and minRouteOptions 2; accept it.
    const assets = [{ assetId: STARTER_DRIVER, kind: 'driver' }, { assetId: STARTER_TRUCK, kind: 'truck' }];
    const v6 = (await generateContractOffers(db, auth, req('v6_offers'), { configVersion: 'lc_dev_contract_v6', epoch: Math.floor(clock.now / EPOCH), assets }, tick)).result;
    const old = (await root.collection('contracts').doc(v6.contractIds[1]).get()).data();
    assert.equal(old.terms.configVersion, 'lc_dev_contract_v6'); assert.equal(old.terms.templateId, 'lc_tr_job_regional_ankara_cold_v6');
    assert.equal(old.terms.routeChoice.minRouteOptions, 2); assert.ok(old.terms.routeChoice.options.length >= 2);
    const oldItem = (await readMyContracts(db, auth, { protocolVersion: 1 }, tick)).result.items.find(x => x.contractId === old.contractId);
    const oldAccepted = (await acceptContractCommand(db, auth, req('v6_accept', { contractId: old.contractId }), tick)).result;
    assert.deepEqual(oldAccepted.settlement, oldItem.routeOptions[0].settlement);

    // Next epochs: the dev generator issues v7; find a single-route job outside slot 0.
    let single = null;
    for (let i = 0; i < 20 && !single; i++) {
      clock.now = (Math.floor(clock.now / EPOCH) + 1) * EPOCH + 1000;
      // FB12: the dev generator issues lc_dev_contract_v8; v7 pools come from the same trusted plan with v7 named.
      const pool = (await generateContractOffers(db, auth, req(`v7_offers_${i}`), { configVersion: 'lc_dev_contract_v7', epoch: Math.floor(clock.now / EPOCH), assets }, tick)).result;
      const items = (await allContracts(db, auth, tick)).filter(x => pool.contractIds.includes(x.contractId));
      assert.equal(items.length, 5);
      for (const x of items) {
        const slot = pool.contractIds.indexOf(x.contractId);
        assert.equal(x.configVersion, 'lc_dev_contract_v7');
        assert.ok(x.routeOptions.length >= 1 && x.routeOptions.length <= 3);
        const c = (await root.collection('contracts').doc(x.contractId).get()).data();
        assert.equal(c.terms.routeChoice.policy, 'route_choice_v3'); assert.equal(c.terms.routeChoice.minRouteOptions, 1);
        if (!single && slot > 0 && x.routeOptions.length === 1) single = x;
      }
    }
    assert.ok(single, 'no single-route v7 job in slots 1–4 in 20 epochs');
    assert.equal(single.routeOptions[0].kind, 'shortest'); assert.equal(single.routeOptions[0].settlement.speedPremium, '0');

    // Both are delivered and paid with their pinned settlements: the v6 contract first, then the single-route v7 job.
    for (const [key, item, settlement] of [['v6', oldItem, oldItem.routeOptions[0].settlement], ['v7', single, single.routeOptions[0].settlement]]) {
      if (key === 'v7') {
        const accepted = (await acceptContractCommand(db, auth, req('v7_accept', { contractId: item.contractId }), tick)).result;
        assert.deepEqual(accepted.settlement, settlement);
      }
      const before = Number((await root.collection('state').doc('finance').get()).data().balance);
      const started = (await startDeliveryCommand(db, auth, req(`${key}_start`, { contractId: item.contractId, truckId: STARTER_TRUCK, driverId: STARTER_DRIVER }), tick)).result;
      assert.equal(started.routeId, item.routeOptions[0].routeId);
      for (;;) {
        const d = (await readMyDeliveries(db, auth, { protocolVersion: 1 }, tick)).result.items.find(x => x.deliveryId === started.deliveryId);
        if (d.arrivalReady) { assert.deepEqual(d.settlement, settlement); break; }
        clock.now = Math.max(clock.now + 1, Date.parse(d.expectedArrivalAt));
      }
      const claimed = (await claimDeliveryRewardCommand(db, auth, req(`${key}_claim`, { deliveryId: started.deliveryId }), tick)).result;
      assert.deepEqual(claimed.settlement, settlement);
      assert.equal(Number(claimed.balance), before + Number(settlement.netReward));
    }
  } finally {
    for (const ref of cleanup) await db.recursiveDelete(ref);
    for (const ref of created.reverse()) await ref.delete();
    await db.terminate();
    if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
