// İ6 economy tuning against the real Firestore emulator (ROUTE_CHOICE_CONTRACT "İ6 eki"): the dev generator issues
// lc_dev_contract_v9 (İ10: v8 under road_events_v3; FB12: v7 with varied cargo; FB8: İ6b pay and XP under route_choice_v3; 20-minute pools, lc_dev_operating_cost_v3); FB11: every slot may offer one route;
// a route faster than the job's standard (shortest) route carries a speed premium in the read and in the accept response,
// and the claim pays cost net + warehouse bonus + speed premium in one ledger delta.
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
const { generateCompanyContractOffersCommand } = await import('../functions/lib/devContract.js');
const { acceptContractCommand, readMyContracts } = await import('../functions/lib/contracts.js');
const { startDeliveryCommand, claimDeliveryRewardCommand, readMyDeliveries } = await import('../functions/lib/deliveries.js');
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { canonicalJson } = await import('../functions/lib/commands.js');
const { speedPremiumBps, speedPremiumAmount } = await import('../functions/lib/speedPremium.js');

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
const EPOCH = 1200000;

test('İ6 economy on the emulator: v5 pools (v4 rules), single-route slot 0, speed premium shown and paid', { timeout: 300000 }, async () => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore(), created = [], cleanup = [];
  try {
    for (const { path, data } of devWorldDocuments()) {
      const ref = db.doc(path), current = (await ref.get()).data();
      if (current === undefined) { await ref.create(data); created.push(ref); }
      else assert.equal(canonicalJson(current, 65536), canonicalJson(data, 65536), path);
    }
    const uid = `econ_${randomUUID().replaceAll('-', '')}`, auth = { uid }, cid = companyIdForUid(uid), root = db.doc(`v2Companies/${cid}`);
    cleanup.push(root, db.doc(`v2Players/${uid}`));
    const clock = { now: Math.floor(Date.now() / EPOCH) * EPOCH + 60000 }, tick = () => clock.now;
    await initializeIdentity(db, auth, { protocolVersion: 1 });
    await createCompanyCommand(db, auth, req('company', { name: 'Economy Company' }));
    await initializeCompanyEconomyCommand(db, auth, req('economy'));
    await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
    await repinCompanyLogisticsCatalogCommand(db, auth, req('repin'));
    await F.provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);

    // Pools every 20 minutes until one offers a route faster than its shortest route (FB8: only ≥ 10 % faster ones are offered,
    // mostly on long jobs; FB11: most offers are single-route, so it can take many pools).
    let fast = null, item = null;
    for (let i = 0; i < 200 && !fast; i++) {
      const offers = (await generateCompanyContractOffersCommand(db, auth, req(`offers_${i}`), tick)).result;
      const pool = (await root.collection('contractPools').doc(`epoch_${Math.floor(clock.now / EPOCH)}`).get()).data();
      assert.equal(pool.epochDurationMs, EPOCH); assert.equal(pool.configVersion, 'lc_dev_contract_v12'); assert.equal(offers.contractIds.length, 5);
      const items = (await allContracts(db, auth, tick)).filter(x => offers.contractIds.includes(x.contractId));
      for (const x of items) {
        const slot = offers.contractIds.indexOf(x.contractId);
        assert.equal(x.configVersion, 'lc_dev_contract_v12');
        assert.ok(x.routeOptions.length >= 1 && x.routeOptions.length <= 3, `${slot} ${x.routeOptions.length}`);
        const shortest = x.routeOptions[0];
        assert.equal(shortest.kind, 'shortest'); assert.equal(shortest.settlement.speedPremium, '0'); assert.equal(shortest.settlement.speedPremiumBps, 0);
        for (const o of x.routeOptions) {
          assert.ok(o.distanceKm * 100 <= shortest.distanceKm * 150, 'detour cap');
          if (o.kind === 'fastest') assert.ok((shortest.driveMinutes - o.driveMinutes) * 10 >= shortest.driveMinutes, 'FB8: ≥ 10 % faster');
          const bps = speedPremiumBps(shortest.driveMinutes, o.driveMinutes);
          assert.equal(o.settlement.speedPremiumBps, bps); assert.equal(o.settlement.speedPremium, String(speedPremiumAmount(Number(x.reward), bps)));
          assert.equal(Number(o.settlement.netReward), Number(o.settlement.grossReward) - Number(o.settlement.totalOperatingCosts) +
            Number(o.settlement.warehouseBonus) + Number(o.settlement.speedPremium));
          if (!fast && bps > 0) { fast = o; item = x; }
        }
      }
      if (!fast) clock.now += EPOCH;
    }
    assert.ok(fast, 'no pool with a faster-than-standard route in 200 epochs');

    // Accept on the fast route: the response shows its settlement with the premium; start, arrive, claim pays it.
    const accepted = (await acceptContractCommand(db, auth, req('accept_fast', { contractId: item.contractId, routeId: fast.routeId }), tick)).result;
    assert.deepEqual(accepted.settlement, fast.settlement);
    const before = Number((await root.collection('state').doc('finance').get()).data().balance);
    const started = (await startDeliveryCommand(db, auth, req('start_fast', { contractId: item.contractId, truckId: STARTER_TRUCK, driverId: STARTER_DRIVER }), tick)).result;
    assert.equal(started.routeId, fast.routeId);
    for (;;) {
      const d = (await readMyDeliveries(db, auth, { protocolVersion: 1 }, tick)).result.items.find(x => x.deliveryId === started.deliveryId);
      if (d.arrivalReady) { assert.deepEqual(d.settlement, fast.settlement); break; }
      clock.now = Math.max(clock.now + 1, Date.parse(d.expectedArrivalAt));
    }
    const claimed = (await claimDeliveryRewardCommand(db, auth, req('claim_fast', { deliveryId: started.deliveryId }), tick)).result;
    assert.deepEqual(claimed.settlement, fast.settlement);
    assert.equal(Number(claimed.balance), before + Number(fast.settlement.netReward));
    assert.ok(Number(fast.settlement.speedPremium) > 0);
  } finally {
    for (const ref of cleanup) await db.recursiveDelete(ref);
    for (const ref of created.reverse()) await ref.delete();
    await db.terminate();
    if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
