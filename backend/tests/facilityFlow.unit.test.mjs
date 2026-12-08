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
const staffRates = { workerPrepLoadsPerHour: 4, workerSalaryPerHour: 30000, forkliftRampLoadsPerHour: 6, forkliftSalaryPerHour: 45000, managerSalaryPerHour: 90000 };
const oneEach = async () => ({ staff: { warehouseWorkers: 1, forkliftOperators: 1, warehouseManagers: 0 }, rates: staffRates });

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
  db.seed(`v2OfflineEarningsRules/${F.LOCAL_DEV_OFFLINE_RULES_VERSION}`, devOfflineRulesDocument(economy, catalog));
  const auth = { uid: UID };
  const cmd = (fn, key, payload, ...rest) => fn(db, auth, { protocolVersion: 1, idempotencyKey: key, payload }, () => clock.now, ...rest);
  const read = (fn, ...rest) => fn(db, auth, { protocolVersion: 1 }, () => clock.now, ...rest);
  return { db, clock, cmd, read, balance: () => db.get(`v2Companies/${CO}/state/finance`).balance,
    xp: () => db.get(`v2Companies/${CO}/state/progression`).xp, facility: () => db.get(`v2Companies/${CO}/facility/state`) };
}
const code = c => e => { assert.equal(e?.details?.code, c, `${e?.details?.code ?? e} !== ${c}`); return true; };
const place = (structureType, ordinal, x, y, rotation = 0) => ({ structureType, ordinal, x, y, rotation });

test('read before provisioning reports facilityReady:false; provisioning is single-use and replayable', async () => {
  const s = setup();
  assert.deepEqual((await s.read(F.readMyFacilityState)).result, { hasCompany: true, economyReady: true, facilityReady: false, currency: 'LGC', scale: 2 });
  await assert.rejects(s.cmd(F.placeStructureCommand, 'p0', place('waiting_area', 1, 8, 0)), code('FACILITY_NOT_READY'));
  await assert.rejects(s.cmd(O.claimOfflineEarningsCommand, 'o0', { claimSeq: 0 }), code('OFFLINE_EARNINGS_NOT_READY'));
  const first = await s.cmd(F.provisionCompanyStarterFacilityCommand, 'prov1', {});
  assert.deepEqual(first.result, { facilityReady: true, offlineReady: true, catalogVersion: 'lc_dev_facility_v1', rulesVersion: 'lc_dev_offline_v1' });
  assert.deepEqual(await s.cmd(F.provisionCompanyStarterFacilityCommand, 'prov1', {}), first);
  await assert.rejects(s.cmd(F.provisionCompanyStarterFacilityCommand, 'prov2', {}), code('FAILED_PRECONDITION'));
  await assert.rejects(s.cmd(F.provisionCompanyStarterFacilityCommand, 'prov3', { catalogVersion: 'x' }), code('FAILED_PRECONDITION'));
  const offline = s.db.get(`v2Companies/${CO}/state/offlineEarnings`);
  assert.equal(offline.anchorAt.toMillis(), T0); assert.equal(offline.claimSeq, 0);
  assert.equal(s.facility().placementSeq, 0);
});

test('place → busy queue → lazy completion → claim XP; replay and conflict', async () => {
  const s = setup();
  await s.cmd(F.provisionCompanyStarterFacilityCommand, 'prov', {});
  const placed = await s.cmd(F.placeStructureCommand, 'p1', place('extra_ramp', 1, 6, 3));
  const r = placed.result;
  assert.equal(r.status, 'under_construction'); assert.equal(r.price, '1500000'); assert.equal(r.balance, String(100000000 - 1500000));
  assert.equal(r.finishAt, new Date(T0 + 90000).toISOString());
  assert.equal(s.balance(), 100000000 - 1500000);
  const ledger = s.db.get(`v2Companies/${CO}/ledger/${operationId(CO, `facility_build_${r.structureId}`)}`);
  assert.equal(ledger.reason, 'facility_construction'); assert.equal(ledger.delta, -1500000);
  // Replay returns the historical result; a different intent under the same key conflicts.
  s.clock.now += 1000;
  assert.deepEqual(await s.cmd(F.placeStructureCommand, 'p1', place('extra_ramp', 1, 6, 3)), placed);
  await assert.rejects(s.cmd(F.placeStructureCommand, 'p1', place('extra_ramp', 1, 6, 6)), code('IDEMPOTENCY_CONFLICT'));
  await assert.rejects(s.cmd(F.placeStructureCommand, 'p2', place('waiting_area', 1, 8, 0)), code('FACILITY_QUEUE_BUSY'));
  await assert.rejects(s.cmd(F.placeStructureCommand, 'p3', place('extra_ramp', 1, 6, 6)), code('FACILITY_STALE'));
  await assert.rejects(s.cmd(F.placeStructureCommand, 'p4', place('extra_ramp', 2, 6, 4)), code('FACILITY_CELL_OCCUPIED'));
  await assert.rejects(s.cmd(F.claimStructureCompletionCommand, 'c0', { structureId: r.structureId }), code('CONSTRUCTION_NOT_FINISHED'));
  let view = (await s.read(F.readMyFacilityState)).result;
  assert.equal(view.construction.remainingMs, 89000);
  assert.deepEqual(view.capacity, { loadingDocks: 1, queueSlots: 0, storageUnits: 0 });
  assert.equal(view.structures[0].w, 2); assert.equal(view.structures[0].h, 3);
  // Lazy completion: the read derives completion but never writes.
  s.clock.now = T0 + 90000;
  const commits = s.db.commits;
  view = (await s.read(F.readMyFacilityState)).result;
  assert.equal(s.db.commits, commits);
  assert.equal(view.structures[0].status, 'completed'); assert.equal(view.structures[0].xpClaimable, true);
  assert.equal(view.construction, null);
  assert.deepEqual(view.capacity, { loadingDocks: 2, queueSlots: 0, storageUnits: 0 });
  assert.equal(view.nextBuilds.find(b => b.structureType === 'extra_ramp').nextOrdinal, 2);
  assert.equal(s.facility().structures[0].status, 'under_construction');
  const xp = s.xp();
  const claimed = await s.cmd(F.claimStructureCompletionCommand, 'c1', { structureId: r.structureId });
  assert.equal(claimed.result.xp, 30); assert.equal(claimed.result.completedAt, new Date(T0 + 90000).toISOString());
  assert.equal(s.xp(), xp + 30);
  const stored = s.facility().structures[0];
  assert.equal(stored.status, 'completed'); assert.equal(stored.xpClaimed, true); assert.equal(stored.completedAt.toMillis(), T0 + 90000);
  await assert.rejects(s.cmd(F.claimStructureCompletionCommand, 'c2', { structureId: r.structureId }), code('FAILED_PRECONDITION'));
  // Queue is free again.
  assert.equal((await s.cmd(F.placeStructureCommand, 'p5', place('waiting_area', 1, 8, 0))).result.status, 'under_construction');
});

test('cancel refunds by catalog bps, removes the structure, never rewinds placementSeq', async () => {
  const s = setup();
  await s.cmd(F.provisionCompanyStarterFacilityCommand, 'prov', {});
  const { result: a } = await s.cmd(F.placeStructureCommand, 'p1', place('waiting_area', 1, 8, 0));
  const cancelled = await s.cmd(F.cancelConstructionCommand, 'x1', { structureId: a.structureId });
  assert.equal(cancelled.result.status, 'cancelled'); assert.equal(cancelled.result.refund, '500000');
  assert.equal(s.balance(), 100000000);
  assert.equal(s.facility().structures.length, 0); assert.equal(s.facility().placementSeq, 1);
  await assert.rejects(s.cmd(F.cancelConstructionCommand, 'x2', { structureId: a.structureId }), code('CONSTRUCTION_NOT_ACTIVE'));
  const { result: b } = await s.cmd(F.placeStructureCommand, 'p2', place('waiting_area', 1, 8, 0));
  assert.notEqual(b.structureId, a.structureId);
  s.clock.now += 30000;
  await assert.rejects(s.cmd(F.cancelConstructionCommand, 'x3', { structureId: b.structureId }), code('CONSTRUCTION_NOT_ACTIVE'));
});

test('level lock, insufficient funds and placement errors write nothing', async () => {
  const s = setup({ xp: 0, balance: 400000 });
  await s.cmd(F.provisionCompanyStarterFacilityCommand, 'prov', {});
  const before = s.db.commits;
  await assert.rejects(s.cmd(F.placeStructureCommand, 'p1', place('extra_ramp', 1, 6, 3)), code('FACILITY_LOCKED'));
  await assert.rejects(s.cmd(F.placeStructureCommand, 'p2', place('waiting_area', 1, 8, 0)), code('INSUFFICIENT_FUNDS'));
  await assert.rejects(s.cmd(F.placeStructureCommand, 'p3', place('waiting_area', 1, 2, 0)), code('FACILITY_PLACEMENT_INVALID'));
  await assert.rejects(s.cmd(F.placeStructureCommand, 'p4', { ...place('waiting_area', 1, 8, 0), price: 1 }), code('INVALID_ARGUMENT'));
  await assert.rejects(F.placeStructureCommand(s.db, undefined, { protocolVersion: 1, idempotencyKey: 'p5', payload: place('waiting_area', 1, 8, 0) }),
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
  // No STAFF yet: production 0, nothing claimable.
  const idle = (await s.read(O.readMyOfflineEarnings)).result;
  assert.equal(idle.offlineReady, true); assert.equal(idle.claimable, false); assert.equal(idle.staffReady, false);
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
  const { result } = await s.cmd(F.placeStructureCommand, 'p1', place('storage_section', 1, 0, 0));
  s.clock.now = T0 + 2 * H;
  const claimed = await s.cmd(O.claimOfflineEarningsCommand, 'o1', { claimSeq: 0 }, oneEach);
  // 120 s at fee 50000, then fee 60000: floor(4*50000*120000/H) + floor-free remainder in one BigInt sum.
  assert.equal(claimed.result.amount, String(Math.floor((4 * 50000 * 120000 + 4 * 60000 * (2 * H - 120000)) / H) - 150000));
  const stored = s.facility().structures[0];
  assert.equal(stored.structureId, result.structureId); assert.equal(stored.status, 'completed');
  assert.equal(stored.completedAt.toMillis(), T0 + 120000);
});
