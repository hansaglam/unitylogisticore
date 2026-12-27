// ROAD_MOMENTS_CONTRACT road_moments_v2 against the real Firestore/Auth/Functions emulators (run by npm run test:emulators): a due moment is
// written at the start of a delivery on the current catalog, opens at its server time, is answered once even when two taps with two keys
// arrive together, moves the arrival by exactly its time, pays exactly what the read said, and the delivery is claimed at the new arrival.
import test from 'node:test';
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { assertLocalEnvironment, LOCAL_PROJECT } from '../functions/lib/localEnvironment.js';
assertLocalEnvironment(process.env);
const { createLocalFirestore, initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand } = await import('../functions/lib/company.js');
const { initializeCompanyEconomyCommand, readMyEconomyState } = await import('../functions/lib/economy.js');
const { provisionCompanyStarterFleetCommand } = await import('../functions/lib/fleet.js');
const { repinCompanyLogisticsCatalogCommand } = await import('../functions/lib/repinCatalog.js');
const { provisionCompanyStarterFacilityCommand } = await import('../functions/lib/facility.js');
const { generateCompanyContractOffersCommand, DEV_CONTRACT_V4_POOL } = await import('../functions/lib/devContract.js');
const { acceptContractCommand } = await import('../functions/lib/contracts.js');
const DV = await import('../functions/lib/deliveries.js');
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { canonicalJson } = await import('../functions/lib/commands.js');
const { paceDocument } = await import('../functions/lib/roadMomentsModel.js');

const EPOCH = DEV_CONTRACT_V4_POOL.epochDurationMs, req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
test('road moments on the emulators', { timeout: 300000 }, async () => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore(), created = [], cleanup = [];
  try {
    // Over HTTP nobody answers without signing in.
    const r = await fetch(`http://127.0.0.1:5001/${LOCAL_PROJECT}/us-central1/resolveRoadMoment`, { method: 'POST', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ data: req('k', { deliveryId: 'd', choiceId: 'help' }) }), signal: AbortSignal.timeout(20000) });
    assert.equal(r.status, 401);
    for (const { path, data } of devWorldDocuments()) {
      const ref = db.doc(path), current = (await ref.get()).data();
      if (current === undefined) { await ref.create(data); created.push(ref); } else assert.equal(canonicalJson(current, 65536), canonicalJson(data, 65536), path);
    }
    const uid = `rm_${randomUUID().replaceAll('-', '')}`, auth = { uid }, cid = companyIdForUid(uid), root = db.doc(`v2Companies/${cid}`);
    cleanup.push(root, db.doc(`v2Players/${uid}`));
    const clock = { now: Math.floor(Date.now() / EPOCH) * EPOCH + 60000 }, tick = () => clock.now;
    await initializeIdentity(db, auth, { protocolVersion: 1 });
    await createCompanyCommand(db, auth, req('company', { name: 'Road Moment Co' }));
    await initializeCompanyEconomyCommand(db, auth, req('economy')); await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
    await repinCompanyLogisticsCatalogCommand(db, auth, req('repin')); await provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);
    const item = async id => (await DV.readMyDeliveries(db, auth, { protocolVersion: 1 }, tick)).result.items.find(x => x.deliveryId === id);
    const balance = async () => Number((await readMyEconomyState(db, auth, { protocolVersion: 1 })).result.balance);
    let started = null;
    for (let i = 0; i < 30 && !started; i++) {
      clock.now = (Math.floor(clock.now / EPOCH) + 1) * EPOCH + 1000;
      const pool = (await generateCompanyContractOffersCommand(db, auth, req(`offers_${i}`), tick)).result;
      for (const id of pool.contractIds) {
        const t = (await root.collection('contracts').doc(id).get()).data().terms, o = t.routeChoice.options[0];
        if (t.coldChain || o.edgeIds.length < 4 || o.durationMs < 240000) continue;
        await acceptContractCommand(db, auth, req('accept', { contractId: id }), tick);
        await root.collection('roadMoments').doc('pace').set(paceDocument({ dayKey: '2026-01-01', today: 0, sinceLast: 5, recent: ['convoy'] }));
        const asset = kind => t.candidateAssets.find(a => a.kind === kind)?.assetId;
        started = (await DV.startDeliveryCommand(db, auth, req('start', { contractId: id, truckId: asset('truck'), driverId: asset('driver'), ...(asset('trailer') ? { trailerId: asset('trailer') } : {}) }), tick)).result;
        break;
      }
    }
    assert.ok(started, 'no long dry offer');
    const waiting = (await item(started.deliveryId)).roadMoment;
    // §5a: every answer of all players in five count documents.
    const crowd = [0, 1, 2, 3, 4].map(i => db.doc(`v2RoadMomentCrowd/road_moments_v2_${waiting.type}_${i}`));
    const counts = async () => (await Promise.all(crowd.map(r => r.get()))).reduce((sum, d) => { for (const [k, n] of Object.entries(d.data()?.counts ?? {})) sum[k] = (sum[k] ?? 0) + n; return sum; }, {});
    const countedBefore = await counts(); if (Object.keys(countedBefore).length === 0) cleanup.push(...crowd);
    assert.ok(waiting && Date.parse(waiting.opensAt) > clock.now);
    clock.now = Date.parse(waiting.opensAt) + 1000;
    const before = await item(started.deliveryId), choice = before.roadMoment.choices[0], money = await balance();
    const both = await Promise.allSettled(['a', 'b'].map(k => DV.resolveRoadMomentCommand(db, auth, req(`answer_${k}`, { deliveryId: started.deliveryId, choiceId: choice.choiceId }), tick)));
    const won = both.filter(x => x.status === 'fulfilled'), lost = both.filter(x => x.status === 'rejected');
    assert.equal(won.length, 1); assert.equal(lost[0].reason.details.code, 'MOMENT_ALREADY_RESOLVED');
    const answer = won[0].value.result;
    assert.deepEqual(await counts(), { ...countedBefore, [choice.choiceId]: (countedBefore[choice.choiceId] ?? 0) + 1 }, 'two taps, one answer counted');
    const total = Object.values(await counts()).reduce((a, b) => a + b, 0);
    assert.equal(Object.hasOwn(answer, 'crowd'), total >= 50); if (answer.crowd) assert.equal(answer.crowd.reduce((a, c) => a + c.pct, 0), 100);
    const bad = answer.lucky === false, minor = bad ? choice.otherwiseMinor : choice.rewardMinor;
    assert.equal(await balance(), money + Number(minor)); assert.equal(answer.rewardMinor, minor);
    assert.equal(Date.parse(answer.expectedArrivalAt), Date.parse(before.expectedArrivalAt) + (bad ? choice.otherwiseMs : choice.extraMs));
    const after = await item(started.deliveryId);
    assert.equal(after.expectedArrivalAt, answer.expectedArrivalAt); assert.equal(after.roadMoment.answer.choiceId, choice.choiceId);
    for (;;) { const d = await item(started.deliveryId); if (d.arrivalReady) break; clock.now = Math.max(clock.now + 1, Date.parse(d.expectedArrivalAt)); }
    assert.equal((await DV.claimDeliveryRewardCommand(db, auth, req('claim', { deliveryId: started.deliveryId }), tick)).result.status, 'completed');
    assert.equal((await item(started.deliveryId)).roadMoment.answer.rewardMinor, minor);
  } finally {
    for (const ref of cleanup) await db.recursiveDelete(ref);
    for (const ref of created.reverse()) await ref.delete();
    await db.terminate();
    if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
