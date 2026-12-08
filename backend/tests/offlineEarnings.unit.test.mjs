import test from 'node:test';
import assert from 'node:assert/strict';
import { validateConfig } from '../functions/lib/economyModel.js';
import { validateFacilityCatalog } from '../functions/lib/facilityModel.js';
import { devFacilityCatalogDocument, devOfflineRulesDocument } from '../functions/lib/devFacilityCatalog.js';
import {
  validateOfflineRules, computeOfflineAccrual, rateAt, claimNotReady, rebaseOffline, claimOfflinePayload, NO_STAFF, NO_STAFF_RATES,
} from '../functions/lib/offlineEarningsModel.js';

const economy = validateConfig({
  schemaVersion: 1, version: 'synthetic_economy_v1', approval: 'synthetic_emulator_only', currency: 'LGC', scale: 2,
  maxBalance: 100000000000, startingBalance: 1500000, maxXp: 1000000, initialXp: 0,
  thresholds: [0, 100, 300, 600, 1000, 1500, 2100, 2800, 3600, 4500], rulesVersion: 'synthetic_v1',
}, 'synthetic_economy_v1');
const facilityCatalog = validateFacilityCatalog(devFacilityCatalogDocument(economy), 'lc_dev_facility_v2', economy);
const rulesDoc = () => structuredClone(devOfflineRulesDocument(economy, facilityCatalog));
const rules = validateOfflineRules(rulesDoc(), 'lc_dev_offline_v2', economy, facilityCatalog);
// Candidate STAFF numbers from OFFLINE_EARNINGS_CONTRACT §2 (synthetic; STAFF is Day 5–6).
const staffRates = { workerPrepLoadsPerHour: 4, workerSalaryPerHour: 30000, forkliftRampLoadsPerHour: 6, forkliftSalaryPerHour: 45000, managerSalaryPerHour: 90000 };
const H = 3600000, T0 = 1_800_000_000_000;
const base = (over = {}) => ({ rules, facilityCatalog, staffRates, staff: { warehouseWorkers: 1, forkliftOperators: 1, warehouseManagers: 0 },
  structures: [{ type: 'waiting_area', finishAtMs: T0 - 1 }], anchorMs: T0, nowMs: T0 + 5 * H, pendingMinor: 0, pendingCreditedMs: 0, ...over });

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

test('no staff means zero production (Day 5–6 extension point)', () => {
  const a = computeOfflineAccrual(base({ staff: NO_STAFF, staffRates: NO_STAFF_RATES }));
  assert.equal(a.grossMinor, 0); assert.equal(a.salaryMinor, 0); assert.equal(a.claimableMinor, 0);
  assert.equal(claimNotReady(rules, a, T0 + 5 * H), true);
});

test('window splits at finishAt; a structure only counts from its finishAt', () => {
  // Storage section finishes after 1 h: fee 50000 -> 60000 for the remaining 3 credited hours.
  const a = computeOfflineAccrual(base({ structures: [{ type: 'waiting_area', finishAtMs: T0 - 1 }, { type: 'storage_section', finishAtMs: T0 + H }] }));
  assert.equal(a.segments.length, 2);
  assert.equal(a.segments[0].feePerLoad, 50000);
  assert.equal(a.segments[1].feePerLoad, 60000);
  assert.equal(a.grossMinor, 4 * 50000 * 1 + 4 * 60000 * 3);
  // A structure finishing after the credited window never contributes.
  const late = computeOfflineAccrual(base({ structures: [{ type: 'storage_section', finishAtMs: T0 + 4 * H + 1 }] }));
  assert.equal(late.segments.length, 1);
});

test('rate is the minimum of ramp, preparation and arrival capacity', () => {
  const r = s => rateAt({ rules, facilityCatalog, staffRates, staff: s.staff, structures: s.structures }, T0);
  // Ramp bound: 1 fixed ramp, 3 operators -> min(1,3)*6 = 6; workers 3 -> 12; arrival 6 -> 6.
  assert.equal(r({ staff: { warehouseWorkers: 3, forkliftOperators: 3, warehouseManagers: 0 }, structures: [] }).loadsPerHour, 6);
  // Extra ramp + waiting area: ramps 2 -> 12, workers 3 -> 12, arrival 6+3 = 9 -> 9.
  assert.equal(r({ staff: { warehouseWorkers: 3, forkliftOperators: 3, warehouseManagers: 0 },
    structures: [{ type: 'extra_ramp', finishAtMs: T0 }, { type: 'waiting_area', finishAtMs: T0 }] }).loadsPerHour, 9);
  // No operators -> nothing leaves the dock.
  assert.equal(r({ staff: { warehouseWorkers: 3, forkliftOperators: 0, warehouseManagers: 0 }, structures: [] }).loadsPerHour, 0);
});

test('manager adds cap bonus; credited time is the earliest part of the absence', () => {
  const a = computeOfflineAccrual(base({ staff: { warehouseWorkers: 1, forkliftOperators: 1, warehouseManagers: 1 }, nowMs: T0 + 10 * H }));
  assert.equal(a.capMs, 8 * H);
  assert.equal(a.windowEndMs, T0 + 8 * H);
  assert.equal(a.salaryMinor, (75000 + 90000) * 8);
  assert.equal(a.grossMinor, 4 * 50000 * 8);
  assert.equal(a.windowNetMinor, 1600000 - 1320000);
});

test('negative window net floors at zero; wallet never decreases', () => {
  const a = computeOfflineAccrual(base({ staff: { warehouseWorkers: 0, forkliftOperators: 0, warehouseManagers: 1 } }));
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
  const small = validateOfflineRules({ ...rulesDoc(), maxClaimMinor: 100000 }, 'lc_dev_offline_v2', economy, facilityCatalog);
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
  const after = computeOfflineAccrual(base({ staff: { warehouseWorkers: 1, forkliftOperators: 1, warehouseManagers: 1 },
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
  ];
  for (const mutate of bad) {
    const d = rulesDoc(); mutate(d);
    assert.throws(() => validateOfflineRules(d, 'lc_dev_offline_v2', economy, facilityCatalog), { code: 'failed-precondition' }, mutate.toString());
  }
  const pinned = { ...rulesDoc(), staffCatalogVersion: 'staff_v1', staffCatalogHash: 'a'.repeat(64) };
  assert.equal(validateOfflineRules(pinned, 'lc_dev_offline_v2', economy, facilityCatalog).staffCatalogVersion, 'staff_v1');
});

test('claim payload accepts only claimSeq', () => {
  assert.deepEqual(claimOfflinePayload({ claimSeq: 7 }), { claimSeq: 7 });
  for (const bad of [{}, { claimSeq: -1 }, { claimSeq: 1.5 }, { claimSeq: '7' }, { claimSeq: 7, awayMs: 1 }, { claimSeq: 7, adRewardId: 'x' }, { claimSeq: 7, amount: 1 }]) {
    assert.throws(() => claimOfflinePayload(bad), { code: 'invalid-argument' });
  }
});
