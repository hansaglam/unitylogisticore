// İ10 upcomingEvent (ROUTE_CHOICE_CONTRACT "İ10 eki") against the real Firestore emulator: an active v9 delivery whose route has an
// event on a motorway edge it has not entered yet shows upcomingEvent (enterInMs > 0, reroutesLeft 2, the preview delta). A reroute
// option that avoids that edge (from plan.rerouteOptions, the strip's list) is taken with rerouteDelivery: arrival and settlement are
// exactly the preview's. At the reroute limit plan.rerouteOptions is empty. Completed deliveries carry no upcomingEvent; a v8
// delivery with no event ahead keeps its DTO shape (no new field).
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
const { startDeliveryCommand, claimDeliveryRewardCommand, readMyDeliveries, rerouteDeliveryCommand } = await import('../functions/lib/deliveries.js');
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { canonicalJson } = await import('../functions/lib/commands.js');
const { trRoadNetwork } = await import('../functions/lib/roadNetworkModel.js');
const { currentRoute, firstLeg, schedule, upcomingEventDto } = await import('../functions/lib/routePlanModel.js');
const { placeKeyForEdge } = await import('../functions/lib/roadPlaceNames.js');

const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
const EPOCH = DEV_CONTRACT_V4_POOL.epochDurationMs;
const network = trRoadNetwork(), edge = id => network.edges.find(e => e.id === id);
const PLAN_KEYS = ['policy', 'rerouteCount', 'maxReroutes', 'passedNodeIndex', 'nodeTimes', 'delays', 'eventsAhead', 'rerouteOptions'];

/** Pure preview of what the server will show `now` for a delivery of `choice`/`routeId` started at `startedAt`. */
function preview(choice, routeId, startedAt, now) {
  const route = currentRoute(choice, firstLeg(routeId, startedAt), network);
  const known = schedule(network, route.nodeIds, route.edgeIds, route.legs, choice.msPerDriveMinute, now, choice.eventPolicy);
  return upcomingEventDto(network, route, known, now, choice.msPerDriveMinute, choice.maxReroutes, choice.eventPolicy);
}

test('İ10 upcomingEvent on the emulator: event ahead, reroute preview = result, limit, completed and v8 shapes', { timeout: 300000 }, async () => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore(), created = [], cleanup = [];
  try {
    for (const { path, data } of devWorldDocuments()) {
      const ref = db.doc(path), current = (await ref.get()).data();
      if (current === undefined) { await ref.create(data); created.push(ref); }
      else assert.equal(canonicalJson(current, 65536), canonicalJson(data, 65536), path);
    }
    const uid = `upc_${randomUUID().replaceAll('-', '')}`, auth = { uid }, cid = companyIdForUid(uid), root = db.doc(`v2Companies/${cid}`);
    cleanup.push(root, db.doc(`v2Players/${uid}`));
    const clock = { now: Math.floor(Date.now() / EPOCH) * EPOCH + 60000 }, tick = () => clock.now;
    await initializeIdentity(db, auth, { protocolVersion: 1 });
    await createCompanyCommand(db, auth, req('company', { name: 'Upcoming Event Co' }));
    await initializeCompanyEconomyCommand(db, auth, req('economy'));
    await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
    await repinCompanyLogisticsCatalogCommand(db, auth, req('repin'));
    await F.provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);
    const item = async id => (await readMyDeliveries(db, auth, { protocolVersion: 1 }, tick)).result.items.find(x => x.deliveryId === id);
    const terms = async id => (await root.collection('contracts').doc(id).get()).data().terms;
    const finish = async (key, deliveryId) => {
      for (;;) { const d = await item(deliveryId); if (d.arrivalReady) break; clock.now = Math.max(clock.now + 1, Date.parse(d.expectedArrivalAt)); }
      return (await claimDeliveryRewardCommand(db, auth, req(`${key}_claim`, { deliveryId }), tick)).result;
    };

    // A v9 offer with an alternative route, accepted on its first (shortest) route, and a start time when, one second later, an
    // event is active on an edge of that route the truck has not entered and that an alternative route avoids. Searched purely
    // from the pinned terms (the server shows the same values); the offer is accepted while its pool is open.
    let picked = null, start = null;
    for (let i = 0; i < 24 && !picked; i++) { // random pools: six were sometimes not enough
      clock.now = (Math.floor(clock.now / EPOCH) + 1) * EPOCH + 1000;
      const pool = (await generateCompanyContractOffersCommand(db, auth, req(`offers_${i}`), tick)).result;
      for (const id of pool.contractIds) {
        const t = await terms(id), [o, ...others] = t.routeChoice.options;
        assert.equal(t.configVersion, 'lc_dev_contract_v12');
        if (!others.length) continue;
        for (let s0 = clock.now; s0 < clock.now + 20 * 24 * 3600000; s0 += 10 * 60000) {
          const p = preview(t.routeChoice, o.routeId, s0, s0 + 1000);
          if (p && others.some(x => !x.edgeIds.includes(p.edgeId))) { start = s0; break; }
        }
        if (start) { picked = { id, t, o }; break; }
      }
    }
    assert.ok(picked, 'no v9 offer with an avoidable event ahead');
    await acceptContractCommand(db, auth, req('accept', { contractId: picked.id }), tick);
    const choice = picked.t.routeChoice;
    clock.now = start;
    const started = (await startDeliveryCommand(db, auth, req('start', { contractId: picked.id, truckId: STARTER_TRUCK, driverId: STARTER_DRIVER }), tick)).result;
    clock.now = start + 1000;
    const r1 = await item(started.deliveryId), ue = r1.upcomingEvent, expected = preview(choice, picked.o.routeId, start, clock.now);
    assert.ok(ue, 'no upcomingEvent'); assert.deepEqual(ue, expected);
    assert.ok(ue.enterInMs > 0); assert.equal(ue.reroutesLeft, 2);
    const index = picked.o.edgeIds.indexOf(ue.edgeId); // not rerouted yet: the accepted option's edges
    assert.equal(ue.enterInMs, Date.parse(r1.plan.nodeTimes[index]) - clock.now);
    if (placeKeyForEdge(ue.edgeId)) assert.equal(ue.placeKey, placeKeyForEdge(ue.edgeId)); else assert.ok(!Object.hasOwn(ue, 'placeKey'));

    // The strip's "change route" list: options that avoid the event edge. Taking one gives exactly the previewed arrival and settlement.
    const avoid = r1.plan.rerouteOptions.filter(o => !o.edgeIds.includes(ue.edgeId));
    assert.ok(avoid.length > 0, `no option avoids ${ue.edgeId}: ${r1.plan.rerouteOptions.map(o => o.routeId)}`);
    const pickOption = avoid[0];
    const rerouted = (await rerouteDeliveryCommand(db, auth, req('reroute_1', { deliveryId: started.deliveryId, routeId: pickOption.routeId }), tick)).result;
    assert.equal(rerouted.expectedArrivalAt, pickOption.expectedArrivalAt);
    assert.deepEqual(rerouted.settlement, pickOption.settlement);
    const r2 = await item(started.deliveryId);
    assert.equal(r2.expectedArrivalAt, pickOption.expectedArrivalAt); assert.deepEqual(r2.settlement, pickOption.settlement);
    assert.equal(r2.plan.rerouteCount, 1);
    assert.notEqual(r2.upcomingEvent?.edgeId, ue.edgeId, 'the avoided edge is no longer ahead');
    if (r2.upcomingEvent) assert.equal(r2.upcomingEvent.reroutesLeft, 1);

    // Second reroute uses the limit: no options any more, and an event ahead would show reroutesLeft 0.
    clock.now += 1000;
    const r2b = await item(started.deliveryId);
    assert.ok(r2b.plan.rerouteOptions.length > 0);
    await rerouteDeliveryCommand(db, auth, req('reroute_2', { deliveryId: started.deliveryId, routeId: r2b.plan.rerouteOptions[0].routeId }), tick);
    const r3 = await item(started.deliveryId);
    assert.equal(r3.plan.rerouteCount, 2); assert.deepEqual(r3.plan.rerouteOptions, []);
    if (r3.upcomingEvent) assert.equal(r3.upcomingEvent.reroutesLeft, 0);

    // Completed: no upcomingEvent.
    const claimed = await finish('v9', started.deliveryId);
    assert.deepEqual(claimed.settlement, r3.settlement);
    const done = await item(started.deliveryId);
    assert.equal(done.status, 'completed'); assert.ok(!Object.hasOwn(done, 'upcomingEvent'));

    // A v8 delivery read when no event is ahead: no upcomingEvent, the item and plan keep their shape.
    clock.now = (Math.floor(clock.now / EPOCH) + 1) * EPOCH + 1000;
    const assets = [{ assetId: STARTER_DRIVER, kind: 'driver' }, { assetId: STARTER_TRUCK, kind: 'truck' }];
    const v8 = (await generateContractOffers(db, auth, req('v8_offers'), { configVersion: 'lc_dev_contract_v8', epoch: Math.floor(clock.now / EPOCH), assets }, tick)).result;
    const t8 = await terms(v8.contractIds[0]), o8 = t8.routeChoice.options[0];
    assert.equal(t8.routeChoice.eventPolicy, 'road_events_v2');
    await acceptContractCommand(db, auth, req('v8_accept', { contractId: v8.contractIds[0] }), tick);
    let quiet = null;
    for (let t = clock.now; !quiet && t < clock.now + 30 * 24 * 3600000; t += 60000) if (!preview(t8.routeChoice, o8.routeId, t, t + 1000)) quiet = t;
    assert.ok(quiet);
    clock.now = quiet;
    const s8 = (await startDeliveryCommand(db, auth, req('v8_start', { contractId: v8.contractIds[0], truckId: STARTER_TRUCK, driverId: STARTER_DRIVER }), tick)).result;
    clock.now = quiet + 1000;
    const r8 = await item(s8.deliveryId);
    assert.ok(!Object.hasOwn(r8, 'upcomingEvent'));
    const plain = o => Object.keys(o).filter(k => k !== 'upcomingEvent' && k !== 'roadMoment'); // a road moment may come on any delivery (26 Dec)
    assert.deepEqual(plain(r8), plain(done), 'same item shape as before İ10');
    assert.deepEqual(Object.keys(r8.plan), PLAN_KEYS);
    await finish('v8', s8.deliveryId);
  } finally {
    for (const ref of cleanup) await db.recursiveDelete(ref);
    for (const ref of created.reverse()) await ref.delete();
    await db.terminate();
    if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
