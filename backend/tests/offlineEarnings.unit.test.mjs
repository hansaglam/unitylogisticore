import test from 'node:test';
import assert from 'node:assert/strict';
import { validateConfig } from '../functions/lib/economyModel.js';
import { validateFacilityCatalog } from '../functions/lib/facilityModel.js';
import { devFacilityCatalogDocument, devOfflineRulesDocument } from '../functions/lib/devFacilityCatalog.js';
import {
  validateOfflineRules, computeOfflineAccrual, rateAt, claimNotReady, rebaseOffline, claimOfflinePayload, NO_STAFF, rampLoadsPerHour,
} from '../functions/lib/offlineEarningsModel.js';

const economy = validateConfig({
  schemaVersion: 1, version: 'synthetic_economy_v1', approval: 'synthetic_emulator_only', currency: 'LGC', scale: 2,
  maxBalance: 100000000000, startingBalance: 1500000, maxXp: 1000000, initialXp: 0,
  thresholds: [0, 100, 300, 600, 1000, 1500, 2100, 2800, 3600, 4500], rulesVersion: 'synthetic_v1',
}, 'synthetic_economy_v1');
const facilityCatalog = validateFacilityCatalog(devFacilityCatalogDocument(economy), 'lc_dev_facility_v4', economy);
const rulesDoc = () => structuredClone(devOfflineRulesDocument(economy, facilityCatalog));
const rules = validateOfflineRules(rulesDoc(), 'synthetic_offline_no_staff', economy, facilityCatalog);
// Level-1 candidate STAFF numbers (STAFF_CONTRACT §2): headcount -> aggregated capacity.
const cap = ({ warehouseWorkers, forkliftOperators, warehouseManagers }) => ({
  prepLoadsPerHour: 4 * warehouseWorkers, forkliftLoadsPerHour: Array(forkliftOperators).fill(6),
  salaryPerHour: 30000 * warehouseWorkers + 45000 * forkliftOperators + 90000 * warehouseManagers, capBonus: warehouseManagers >= 1 });
const H = 3600000, T0 = 1_800_000_000_000;
const base = (over = {}) => ({ rules, facilityCatalog, staff: cap({ warehouseWorkers: 1, forkliftOperators: 1, warehouseManagers: 0 }),
  structures: [], anchorMs: T0, nowMs: T0 + 5 * H, pendingMinor: 0, pendingCreditedMs: 0, ...over });

test('contract synthetic example: 5 h away, 4 h cap, net 500000 minor', () => {
  const a = computeOfflineAccrual(base());
  assert.equal(a.capMs, 4 * H);
  assert.equal(a.creditedMs, 4 * H);
  assert.equal(a.capped, true);
  assert.equal(a.cappedMs, H);
  assert.equal(a.grossMinor, 800000);
  assert.equal(a.salaryMinor, 300000);
  assert.equal(a.windowNetMinor, 500000);
  assert.equal(a.claimableMinor, 500000);
  assert.deepEqual(a.segments, [{ fromMs: T0, toMs: T0 + 4 * H, loadsPerHour: 4, feePerLoad: 50000, salaryPerHour: 75000 }]);
});

test('deterministic: same input gives the same output', () => {
  assert.deepEqual(computeOfflineAccrual(base()), computeOfflineAccrual(base()));
});

test('no staff means zero production', () => {
  const a = computeOfflineAccrual(base({ staff: NO_STAFF }));
  assert.equal(a.grossMinor, 0); assert.equal(a.salaryMinor, 0); assert.equal(a.claimableMinor, 0);
  assert.equal(claimNotReady(rules, a, T0 + 5 * H), true);
});

test('window splits at finishAt; a structure only counts from its finishAt', () => {
  // Arrival-bound staff: an extra ramp finishing after 1 h adds a queue slot, arrival 6 -> 9 loads/h for the remaining 3 hours.
  const staff = cap({ warehouseWorkers: 5, forkliftOperators: 3, warehouseManagers: 0 });
  const a = computeOfflineAccrual(base({ staff, structures: [{ type: 'extra_ramp', finishAtMs: T0 + H }] }));
  assert.equal(a.segments.length, 2);
  assert.deepEqual(a.segments.map(x => x.loadsPerHour), [6, 9]);
  assert.equal(a.grossMinor, 6 * 50000 * 1 + 9 * 50000 * 3);
  // A structure finishing after the credited window never contributes.
  const late = computeOfflineAccrual(base({ staff, structures: [{ type: 'extra_ramp', finishAtMs: T0 + 4 * H + 1 }] }));
  assert.equal(late.segments.length, 1);
});

test('facility v3: two fixed ramps; arrivals = base + per queue slot; cold room has no offline effect', () => {
  const r = structures => rateAt({ rules, facilityCatalog, staff: { prepLoadsPerHour: 1000, forkliftLoadsPerHour: Array(5).fill(100), salaryPerHour: 0, capBonus: false },
    structures }, T0);
  assert.equal(rules.baseArrivalPerHour, 0); assert.equal(rules.arrivalPerQueueSlot, 3);
  assert.equal(r([]).loadsPerHour, 6);                                   // 2 queue slots
  assert.equal(r([{ type: 'extra_ramp', finishAtMs: T0 }]).loadsPerHour, 9);
  assert.equal(r([1, 2, 3].map(() => ({ type: 'extra_ramp', finishAtMs: T0 }))).loadsPerHour, 15); // 5 slots
  assert.equal(r([{ type: 'cold_room', finishAtMs: T0 }]).loadsPerHour, 6);
  assert.equal(r([{ type: 'cold_room', finishAtMs: T0 }]).feePerLoad, 50000);
});

test('rate is the minimum of ramp, preparation and arrival capacity', () => {
  const r = s => rateAt({ rules, facilityCatalog, staff: s.staff, structures: s.structures }, T0);
  // 2 fixed ramps, 3 operators -> min(2,3)*6 = 12; workers 3 -> 12; arrival 2 slots x 3 = 6 -> 6.
  assert.equal(r({ staff: cap({ warehouseWorkers: 3, forkliftOperators: 3, warehouseManagers: 0 }), structures: [] }).loadsPerHour, 6);
  // Extra ramp + cold room: ramps 3 -> 18, workers 3 -> 12, arrival 3 x 3 = 9 -> 9.
  assert.equal(r({ staff: cap({ warehouseWorkers: 3, forkliftOperators: 3, warehouseManagers: 0 }),
    structures: [{ type: 'extra_ramp', finishAtMs: T0 }, { type: 'cold_room', finishAtMs: T0 }] }).loadsPerHour, 9);
  // No operators -> nothing leaves the dock.
  assert.equal(r({ staff: cap({ warehouseWorkers: 3, forkliftOperators: 0, warehouseManagers: 0 }), structures: [] }).loadsPerHour, 0);
});

test('manager adds cap bonus; credited time is the earliest part of the absence', () => {
  const a = computeOfflineAccrual(base({ staff: cap({ warehouseWorkers: 1, forkliftOperators: 1, warehouseManagers: 1 }), nowMs: T0 + 10 * H }));
  assert.equal(a.capMs, 8 * H);
  assert.equal(a.windowEndMs, T0 + 8 * H);
  assert.equal(a.salaryMinor, (75000 + 90000) * 8);
  assert.equal(a.grossMinor, 4 * 50000 * 8);
  assert.equal(a.windowNetMinor, 1600000 - 1320000);
});

test('negative window net floors at zero; wallet never decreases', () => {
  const a = computeOfflineAccrual(base({ staff: cap({ warehouseWorkers: 0, forkliftOperators: 0, warehouseManagers: 1 }) }));
  assert.equal(a.grossMinor, 0);
  assert.equal(a.salaryMinor, 90000 * 5); // manager cap 8 h, 5 h away
  assert.equal(a.windowNetMinor, 0);
  assert.equal(a.claimableMinor, 0);
});

test('gross floors and salary ceils on partial hours', () => {
  const a = computeOfflineAccrual(base({ nowMs: T0 + 1001 }));
  assert.equal(a.grossMinor, Math.floor(4 * 50000 * 1001 / H)); // 55.6 -> 55
  assert.equal(a.salaryMinor, Math.ceil(75000 * 1001 / H));     // 20.85 -> 21
});

test('pending accrual consumes the cap and is paid with the live window; maxClaimMinor bounds one claim', () => {
  const a = computeOfflineAccrual(base({ pendingMinor: 1000, pendingCreditedMs: 3 * H }));
  assert.equal(a.windowEndMs, T0 + H);
  assert.equal(a.creditedMs, 4 * H);
  assert.equal(a.claimableMinor, 1000 + 125000);
  const full = computeOfflineAccrual(base({ pendingMinor: 7, pendingCreditedMs: 4 * H }));
  assert.equal(full.windowMs, 0); assert.equal(full.claimableMinor, 7); assert.equal(full.capped, true);
  const small = validateOfflineRules({ ...rulesDoc(), maxClaimMinor: 100000 }, 'synthetic_offline_no_staff', economy, facilityCatalog);
  assert.equal(computeOfflineAccrual(base({ rules: small })).claimableMinor, 100000);
  assert.throws(() => computeOfflineAccrual(base({ rules: small, pendingMinor: 100001 })), { code: 'failed-precondition' });
});

test('backwards server clock credits nothing instead of failing', () => {
  const a = computeOfflineAccrual(base({ nowMs: T0 - 5000 }));
  assert.equal(a.windowMs, 0); assert.equal(a.claimableMinor, 0); assert.equal(a.capped, false);
});

test('minimum claim window and zero amount are NOT_READY', () => {
  const short = computeOfflineAccrual(base({ nowMs: T0 + 59999 }));
  assert.ok(short.claimableMinor > 0);
  assert.equal(claimNotReady(rules, short, T0 + 59999), true);
  assert.equal(claimNotReady(rules, computeOfflineAccrual(base({ nowMs: T0 + 60000 })), T0 + 60000), false);
  // Frozen pending is claimable even before the anti-spam window.
  const pending = computeOfflineAccrual(base({ nowMs: T0 + 1, pendingMinor: 5 }));
  assert.equal(claimNotReady(rules, pending, T0 + 1), false);
});

test('rebase freezes the old-rate window into pending and moves the anchor', () => {
  const r = rebaseOffline(base({ nowMs: T0 + 2 * H }));
  assert.deepEqual(r, { anchorMs: T0 + 2 * H, pendingMinor: 250000, pendingCreditedMs: 2 * H });
  // Hiring a manager right before a claim cannot earn past hours: the window restarts at the rebase.
  const after = computeOfflineAccrual(base({ staff: cap({ warehouseWorkers: 1, forkliftOperators: 1, warehouseManagers: 1 }),
    anchorMs: r.anchorMs, pendingMinor: r.pendingMinor, pendingCreditedMs: r.pendingCreditedMs, nowMs: r.anchorMs + 1000 }));
  assert.equal(after.creditedMs, 2 * H + 1000);
});

test('rules are strict: premium bonus must be 0, staff pin is null-pair or version+hash, pins must match', () => {
  const bad = [
    d => { d.premiumCapBonusMs = 1; },
    d => { d.staffCatalogHash = 'a'.repeat(64); },
    d => { d.staffCatalogVersion = 'staff_v1'; },
    d => { d.facilityCatalogHash = 'a'.repeat(64); },
    d => { d.economyHash = 'a'.repeat(64); },
    d => { d.policy = 'other'; },
    d => { d.maxClaimMinor = 0; },
    d => { d.minClaimWindowMs = d.baseCapMs + 1; },
    d => { d.baseFeePerLoad = 1.5; },
    d => { d.extra = 1; },
    d => { delete d.arrivalPerQueueSlot; },
    d => { d.arrivalPerQueueSlot = -1; },
  ];
  for (const mutate of bad) {
    const d = rulesDoc(); mutate(d);
    assert.throws(() => validateOfflineRules(d, 'synthetic_offline_no_staff', economy, facilityCatalog), { code: 'failed-precondition' }, mutate.toString());
  }
  const pinned = { ...rulesDoc(), staffCatalogVersion: 'staff_v1', staffCatalogHash: 'a'.repeat(64) };
  assert.equal(validateOfflineRules(pinned, 'synthetic_offline_no_staff', economy, facilityCatalog).staffCatalogVersion, 'staff_v1');
});

test('claim payload accepts only claimSeq', () => {
  assert.deepEqual(claimOfflinePayload({ claimSeq: 7 }), { claimSeq: 7 });
  for (const bad of [{}, { claimSeq: -1 }, { claimSeq: 1.5 }, { claimSeq: '7' }, { claimSeq: 7, awayMs: 1 }, { claimSeq: 7, adRewardId: 'x' }, { claimSeq: 7, amount: 1 }]) {
    assert.throws(() => claimOfflinePayload(bad), { code: 'invalid-argument' });
  }
});

test('mixed operator levels: only the best min(ramps, operators) forklifts count', () => {
  assert.deepEqual(rampLoadsPerHour([6, 10, 8], 2), { loadsPerHour: 18, activeForklifts: 2 });
  assert.deepEqual(rampLoadsPerHour([6], 3), { loadsPerHour: 6, activeForklifts: 1 });
  assert.deepEqual(rampLoadsPerHour([], 3), { loadsPerHour: 0, activeForklifts: 0 });
  const staff = { prepLoadsPerHour: 100, forkliftLoadsPerHour: [6, 10, 8], salaryPerHour: 0, capBonus: false };
  const open = validateOfflineRules({ ...rulesDoc(), arrivalPerQueueSlot: 100 }, 'synthetic_offline_no_staff', economy, facilityCatalog);
  // Two fixed ramps: the level-3 (10) and level-2 (8) operators work, the level-1 one waits for a ramp.
  assert.equal(rateAt({ rules: open, facilityCatalog, staff, structures: [] }, T0).loadsPerHour, 18);
  assert.equal(rateAt({ rules: open, facilityCatalog, staff, structures: [{ type: 'extra_ramp', finishAtMs: 0 }] }, T0).loadsPerHour, 24);
  assert.throws(() => computeOfflineAccrual(base({ staff: { ...staff, forkliftLoadsPerHour: [1.5] } })));
  assert.throws(() => computeOfflineAccrual(base({ staff: { ...staff, capBonus: 1 } })));
});
