// STAFF_CONTRACT pure model: catalog, roster, capacity, limits and hire checks.
import test from 'node:test';
import assert from 'node:assert/strict';
import { Timestamp } from 'firebase-admin/firestore';
import { validateConfig } from '../functions/lib/economyModel.js';
import { validateFacilityCatalog } from '../functions/lib/facilityModel.js';
import { devFacilityCatalogDocument, devOfflineRulesDocument } from '../functions/lib/devFacilityCatalog.js';
import { devStaffCatalogDocument } from '../functions/lib/devStaffCatalog.js';
import { validateOfflineRules } from '../functions/lib/offlineEarningsModel.js';
import {
  validateStaffCatalog, staffCatalogHash, validateStaffState, staffCapacity, roleLimit, checkHire, staffIdFor, staffSourceId,
  hirePayload, firePayload, effectsDto, staffTotals,
} from '../functions/lib/staffModel.js';

const economy = validateConfig({
  schemaVersion: 1, version: 'synthetic_economy_v1', approval: 'synthetic_emulator_only', currency: 'LGC', scale: 2,
  maxBalance: 100000000000, startingBalance: 1500000, maxXp: 1000000, initialXp: 0,
  thresholds: [0, 100, 300, 600, 1000, 1500, 2100, 2800, 3600, 4500], rulesVersion: 'synthetic_v1',
}, 'synthetic_economy_v1');
const facility = validateFacilityCatalog(devFacilityCatalogDocument(economy), 'lc_dev_facility_v4', economy);
const doc = () => structuredClone(devStaffCatalogDocument(economy, facility));
const catalog = validateStaffCatalog(doc(), 'lc_dev_staff_v3', economy, facility);
const CO = 'co_synthetic';
const T0 = 1_800_000_000_000;
const code = c => e => { assert.equal(e?.details?.code, c); return true; };

test('dev fixture is valid and matches the economy table level-1 candidates', () => {
  assert.equal(catalog.maxStaffTotal, 16);
  assert.deepEqual(catalog.roles.map(r => [r.role, r.specialty]),
    [['warehouse_worker', 'preparation'], ['forklift_operator', 'loading'], ['warehouse_manager', 'management']]);
  const l1 = catalog.roles.map(r => r.levels[0]);
  assert.deepEqual(l1.map(l => [l.requiredLevel, l.hirePrice, l.salaryPerHour]), [[2, 300000, 30000], [3, 400000, 45000], [6, 1500000, 90000]]);
  assert.equal(l1[0].effects.prepLoadsPerHour, 4); assert.equal(l1[1].effects.rampLoadsPerHour, 6); assert.equal(l1[2].effects.offlineCapBonus, 1);
  assert.match(staffCatalogHash(catalog), /^[a-f0-9]{64}$/);
  assert.equal(staffCatalogHash(catalog), staffCatalogHash(validateStaffCatalog(doc(), 'lc_dev_staff_v3', economy, facility)));
});

test('offline rules v4 pin the staff catalog; the test-only no-staff rules keep the null pin', () => {
  const v4 = validateOfflineRules(devOfflineRulesDocument(economy, facility, catalog), 'lc_dev_offline_v5', economy, facility);
  assert.equal(v4.staffCatalogVersion, 'lc_dev_staff_v3'); assert.equal(v4.staffCatalogHash, staffCatalogHash(catalog));
  const none = validateOfflineRules(devOfflineRulesDocument(economy, facility), 'synthetic_offline_no_staff', economy, facility);
  assert.equal(none.staffCatalogVersion, null);
});

test('catalog is strict', () => {
  const bad = [
    d => { d.extra = 1; },
    d => { d.maxStaffTotal = 0; },
    d => { d.maxStaffTotal = 33; },
    d => { d.economyHash = 'a'.repeat(64); },
    d => { d.facilityCatalogHash = 'a'.repeat(64); },
    d => { d.roles.reverse(); },
    d => { d.roles[0].specialty = 'loading'; },
    d => { d.roles[0].levels[1].level = 3; },
    d => { d.roles[0].levels[1].requiredLevel = 1; },          // decreasing unlock level
    d => { d.roles[0].levels[0].requiredLevel = 11; },         // beyond threshold count
    d => { d.roles[0].levels[0].hirePrice = 0; },              // no free hire
    d => { d.roles[0].levels[0].salaryPerHour = 0; },
    d => { d.roles[0].levels[0].salaryPerHour = 300.5; },
    d => { d.roles[0].levels[0].hirePrice = '300000'; },
    d => { d.roles[0].levels[0].effects.rampLoadsPerHour = 1; }, // worker may only prepare
    d => { d.roles[0].levels[0].effects.prepLoadsPerHour = 0; },
    d => { d.roles[2].levels[0].effects.offlineCapBonus = 2; },
    d => { d.roles[2].levels[0].effects.prepLoadsPerHour = 1; },
    d => { d.roles[1].limit.perStructure.dock = 1; },
    d => { d.roles[0].limit.perStructure.storage_section = 2; },  // removed in facility v3
    d => { delete d.roles[0].limit.perStructure.cold_room; },
    d => { d.roles[1].limit.base = 40; },
    d => { d.roles[0].levels = []; },
  ];
  for (const mutate of bad) {
    const d = doc(); mutate(d);
    assert.throws(() => validateStaffCatalog(d, 'lc_dev_staff_v3', economy, facility), code('FAILED_PRECONDITION'), mutate.toString());
  }
  assert.throws(() => validateStaffCatalog(doc(), 'other_version', economy, facility), code('FAILED_PRECONDITION'));
});

const employee = (hireSeq, role, level) => {
  const def = catalog.roles.find(r => r.role === role).levels[level - 1];
  const staffId = staffIdFor(CO, hireSeq);
  return { staffId, hireSeq, role, specialty: catalog.roles.find(r => r.role === role).specialty, level,
    hirePrice: def.hirePrice, salaryPerHour: def.salaryPerHour, hiredAt: Timestamp.fromMillis(T0), sourceId: staffSourceId(staffId) };
};
const stateDoc = employees => ({ schemaVersion: 1, companyId: CO, catalogVersion: 'lc_dev_staff_v3', catalogHash: staffCatalogHash(catalog),
  staffSeq: 5, employees, createdAt: Timestamp.fromMillis(T0), updatedAt: Timestamp.fromMillis(T0) });

test('roster state re-proves ids and catalog values; drift fails closed', () => {
  const ok = validateStaffState(stateDoc([employee(1, 'warehouse_worker', 1), employee(3, 'forklift_operator', 2)]), CO, catalog);
  assert.equal(ok.staffSeq, 5); assert.equal(ok.employees.length, 2);
  assert.match(ok.employees[0].staffId, /^st_[a-f0-9]{24}$/);
  const bad = [
    s => { s.employees[0].salaryPerHour = 1; },
    s => { s.employees[0].hirePrice = 1; },
    s => { s.employees[0].staffId = staffIdFor(CO, 2); },
    s => { s.employees[0].sourceId = 'x'; },
    s => { s.employees[0].level = 9; },
    s => { s.employees[0].specialty = 'loading'; },
    s => { s.employees.reverse(); },                    // hireSeq must increase
    s => { s.employees[1].hireSeq = 6; },               // beyond staffSeq
    s => { s.catalogHash = 'a'.repeat(64); },
    s => { s.companyId = 'co_other'; },
    s => { s.extra = true; },
  ];
  for (const mutate of bad) {
    const s = stateDoc([employee(1, 'warehouse_worker', 1), employee(3, 'forklift_operator', 2)]); mutate(s);
    assert.throws(() => validateStaffState(s, CO, catalog), code('FAILED_PRECONDITION'), mutate.toString());
  }
});

test('capacity aggregates per employee level; totals use only operators that have a ramp', () => {
  const c = staffCapacity(catalog, [{ role: 'warehouse_worker', level: 1 }, { role: 'warehouse_worker', level: 3 },
    { role: 'forklift_operator', level: 1 }, { role: 'forklift_operator', level: 3 }, { role: 'warehouse_manager', level: 1 }]);
  assert.deepEqual(c, { prepLoadsPerHour: 12, forkliftLoadsPerHour: [6, 10], salaryPerHour: 30000 + 60000 + 45000 + 85000 + 90000, capBonus: true });
  assert.deepEqual(staffTotals(c, 1), { salaryPerHour: '310000', prepLoadsPerHour: 12, rampLoadsPerHour: 10, activeForklifts: 1, offlineCapBonus: true });
  assert.deepEqual(effectsDto(catalog.roles[1].levels[0].effects), { rampLoadsPerHour: 6 });
});

test('role limits grow only with claimed structures (2 fixed ramps, extra ramp, cold room)', () => {
  const s = (type, xpClaimed) => ({ type, xpClaimed });
  assert.deepEqual(catalog.roles.map(r => [r.limit.base, r.limit.perStructure]), [
    [2, { extra_ramp: 1, cold_room: 2 }], [2, { extra_ramp: 1, cold_room: 0 }], [1, { extra_ramp: 0, cold_room: 0 }]]);
  assert.equal(roleLimit(catalog, 'warehouse_worker', []), 2);
  assert.equal(roleLimit(catalog, 'forklift_operator', []), 2);  // one operator per fixed ramp
  // Finished but unclaimed structures are still construction sites: no limit.
  const unclaimed = [s('cold_room', false), s('extra_ramp', false), s('extra_ramp', false)];
  assert.equal(roleLimit(catalog, 'warehouse_worker', unclaimed), 2);
  assert.equal(roleLimit(catalog, 'forklift_operator', unclaimed), 2);
  const structures = [s('cold_room', false), s('extra_ramp', true), s('extra_ramp', true)];
  assert.equal(roleLimit(catalog, 'warehouse_worker', structures), 4);      // cold room not claimed yet
  assert.equal(roleLimit(catalog, 'warehouse_worker', structures.map(x => ({ ...x, xpClaimed: true }))), 6);
  assert.equal(roleLimit(catalog, 'forklift_operator', structures), 4);     // == claimed ramps
  assert.equal(roleLimit(catalog, 'warehouse_manager', structures), 1);
  assert.equal(checkHire(catalog, [{ role: 'forklift_operator' }, { role: 'forklift_operator' }], unclaimed, 'forklift_operator', 1, 10, 1e9).code,
    'STAFF_LIMIT_REACHED');
});

test('hire check order: unknown level, lock, limit, funds', () => {
  const two = [{ role: 'warehouse_worker' }, { role: 'warehouse_worker' }];
  assert.throws(() => checkHire(catalog, [], [], 'warehouse_manager', 2, 10, 1e9), code('INVALID_ARGUMENT'));
  assert.equal(checkHire(catalog, two, [], 'warehouse_worker', 3, 1, 0).code, 'STAFF_LOCKED');
  assert.equal(checkHire(catalog, two, [], 'warehouse_worker', 1, 10, 0).code, 'STAFF_LIMIT_REACHED');
  assert.equal(checkHire(catalog, [], [], 'warehouse_worker', 1, 10, 299999).code, 'INSUFFICIENT_FUNDS');
  const ok = checkHire(catalog, [], [], 'warehouse_worker', 1, 2, 300000);
  assert.equal(ok.code, null); assert.equal(ok.def.hirePrice, 300000);
  const full = Array(16).fill({ role: 'forklift_operator' });
  assert.equal(checkHire(catalog, full, [], 'warehouse_manager', 1, 10, 1e9).code, 'STAFF_LIMIT_REACHED');
});

test('payload allowlists are exact', () => {
  assert.deepEqual(hirePayload({ role: 'warehouse_worker', level: 1, staffSeq: 0 }), { role: 'warehouse_worker', level: 1, staffSeq: 0 });
  for (const p of [{ role: 'driver', level: 1, staffSeq: 0 }, { role: 'warehouse_worker', level: 0, staffSeq: 0 },
    { role: 'warehouse_worker', level: 1, staffSeq: -1 }, { role: 'warehouse_worker', level: 1 }, { role: 'warehouse_worker', level: 1.5, staffSeq: 0 },
    { role: 'warehouse_worker', level: 1, staffSeq: 0, hirePrice: 1 }, { role: 'warehouse_worker', level: '1', staffSeq: 0 }, null, []]) {
    assert.throws(() => hirePayload(p), code('INVALID_ARGUMENT'), JSON.stringify(p));
  }
  const id = staffIdFor(CO, 1);
  assert.deepEqual(firePayload({ staffId: id, staffSeq: 1 }), { staffId: id, staffSeq: 1 });
  for (const p of [{ staffId: 'st_x', staffSeq: 1 }, { staffId: id }, { staffId: id, staffSeq: 1, refund: true }]) {
    assert.throws(() => firePayload(p), code('INVALID_ARGUMENT'));
  }
});
