// End-to-end command flows against an in-memory Firestore (no Java/emulator needed).
import test from 'node:test';
import assert from 'node:assert/strict';
import { Timestamp } from 'firebase-admin/firestore';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { FakeFirestore } from './fakeFirestore.mjs';

Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
const { validateConfig, configHash, levelFor } = await import('../functions/lib/economyModel.js');
const { companyIdForUid } = await import('../functions/lib/company.js');
const { validateFacilityCatalog } = await import('../functions/lib/facilityModel.js');
const { devFacilityCatalogDocument, devOfflineRulesDocument } = await import('../functions/lib/devFacilityCatalog.js');
const { devStaffCatalogDocument } = await import('../functions/lib/devStaffCatalog.js');
const { validateStaffCatalog } = await import('../functions/lib/staffModel.js');
const F = await import('../functions/lib/facility.js');
const O = await import('../functions/lib/offlineEarnings.js');
const { operationId } = await import('../functions/lib/economy.js');

const UID = 'synthetic-player-1';
const CO = companyIdForUid(UID);
const H = 3600000, T0 = 1_800_000_000_000;
const economyDoc = {
  schemaVersion: 1, version: 'synthetic_economy_v1', approval: 'synthetic_emulator_only', currency: 'LGC', scale: 2,
  maxBalance: 100000000000, startingBalance: 1500000, maxXp: 1000000, initialXp: 0,
  thresholds: [0, 100, 300, 600, 1000, 1500, 2100, 2800, 3600, 4500], rulesVersion: 'synthetic_v1',
};
const economy = validateConfig(economyDoc, economyDoc.version);
// Injected STAFF reader: one level-1 worker and one level-1 operator, independent of the seeded roster.
const oneEach = async () => ({ ready: false, capacity: { prepLoadsPerHour: 4, forkliftLoadsPerHour: [6], salaryPerHour: 75000, capBonus: false } });

function setup({ xp = 4500, balance = 100000000 } = {}) {
  const clock = { now: T0 };
  const time = () => clock.now;
  const db = new FakeFirestore(time);
  const ts = Timestamp.fromMillis(T0 - H);
  db.seed(`v2Players/${UID}`, { schemaVersion: 1, authUid: UID, identityStatus: 'active', createdAt: ts, companyId: CO });
  db.seed(`v2Companies/${CO}`, { schemaVersion: 1, ownerUid: UID, name: 'Synthetic Co', bootstrapStatus: 'economy_ready', createdAt: ts });
  db.seed('v2WorldConfig/synthetic_economy_v1', economyDoc);
  const common = { schemaVersion: 1, configVersion: economy.version, configHash: configHash(economy), updatedAt: ts };
  db.seed(`v2Companies/${CO}/state/finance`, { ...common, balance, currency: 'LGC', scale: 2 });
  db.seed(`v2Companies/${CO}/state/progression`, { ...common, xp, level: levelFor(xp, economy), rulesVersion: economy.rulesVersion });
  const facilityDoc = devFacilityCatalogDocument(economy);
  db.seed(`v2FacilityCatalog/${F.LOCAL_DEV_FACILITY_VERSION}`, facilityDoc);
  const catalog = validateFacilityCatalog(facilityDoc, F.LOCAL_DEV_FACILITY_VERSION, economy);
  const staffDoc = devStaffCatalogDocument(economy, catalog);
  db.seed(`v2StaffCatalog/${F.LOCAL_DEV_STAFF_VERSION}`, staffDoc);
  const staffCatalog = validateStaffCatalog(staffDoc, F.LOCAL_DEV_STAFF_VERSION, economy, catalog);
  db.seed(`v2OfflineEarningsRules/${F.LOCAL_DEV_OFFLINE_RULES_VERSION}`, devOfflineRulesDocument(economy, catalog, staffCatalog));
  const auth = { uid: UID };
  const cmd = (fn, key, payload, ...rest) => fn(db, auth, { protocolVersion: 1, idempotencyKey: key, payload }, () => clock.now, ...rest);
  const read = (fn, ...rest) => fn(db, auth, { protocolVersion: 1 }, () => clock.now, ...rest);
  return { db, clock, cmd, read, balance: () => db.get(`v2Companies/${CO}/state/finance`).balance,
    xp: () => db.get(`v2Companies/${CO}/state/progression`).xp, facility: () => db.get(`v2Companies/${CO}/facility/state`) };
}
const code = c => e => { assert.equal(e?.details?.code, c, `${e?.details?.code ?? e} !== ${c}`); return true; };
const place = (structureType, ordinal) => ({ structureType, ordinal });

test('read before provisioning reports facilityReady:false; provisioning is single-use and replayable', async () => {
  const s = setup();
  assert.deepEqual((await s.read(F.readMyFacilityState)).result, { hasCompany: true, economyReady: true, facilityReady: false, currency: 'LGC', scale: 2 });
  await assert.rejects(s.cmd(F.placeStructureCommand, 'p0', place('cold_room', 1)), code('FACILITY_NOT_READY'));
  await assert.rejects(s.cmd(O.claimOfflineEarningsCommand, 'o0', { claimSeq: 0 }), code('OFFLINE_EARNINGS_NOT_READY'));
  const first = await s.cmd(F.provisionCompanyStarterFacilityCommand, 'prov1', {});
  assert.deepEqual(first.result, { facilityReady: true, offlineReady: true, catalogVersion: 'lc_dev_facility_v4', rulesVersion: 'lc_dev_offline_v5', facilityCityId: 'ankara' });
  assert.deepEqual(await s.cmd(F.provisionCompanyStarterFacilityCommand, 'prov1', {}), first);
  await assert.rejects(s.cmd(F.provisionCompanyStarterFacilityCommand, 'prov2', {}), code('FAILED_PRECONDITION'));
  await assert.rejects(s.cmd(F.provisionCompanyStarterFacilityCommand, 'prov3', { catalogVersion: 'x' }), code('FAILED_PRECONDITION'));
  const offline = s.db.get(`v2Companies/${CO}/state/offlineEarnings`);
  assert.equal(offline.anchorAt.toMillis(), T0); assert.equal(offline.claimSeq, 0);
  assert.equal(s.facility().placementSeq, 0); assert.equal(s.facility().schemaVersion, 2); assert.equal(s.facility().facilityCityId, 'ankara');
});

test('place → busy queue → lazy completion → claim XP; replay and conflict', async () => {
  const s = setup();
  await s.cmd(F.provisionCompanyStarterFacilityCommand, 'prov', {});
  const placed = await s.cmd(F.placeStructureCommand, 'p1', place('extra_ramp', 1));
  const r = placed.result;
  assert.equal(r.slot, 3); assert.deepEqual(r.rect, { x: 30, y: 9, w: 2, h: 2 });
  assert.equal(r.status, 'under_construction'); assert.equal(r.price, '1550000'); assert.equal(r.balance, String(100000000 - 1550000));
  assert.equal(r.finishAt, new Date(T0 + 180000).toISOString());
  assert.equal(s.balance(), 100000000 - 1550000);
  const ledger = s.db.get(`v2Companies/${CO}/ledger/${operationId(CO, `facility_build_${r.structureId}`)}`);
  assert.equal(ledger.reason, 'facility_construction'); assert.equal(ledger.delta, -1550000);
  // Replay returns the historical result; a different intent under the same key conflicts.
  s.clock.now += 1000;
  assert.deepEqual(await s.cmd(F.placeStructureCommand, 'p1', place('extra_ramp', 1)), placed);
  await assert.rejects(s.cmd(F.placeStructureCommand, 'p1', place('cold_room', 1)), code('IDEMPOTENCY_CONFLICT'));
  await assert.rejects(s.cmd(F.placeStructureCommand, 'p2', place('cold_room', 1)), code('FACILITY_QUEUE_BUSY'));
  await assert.rejects(s.cmd(F.placeStructureCommand, 'p3', place('extra_ramp', 1)), code('FACILITY_STALE'));
  await assert.rejects(s.cmd(F.placeStructureCommand, 'p4', place('extra_ramp', 2)), code('FACILITY_QUEUE_BUSY'));
  await assert.rejects(s.cmd(F.claimStructureCompletionCommand, 'c0', { structureId: r.structureId }), code('CONSTRUCTION_NOT_FINISHED'));
  let view = (await s.read(F.readMyFacilityState)).result;
  assert.equal(view.construction.remainingMs, 179000);
  assert.deepEqual(view.capacity, { loadingDocks: 2, queueSlots: 2, coldRoom: false });
  assert.deepEqual([view.structures[0].slot, view.structures[0].x, view.structures[0].y, view.structures[0].w, view.structures[0].h], [3, 30, 9, 2, 2]);
  assert.deepEqual(view.dockSlots.map(d => d.state), ['fixed', 'fixed', 'under_construction', 'empty', 'empty']);
  assert.equal(view.coldRoomSlot.state, 'empty');
  // Lazy completion: the read derives completion but never writes.
  s.clock.now = T0 + 180000;
  const commits = s.db.commits;
  view = (await s.read(F.readMyFacilityState)).result;
  assert.equal(s.db.commits, commits);
  assert.equal(view.structures[0].status, 'completed'); assert.equal(view.structures[0].xpClaimable, true);
  assert.equal(view.construction, null);
  // Finished but not claimed: still a construction site, not counted (FACILITY_CONTRACT §0.9).
  assert.deepEqual(view.capacity, { loadingDocks: 2, queueSlots: 2, coldRoom: false });
  assert.deepEqual(view.dockSlots.map(d => d.state), ['fixed', 'fixed', 'completed', 'empty', 'empty']);
  assert.equal(view.nextBuilds.find(b => b.structureType === 'extra_ramp').nextOrdinal, 2);
  assert.equal(view.nextBuilds.find(b => b.structureType === 'extra_ramp').slot, 4);
  // The ramp waiting for its claim is not paid yet, but the next ramp's own part is still 2 points.
  assert.deepEqual(view.nextBuilds.find(b => b.structureType === 'extra_ramp').depotBonus,
    { standard: { fromBps: 1700, toBps: 1900 }, coldChain: { fromBps: 700, toBps: 900 } });
  assert.equal(s.facility().structures[0].status, 'under_construction');
  const xp = s.xp();
  const claimed = await s.cmd(F.claimStructureCompletionCommand, 'c1', { structureId: r.structureId });
  assert.equal(claimed.result.xp, 30); assert.equal(claimed.result.completedAt, new Date(T0 + 180000).toISOString());
  assert.equal(s.xp(), xp + 30);
  const stored = s.facility().structures[0];
  assert.equal(stored.status, 'completed'); assert.equal(stored.xpClaimed, true); assert.equal(stored.completedAt.toMillis(), T0 + 180000);
  assert.deepEqual((await s.read(F.readMyFacilityState)).result.capacity, { loadingDocks: 3, queueSlots: 3, coldRoom: false });
  // The claim froze the offline window with the pre-claim ramps.
  assert.equal(s.db.get(`v2Companies/${CO}/state/offlineEarnings`).anchorAt.toMillis(), T0 + 180000);
  await assert.rejects(s.cmd(F.claimStructureCompletionCommand, 'c2', { structureId: r.structureId }), code('FAILED_PRECONDITION'));
  // Queue is free again.
  assert.equal((await s.cmd(F.placeStructureCommand, 'p5', place('cold_room', 1))).result.status, 'under_construction');
});

test('cancel refunds 50% by catalog bps, removes the structure, never rewinds placementSeq', async () => {
  const s = setup();
  await s.cmd(F.provisionCompanyStarterFacilityCommand, 'prov', {});
  const { result: a } = await s.cmd(F.placeStructureCommand, 'p1', place('cold_room', 1));
  const cancelled = await s.cmd(F.cancelConstructionCommand, 'x1', { structureId: a.structureId });
  assert.equal(cancelled.result.status, 'cancelled'); assert.equal(cancelled.result.refund, '1240000'); assert.equal(cancelled.result.refundBps, 5000); assert.equal(cancelled.result.adRefund, false);
  assert.equal(s.balance(), 100000000 - 1240000); // 50% of 2480000 without an ad
  assert.equal(s.facility().structures.length, 0); assert.equal(s.facility().placementSeq, 1);
  await assert.rejects(s.cmd(F.cancelConstructionCommand, 'x2', { structureId: a.structureId }), code('CONSTRUCTION_NOT_ACTIVE'));
  const { result: b } = await s.cmd(F.placeStructureCommand, 'p2', place('cold_room', 1));
  assert.notEqual(b.structureId, a.structureId);
  s.clock.now += 1200000;
  await assert.rejects(s.cmd(F.cancelConstructionCommand, 'x3', { structureId: b.structureId }), code('CONSTRUCTION_NOT_ACTIVE'));
});

test('level lock, insufficient funds and placement errors write nothing', async () => {
  const s = setup({ xp: 300, balance: 400000 }); // level 3: ramp unlocked, cold room (L4) locked
  await s.cmd(F.provisionCompanyStarterFacilityCommand, 'prov', {});
  const before = s.db.commits;
  await assert.rejects(s.cmd(F.placeStructureCommand, 'p1', place('cold_room', 1)), code('FACILITY_LOCKED'));
  await assert.rejects(s.cmd(F.placeStructureCommand, 'p2', place('extra_ramp', 1)), code('INSUFFICIENT_FUNDS'));
  await assert.rejects(s.cmd(F.placeStructureCommand, 'p3', { ...place('extra_ramp', 1), x: 10, y: 9, rotation: 0 }), code('INVALID_ARGUMENT'));
  await assert.rejects(s.cmd(F.placeStructureCommand, 'p6', place('waiting_area', 1)), code('INVALID_ARGUMENT'));
  await assert.rejects(s.cmd(F.placeStructureCommand, 'p4', { ...place('cold_room', 1), price: 1 }), code('INVALID_ARGUMENT'));
  await assert.rejects(F.placeStructureCommand(s.db, undefined, { protocolVersion: 1, idempotencyKey: 'p5', payload: place('cold_room', 1) }),
    code('UNAUTHENTICATED'));
  await assert.rejects(s.read.call(null, (db, auth, data, clock) => F.readMyFacilityState(db, auth, { ...data, uid: 'other' }, clock)),
    e => e.code === 'invalid-argument');
  assert.equal(s.db.commits, before);
  assert.equal(s.balance(), 400000);
});

test('offline earnings: zero without staff, claimSeq pin, one payment per window, journal', async () => {
  const s = setup();
  await s.cmd(F.provisionCompanyStarterFacilityCommand, 'prov', {});
  s.clock.now = T0 + 5 * H;
  // STAFF catalog pinned but nobody hired: production 0, nothing claimable.
  const idle = (await s.read(O.readMyOfflineEarnings)).result;
  assert.equal(idle.offlineReady, true); assert.equal(idle.claimable, false); assert.equal(idle.staffReady, true);
  assert.equal(idle.estimate.claimableMinor, '0'); assert.equal(idle.awayMs, 5 * H);
  await assert.rejects(s.cmd(O.claimOfflineEarningsCommand, 'o1', { claimSeq: 0 }), code('OFFLINE_EARNINGS_NOT_READY'));
  await assert.rejects(s.cmd(O.claimOfflineEarningsCommand, 'o2', { claimSeq: 3 }), code('OFFLINE_EARNINGS_STALE'));
  // With staff injected through the Day 5–6 seam the contract example pays 500000 minor.
  const estimate = (await s.read(O.readMyOfflineEarnings, oneEach)).result;
  assert.equal(estimate.estimate.claimableMinor, '500000'); assert.equal(estimate.capped, true); assert.equal(estimate.claimable, true);
  assert.deepEqual(estimate.rate, { loadsPerHour: 4, feePerLoad: '50000', grossPerHour: '200000', salaryPerHour: '75000', netPerHour: '125000' });
  const balance = s.balance();
  const claimed = await s.cmd(O.claimOfflineEarningsCommand, 'o3', { claimSeq: 0 }, oneEach);
  assert.equal(claimed.result.amount, '500000'); assert.equal(claimed.result.awayMs, 5 * H);
  assert.equal(claimed.result.creditedMs, 4 * H); assert.equal(claimed.result.capped, true);
  assert.equal(s.balance(), balance + 500000);
  const source = O.offlineSourceId(CO, 0), op = operationId(CO, source);
  assert.equal(s.db.get(`v2Companies/${CO}/ledger/${op}`).reason, 'offline_earnings');
  const journal = s.db.get(`v2Companies/${CO}/offlineSettlements/${op}`);
  assert.equal(journal.netMinor, 500000); assert.equal(journal.grossMinor, 800000); assert.equal(journal.salaryMinor, 300000);
  assert.equal(journal.windowStart.toMillis(), T0); assert.equal(journal.windowEnd.toMillis(), T0 + 4 * H);
  const offline = s.db.get(`v2Companies/${CO}/state/offlineEarnings`);
  assert.equal(offline.claimSeq, 1); assert.equal(offline.anchorAt.toMillis(), T0 + 5 * H); assert.equal(offline.pendingMinor, 0);
  // Replay is historical; stale seq and immediate re-claim cannot pay twice.
  assert.deepEqual(await s.cmd(O.claimOfflineEarningsCommand, 'o3', { claimSeq: 0 }, oneEach), claimed);
  await assert.rejects(s.cmd(O.claimOfflineEarningsCommand, 'o4', { claimSeq: 0 }, oneEach), code('OFFLINE_EARNINGS_STALE'));
  await assert.rejects(s.cmd(O.claimOfflineEarningsCommand, 'o5', { claimSeq: 1 }, oneEach), code('OFFLINE_EARNINGS_NOT_READY'));
  assert.equal(s.balance(), balance + 500000);
});

test('offline claim materializes finished construction with completedAt == finishAt', async () => {
  const s = setup();
  await s.cmd(F.provisionCompanyStarterFacilityCommand, 'prov', {});
  const { result } = await s.cmd(F.placeStructureCommand, 'p1', place('extra_ramp', 1));
  s.clock.now = T0 + 2 * H;
  const claimed = await s.cmd(O.claimOfflineEarningsCommand, 'o1', { claimSeq: 0 }, oneEach);
  // Prep (4/h) is the bottleneck before and after the ramp: 2 h x 4 x 50000 minus 2 h salary 75000/h.
  assert.equal(claimed.result.amount, String(2 * 4 * 50000 - 150000));
  const stored = s.facility().structures[0];
  assert.equal(stored.structureId, result.structureId); assert.equal(stored.status, 'completed');
  assert.equal(stored.completedAt.toMillis(), T0 + 180000);
});

const acceptingVerifier = (log) => ({
  async prepare(_tx, _db, request) { log.push({ prepared: request }); return { consume() { log.push({ consumed: request.adRewardId }); } }; },
});

test('ad refund: verifier unavailable rejects the whole cancel with no writes and no silent 50% fallback', async () => {
  const s = setup();
  await s.cmd(F.provisionCompanyStarterFacilityCommand, 'prov', {});
  const { result } = await s.cmd(F.placeStructureCommand, 'p1', place('cold_room', 1));
  const commits = s.db.commits, balance = s.balance();
  await assert.rejects(s.cmd(F.cancelConstructionCommand, 'x1', { structureId: result.structureId, adRewardId: 'ad_reward_1' }),
    code('AD_VERIFICATION_UNAVAILABLE'));
  assert.equal(s.db.commits, commits); assert.equal(s.balance(), balance); assert.equal(s.facility().structures.length, 1);
  assert.equal(s.db.get(`v2Companies/${CO}/facility/adCancelRefunds`), undefined);
  // A client flag is not a field the server accepts at all.
  await assert.rejects(s.cmd(F.cancelConstructionCommand, 'x2', { structureId: result.structureId, adWatched: true }), code('INVALID_ARGUMENT'));
  const view = (await s.read(F.readMyFacilityState)).result;
  assert.deepEqual(view.cancelRefund, { refundBps: 5000, ad: { refundBps: 10000, dailyLimit: 3, usedToday: 0, remainingToday: 3, verification: 'unavailable' } });
  assert.equal(view.plotId, 'starter_46x24'); assert.deepEqual(view.grid, { width: 46, height: 24 }); assert.equal(view.cellMeters, 2);
  assert.equal(view.facilityCityId, 'ankara'); assert.deepEqual(view.building, { x: 17, y: 1, w: 12, h: 8 }); assert.equal(view.dockFace, 'south');
  assert.equal(view.dockSlots.length, 5); assert.deepEqual(view.closedZones.map(z => z.zoneId), ['entry_lane', 'exit_lane', 'waiting_yard', 'dock_apron']);
  assert.deepEqual(view.gate, { x: 0, y: 19, w: 1, h: 4 });
  assert.deepEqual(view.dockSlots.map(d => [d.slot, d.state, d.wing?.x ?? null]), [[1, 'fixed', null], [2, 'fixed', null], [3, 'empty', 29], [4, 'empty', 33], [5, 'empty', 37]]);
  assert.deepEqual(view.coldRoomSlot, { x: 13, y: 2, w: 4, h: 6, state: 'under_construction' });
  assert.equal(view.fixed, undefined); assert.equal(view.zones, undefined);
});

test('ad refund with a verified reward: 100% refund, daily limit 3 per server UTC day, counter resets next day', async () => {
  const s = setup();
  await s.cmd(F.provisionCompanyStarterFacilityCommand, 'prov', {});
  const log = [], verifier = acceptingVerifier(log);
  s.clock.now = Date.UTC(2027, 0, 15, 23, 0, 0);
  for (let i = 1; i <= 3; i++) {
    const { result } = await s.cmd(F.placeStructureCommand, `p${i}`, place('cold_room', 1));
    const balance = s.balance();
    const out = await s.cmd(F.cancelConstructionCommand, `x${i}`, { structureId: result.structureId, adRewardId: `ad_${i}` }, verifier);
    assert.equal(out.result.refund, '2480000'); assert.equal(out.result.refundBps, 10000); assert.equal(out.result.adRefund, true);
    assert.equal(out.result.adRefundsRemainingToday, 3 - i);
    assert.equal(s.balance(), balance + 2480000);
    const ledger = s.db.get(`v2Companies/${CO}/ledger/${operationId(CO, `facility_cancel_${result.structureId}`)}`);
    assert.equal(ledger.reason, 'facility_construction_refund_ad');
  }
  assert.deepEqual(log.filter(e => e.consumed).map(e => e.consumed), ['ad_1', 'ad_2', 'ad_3']);
  assert.equal(log[0].prepared.placement, 'facility_cancel_refund'); assert.equal(log[0].prepared.companyId, CO);
  const counter = s.db.get(`v2Companies/${CO}/facility/adCancelRefunds`);
  assert.equal(counter.day, '2027-01-15'); assert.equal(counter.count, 3);
  const { result: fourth } = await s.cmd(F.placeStructureCommand, 'p4', place('cold_room', 1));
  const prepared = log.length;
  await assert.rejects(s.cmd(F.cancelConstructionCommand, 'x4', { structureId: fourth.structureId, adRewardId: 'ad_4' }, verifier),
    code('AD_REFUND_LIMIT_REACHED'));
  assert.equal(log.length, prepared); // limit is checked before the ad reward is touched
  assert.equal((await s.read(F.readMyFacilityState)).result.cancelRefund.ad.remainingToday, 0);
  // Plain 50% cancel still works when the ad limit is exhausted.
  assert.equal((await s.cmd(F.cancelConstructionCommand, 'x5', { structureId: fourth.structureId })).result.refund, '1240000');
  // Next server UTC day: the counter starts over.
  s.clock.now = Date.UTC(2027, 0, 16, 0, 0, 1);
  const { result: fifth } = await s.cmd(F.placeStructureCommand, 'p5', place('cold_room', 1));
  const next = await s.cmd(F.cancelConstructionCommand, 'x6', { structureId: fifth.structureId, adRewardId: 'ad_5' }, verifier);
  assert.equal(next.result.adRefundsRemainingToday, 2);
  assert.deepEqual(s.db.get(`v2Companies/${CO}/facility/adCancelRefunds`).day, '2027-01-16');
});
