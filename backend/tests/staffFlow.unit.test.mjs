// STAFF command flows against the in-memory Firestore (no Java/emulator): hire/fire, rebase, salary, reads.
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
const { validateStaffCatalog, staffIdFor } = await import('../functions/lib/staffModel.js');
const F = await import('../functions/lib/facility.js');
const O = await import('../functions/lib/offlineEarnings.js');
const S = await import('../functions/lib/staff.js');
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

async function setup({ xp = 4500, balance = 100000000, provision = true } = {}) {
  const clock = { now: T0 };
  const db = new FakeFirestore(() => clock.now);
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
  db.seed(`v2OfflineEarningsRules/${F.LOCAL_DEV_OFFLINE_RULES_NO_STAFF}`, devOfflineRulesDocument(economy, catalog));
  db.seed(`v2OfflineEarningsRules/${F.LOCAL_DEV_OFFLINE_RULES_VERSION}`, devOfflineRulesDocument(economy, catalog, staffCatalog));
  const auth = { uid: UID };
  const cmd = (fn, key, payload, ...rest) => fn(db, auth, { protocolVersion: 1, idempotencyKey: key, payload }, () => clock.now, ...rest);
  const read = fn => fn(db, auth, { protocolVersion: 1 }, () => clock.now);
  if (provision) await cmd(F.provisionCompanyStarterFacilityCommand, 'prov', {});
  let seq = 0;
  const s = { db, clock, cmd, read,
    balance: () => db.get(`v2Companies/${CO}/state/finance`).balance,
    offline: () => db.get(`v2Companies/${CO}/state/offlineEarnings`),
    roster: () => db.get(`v2Companies/${CO}/staff/state`),
    staffSeq: () => db.get(`v2Companies/${CO}/staff/state`)?.staffSeq ?? 0,
    hire: (role, level = 1) => cmd(S.hireStaffCommand, `h${++seq}`, { role, level, staffSeq: s.staffSeq() }),
    fire: staffId => cmd(S.fireStaffCommand, `f${++seq}`, { staffId, staffSeq: s.staffSeq() }) };
  return s;
}
const code = c => e => { assert.equal(e?.details?.code, c, `${e?.details?.code ?? e} !== ${c}`); return true; };

test('not ready before provisioning and for a company provisioned with the pre-STAFF rules', async () => {
  const s = await setup({ provision: false });
  await assert.rejects(s.cmd(S.hireStaffCommand, 'h0', { role: 'warehouse_worker', level: 1, staffSeq: 0 }), code('STAFF_NOT_READY'));
  assert.deepEqual((await s.read(S.readMyStaff)).result, { hasCompany: true, economyReady: true, staffReady: false });
  assert.deepEqual((await s.read(S.readStaffHiringOptions)).result, { hasCompany: true, economyReady: true, staffReady: false });
  await F.provisionStarterFacility(s.db, { uid: UID }, { protocolVersion: 1, idempotencyKey: 'prov_v2', payload: {} },
    F.LOCAL_DEV_FACILITY_VERSION, F.LOCAL_DEV_OFFLINE_RULES_NO_STAFF, () => s.clock.now);
  await assert.rejects(s.cmd(S.hireStaffCommand, 'h1', { role: 'warehouse_worker', level: 1, staffSeq: 0 }), code('STAFF_NOT_READY'));
  assert.equal((await s.read(S.readMyStaff)).result.staffReady, false);
  assert.equal((await s.read(O.readMyOfflineEarnings)).result.staffReady, false);
  assert.equal((await s.read(O.readMyOfflineEarnings)).result.staffHire, null, 'no staff catalog: nothing to hire');
});

test('hire debits the catalog price once, pins the catalog, replays and conflicts', async () => {
  const s = await setup();
  const hired = await s.cmd(S.hireStaffCommand, 'h1', { role: 'warehouse_worker', level: 1, staffSeq: 0 });
  const r = hired.result;
  assert.equal(r.staffId, staffIdFor(CO, 1)); assert.equal(r.specialty, 'preparation'); assert.equal(r.hirePrice, '300000');
  assert.equal(r.salaryPerHour, '30000'); assert.equal(r.staffSeq, 1); assert.equal(r.balance, String(100000000 - 300000));
  assert.equal(r.hiredAt, new Date(T0).toISOString());
  assert.equal(s.balance(), 100000000 - 300000);
  const ledger = s.db.get(`v2Companies/${CO}/ledger/${operationId(CO, `staff_hire_${r.staffId}`)}`);
  assert.equal(ledger.reason, 'staff_hire'); assert.equal(ledger.delta, -300000);
  const roster = s.roster();
  assert.equal(roster.catalogVersion, 'lc_dev_staff_v3'); assert.equal(roster.staffSeq, 1); assert.equal(roster.employees.length, 1);
  // Replay is historical; a different intent under the same key conflicts; a second tap with a new key is stale.
  s.clock.now += 1000;
  assert.deepEqual(await s.cmd(S.hireStaffCommand, 'h1', { role: 'warehouse_worker', level: 1, staffSeq: 0 }), hired);
  await assert.rejects(s.cmd(S.hireStaffCommand, 'h1', { role: 'warehouse_worker', level: 2, staffSeq: 0 }), code('IDEMPOTENCY_CONFLICT'));
  await assert.rejects(s.cmd(S.hireStaffCommand, 'h2', { role: 'warehouse_worker', level: 1, staffSeq: 0 }), code('STAFF_STALE'));
  await assert.rejects(s.cmd(S.hireStaffCommand, 'h3', { role: 'warehouse_worker', level: 9, staffSeq: 1 }), code('INVALID_ARGUMENT'));
  await assert.rejects(s.cmd(S.hireStaffCommand, 'h4', { role: 'warehouse_worker', level: 4, staffSeq: 1 }), code('INVALID_ARGUMENT'));
  await assert.rejects(s.cmd(S.hireStaffCommand, 'h5', { role: 'warehouse_worker', level: 1, staffSeq: 1, salaryPerHour: 1 }), code('INVALID_ARGUMENT'));
  await assert.rejects(S.hireStaffCommand(s.db, undefined, { protocolVersion: 1, idempotencyKey: 'h6', payload: { role: 'warehouse_worker', level: 1, staffSeq: 1 } }),
    code('UNAUTHENTICATED'));
  assert.equal(s.balance(), 100000000 - 300000);
});

test('lock, limit and funds write nothing; limits grow only with a claimed extra ramp', async () => {
  const low = await setup({ xp: 100, balance: 350000 }); // level 2
  const before = low.db.commits;
  await assert.rejects(low.hire('forklift_operator'), code('STAFF_LOCKED'));
  await assert.rejects(low.hire('warehouse_worker', 2), code('STAFF_LOCKED'));
  await low.hire('warehouse_worker');
  await assert.rejects(low.hire('warehouse_worker'), code('INSUFFICIENT_FUNDS'));
  assert.equal(low.db.commits, before + 1); assert.equal(low.balance(), 50000);

  const s = await setup();
  await s.hire('warehouse_worker'); await s.hire('warehouse_worker');
  await assert.rejects(s.hire('warehouse_worker'), code('STAFF_LIMIT_REACHED'));
  await s.hire('forklift_operator'); await s.hire('forklift_operator'); // two fixed ramps
  await assert.rejects(s.hire('forklift_operator'), code('STAFF_LIMIT_REACHED'));
  await assert.rejects(s.hire('warehouse_manager', 2), code('INVALID_ARGUMENT'));
  const { result } = await s.cmd(F.placeStructureCommand, 'p1', { structureType: 'extra_ramp', ordinal: 1 });
  await assert.rejects(s.hire('forklift_operator'), code('STAFF_LIMIT_REACHED')); // under construction
  s.clock.now = Date.parse(result.finishAt);
  await assert.rejects(s.hire('forklift_operator'), code('STAFF_LIMIT_REACHED')); // finished but not claimed: still a site
  assert.equal((await s.read(S.readStaffHiringOptions)).result.roles.find(r => r.role === 'forklift_operator').limit, 2);
  await s.cmd(F.claimStructureCompletionCommand, 'c1', { structureId: result.structureId });
  assert.equal((await s.hire('forklift_operator', 3)).result.level, 3);
  const opts = (await s.read(S.readStaffHiringOptions)).result;
  const forklift = opts.roles.find(r => r.role === 'forklift_operator');
  assert.equal(forklift.hired, 3); assert.equal(forklift.limit, 3);
  assert.deepEqual(forklift.options.map(o => o.blockedReason), ['limit_reached', 'limit_reached', 'limit_reached']);
  const manager = opts.roles.find(r => r.role === 'warehouse_manager');
  assert.deepEqual(manager.options[0], { level: 1, requiredLevel: 6, hirePrice: '1500000', salaryPerHour: '90000',
    effects: { offlineCapBonus: 1 }, canHire: true, blockedReason: null });
});

test('a finished but unclaimed ramp adds no offline capacity; after the claim it counts from the claim onwards only', async () => {
  const s = await setup();
  // Arrival is the bottleneck: 3 per queue slot (2 slots = 6/h, 3 slots = 9/h); prep 16/h and ramps 20/h are not.
  await s.hire('warehouse_worker', 3); await s.hire('warehouse_worker', 3);
  await s.hire('forklift_operator', 3); await s.hire('forklift_operator', 3);
  const { result } = await s.cmd(F.placeStructureCommand, 'p1', { structureType: 'extra_ramp', ordinal: 1 });
  s.clock.now = T0 + 2 * H; // finished at T0 + 3 min, never claimed
  let view = (await s.read(O.readMyOfflineEarnings)).result;
  assert.equal(view.rate.loadsPerHour, 6);
  // 2 h at 6 loads/h: gross 600000, salary 2×60000 + 2×85000 = 290000/h → 580000, net 20000.
  assert.deepEqual(view.estimate, { grossMinor: '600000', salaryMinor: '580000', pendingMinor: '0', claimableMinor: '20000' });
  const claimed = await s.cmd(F.claimStructureCompletionCommand, 'c1', { structureId: result.structureId });
  assert.equal(claimed.result.status, 'completed');
  // The claim froze the pre-claim window: no retroactive third queue slot for the 2 h before it.
  const offline = s.offline();
  assert.equal(offline.anchorAt.toMillis(), T0 + 2 * H); assert.equal(offline.pendingMinor, 20000); assert.equal(offline.pendingCreditedMs, 2 * H);
  s.clock.now = T0 + 3 * H;
  view = (await s.read(O.readMyOfflineEarnings)).result;
  assert.equal(view.rate.loadsPerHour, 9);
  assert.deepEqual(view.estimate, { grossMinor: '450000', salaryMinor: '290000', pendingMinor: '20000', claimableMinor: '180000' });
});

test('"While you were away" is non-zero with staff: contract example 500000 minor, salary netted, journal', async () => {
  const s = await setup();
  await s.hire('warehouse_worker'); await s.hire('forklift_operator');
  s.clock.now = T0 + 5 * H;
  const view = (await s.read(O.readMyOfflineEarnings)).result;
  assert.deepEqual(view.staffHire, { requiredLevel: 2, priceMinor: '300000' }, 'the hire a company can make first');
  assert.equal(view.staffReady, true); assert.equal(view.claimable, true); assert.equal(view.capped, true);
  assert.deepEqual(view.estimate, { grossMinor: '800000', salaryMinor: '300000', pendingMinor: '0', claimableMinor: '500000' });
  assert.deepEqual(view.rate, { loadsPerHour: 4, feePerLoad: '50000', grossPerHour: '200000', salaryPerHour: '75000', netPerHour: '125000' });
  const balance = s.balance();
  const claimed = await s.cmd(O.claimOfflineEarningsCommand, 'o1', { claimSeq: 0 });
  assert.equal(claimed.result.amount, '500000'); assert.equal(s.balance(), balance + 500000);
  const journal = s.db.get(`v2Companies/${CO}/offlineSettlements/${operationId(CO, O.offlineSourceId(CO, 0))}`);
  assert.equal(journal.grossMinor, 800000); assert.equal(journal.salaryMinor, 300000);
  const mine = (await s.read(S.readMyStaff)).result;
  assert.equal(mine.staffSeq, 2); assert.equal(mine.totalHired, 2); assert.equal(mine.maxStaffTotal, 16);
  assert.deepEqual(mine.totals, { salaryPerHour: '75000', prepLoadsPerHour: 4, rampLoadsPerHour: 6, activeForklifts: 1, offlineCapBonus: false });
  assert.deepEqual(mine.employees[1], { staffId: staffIdFor(CO, 2), role: 'forklift_operator', specialty: 'loading', level: 1,
    salaryPerHour: '45000', effects: { rampLoadsPerHour: 6 }, hiredAt: new Date(T0).toISOString() });
  assert.deepEqual(mine.roles.map(r => [r.role, r.hired, r.limit]), [['warehouse_worker', 1, 2], ['forklift_operator', 1, 2], ['warehouse_manager', 0, 1]]);
});

test('fire rebases: the old window is frozen into pending, later windows use the new roster', async () => {
  const s = await setup();
  await s.hire('warehouse_worker');
  const { result: op } = await s.hire('forklift_operator');
  s.clock.now = T0 + 2 * H;
  const balance = s.balance();
  const fired = await s.fire(op.staffId);
  assert.deepEqual(fired.result, { staffId: op.staffId, status: 'fired', staffSeq: 3 });
  assert.equal(s.balance(), balance); // no refund, no ledger
  const offline = s.offline();
  assert.equal(offline.pendingMinor, 250000); assert.equal(offline.pendingCreditedMs, 2 * H);
  assert.equal(offline.anchorAt.toMillis(), T0 + 2 * H); assert.equal(offline.claimSeq, 0);
  assert.equal(s.roster().employees.length, 1);
  await assert.rejects(s.fire(op.staffId), code('STAFF_NOT_FOUND'));
  // Worker alone: no ramp capacity, salary floored to 0 per window. Pending is still paid.
  s.clock.now = T0 + 3 * H;
  const view = (await s.read(O.readMyOfflineEarnings)).result;
  assert.equal(view.estimate.pendingMinor, '250000'); assert.equal(view.estimate.claimableMinor, '250000');
  assert.equal((await s.cmd(O.claimOfflineEarningsCommand, 'o1', { claimSeq: 0 })).result.amount, '250000');
});

test('hire rebases too: a manager hired late only extends the cap from the hire onwards', async () => {
  const s = await setup();
  await s.hire('warehouse_worker'); await s.hire('forklift_operator');
  s.clock.now = T0 + 6 * H; // 4 h cap already full
  await s.hire('warehouse_manager');
  const offline = s.offline();
  assert.equal(offline.pendingMinor, 500000); assert.equal(offline.pendingCreditedMs, 4 * H);
  s.clock.now = T0 + 16 * H;
  // Cap 8 h, 4 h already credited: 4 more hours at 200000 gross − 165000 salary per hour.
  const view = (await s.read(O.readMyOfflineEarnings)).result;
  assert.equal(view.capMs, 8 * H); assert.equal(view.creditedMs, 8 * H);
  assert.equal(view.estimate.claimableMinor, String(500000 + 4 * 35000));
});

test('tampered roster fails closed on reads and commands', async () => {
  const s = await setup();
  await s.hire('warehouse_worker');
  const roster = s.roster();
  roster.employees[0].salaryPerHour = 1;
  s.db.seed(`v2Companies/${CO}/staff/state`, roster);
  await assert.rejects(s.read(S.readMyStaff), code('FAILED_PRECONDITION'));
  await assert.rejects(s.read(O.readMyOfflineEarnings), code('FAILED_PRECONDITION'));
  await assert.rejects(s.hire('warehouse_worker'), code('FAILED_PRECONDITION'));
});
