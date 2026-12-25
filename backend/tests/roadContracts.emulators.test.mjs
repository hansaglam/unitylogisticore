// İ2 Türkiye road network against the real Firestore emulator: the full dev world (v1 + network v2 documents), a fresh
// company in Ankara, network-built offers (81 provinces, ROAD, domestic), accept/start/claim timed and paid from the pinned
// routing, reads expose distanceKm + routing, a pre-İ2 v1 pool keeps working beside it, and a drifted network fails closed.
// İ3: the dev generator now issues lc_dev_contract_v3 (route choice); without a routeId everything defaults to the shortest route,
// so this İ2 flow is unchanged apart from road events, which may lengthen the drive (the claim waits for the true arrival).
// İ6/İ6b/FB8/FB11/FB12/İ10: the generator issues lc_dev_contract_v9 (v5 pay under route_choice_v3, single-route jobs in every slot, v4 rules: 20-minute pools, slot 0 near Ankara from 80 km; long jobs 400–900 km); the shortest route earns no speed premium.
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
const { generateContractOffers, acceptContractCommand, readMyContracts } = await import('../functions/lib/contracts.js');
const { startDeliveryCommand, claimDeliveryRewardCommand, readMyDeliveries } = await import('../functions/lib/deliveries.js');
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { canonicalJson } = await import('../functions/lib/commands.js');
const { ROAD_NETWORK_COLLECTION, TR_ROAD_NETWORK_VERSION } = await import('../functions/lib/roadNetworkModel.js');

const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
const code = c => e => e.details?.code === c || e.message === c;

test('İ2 network contracts on the emulator: offers, accept, timed delivery, claim, reads, v1 beside v2, drift fails closed', { timeout: 240000 }, async () => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore(), created = [], cleanup = [];
  try {
    // The dev world: create what is missing, never overwrite (the same immutability rule as seed:emulator).
    for (const { path, data } of devWorldDocuments()) {
      const ref = db.doc(path), current = (await ref.get()).data();
      if (current === undefined) { await ref.create(data); created.push(ref); }
      else assert.equal(canonicalJson(current, 65536), canonicalJson(data, 65536), path);
    }
    const uid = `road_${randomUUID().replaceAll('-', '')}`, auth = { uid }, cid = companyIdForUid(uid), root = db.doc(`v2Companies/${cid}`);
    cleanup.push(root, db.doc(`v2Players/${uid}`));
    const H = 3600000, clock = { now: Math.floor(Date.now() / H) * H + 60000 }, tick = () => clock.now;
    await initializeIdentity(db, auth, { protocolVersion: 1 });
    await createCompanyCommand(db, auth, req('company', { name: 'Road Network Company' }));
    await initializeCompanyEconomyCommand(db, auth, req('economy'));
    await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
    await repinCompanyLogisticsCatalogCommand(db, auth, req('repin'));
    await F.provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);

    const offers = (await generateCompanyContractOffersCommand(db, auth, req('offers'), tick)).result;
    assert.equal(offers.contractIds.length, 5);
    const contracts = await Promise.all(offers.contractIds.map(async id => (await root.collection('contracts').doc(id).get()).data()));
    contracts.forEach((c, slot) => {
      const t = c.terms;
      assert.equal(t.configVersion, 'lc_dev_contract_v11'); assert.equal(c.slot, slot);
      assert.match(t.route.originCityId, /^tr-\d{2}-[a-z]+$/); assert.match(t.route.destinationCityId, /^tr-\d{2}-[a-z]+$/);
      assert.equal(t.route.verification, 'tr_road_network'); assert.equal(t.routing.networkVersion, TR_ROAD_NETWORK_VERSION);
      if (slot < 3) assert.equal(t.route.originCityId, 'tr-06-ankara');
      assert.ok(t.route.distance >= (slot === 2 || slot === 4 ? 400 : slot === 0 ? 80 : 100));
      if (slot === 2 || slot === 4) assert.ok(t.route.distance <= 900, `${slot} ${t.route.distance}`);
    });

    // Read: every item carries distanceKm and the routing block the client draws.
    const listed = (await readMyContracts(db, auth, { protocolVersion: 1 }, tick)).result.items;
    assert.equal(listed.length, 5);
    for (const item of listed) {
      const c = contracts.find(x => x.contractId === item.contractId);
      assert.equal(item.distanceKm, c.terms.route.distance); assert.equal(item.routing.routeId, c.terms.route.id);
      assert.deepEqual(item.routing.edgeIds, c.terms.routing.edgeIds); assert.equal(item.routing.durationMs, c.terms.routing.durationMs);
    }

    // Accept slot 0 (Ankara, general cargo), start, claim after the pinned duration.
    const job = contracts[0];
    const accepted = (await acceptContractCommand(db, auth, req('accept', { contractId: job.contractId }), tick)).result;
    assert.equal(accepted.settlement.warehouseBonusBps, 1500);
    const before = (await root.collection('state').doc('finance').get()).data().balance;
    const xpBefore = (await root.collection('state').doc('progression').get()).data().xp;
    const started = (await startDeliveryCommand(db, auth, req('start', { contractId: job.contractId, truckId: STARTER_TRUCK, driverId: STARTER_DRIVER }), tick)).result;
    // Road events (İ3) can only lengthen the pinned drive time.
    assert.ok(Date.parse(started.expectedArrivalAt) - Date.parse(started.startedAt) >= job.terms.routing.durationMs);
    const active = (await readMyDeliveries(db, auth, { protocolVersion: 1 }, tick)).result.items;
    assert.equal(active.length, 1); assert.equal(active[0].distanceKm, job.terms.route.distance); assert.deepEqual(active[0].routing.nodeIds, job.terms.routing.nodeIds);
    await assert.rejects(claimDeliveryRewardCommand(db, auth, req('early', { deliveryId: started.deliveryId }), tick), code('DELIVERY_NOT_ARRIVED'));
    clock.now = Date.parse(started.expectedArrivalAt);
    for (let item; !(item = (await readMyDeliveries(db, auth, { protocolVersion: 1 }, tick)).result.items[0]).arrivalReady;) clock.now = Date.parse(item.expectedArrivalAt);
    const claimed = (await claimDeliveryRewardCommand(db, auth, req('claim', { deliveryId: started.deliveryId }), tick)).result;
    const paid = job.terms.settlement.netReward + job.terms.warehouse.bonus;
    assert.equal(claimed.settlement.netReward, String(paid));
    assert.equal(Number(claimed.balance), Number(before) + paid);
    assert.equal(Number(claimed.xp), Number(xpBefore) + job.terms.routing.xp);

    // A pre-İ2 lc_dev_contract_v1 pool (next epoch) is still generated, accepted and read with the legacy city ids.
    clock.now = (Math.floor(clock.now / H) + 1) * H + 1000;
    const v1 = (await generateContractOffers(db, auth, req('v1_offers'), { configVersion: 'lc_dev_contract_v1', epoch: Math.floor(clock.now / H),
      assets: [{ assetId: STARTER_DRIVER, kind: 'driver' }, { assetId: STARTER_TRUCK, kind: 'truck' }] }, tick)).result;
    const old = (await root.collection('contracts').doc(v1.contractIds[0]).get()).data();
    assert.equal(old.terms.route.originCityId, 'ankara'); assert.equal(old.terms.routing, undefined);
    await acceptContractCommand(db, auth, req('v1_accept', { contractId: old.contractId }), tick);
    const all = (await readMyContracts(db, auth, { protocolVersion: 1 }, tick)).result.items;
    const oldItem = all.find(i => i.contractId === old.contractId);
    assert.equal(oldItem.status, 'accepted'); assert.equal(oldItem.distanceKm, old.terms.route.distance); assert.equal(oldItem.routing, undefined);

    // Drift: a network document that differs from the source copy refuses new network offers (fails closed, no pool).
    const networkRef = db.collection(ROAD_NETWORK_COLLECTION).doc(TR_ROAD_NETWORK_VERSION), saved = (await networkRef.get()).data();
    const drifted = structuredClone(saved); drifted.edges[0] = drifted.edges[0].replace(/\|(\d+)\|/, (_, n) => `|${Number(n) + 1}|`);
    await networkRef.set(drifted);
    try {
      clock.now += H;
      await assert.rejects(generateCompanyContractOffersCommand(db, auth, req('drift_offers'), tick), code('FAILED_PRECONDITION'));
      assert.equal((await root.collection('contractPools').doc(`epoch_${Math.floor(clock.now / 1200000)}`).get()).exists, false);
    } finally { await networkRef.set(saved); }
  } finally {
    for (const ref of cleanup) await db.recursiveDelete(ref);
    for (const ref of created.reverse()) await ref.delete();
    await db.terminate();
    if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
