// İ10 (ROUTE_CHOICE_CONTRACT "İ10 eki", 20 Dec) against the real Firestore emulator: a v8 contract (road_events_v2) accepted before
// the switch is delivered and paid as pinned, while the dev generator issues lc_dev_contract_v9 pools pinned to road_events_v3. A v9
// delivery that enters a motorway edge during a clear road arrives earlier (negative extraMinutes / extraMs in plan.delays[], with
// the edge's placeKey when it has one) and is paid its pinned settlement; getMyRoadEvents summarises the world under the current policy (road_events_v5).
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
const { generateCompanyContractOffersCommand, DEV_CONTRACT_V4_POOL } = await import('../functions/lib/devContract.js');
const { generateContractOffers, acceptContractCommand, readMyContracts } = await import('../functions/lib/contracts.js');
const { startDeliveryCommand, claimDeliveryRewardCommand, readMyDeliveries, readMyRoadEvents } = await import('../functions/lib/deliveries.js');
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { canonicalJson } = await import('../functions/lib/commands.js');
const { trRoadNetwork } = await import('../functions/lib/roadNetworkModel.js');
const { activeEventAt, activeEvents, roadEventPolicyHash } = await import('../functions/lib/roadEventsModel.js');
const { placeKeyForEdge } = await import('../functions/lib/roadPlaceNames.js');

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
const network = trRoadNetwork(), edge = id => network.edges.find(e => e.id === id);

test('İ10 on the emulator: v8 contract paid as pinned beside lc_dev_contract_v9 pools; a clear road shortens a v9 delivery', { timeout: 300000 }, async () => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore(), created = [], cleanup = [];
  try {
    for (const { path, data } of devWorldDocuments()) {
      const ref = db.doc(path), current = (await ref.get()).data();
      if (current === undefined) { await ref.create(data); created.push(ref); }
      else assert.equal(canonicalJson(current, 65536), canonicalJson(data, 65536), path);
    }
    const uid = `i10_${randomUUID().replaceAll('-', '')}`, auth = { uid }, cid = companyIdForUid(uid), root = db.doc(`v2Companies/${cid}`);
    cleanup.push(root, db.doc(`v2Players/${uid}`));
    const clock = { now: Math.floor(Date.now() / EPOCH) * EPOCH + 60000 }, tick = () => clock.now;
    await initializeIdentity(db, auth, { protocolVersion: 1 });
    await createCompanyCommand(db, auth, req('company', { name: 'Clear Road Company' }));
    await initializeCompanyEconomyCommand(db, auth, req('economy'));
    await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
    await repinCompanyLogisticsCatalogCommand(db, auth, req('repin'));
    await F.provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);
    const finance = async () => Number((await root.collection('state').doc('finance').get()).data().balance);
    const deliveryItem = async id => (await readMyDeliveries(db, auth, { protocolVersion: 1 }, tick)).result.items.find(x => x.deliveryId === id);
    const deliverAndClaim = async (key, deliveryId, settlement) => {
      for (;;) {
        const d = await deliveryItem(deliveryId);
        if (d.arrivalReady) { assert.deepEqual(d.settlement, settlement); break; }
        clock.now = Math.max(clock.now + 1, Date.parse(d.expectedArrivalAt));
      }
      const before = await finance();
      const claimed = (await claimDeliveryRewardCommand(db, auth, req(`${key}_claim`, { deliveryId }), tick)).result;
      assert.deepEqual(claimed.settlement, settlement);
      assert.equal(Number(claimed.balance), before + Number(settlement.netReward));
    };

    // A v8 pool (what an emulator seeded before İ10 holds): road_events_v2; accept slot 0 and deliver it after the switch.
    const assets = [{ assetId: STARTER_DRIVER, kind: 'driver' }, { assetId: STARTER_TRUCK, kind: 'truck' }];
    const v8 = (await generateContractOffers(db, auth, req('v8_offers'), { configVersion: 'lc_dev_contract_v8', epoch: Math.floor(clock.now / EPOCH), assets }, tick)).result;
    const oldItem = (await readMyContracts(db, auth, { protocolVersion: 1 }, tick)).result.items.find(x => x.contractId === v8.contractIds[0]);
    assert.equal(oldItem.configVersion, 'lc_dev_contract_v8');
    assert.equal((await root.collection('contracts').doc(oldItem.contractId).get()).data().terms.routeChoice.eventPolicy, 'road_events_v2');
    const oldAccepted = (await acceptContractCommand(db, auth, req('v8_accept', { contractId: oldItem.contractId }), tick)).result;
    assert.deepEqual(oldAccepted.settlement, oldItem.routeOptions[0].settlement);

    // Next epochs: the dev generator issues v9 pinned to road_events_v3; pick an offer whose route starts on a motorway edge.
    let pick = null;
    for (let i = 0; i < 6 && !pick; i++) {
      clock.now = (Math.floor(clock.now / EPOCH) + 1) * EPOCH + 1000;
      const pool = (await generateContractOffers(db, auth, req(`v9_offers_${i}`), { configVersion: 'lc_dev_contract_v9', epoch: Math.floor(clock.now / EPOCH), assets }, tick)).result;
      const items = (await allContracts(db, auth, tick)).filter(x => pool.contractIds.includes(x.contractId));
      assert.equal(items.length, 5);
      for (const x of items) {
        assert.equal(x.configVersion, 'lc_dev_contract_v9'); assert.match(x.templateId ?? 'lc_tr_job_x_v9', /_v9$/);
        const terms = (await root.collection('contracts').doc(x.contractId).get()).data().terms;
        assert.equal(terms.routeChoice.eventPolicy, 'road_events_v3'); assert.equal(terms.routeChoice.eventPolicyHash, roadEventPolicyHash('road_events_v3'));
        const option = x.routeOptions.find(o => edge(o.edgeIds[0]).roadClass === 'motorway');
        if (!pick && option) pick = { item: x, option, ms: terms.routeChoice.msPerDriveMinute };
      }
    }
    assert.ok(pick, 'no v9 offer starts on a motorway edge');
    const { item, option, ms } = pick;
    const accepted = (await acceptContractCommand(db, auth, req('v9_accept', { contractId: item.contractId, routeId: option.routeId }), tick)).result;
    assert.deepEqual(accepted.settlement, option.settlement);

    // The v8 contract is delivered and paid as pinned (its policy, its settlement).
    const oldStart = (await startDeliveryCommand(db, auth, req('v8_start', { contractId: oldItem.contractId, truckId: STARTER_TRUCK, driverId: STARTER_DRIVER }), tick)).result;
    await deliverAndClaim('v8', oldStart.deliveryId, oldItem.routeOptions[0].settlement);

    // Start the v9 delivery when its first (motorway) edge has an active clear road: it arrives earlier, money unchanged.
    const first = edge(option.edgeIds[0]);
    let clear = null;
    for (let t = clock.now + 60000; !clear && t < clock.now + 30 * 24 * 3600000; t += 60000) {
      const e = activeEventAt(network.version, first, t, 'road_events_v3');
      if (e?.type === 'clear_road') { clear = e; clock.now = t; }
    }
    assert.ok(clear, `no clear road on ${first.id}`);
    assert.ok(clear.extraMinutes < 0 && clear.extraMinutes >= -Math.floor(first.driveMinutes / 2));
    const started = (await startDeliveryCommand(db, auth, req('v9_start', { contractId: item.contractId, truckId: STARTER_TRUCK, driverId: STARTER_DRIVER }), tick)).result;
    assert.equal(started.routeId, option.routeId);
    assert.equal(Date.parse(started.expectedArrivalAt) - Date.parse(started.startedAt), option.durationMs + clear.extraMinutes * ms);
    const read = await deliveryItem(started.deliveryId);
    const delay = read.plan.delays.find(d => d.eventId === clear.eventId);
    const named = placeKeyForEdge(first.id);
    assert.deepEqual(delay, { eventId: clear.eventId, edgeId: first.id, type: 'clear_road', extraMinutes: clear.extraMinutes, extraMs: clear.extraMinutes * ms,
      appliedAt: new Date(clock.now).toISOString(), ...(named ? { placeKey: named } : {}) });

    // The world summary is the current policy, not the delivery's; events on named edges carry their placeKey.
    const roadEvents = (await readMyRoadEvents(db, auth, { protocolVersion: 1 }, tick)).result;
    assert.equal(roadEvents.eventPolicy, 'road_events_v5');
    const world = activeEvents(network, clock.now, 'road_events_v5');
    assert.deepEqual(roadEvents.events.map(e => e.eventId), world.map(e => e.eventId));
    assert.ok(roadEvents.events.length > 0);
    for (const e of roadEvents.events) assert.equal(e.placeKey, placeKeyForEdge(e.edgeId));

    await deliverAndClaim('v9', started.deliveryId, option.settlement);
  } finally {
    for (const ref of cleanup) await db.recursiveDelete(ref);
    for (const ref of created.reverse()) await ref.delete();
    await db.terminate();
    if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
