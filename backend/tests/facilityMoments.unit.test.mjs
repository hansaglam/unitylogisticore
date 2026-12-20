// FACILITY_MOMENTS_CONTRACT facility_moments_v1 pure model: one sha256 roll per 20-minute bucket of server time and company id,
// moments active 30 minutes (at most 3 at once), the state filter (§2.1), the Turkish day boundary at 21:00Z, the stored daily
// counter and the payload. Pure: no emulator.
import test from 'node:test';
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import {
  FACILITY_MOMENT_POLICY, FACILITY_MOMENT_RULES, facilityMomentRulesHash, momentById, momentDayKey, momentDto, momentInBucket, momentPayload,
  momentsAt, validateMomentDay, visibleMoments,
} from '../functions/lib/facilityMomentsModel.js';

const MIN = 60000, BUCKET = 20 * MIN;
const code = c => e => { assert.equal(e?.details?.code, c, `${e?.details?.code ?? e} !== ${c}`); return true; };
const FULL = { loadingDocks: 3, forkliftOperators: 1, staff: 4 };
const BARE = { loadingDocks: 2, forkliftOperators: 0, staff: 0 };
const T0 = Date.parse('2026-12-20T09:00:00.000Z');
const b0 = Math.floor(T0 / BUCKET);
const buckets = (n, facility, companyId = 'co_moments') => Array.from({ length: n }, (_, i) => momentInBucket(companyId, facility, b0 + i));

test('policy facility_moments_v1: rules are code constants pinned by their hash', () => {
  assert.equal(FACILITY_MOMENT_POLICY, 'facility_moments_v1');
  assert.deepEqual(FACILITY_MOMENT_RULES, {
    policy: 'facility_moments_v1', bucketMs: 1200000, activeMs: 1800000, maxActive: 3, dailyLimit: 6, dayOffsetMs: 10800000,
    currency: 'LGC', scale: 2,
    types: [
      { type: 'pallet_tipped', anchor: 'ramp', rewardMinor: 15000, rewardXp: 5 },
      { type: 'truck_at_gate', anchor: 'gate', rewardMinor: 10000, rewardXp: 3 },
      { type: 'staff_break', anchor: 'staff', rewardMinor: 10000, rewardXp: 3 },
    ],
  });
  assert.ok(Object.isFrozen(FACILITY_MOMENT_RULES));
  assert.equal(facilityMomentRulesHash(), 'ff765df6db9387a565a1cfd8fdd44661d5262940e107308504c3b2a75ed3f9f1');
});

test('one roll per bucket: sha256("facility_moments_v1|" + companyId + "|" + bucket), big-endian words', () => {
  for (const b of [b0, b0 + 1, b0 + 77]) {
    const h = createHash('sha256').update(`facility_moments_v1|co_moments|${b}`).digest();
    const m = momentInBucket('co_moments', FULL, b);
    const eligible = ['pallet_tipped', 'truck_at_gate', 'staff_break'];
    const type = eligible[h.readUInt32BE(0) % 3];
    const startsAt = b * BUCKET + (h.readUInt32BE(4) % 20) * MIN;
    const index = type === 'pallet_tipped' ? h.readUInt32BE(8) % FULL.loadingDocks : type === 'staff_break' ? h.readUInt32BE(8) % FULL.staff : 0;
    assert.deepEqual(m, { momentId: `fm-${b}`, bucket: b, type, anchor: { kind: { pallet_tipped: 'ramp', truck_at_gate: 'gate', staff_break: 'staff' }[type], index },
      startsAt, endsAt: startsAt + 30 * MIN, rewardMinor: type === 'pallet_tipped' ? 15000 : 10000, rewardXp: type === 'pallet_tipped' ? 5 : 3 });
  }
});

test('same input gives the same moments; another company or another time gives others', () => {
  const t = T0 + 13 * MIN;
  assert.deepEqual(momentsAt('co_moments', FULL, t), momentsAt('co_moments', FULL, t));
  assert.deepEqual(buckets(50, FULL), buckets(50, FULL));
  assert.notDeepEqual(buckets(50, FULL, 'co_moments'), buckets(50, FULL, 'co_other'));
});

test('without staff there is never a staff_break; with staff it appears and anchors to a hired index', () => {
  const none = buckets(2000, { loadingDocks: 5, forkliftOperators: 0, staff: 0 });
  assert.ok(none.every(m => m.type !== 'staff_break'));
  const staffed = buckets(2000, { loadingDocks: 2, forkliftOperators: 0, staff: 3 }).filter(m => m.type === 'staff_break');
  assert.ok(staffed.length > 0);
  assert.ok(staffed.every(m => m.anchor.kind === 'staff' && m.anchor.index >= 0 && m.anchor.index < 3));
  assert.deepEqual(new Set(staffed.map(m => m.anchor.index)), new Set([0, 1, 2]));
});

test('pallet_tipped needs a claimed ramp and a forklift operator', () => {
  for (const facility of [{ loadingDocks: 0, forkliftOperators: 2, staff: 2 }, { loadingDocks: 4, forkliftOperators: 0, staff: 2 }]) {
    assert.ok(buckets(2000, facility).every(m => m.type !== 'pallet_tipped'), JSON.stringify(facility));
  }
  const tipped = buckets(2000, FULL).filter(m => m.type === 'pallet_tipped');
  assert.ok(tipped.length > 0);
  assert.ok(tipped.every(m => m.anchor.kind === 'ramp' && m.anchor.index < FULL.loadingDocks && m.rewardMinor === 15000 && m.rewardXp === 5));
});

test('truck_at_gate is always eligible: every bucket of a bare facility has a gate moment', () => {
  const all = buckets(500, BARE);
  assert.ok(all.every(m => m.type === 'truck_at_gate' && m.anchor.kind === 'gate' && m.anchor.index === 0 && m.rewardMinor === 10000 && m.rewardXp === 3));
});

test('a moment starts inside its bucket and lasts 30 minutes; at most 3 are active at once, ordered by start', () => {
  for (const m of buckets(500, FULL)) {
    assert.ok(m.startsAt >= m.bucket * BUCKET && m.startsAt <= m.bucket * BUCKET + 19 * MIN && m.startsAt % MIN === 0);
    assert.equal(m.endsAt - m.startsAt, 30 * MIN);
  }
  let max = 0;
  for (let t = T0; t < T0 + 3 * 86400000; t += MIN / 2) {
    const active = momentsAt('co_moments', FULL, t);
    max = Math.max(max, active.length);
    assert.ok(active.length <= 3);
    for (const m of active) assert.ok(m.startsAt <= t && t < m.endsAt);
    for (let i = 1; i < active.length; i++) {
      const a = active[i - 1], b = active[i];
      assert.ok(a.startsAt < b.startsAt || (a.startsAt === b.startsAt && a.momentId < b.momentId));
    }
  }
  assert.equal(max, 3);
});

test('momentById finds only an active moment of the current state', () => {
  const t = T0 + 13 * MIN, active = momentsAt('co_moments', FULL, t);
  assert.ok(active.length > 0);
  for (const m of active) assert.deepEqual(momentById('co_moments', FULL, m.momentId, t), m);
  const first = active[0];
  assert.equal(momentById('co_moments', FULL, first.momentId, first.endsAt), null);
  assert.equal(momentById('co_moments', FULL, first.momentId, first.startsAt - 1), null);
  assert.equal(momentById('co_moments', FULL, `fm-${b0 + 10}`, t), null);
  // A staff_break of a staffed facility is not active once the last employee is gone (its bucket rolls among the remaining types).
  const staffBreak = buckets(2000, FULL).find(m => m.type === 'staff_break');
  const during = staffBreak.startsAt;
  assert.equal(momentById('co_moments', FULL, staffBreak.momentId, during).type, 'staff_break');
  assert.notEqual(momentById('co_moments', { ...FULL, staff: 0, forkliftOperators: 0 }, staffBreak.momentId, during).type, 'staff_break');
});

test('Turkish day: the boundary is 21:00:00.000Z', () => {
  assert.equal(momentDayKey(Date.parse('2026-12-20T20:59:59.999Z')), '2026-12-20');
  assert.equal(momentDayKey(Date.parse('2026-12-20T21:00:00.000Z')), '2026-12-21');
  assert.equal(momentDayKey(Date.parse('2026-12-20T00:00:00.000Z')), '2026-12-20');
  assert.equal(momentDayKey(Date.parse('2026-12-19T21:00:00.000Z')), '2026-12-20');
});

test('stored daily counter: strict {schemaVersion, resolvedIds, count}, count = resolvedIds.length <= 6, else FAILED_PRECONDITION', () => {
  assert.deepEqual(validateMomentDay(undefined), { resolvedIds: [], count: 0 });
  assert.deepEqual(validateMomentDay({ schemaVersion: 1, resolvedIds: ['fm-1', 'fm-2'], count: 2 }), { resolvedIds: ['fm-1', 'fm-2'], count: 2 });
  const six = ['fm-1', 'fm-2', 'fm-3', 'fm-4', 'fm-5', 'fm-6'];
  assert.equal(validateMomentDay({ schemaVersion: 1, resolvedIds: six, count: 6 }).count, 6);
  for (const bad of [
    { schemaVersion: 1, resolvedIds: ['fm-1'], count: 2 },
    { schemaVersion: 1, resolvedIds: [...six, 'fm-7'], count: 7 },
    { schemaVersion: 2, resolvedIds: [], count: 0 },
    { schemaVersion: 1, resolvedIds: ['fm-1', 'fm-1'], count: 2 },
    { schemaVersion: 1, resolvedIds: ['moment'], count: 1 },
    { schemaVersion: 1, resolvedIds: [], count: 0, extra: true },
    { schemaVersion: 1, count: 0 },
  ]) assert.throws(() => validateMomentDay(bad), code('FAILED_PRECONDITION'), JSON.stringify(bad));
});

test('visible moments: resolved ones are dropped, and none once the daily limit is reached', () => {
  const t = T0 + 13 * MIN, active = momentsAt('co_moments', FULL, t);
  assert.ok(active.length >= 2);
  assert.deepEqual(visibleMoments(active, new Set(), 0), active);
  assert.deepEqual(visibleMoments(active, new Set([active[0].momentId]), 1), active.slice(1));
  assert.deepEqual(visibleMoments(active, new Set(), 5), active);
  assert.deepEqual(visibleMoments(active, new Set(), 6), []);
});

test('moment DTO: money as a minor-unit string, ISO times, currency and scale', () => {
  const m = momentInBucket('co_moments', FULL, b0);
  assert.deepEqual(momentDto(m), { momentId: m.momentId, type: m.type, anchor: m.anchor, startsAt: new Date(m.startsAt).toISOString(),
    endsAt: new Date(m.endsAt).toISOString(), rewardMinor: String(m.rewardMinor), rewardXp: m.rewardXp, currency: 'LGC', scale: 2 });
});

test('payload: exactly {momentId} matching ^fm-[0-9]{1,15}$, else INVALID_ARGUMENT', () => {
  assert.deepEqual(momentPayload({ momentId: 'fm-1477470' }), { momentId: 'fm-1477470' });
  for (const bad of [{}, { momentId: 'fm-' }, { momentId: 'fm-1234567890123456' }, { momentId: 'fm-12a' }, { momentId: 12 },
    { momentId: 'fm-1', extra: 1 }, null, []]) assert.throws(() => momentPayload(bad), code('INVALID_ARGUMENT'), JSON.stringify(bad));
});
