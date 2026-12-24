// Facility v3.1 (lc_dev_facility_v4 geometry), offline earnings and staff against the real Firestore/Auth/Functions emulators (run by npm run test:emulators).
// Catalog versions are random per run, so nothing collides with the seeded lc_dev_* documents or other test files.
import test from 'node:test';
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { assertLocalEnvironment, LOCAL_PROJECT } from '../functions/lib/localEnvironment.js';
assertLocalEnvironment(process.env);
const { createLocalFirestore, initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand, readFoundation } = await import('../functions/lib/company.js');
const { runEconomyCommand, operationId } = await import('../functions/lib/economy.js');
const { validateConfig } = await import('../functions/lib/economyModel.js');
const { validateFacilityCatalog } = await import('../functions/lib/facilityModel.js');
const { validateStaffCatalog, staffIdFor } = await import('../functions/lib/staffModel.js');
const { devFacilityCatalogDocument, devOfflineRulesDocument } = await import('../functions/lib/devFacilityCatalog.js');
const { devStaffCatalogDocument } = await import('../functions/lib/devStaffCatalog.js');
const F = await import('../functions/lib/facility.js');
const O = await import('../functions/lib/offlineEarnings.js');
const S = await import('../functions/lib/staff.js');
const { readCityState } = await import('../functions/lib/cities.js');
const { freeNeighbourCityIds } = await import('../functions/lib/cityUnlockModel.js');
const { trRoadNetwork } = await import('../functions/lib/roadNetworkModel.js');
const { Timestamp } = await import('firebase-admin/firestore');

const H = 3600000;
const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
const code = c => e => { assert.equal(e?.details?.code, c, `${e?.details?.code ?? e} !== ${c}`); return true; };
async function post(url, data, token) {
  const r = await fetch(url, { method: 'POST', redirect: 'error', headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: `Bearer ${token}` } : {}) },
    body: JSON.stringify(data), signal: AbortSignal.timeout(20000) });
  return { status: r.status, body: await r.json() };
}
const endpoint = name => `http://127.0.0.1:5001/${LOCAL_PROJECT}/us-central1/${name}`;

test('facility v3.1, offline earnings and staff on the emulators', { timeout: 300000 }, async t => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore(), catalogs = [];
  let token, uid, cid;
  try {
    const signed = await post('http://127.0.0.1:9099/identitytoolkit.googleapis.com/v1/accounts:signUp?key=synthetic-key', { returnSecureToken: true });
    assert.equal(signed.status, 200);
    uid = signed.body.localId; token = signed.body.idToken; cid = companyIdForUid(uid);
    const auth = { uid }, root = `v2Companies/${cid}`, suffix = randomUUID().slice(0, 8);
    const V = { economy: `synthetic_fac_eco_${suffix}`, facility: `synthetic_fac_${suffix}`, staff: `synthetic_staff_${suffix}`, rules: `synthetic_offline_${suffix}` };
    // Economy: level 10 from the start so every build/hire tier is unlocked; 1,000,000 LGC.
    const economyDoc = { schemaVersion: 1, version: V.economy, approval: 'synthetic_emulator_only', currency: 'LGC', scale: 2,
      maxBalance: 100000000000, startingBalance: 100000000, maxXp: 1000000, initialXp: 4600,
      thresholds: [0, 100, 250, 500, 850, 1300, 1900, 2600, 3500, 4600], rulesVersion: 'synthetic_v1' };
    const economy = validateConfig(economyDoc, V.economy);
    const facilityDoc = { ...devFacilityCatalogDocument(economy), version: V.facility };
    const facility = validateFacilityCatalog(facilityDoc, V.facility, economy);
    const staffDoc = { ...devStaffCatalogDocument(economy, facility), version: V.staff };
    const staff = validateStaffCatalog(staffDoc, V.staff, economy, facility);
    const rulesDoc = { ...devOfflineRulesDocument(economy, facility, staff), version: V.rules };
    for (const [path, data] of [[`v2WorldConfig/${V.economy}`, economyDoc], [`v2FacilityCatalog/${V.facility}`, facilityDoc],
      [`v2StaffCatalog/${V.staff}`, staffDoc], [`v2OfflineEarningsRules/${V.rules}`, rulesDoc]]) {
      catalogs.push(db.doc(path)); await db.doc(path).set(data);
    }
    await initializeIdentity(db, auth, { protocolVersion: 1 });
    await createCompanyCommand(db, auth, req('create', { name: 'Synthetic Facility' }));
    await runEconomyCommand(db, auth, req('init'), { kind: 'initialize', id: V.economy });
    let now = Date.now();
    const clock = () => now;
    const balance = async () => (await db.doc(`${root}/state/finance`).get()).data().balance;
    const facilityState = async () => (await db.doc(`${root}/facility/state`).get()).data();
    const staffSeq = async () => (await db.doc(`${root}/staff/state`).get()).data()?.staffSeq ?? 0;
    const warehouse = () => db.runTransaction(async tx => F.warehouseInputs(await F.readFacility(tx, db, await readFoundation(tx, db, uid))), { readOnly: true });
    const forkliftLimit = async () => (await S.readStaffHiringOptions(db, auth, { protocolVersion: 1 }, clock)).result.roles
      .find(r => r.role === 'forklift_operator').limit;
    let hires = 0;
    const hire = async (role, level = 1) => S.hireStaffCommand(db, auth, req(`hire_${++hires}`, { role, level, staffSeq: await staffSeq() }), clock);
    const fire = async staffId => S.fireStaffCommand(db, auth, req(`fire_${++hires}`, { staffId, staffSeq: await staffSeq() }), clock);

    await t.test('provision: state v2 with facilityCityId, offline state, marker; replay is historical; second package refused', async () => {
      await assert.rejects(F.placeStructureCommand(db, auth, req('early', { structureType: 'extra_ramp', ordinal: 1 }), clock), code('FACILITY_NOT_READY'));
      const first = await F.provisionStarterFacility(db, auth, req('prov'), V.facility, V.rules, clock);
      assert.deepEqual(first.result, { facilityReady: true, offlineReady: true, catalogVersion: V.facility, rulesVersion: V.rules, facilityCityId: 'ankara' });
      assert.deepEqual(await F.provisionStarterFacility(db, auth, req('prov'), V.facility, V.rules, clock), first);
      await assert.rejects(F.provisionStarterFacility(db, auth, req('prov2'), V.facility, V.rules, clock), code('FAILED_PRECONDITION'));
      const state = await facilityState();
      assert.equal(state.schemaVersion, 2); assert.equal(state.facilityCityId, 'ankara'); assert.deepEqual(state.structures, []);
      assert.equal((await db.doc(`${root}/state/offlineEarnings`).get()).data().rulesVersion, V.rules);
      assert.equal((await db.doc(`${root}/provisioning/starterFacility`).get()).exists, true);
    });

    await t.test('place: server-assigned slot, debit, single queue, strict payload, read derives without writing', async () => {
      const before = await balance();
      const placed = await F.placeStructureCommand(db, auth, req('p1', { structureType: 'extra_ramp', ordinal: 1 }), clock);
      assert.equal(placed.result.slot, 3); assert.deepEqual(placed.result.rect, { x: 30, y: 9, w: 2, h: 2 });
      assert.equal(Date.parse(placed.result.finishAt) - Date.parse(placed.result.placedAt), 180000); // tier 1 = 3 min server time
      assert.equal(placed.result.price, '1550000'); assert.equal(await balance(), before - 1550000);
      const ledger = (await db.doc(`${root}/ledger/${operationId(cid, `facility_build_${placed.result.structureId}`)}`).get()).data();
      assert.equal(ledger.reason, 'facility_construction'); assert.equal(ledger.delta, -1550000);
      assert.deepEqual(await F.placeStructureCommand(db, auth, req('p1', { structureType: 'extra_ramp', ordinal: 1 }), clock), placed);
      await assert.rejects(F.placeStructureCommand(db, auth, req('p1', { structureType: 'cold_room', ordinal: 1 }), clock), code('IDEMPOTENCY_CONFLICT'));
      await assert.rejects(F.placeStructureCommand(db, auth, req('p2', { structureType: 'cold_room', ordinal: 1 }), clock), code('FACILITY_QUEUE_BUSY'));
      await assert.rejects(F.placeStructureCommand(db, auth, req('p3', { structureType: 'extra_ramp', ordinal: 1, x: 30, y: 9, rotation: 0 }), clock), code('INVALID_ARGUMENT'));
      await assert.rejects(F.placeStructureCommand(db, auth, req('p4', { structureType: 'waiting_area', ordinal: 1 }), clock), code('INVALID_ARGUMENT'));
      const stored = JSON.stringify(await facilityState());
      const view = (await F.readMyFacilityState(db, auth, { protocolVersion: 1 }, clock)).result;
      assert.equal(JSON.stringify(await facilityState()), stored);
      assert.equal(view.plotId, 'starter_46x24'); assert.equal(view.facilityCityId, 'ankara');
      assert.deepEqual(view.gate, { x: 0, y: 19, w: 1, h: 4 });
      assert.deepEqual(view.closedZones.map(z => z.zoneId), ['entry_lane', 'exit_lane', 'waiting_yard', 'dock_apron']);
      assert.deepEqual(view.dockSlots.map(d => d.wing?.x ?? null), [null, null, 29, 33, 37]);
      assert.deepEqual(view.nextBuilds.map(b => [b.structureType, b.durationMs]), [['extra_ramp', 900000], ['cold_room', 1200000]]);
      assert.deepEqual(view.nextBuilds.map(b => b.depotBonus), [
        { standard: { fromBps: 1700, toBps: 1900 }, coldChain: { fromBps: 700, toBps: 900 } },
        { standard: { fromBps: 1700, toBps: 1700 }, coldChain: { fromBps: 700, toBps: 1700 } }]);
      assert.deepEqual(view.dockSlots.map(d => d.state), ['fixed', 'fixed', 'under_construction', 'empty', 'empty']);
      assert.deepEqual(view.capacity, { loadingDocks: 2, queueSlots: 2, coldRoom: false });
    });

    await t.test('cancel refunds 50%, removes the structure, keeps placementSeq; re-place takes the same slot', async () => {
      const id = (await facilityState()).structures[0].structureId, before = await balance();
      const cancelled = await F.cancelConstructionCommand(db, auth, req('x1', { structureId: id }), clock);
      assert.equal(cancelled.result.refund, '775000'); assert.equal(await balance(), before + 775000);
      const state = await facilityState();
      assert.equal(state.structures.length, 0); assert.equal(state.placementSeq, 1);
      await assert.rejects(F.cancelConstructionCommand(db, auth, req('x2', { structureId: id }), clock), code('CONSTRUCTION_NOT_ACTIVE'));
      const again = await F.placeStructureCommand(db, auth, req('p5', { structureType: 'extra_ramp', ordinal: 1 }), clock);
      assert.equal(again.result.slot, 3); assert.notEqual(again.result.structureId, id);
      await assert.rejects(F.cancelConstructionCommand(db, auth, req('x3', { structureId: again.result.structureId, adRewardId: 'ad_1' }), clock),
        code('AD_VERIFICATION_UNAVAILABLE'));
    });

    await t.test('lazy completion and claim XP: completedAt == finishAt; second claim refused', async () => {
      const [ramp] = (await facilityState()).structures;
      await assert.rejects(F.claimStructureCompletionCommand(db, auth, req('c0', { structureId: ramp.structureId }), clock), code('CONSTRUCTION_NOT_FINISHED'));
      now = ramp.finishAt.toMillis();
      const view = (await F.readMyFacilityState(db, auth, { protocolVersion: 1 }, clock)).result;
      // Finished but not claimed: still a construction site (FACILITY_CONTRACT §0.9), nothing counts yet.
      assert.equal(view.structures[0].status, 'completed'); assert.equal(view.structures[0].xpClaimable, true);
      assert.deepEqual(view.capacity, { loadingDocks: 2, queueSlots: 2, coldRoom: false });
      assert.deepEqual(await warehouse(), { facilityCityId: 'ankara', loadingDocks: 2, coldRoom: false });
      assert.equal(await forkliftLimit(), 2);
      assert.equal((await facilityState()).structures[0].status, 'under_construction'); // read never materializes
      const xpBefore = (await db.doc(`${root}/state/progression`).get()).data().xp;
      const claimed = await F.claimStructureCompletionCommand(db, auth, req('c1', { structureId: ramp.structureId }), clock);
      assert.equal(claimed.result.xp, 30);
      // COMPANY_SCORE_CONTRACT §1.3: the claimed ramp's pinned price becomes facility value (the cancelled one never scored).
      const score = (await db.doc(`${root}/state/companyScore`).get()).data();
      assert.equal(score.inputs.facilityValue, ramp.price); assert.equal(claimed.result.companyScore.deliveryPoints, 0);
      assert.equal(claimed.result.companyScore.total, score.total); assert.ok(score.components.assets >= 995);
      assert.equal((await db.doc(`${root}/state/progression`).get()).data().xp, Math.min(1000000, xpBefore + 30));
      const stored = (await facilityState()).structures[0];
      assert.equal(stored.status, 'completed'); assert.equal(stored.completedAt.toMillis(), ramp.finishAt.toMillis());
      // After the claim the ramp counts everywhere; the offline window was frozen at the claim.
      assert.deepEqual((await F.readMyFacilityState(db, auth, { protocolVersion: 1 }, clock)).result.capacity, { loadingDocks: 3, queueSlots: 3, coldRoom: false });
      assert.deepEqual(await warehouse(), { facilityCityId: 'ankara', loadingDocks: 3, coldRoom: false });
      assert.equal(await forkliftLimit(), 3);
      assert.equal((await db.doc(`${root}/state/offlineEarnings`).get()).data().anchorAt.toMillis(), now);
      await assert.rejects(F.claimStructureCompletionCommand(db, auth, req('c2', { structureId: ramp.structureId }), clock), code('FAILED_PRECONDITION'));
    });

    await t.test('staff: limits follow the completed ramp (3 operators), stale seq, fire without refund', async () => {
      const worker = await hire('warehouse_worker');
      assert.equal(worker.result.hirePrice, '300000');
      const ops = [];
      for (let i = 0; i < 3; i++) ops.push((await hire('forklift_operator')).result.staffId);
      await assert.rejects(hire('forklift_operator'), code('STAFF_LIMIT_REACHED'));
      await assert.rejects(S.hireStaffCommand(db, auth, req('stale', { role: 'warehouse_worker', level: 1, staffSeq: 0 }), clock), code('STAFF_STALE'));
      await assert.rejects(S.hireStaffCommand(db, auth, req('bad', { role: 'warehouse_worker', level: 1, staffSeq: await staffSeq(), salaryPerHour: 1 }), clock),
        code('INVALID_ARGUMENT'));
      const before = await balance();
      for (const staffId of ops.slice(1)) assert.equal((await fire(staffId)).result.status, 'fired');
      assert.equal(await balance(), before);
      const mine = (await S.readMyStaff(db, auth, { protocolVersion: 1 }, clock)).result;
      assert.deepEqual(mine.roles.map(r => [r.role, r.hired, r.limit]), [['warehouse_worker', 1, 3], ['forklift_operator', 1, 3], ['warehouse_manager', 0, 1]]);
      assert.equal(mine.employees[0].staffId, staffIdFor(cid, 1));
    });

    await t.test('offline with staff: 5 h away, 4 h cap (minus the staffless window), one payment, journal; fire freezes pending', async () => {
      now += 5 * H;
      const view = (await O.readMyOfflineEarnings(db, auth, { protocolVersion: 1 }, clock)).result;
      assert.equal(view.staffReady, true); assert.equal(view.capped, true); assert.equal(view.claimable, true);
      // prep 4/h is the bottleneck (3 ramps, 1 operator 6/h, arrival 9/h): 4 x 50000 - (30000 + 45000) = 125000/h.
      assert.deepEqual(view.rate, { loadsPerHour: 4, feePerLoad: '50000', grossPerHour: '200000', salaryPerHour: '75000', netPerHour: '125000' });
      // The staffless 3 min ramp build (extra_ramp tier 1, lc_dev_facility_v4) before the first hire was credited (at rate 0)
      // against the 4 h cap: 3 h 57 min paid. Salary 75000/h x 3.95 h = 296250; gross at most 200000/h x 3.95 h = 790000.
      const e = view.estimate;
      assert.equal(e.salaryMinor, '296250'); assert.equal(e.pendingMinor, '0');
      assert.ok(BigInt(e.grossMinor) > 773333n && BigInt(e.grossMinor) <= 790000n, e.grossMinor);
      assert.equal(BigInt(e.claimableMinor), BigInt(e.grossMinor) - 296250n);
      const offline = (await db.doc(`${root}/state/offlineEarnings`).get()).data();
      const before = await balance();
      const claimed = await O.claimOfflineEarningsCommand(db, auth, req('o1', { claimSeq: offline.claimSeq }), clock);
      const paid = Number(e.claimableMinor);
      assert.equal(claimed.result.amount, e.claimableMinor); assert.equal(await balance(), before + paid);
      const op = operationId(cid, O.offlineSourceId(cid, offline.claimSeq));
      assert.equal((await db.doc(`${root}/ledger/${op}`).get()).data().reason, 'offline_earnings');
      assert.equal((await db.doc(`${root}/offlineSettlements/${op}`).get()).data().netMinor, paid);
      assert.deepEqual(await O.claimOfflineEarningsCommand(db, auth, req('o1', { claimSeq: offline.claimSeq }), clock), claimed);
      await assert.rejects(O.claimOfflineEarningsCommand(db, auth, req('o2', { claimSeq: offline.claimSeq }), clock), code('OFFLINE_EARNINGS_STALE'));
      // Two hours later firing the operator freezes 2 h of the old rate into pending (no wallet write).
      now += 2 * H;
      const operator = (await S.readMyStaff(db, auth, { protocolVersion: 1 }, clock)).result.employees.find(e => e.role === 'forklift_operator');
      const walletBefore = await balance();
      await fire(operator.staffId);
      assert.equal(await balance(), walletBefore);
      const frozen = (await db.doc(`${root}/state/offlineEarnings`).get()).data();
      assert.equal(frozen.pendingMinor, 250000); assert.equal(frozen.pendingCreditedMs, 2 * H); assert.equal(frozen.anchorAt.toMillis(), now);
    });

    await t.test('a finished but unclaimed second ramp adds no offline capacity, staff limit or bonus share; the claim adds them from then on', async () => {
      // Arrival is the bottleneck: prep 4 + 2 x 8 = 20/h, 2 operators x 10 = 20/h, arrival 3 per queue slot.
      await hire('warehouse_worker', 3); await hire('warehouse_worker', 3);
      await hire('forklift_operator', 3); await hire('forklift_operator', 3);
      const placed = await F.placeStructureCommand(db, auth, req('p_ramp2', { structureType: 'extra_ramp', ordinal: 2 }), clock);
      now = Date.parse(placed.result.finishAt) + H;
      const rate = async () => (await O.readMyOfflineEarnings(db, auth, { protocolVersion: 1 }, clock)).result.rate.loadsPerHour;
      assert.equal(await rate(), 9); // still 3 queue slots
      assert.equal(await forkliftLimit(), 3);
      assert.deepEqual(await warehouse(), { facilityCityId: 'ankara', loadingDocks: 3, coldRoom: false });
      assert.deepEqual((await F.readMyFacilityState(db, auth, { protocolVersion: 1 }, clock)).result.capacity, { loadingDocks: 3, queueSlots: 3, coldRoom: false });
      const pendingBefore = (await O.readMyOfflineEarnings(db, auth, { protocolVersion: 1 }, clock)).result.estimate.claimableMinor;
      await F.claimStructureCompletionCommand(db, auth, req('c_ramp2', { structureId: placed.result.structureId }), clock);
      // The claim froze the window at the old rate: nothing retroactive.
      const frozen = (await db.doc(`${root}/state/offlineEarnings`).get()).data();
      assert.equal(frozen.anchorAt.toMillis(), now); assert.equal(String(frozen.pendingMinor), pendingBefore);
      assert.equal(await rate(), 12); // 4 queue slots
      assert.equal(await forkliftLimit(), 4);
      assert.deepEqual(await warehouse(), { facilityCityId: 'ankara', loadingDocks: 4, coldRoom: false });
    });

    await t.test('Ş5: a headquarters moves the bonus city to the HQ; ramps stay the facility\'s; an Ankara HQ pins "ankara"', async () => {
      // What contract generation does (CITY_UNLOCK_CONTRACT §10a): facility + city state in one transaction.
      const bonusFacts = () => db.runTransaction(async tx => {
        const state = await readFoundation(tx, db, uid), facility = await F.readFacility(tx, db, state);
        return F.warehouseInputs(facility, (await readCityState(tx, state))?.headquartersCityId ?? null);
      }, { readOnly: true });
      assert.deepEqual(await bonusFacts(), { facilityCityId: 'ankara', loadingDocks: 4, coldRoom: false }, 'no HQ: unchanged');
      const cities = db.doc(`${root}/state/cities`), at = Timestamp.now();
      const hq = id => cities.set({ schemaVersion: 1, rulesVersion: 'city_unlock_v1', headquartersCityId: id,
        freeNeighbourCityIds: freeNeighbourCityIds(trRoadNetwork(), id), unlockedCityIds: [], selectedAt: at, updatedAt: at });
      try {
        await hq('tr-50-nevsehir');
        assert.deepEqual(await bonusFacts(), { facilityCityId: 'tr-50-nevsehir', loadingDocks: 4, coldRoom: false });
        await hq('tr-06-ankara');
        assert.deepEqual(await bonusFacts(), { facilityCityId: 'ankara', loadingDocks: 4, coldRoom: false });
      } finally { await cities.delete(); }
    });

    await t.test('callables over HTTP: authenticated read works; unauthenticated, extra fields and client cells are refused', async () => {
      const read = await post(endpoint('getMyFacilityState'), { data: { protocolVersion: 1 } }, token);
      assert.equal(read.status, 200, JSON.stringify(read.body));
      assert.equal(read.body.result.result.facilityReady, true); assert.equal(read.body.result.result.plotId, 'starter_46x24');
      assert.equal((await post(endpoint('getMyFacilityState'), { data: { protocolVersion: 1 } })).status, 401);
      assert.equal((await post(endpoint('getMyFacilityState'), { data: { protocolVersion: 1, uid: 'other' } }, token)).status, 400);
      assert.equal((await post(endpoint('placeStructure'), { data: req('http_p', { structureType: 'cold_room', ordinal: 1, x: 1, y: 2 }) }, token)).status, 400);
      assert.equal((await post(endpoint('getMyOfflineEarnings'), { data: { protocolVersion: 1 } }, token)).status, 200);
      assert.equal((await post(endpoint('getMyStaff'), { data: { protocolVersion: 1 } }, token)).status, 200);
    });
  } finally {
    if (token) await post('http://127.0.0.1:9099/identitytoolkit.googleapis.com/v1/accounts:delete?key=synthetic-key', { idToken: token });
    if (cid) await db.recursiveDelete(db.doc(`v2Companies/${cid}`));
    if (uid) await db.recursiveDelete(db.doc(`v2Players/${uid}`));
    for (const ref of catalogs) await ref.delete();
    await db.terminate();
    if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
