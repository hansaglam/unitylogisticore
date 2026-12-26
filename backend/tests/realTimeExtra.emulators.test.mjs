// Görev 8 (ROUTE_CHOICE_CONTRACT "Görev 8 eki", 21 Dec) against the real Firestore emulator: v9 offers read with getMyContracts at a
// time an event is active on one of their routes carry activeEvents [{eventId, extraMs}] with extraMs = extraMinutes × the contract's
// own msPerDriveMinute, the same events as activeEventIds; getMyRoadEvents gives every event extraMs with the new offers' timing.
import test from 'node:test';
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { assertLocalEnvironment } from '../functions/lib/localEnvironment.js';
assertLocalEnvironment(process.env);
const { createLocalFirestore, initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand } = await import('../functions/lib/company.js');
const { initializeCompanyEconomyCommand } = await import('../functions/lib/economy.js');
const { provisionCompanyStarterFleetCommand } = await import('../functions/lib/fleet.js');
const { repinCompanyLogisticsCatalogCommand } = await import('../functions/lib/repinCatalog.js');
const F = await import('../functions/lib/facility.js');
const { generateCompanyContractOffersCommand, DEV_CONTRACT_V4_POOL } = await import('../functions/lib/devContract.js');
const { NEW_OFFER_MS_PER_DRIVE_MINUTE } = await import('../functions/lib/devContractIds.js');
const { readMyContracts } = await import('../functions/lib/contracts.js');
const { readMyRoadEvents } = await import('../functions/lib/deliveries.js');
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { canonicalJson } = await import('../functions/lib/commands.js');
const { trRoadNetwork } = await import('../functions/lib/roadNetworkModel.js');
const { activeEventAt, activeEvents } = await import('../functions/lib/roadEventsModel.js');

const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
const EPOCH = DEV_CONTRACT_V4_POOL.epochDurationMs;
const network = trRoadNetwork(), edge = id => network.edges.find(e => e.id === id);

async function allContracts(db, auth, tick) {
  const items = [];
  for (let after; ;) {
    const page = (await readMyContracts(db, auth, { protocolVersion: 1, ...(after ? { after } : {}) }, tick)).result;
    // A later page may repeat an open job of the first one (CONTRACT_CONTRACT "Açık kayıtlar ilk sayfada").
    items.push(...page.items.filter(x => !items.some(y => y.contractId === x.contractId))); if (!page.nextCursor) return items; after = page.nextCursor;
  }
}

test('Görev 8 on the emulator: route options carry activeEvents with the contract\'s extraMs; road events carry extraMs for new jobs', { timeout: 300000 }, async () => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore(), created = [], cleanup = [];
  try {
    for (const { path, data } of devWorldDocuments()) {
      const ref = db.doc(path), current = (await ref.get()).data();
      if (current === undefined) { await ref.create(data); created.push(ref); }
      else assert.equal(canonicalJson(current, 65536), canonicalJson(data, 65536), path);
    }
    const uid = `g8_${randomUUID().replaceAll('-', '')}`, auth = { uid }, cid = companyIdForUid(uid), root = db.doc(`v2Companies/${cid}`);
    cleanup.push(root, db.doc(`v2Players/${uid}`));
    const clock = { now: Math.floor(Date.now() / EPOCH) * EPOCH + 60000 }, tick = () => clock.now;
    await initializeIdentity(db, auth, { protocolVersion: 1 });
    await createCompanyCommand(db, auth, req('company', { name: 'Real Time Company' }));
    await initializeCompanyEconomyCommand(db, auth, req('economy'));
    await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
    await repinCompanyLogisticsCatalogCommand(db, auth, req('repin'));
    await F.provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);

    clock.now = (Math.floor(clock.now / EPOCH) + 1) * EPOCH + 1000;
    const pool = (await generateCompanyContractOffersCommand(db, auth, req('offers'), tick)).result;
    const offered = (await allContracts(db, auth, tick)).filter(x => pool.contractIds.includes(x.contractId));
    assert.equal(offered.length, 5);
    const ms = new Map();
    for (const x of offered) ms.set(x.contractId, (await root.collection('contracts').doc(x.contractId).get()).data().terms.routeChoice.msPerDriveMinute);

    // Move the clock to a minute at which some option of the pool has an active event (the offers are read, expired or not).
    const policy = 'road_events_v5', options = offered.flatMap(x => x.routeOptions);
    let at = null;
    for (let t = clock.now; !at && t < clock.now + 30 * 24 * 3600000; t += 15 * 60000)
      if (options.some(o => o.edgeIds.some(id => activeEventAt(network.version, edge(id), t, policy)))) at = t;
    assert.ok(at, 'no event on the pool\'s routes within 30 days');
    clock.now = at;

    let withEvents = 0;
    for (const x of (await allContracts(db, auth, tick)).filter(i => pool.contractIds.includes(i.contractId))) {
      assert.equal(ms.get(x.contractId), 800, 'v9 timing');
      for (const o of x.routeOptions) {
        const expected = o.edgeIds.flatMap(id => { const e = activeEventAt(network.version, edge(id), at, policy); return e ? [e] : []; });
        assert.deepEqual(o.activeEventIds, expected.map(e => e.eventId));
        assert.deepEqual(o.activeEvents, expected.map(e => ({ eventId: e.eventId, extraMs: e.extraMinutes * ms.get(x.contractId) })));
        withEvents += o.activeEvents.length;
      }
    }
    assert.ok(withEvents > 0);

    // The world summary: every event's extraMs uses the new offers' timing.
    const roadEvents = (await readMyRoadEvents(db, auth, { protocolVersion: 1 }, tick)).result;
    const world = activeEvents(network, at, policy);
    assert.deepEqual(roadEvents.events.map(e => e.eventId), world.map(e => e.eventId));
    assert.ok(roadEvents.events.length > 0);
    for (const e of roadEvents.events) assert.equal(e.extraMs, e.extraMinutes * NEW_OFFER_MS_PER_DRIVE_MINUTE);
  } finally {
    for (const ref of cleanup) await db.recursiveDelete(ref);
    for (const ref of created.reverse()) await ref.delete();
    await db.terminate();
    if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
