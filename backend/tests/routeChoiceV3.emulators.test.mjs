// FB8 (ROUTE_CHOICE_CONTRACT "FB8 eki") against the real Firestore emulator: a v5 offer whose fastest route is less than 10 % faster
// (no longer offered under route_choice_v3) is accepted on that route before the switch and is delivered and paid with its pinned
// settlement and speed premium, while lc_dev_contract_v6 pools (the dev generator's catalog until FB11, now issued directly) carry only
// meaningful options and at least two of them in slots 1–4.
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

const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
const EPOCH = DEV_CONTRACT_V4_POOL.epochDurationMs;

test('FB8 on the emulator: a v5 short-gain fastest route is paid as pinned beside route_choice_v3 pools', { timeout: 300000 }, async () => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore(), created = [], cleanup = [];
  try {
    for (const { path, data } of devWorldDocuments()) {
      const ref = db.doc(path), current = (await ref.get()).data();
      if (current === undefined) { await ref.create(data); created.push(ref); }
      else assert.equal(canonicalJson(current, 65536), canonicalJson(data, 65536), path);
    }
    const uid = `fb8_${randomUUID().replaceAll('-', '')}`, auth = { uid }, cid = companyIdForUid(uid), root = db.doc(`v2Companies/${cid}`);
    cleanup.push(root, db.doc(`v2Players/${uid}`));
    const clock = { now: Math.floor(Date.now() / EPOCH) * EPOCH + 60000 }, tick = () => clock.now;
    await initializeIdentity(db, auth, { protocolVersion: 1 });
    await createCompanyCommand(db, auth, req('company', { name: 'Route Choice Company' }));
    await initializeCompanyEconomyCommand(db, auth, req('economy'));
    await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
    await repinCompanyLogisticsCatalogCommand(db, auth, req('repin'));
    await F.provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);

    // v5 pools (what an emulator seeded before FB8 holds) until an Ankara job offers a fastest route less than 10 % faster whose
    // premium stays below the 15 % cap (a 5–10 % saving reaches the cap; that case is pinned in routeChoiceV3.unit with fixed inputs,
    // so this search no longer depends on the random company id).
    const assets = [{ assetId: STARTER_DRIVER, kind: 'driver' }, { assetId: STARTER_TRUCK, kind: 'truck' }];
    let item = null, fast = null;
    for (let i = 0; i < 40 && !fast; i++) {
      const pool = (await generateContractOffers(db, auth, req(`v5_offers_${i}`), { configVersion: 'lc_dev_contract_v5', epoch: Math.floor(clock.now / EPOCH), assets }, tick)).result;
      const items = (await readMyContracts(db, auth, { protocolVersion: 1 }, tick)).result.items.filter(x => pool.contractIds.includes(x.contractId));
      for (const x of items) {
        assert.equal(x.configVersion, 'lc_dev_contract_v5');
        const s = x.routeOptions[0], f = x.routeOptions.find(o => o.kind === 'fastest');
        if (!fast && f && x.routing.nodeIds[0] === 'tr-06-ankara' && (s.driveMinutes - f.driveMinutes) * 10 < s.driveMinutes &&
          f.settlement.speedPremiumBps < 1500) { item = x; fast = f; }
      }
      if (!fast) clock.now += EPOCH;
    }
    assert.ok(fast, 'no v5 Ankara offer with a short-gain fastest route in 40 epochs');
    assert.ok(fast.settlement.speedPremiumBps > 0 && fast.settlement.speedPremiumBps < 1500, String(fast.settlement.speedPremiumBps));
    const accepted = (await acceptContractCommand(db, auth, req('v5_accept', { contractId: item.contractId, routeId: fast.routeId }), tick)).result;
    assert.deepEqual(accepted.settlement, fast.settlement);

    // Next epoch: a v6 pool under route_choice_v3 (FB11: the dev generator now issues v7); every option is a real choice.
    clock.now = (Math.floor(clock.now / EPOCH) + 1) * EPOCH + 1000;
    const v6 = (await generateContractOffers(db, auth, req('v6_offers'), { configVersion: 'lc_dev_contract_v6', epoch: Math.floor(clock.now / EPOCH), assets }, tick)).result;
    const fresh = await Promise.all(v6.contractIds.map(async id => (await root.collection('contracts').doc(id).get()).data()));
    for (const c of fresh) {
      assert.equal(c.terms.configVersion, 'lc_dev_contract_v6'); assert.equal(c.terms.routeChoice.policy, 'route_choice_v3');
      const [s, ...rest] = c.terms.routeChoice.options;
      assert.ok(c.terms.routeChoice.options.length >= (c.slot === 0 ? 1 : 2));
      for (const o of rest) {
        if (o.kind === 'fastest') assert.ok((s.driveMinutes - o.driveMinutes) * 10 >= s.driveMinutes, `${c.terms.route.id} fastest`);
        else assert.ok((o.settlement.netReward - s.settlement.netReward) * 10000 >= 300 * s.settlement.netReward, `${c.terms.route.id} nomotorway`);
      }
    }

    // The v5 contract is still delivered on its pinned fastest route and paid with its pinned settlement (premium included).
    const before = Number((await root.collection('state').doc('finance').get()).data().balance);
    const started = (await startDeliveryCommand(db, auth, req('v5_start', { contractId: item.contractId, truckId: STARTER_TRUCK, driverId: STARTER_DRIVER }), tick)).result;
    assert.equal(started.routeId, fast.routeId);
    for (;;) {
      const d = (await readMyDeliveries(db, auth, { protocolVersion: 1 }, tick)).result.items.find(x => x.deliveryId === started.deliveryId);
      if (d.arrivalReady) { assert.deepEqual(d.settlement, fast.settlement); break; }
      clock.now = Math.max(clock.now + 1, Date.parse(d.expectedArrivalAt));
    }
    const claimed = (await claimDeliveryRewardCommand(db, auth, req('v5_claim', { deliveryId: started.deliveryId }), tick)).result;
    assert.deepEqual(claimed.settlement, fast.settlement);
    assert.equal(Number(claimed.balance), before + Number(fast.settlement.netReward));
  } finally {
    for (const ref of cleanup) await db.recursiveDelete(ref);
    for (const ref of created.reverse()) await ref.delete();
    await db.terminate();
    if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
