// İ3 route choice against the real Firestore emulator (ROUTE_CHOICE_CONTRACT): lc_dev_contract_v3 offers with 2–3 routes, accept
// with the default and with each routeId (foreign and malformed ids refused), a start pinned on an event so the road event extends
// the drive, getMyRoadEvents, a delivery rerouted twice then refused at the limit, and claims paid from the chosen/rerouted costs.
// İ6: the dev generator moved to lc_dev_contract_v4; this İ3 flow generates its v3 pool explicitly (old catalogs keep working).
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
const { generateContractOffers, acceptContractCommand, readMyContracts } = await import('../functions/lib/contracts.js');
const { startDeliveryCommand, claimDeliveryRewardCommand, readMyDeliveries, rerouteDeliveryCommand, readMyRoadEvents } = await import('../functions/lib/deliveries.js');
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { canonicalJson } = await import('../functions/lib/commands.js');
const { trRoadNetwork } = await import('../functions/lib/roadNetworkModel.js');
const { activeEventAt, activeEvents } = await import('../functions/lib/roadEventsModel.js');

const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
const code = c => e => e.details?.code === c || e.message === c;
const network = trRoadNetwork(), edge = id => network.edges.find(e => e.id === id);
const plate = id => network.cities.find(c => c.id === id).plate;

test('İ3 route choice on the emulator: options, accept per routeId, an event extends a delivery, road events, reroutes, claims', { timeout: 300000 }, async () => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore(), created = [], cleanup = [];
  try {
    for (const { path, data } of devWorldDocuments()) {
      const ref = db.doc(path), current = (await ref.get()).data();
      if (current === undefined) { await ref.create(data); created.push(ref); }
      else assert.equal(canonicalJson(current, 65536), canonicalJson(data, 65536), path);
    }
    const uid = `route_${randomUUID().replaceAll('-', '')}`, auth = { uid }, cid = companyIdForUid(uid), root = db.doc(`v2Companies/${cid}`);
    cleanup.push(root, db.doc(`v2Players/${uid}`));
    const H = 3600000, clock = { now: Math.floor(Date.now() / H) * H + 60000 }, tick = () => clock.now;
    await initializeIdentity(db, auth, { protocolVersion: 1 });
    await createCompanyCommand(db, auth, req('company', { name: 'Route Choice Company' }));
    await initializeCompanyEconomyCommand(db, auth, req('economy'));
    await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
    await repinCompanyLogisticsCatalogCommand(db, auth, req('repin'));
    await F.provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);
    const deliveries = async () => (await readMyDeliveries(db, auth, { protocolVersion: 1 }, tick)).result.items;
    const finance = async () => Number((await root.collection('state').doc('finance').get()).data().balance);
    const xpNow = async () => Number((await root.collection('state').doc('progression').get()).data().xp);
    /** Advance the server clock to the delivery's true arrival (events met on the way can move it). */
    const arrive = async deliveryId => {
      for (;;) {
        const item = (await deliveries()).find(d => d.deliveryId === deliveryId);
        if (item.arrivalReady) return item;
        clock.now = Math.max(clock.now + 1, Date.parse(item.expectedArrivalAt));
      }
    };

    // Offers: lc_dev_contract_v3, every one with 2–3 distinct routes; the read lists them with their own costs.
    const offers = (await generateContractOffers(db, auth, req('offers'), { configVersion: 'lc_dev_contract_v3', epoch: Math.floor(clock.now / H),
      assets: [{ assetId: STARTER_TRUCK, kind: 'truck' }, { assetId: STARTER_DRIVER, kind: 'driver' }] }, tick)).result;
    const listed = (await readMyContracts(db, auth, { protocolVersion: 1 }, tick)).result.items;
    assert.equal(listed.length, 5);
    for (const item of listed) {
      assert.equal(item.configVersion, 'lc_dev_contract_v3'); assert.equal(item.selectedRouteId, null);
      assert.ok(item.routeOptions.length >= 2 && item.routeOptions.length <= 3);
      assert.equal(item.routeOptions[0].routeId, item.routeId); assert.equal(item.routeOptions[0].kind, 'shortest');
      assert.equal(new Set(item.routeOptions.map(o => o.edgeIds.join(','))).size, item.routeOptions.length);
      for (const o of item.routeOptions) {
        assert.equal(o.settlement.grossReward, item.reward); assert.ok(Array.isArray(o.activeEventIds));
        assert.match(o.routeId, new RegExp(`^rt-${plate(item.originCityId)}-${plate(item.destinationCityId)}-${o.kind}$`));
      }
      assert.deepEqual(item.routeOptions[0].settlement, item.settlement);
    }
    const byId = id => listed.find(i => i.contractId === id);
    const [c0, c1, c2] = offers.contractIds.map(byId);

    // Accept: default (shortest), an alternative, a foreign route (refused) and a malformed id (refused), then c2's last option.
    const a0 = (await acceptContractCommand(db, auth, req('accept0', { contractId: c0.contractId }), tick)).result;
    assert.equal(a0.routeId, c0.routeId); assert.deepEqual(a0.settlement, c0.settlement);
    const alt = c1.routeOptions[1];
    const a1 = (await acceptContractCommand(db, auth, req('accept1', { contractId: c1.contractId, routeId: alt.routeId }), tick)).result;
    assert.equal(a1.routeId, alt.routeId); assert.deepEqual(a1.settlement, alt.settlement);
    const foreign = `rt-${plate(c2.destinationCityId)}-${plate(c2.originCityId)}-shortest`;
    await assert.rejects(acceptContractCommand(db, auth, req('accept2_foreign', { contractId: c2.contractId, routeId: foreign }), tick), code('ROUTE_NOT_AVAILABLE'));
    await assert.rejects(acceptContractCommand(db, auth, req('accept2_bad', { contractId: c2.contractId, routeId: 'rt-06-34-scenic' }), tick), code('INVALID_ARGUMENT'));
    const last = c2.routeOptions.at(-1);
    await acceptContractCommand(db, auth, req('accept2', { contractId: c2.contractId, routeId: last.routeId }), tick);
    const doc = async id => (await root.collection('contracts').doc(id).get()).data();
    assert.equal((await doc(c0.contractId)).selectedRouteId, c0.routeId);
    assert.equal((await doc(c1.contractId)).selectedRouteId, alt.routeId);
    assert.equal((await doc(c2.contractId)).selectedRouteId, last.routeId);
    const relisted = (await readMyContracts(db, auth, { protocolVersion: 1 }, tick)).result.items;
    assert.equal(relisted.find(i => i.contractId === c1.contractId).selectedRouteId, alt.routeId);

    // A road event extends a delivery: start c1 at a server time when its route's first edge has an active event.
    const first = edge(alt.edgeIds[0]);
    let event = null;
    for (let t = clock.now; !event; t += 60000) { event = activeEventAt(network.version, first, t); if (event) clock.now = t; }
    const s1 = (await startDeliveryCommand(db, auth, req('start1', { contractId: c1.contractId, truckId: STARTER_TRUCK, driverId: STARTER_DRIVER }), tick)).result;
    assert.equal(s1.routeId, alt.routeId);
    assert.equal(Date.parse(s1.expectedArrivalAt) - Date.parse(s1.startedAt), alt.durationMs + event.extraMinutes * 600);
    const d1 = (await root.collection('deliveries').doc(s1.deliveryId).get()).data();
    assert.deepEqual(d1.plan, { policy: 'route_plan_v1', legs: [{ routeId: alt.routeId, fromNodeIndex: 0, startedAtMs: clock.now }] });
    assert.equal(d1.routeId, alt.routeId); assert.equal(d1.settlement.tollCost, Number(alt.settlement.tollCost));
    const read1 = (await deliveries()).find(d => d.deliveryId === s1.deliveryId);
    assert.equal(read1.routing.routeId, alt.routeId); assert.equal(read1.routing.kind, alt.kind); assert.deepEqual(read1.routing.edgeIds, alt.edgeIds);
    assert.deepEqual(read1.plan.delays.map(d => [d.eventId, d.edgeId, d.extraMs]), [[event.eventId, first.id, event.extraMinutes * 600]]);
    assert.equal(Date.parse(read1.plan.nodeTimes[1]) - clock.now, (first.driveMinutes + event.extraMinutes) * 600);
    assert.equal(read1.plan.passedNodeIndex, 0); assert.ok(read1.plan.eventsAhead.includes(event.eventId));
    // getMyRoadEvents: the world summary is the current policy (25 Dec: road_events_v4); this v3 delivery still meets its pinned
    // road_events_v1 event on its remaining route.
    const roadEvents = (await readMyRoadEvents(db, auth, { protocolVersion: 1 }, tick)).result;
    assert.equal(roadEvents.networkVersion, 'lc_tr_roads_v1'); assert.equal(roadEvents.eventPolicy, 'road_events_v4');
    assert.deepEqual(roadEvents.events.map(e => e.eventId), activeEvents(network, clock.now, 'road_events_v4').map(e => e.eventId));
    assert.deepEqual(roadEvents.onMyRoutes.find(e => e.eventId === event.eventId), { eventId: event.eventId, deliveryIds: [s1.deliveryId] });
    await assert.rejects(readMyRoadEvents(db, auth, { protocolVersion: 1, extra: 1 }, tick));
    // Claim at the true arrival: paid from the chosen route's costs and XP.
    const before1 = await finance(), xp1 = await xpNow();
    clock.now = Date.parse(s1.expectedArrivalAt) - 1;
    await assert.rejects(claimDeliveryRewardCommand(db, auth, req('claim1_early', { deliveryId: s1.deliveryId }), tick), code('DELIVERY_NOT_ARRIVED'));
    const ready1 = await arrive(s1.deliveryId);
    const claimed1 = (await claimDeliveryRewardCommand(db, auth, req('claim1', { deliveryId: s1.deliveryId }), tick)).result;
    assert.deepEqual(claimed1.settlement, alt.settlement); assert.deepEqual(ready1.settlement, alt.settlement);
    assert.equal(await finance(), before1 + Number(alt.settlement.netReward));
    assert.equal(await xpNow(), xp1 + alt.xp);

    // Reroutes: start c0 on the shortest route, switch twice from the origin (still the last passed node), the third is refused.
    clock.now += 1000;
    const s0 = (await startDeliveryCommand(db, auth, req('start0', { contractId: c0.contractId, truckId: STARTER_TRUCK, driverId: STARTER_DRIVER }), tick)).result;
    assert.equal(s0.routeId, c0.routeId);
    await assert.rejects(rerouteDeliveryCommand(db, auth, req('reroute_same_ms', { deliveryId: s0.deliveryId, routeId: c0.routeOptions[1].routeId }), tick),
      code('ROUTE_NOT_AVAILABLE')); // nothing driven yet in this leg
    clock.now += 2000;
    const options0 = (await deliveries()).find(d => d.deliveryId === s0.deliveryId).plan.rerouteOptions;
    assert.ok(options0.length >= 1); assert.ok(options0.every(o => o.fromNodeId === c0.originCityId));
    assert.ok(!options0.some(o => o.routeId === c0.routeId)); // the current route is never offered
    const pick = options0[0];
    await assert.rejects(rerouteDeliveryCommand(db, auth, req('reroute_bad', { deliveryId: s0.deliveryId, routeId: 'rt-06-34' }), tick), code('INVALID_ARGUMENT'));
    await assert.rejects(rerouteDeliveryCommand(db, auth, req('reroute_stale', { deliveryId: s0.deliveryId, routeId: `rt-${plate(c0.destinationCityId)}-${plate(c0.destinationCityId)}-shortest` }), tick),
      code('ROUTE_NOT_AVAILABLE'));
    await assert.rejects(rerouteDeliveryCommand(db, auth, req('reroute_same', { deliveryId: s0.deliveryId, routeId: c0.routeId }), tick), code('ROUTE_NOT_AVAILABLE'));
    const r1 = (await rerouteDeliveryCommand(db, auth, req('reroute1', { deliveryId: s0.deliveryId, routeId: pick.routeId }), tick)).result;
    assert.equal(r1.routeId, pick.routeId); assert.equal(r1.kind, pick.kind); assert.equal(r1.rerouteCount, 1); assert.equal(r1.maxReroutes, 2);
    assert.deepEqual(r1.settlement, pick.settlement); assert.equal(r1.expectedArrivalAt, pick.expectedArrivalAt);
    assert.deepEqual((await rerouteDeliveryCommand(db, auth, req('reroute1', { deliveryId: s0.deliveryId, routeId: pick.routeId }), tick)).result, r1); // replay
    const d0 = (await root.collection('deliveries').doc(s0.deliveryId).get()).data();
    assert.equal(d0.plan.legs.length, 2); assert.equal(d0.routeId, pick.routeId); assert.equal(d0.expectedArrivalAt.toMillis(), Date.parse(r1.expectedArrivalAt));
    const read0 = (await deliveries()).find(d => d.deliveryId === s0.deliveryId);
    assert.equal(read0.routing.routeId, pick.routeId); assert.deepEqual(read0.routing.edgeIds, pick.edgeIds); assert.equal(read0.plan.rerouteCount, 1);
    clock.now += 1000;
    const r2 = (await rerouteDeliveryCommand(db, auth, req('reroute2', { deliveryId: s0.deliveryId, routeId: c0.routeId }), tick)).result; // back to the shortest
    assert.equal(r2.rerouteCount, 2); assert.deepEqual(r2.settlement, c0.settlement);
    clock.now += 1000;
    assert.deepEqual((await deliveries()).find(d => d.deliveryId === s0.deliveryId).plan.rerouteOptions, []);
    await assert.rejects(rerouteDeliveryCommand(db, auth, req('reroute3', { deliveryId: s0.deliveryId, routeId: pick.routeId }), tick), code('REROUTE_LIMIT_REACHED'));
    const before0 = await finance();
    await arrive(s0.deliveryId);
    const claimed0 = (await claimDeliveryRewardCommand(db, auth, req('claim0', { deliveryId: s0.deliveryId }), tick)).result;
    assert.deepEqual(claimed0.settlement, c0.settlement);
    assert.equal(await finance(), before0 + Number(c0.settlement.netReward));
    await assert.rejects(rerouteDeliveryCommand(db, auth, req('reroute_done', { deliveryId: s0.deliveryId, routeId: pick.routeId }), tick), code('DELIVERY_STATE_INVALID'));

    // The start can override the accepted choice (the vehicle has not left yet): c2 accepted on its last option, started on the shortest.
    clock.now += 1000;
    const s2 = (await startDeliveryCommand(db, auth, req('start2', { contractId: c2.contractId, truckId: STARTER_TRUCK, driverId: STARTER_DRIVER, routeId: c2.routeId }), tick)).result;
    assert.equal(s2.routeId, c2.routeId);
    assert.equal((await root.collection('deliveries').doc(s2.deliveryId).get()).data().plan.legs[0].routeId, c2.routeId);
    // A tampered plan (another option) fails closed on read.
    const ref2 = root.collection('deliveries').doc(s2.deliveryId), saved = (await ref2.get()).data();
    await ref2.update({ 'plan.legs': [{ ...saved.plan.legs[0], routeId: last.routeId }] });
    await assert.rejects(deliveries(), code('FAILED_PRECONDITION'));
    await ref2.set(saved);
    assert.equal((await deliveries()).find(d => d.deliveryId === s2.deliveryId).routeId, c2.routeId);
  } finally {
    for (const ref of cleanup) await db.recursiveDelete(ref);
    for (const ref of created.reverse()) await ref.delete();
    await db.terminate();
    if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
