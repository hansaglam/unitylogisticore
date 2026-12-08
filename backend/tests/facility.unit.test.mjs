import test from 'node:test';
import assert from 'node:assert/strict';
import { Timestamp } from 'firebase-admin/firestore';
import { validateConfig } from '../functions/lib/economyModel.js';
import {
  validateFacilityCatalog, facilityCatalogHash, footprintRect, checkPlacement, facilityCapacity, materialize, validateFacilityState,
  structureIdFor, placePayload, structureIdPayload, cancelRefund, nextBuilds, structureRecord, isEffectivelyCompleted, activeConstruction,
} from '../functions/lib/facilityModel.js';
import { devFacilityCatalogDocument } from '../functions/lib/devFacilityCatalog.js';

const economy = validateConfig({
  schemaVersion: 1, version: 'synthetic_economy_v1', approval: 'synthetic_emulator_only', currency: 'LGC', scale: 2,
  maxBalance: 100000000000, startingBalance: 1500000, maxXp: 1000000, initialXp: 0,
  thresholds: [0, 100, 300, 600, 1000, 1500, 2100, 2800, 3600, 4500], rulesVersion: 'synthetic_v1',
}, 'synthetic_economy_v1');
const doc = () => structuredClone(devFacilityCatalogDocument(economy));
const catalog = validateFacilityCatalog(doc(), 'lc_dev_facility_v1', economy);
const CO = 'co_synthetic';
const NOW = 1_800_000_000_000;

function structure(type, ordinal, seq, x, y, rotation, placedMs, extra = {}) {
  const tier = catalog.structures.find(s => s.type === type).tiers[ordinal - 1];
  const structureId = structureIdFor(CO, type, ordinal, seq);
  return { structureId, placementSeq: seq, type, ordinal, x, y, rotation, status: 'under_construction', price: tier.price,
    durationMs: tier.durationMs, placedAt: Timestamp.fromMillis(placedMs), finishAt: Timestamp.fromMillis(placedMs + tier.durationMs),
    completedAt: null, xpClaimed: false, sourceId: `facility_build_${structureId}`, ...extra };
}
function stateDoc(structures, placementSeq = structures.length) {
  return { schemaVersion: 1, companyId: CO, catalogVersion: catalog.version, catalogHash: facilityCatalogHash(catalog),
    layoutVersion: catalog.version, placementSeq, structures: structures.map(structureRecord),
    createdAt: Timestamp.fromMillis(NOW - 1e6), updatedAt: Timestamp.fromMillis(NOW - 1e6) };
}
const intent = (structureType, ordinal, x, y, rotation = 0) => ({ structureType, ordinal, x, y, rotation });

test('dev catalog validates and pins the canonical economy; hash is stable', () => {
  assert.equal(catalog.structures.map(s => s.type).join(','), 'extra_ramp,waiting_area,storage_section');
  assert.equal(facilityCatalogHash(catalog), facilityCatalogHash(validateFacilityCatalog(doc(), 'lc_dev_facility_v1', economy)));
  assert.match(facilityCatalogHash(catalog), /^[a-f0-9]{64}$/);
  const otherEconomy = validateConfig({ ...economy, startingBalance: 1 }, economy.version);
  assert.throws(() => validateFacilityCatalog(doc(), 'lc_dev_facility_v1', otherEconomy), { code: 'failed-precondition' });
});

test('catalog rejects extra/missing fields, floats, string numbers, unknown types, free builds and overlaps', () => {
  const mutations = [
    d => { d.extra = 1; },
    d => { delete d.cancelRefundBps; },
    d => { d.version = 'other'; },
    d => { d.grid.width = 33; },
    d => { d.grid.width = 15.5; },
    d => { d.cancelRefundBps = 10001; },
    d => { d.maxConstructionQueue = 2; },
    d => { d.structures[0].tiers[0].price = 0; },
    d => { d.structures[0].tiers[0].price = '1500000'; },
    d => { d.structures[0].tiers[0].durationMs = 999; },
    d => { d.structures[0].tiers[0].durationMs = 604800001; },
    d => { d.structures[0].tiers[0].requiredLevel = 11; },
    d => { d.structures[0].tiers[1].ordinal = 3; },
    d => { d.structures[0].type = 'helipad'; },
    d => { d.structures[1].type = 'extra_ramp'; },
    d => { d.structures[0].zone = 'roof'; },
    d => { d.structures[0].allowedRotations = [45]; },
    d => { d.structures[0].allowedRotations = [0, 0]; },
    d => { d.structures[0].effects.bonus = 1; },
    d => { d.structures[0].effects.loadingDocks = -1; },
    d => { d.structures.pop(); },
    d => { d.fixed[1].x = 2; d.fixed[1].y = 4; },
    d => { d.zones.dock[0].h = 13; },
    d => { d.zones.yard = []; },
    d => { d.approval = 'production'; },
  ];
  for (const mutate of mutations) {
    const d = doc(); mutate(d);
    assert.throws(() => validateFacilityCatalog(d, 'lc_dev_facility_v1', economy), { code: 'failed-precondition' }, mutate.toString());
  }
});

test('rotation swaps the footprint; anchor stays top-left', () => {
  assert.deepEqual(footprintRect(catalog, 'waiting_area', 8, 0, 0), { x: 8, y: 0, w: 3, h: 2 });
  assert.deepEqual(footprintRect(catalog, 'waiting_area', 8, 0, 90), { x: 8, y: 0, w: 2, h: 3 });
  assert.deepEqual(footprintRect(catalog, 'waiting_area', 8, 0, 180), { x: 8, y: 0, w: 3, h: 2 });
  assert.deepEqual(footprintRect(catalog, 'waiting_area', 8, 0, 270), { x: 8, y: 0, w: 2, h: 3 });
});

test('placement checks follow contract order and return fixed public codes', () => {
  const empty = validateFacilityState(stateDoc([]), CO, catalog);
  const ok = (i, level = 10, balance = 1e9) => checkPlacement(catalog, empty, i, level, balance, NOW);
  assert.equal(ok(intent('extra_ramp', 1, 6, 3)).code, null);
  assert.equal(ok(intent('extra_ramp', 1, 6, 3)).tier.price, 1500000);
  assert.equal(ok(intent('extra_ramp', 2, 6, 3)).code, 'FACILITY_STALE');
  assert.equal(ok(intent('extra_ramp', 1, 6, 3), 2).code, 'FACILITY_LOCKED');
  assert.equal(ok(intent('waiting_area', 1, 8, 0), 1).code, null);
  assert.equal(ok(intent('extra_ramp', 1, 6, 3, 90)).code, 'FACILITY_PLACEMENT_INVALID'); // rotation not allowed
  assert.equal(ok(intent('extra_ramp', 1, 8, 3)).code, 'FACILITY_PLACEMENT_INVALID'); // outside dock zone
  assert.equal(ok(intent('extra_ramp', 1, 6, 10)).code, 'FACILITY_PLACEMENT_INVALID'); // off grid
  assert.equal(ok(intent('waiting_area', 1, 14, 0)).code, 'FACILITY_PLACEMENT_INVALID'); // 14+3 > 16
  assert.equal(ok(intent('waiting_area', 1, 14, 0, 90)).code, null); // rotated fits
  assert.equal(ok(intent('storage_section', 1, 3, 2)).code, 'FACILITY_PLACEMENT_INVALID'); // straddles storage/building
  assert.equal(ok(intent('extra_ramp', 1, 6, 1)).code, 'FACILITY_CELL_OCCUPIED'); // starter ramp
  assert.equal(ok(intent('extra_ramp', 1, 6, 3), 10, 1499999).code, 'INSUFFICIENT_FUNDS');
  assert.equal(ok(intent('extra_ramp', 1, 6, 3), 10, 1500000).code, null);
});

test('existing structures (also under construction) occupy cells and block the single queue', () => {
  const ramp = structure('extra_ramp', 1, 1, 6, 3, 0, NOW - 10000); // finishes NOW + 80000
  const state = validateFacilityState(stateDoc([ramp]), CO, catalog);
  assert.equal(checkPlacement(catalog, state, intent('extra_ramp', 2, 6, 4), 10, 1e9, NOW).code, 'FACILITY_CELL_OCCUPIED');
  assert.equal(checkPlacement(catalog, state, intent('extra_ramp', 1, 6, 6), 10, 1e9, NOW).code, 'FACILITY_STALE');
  assert.equal(checkPlacement(catalog, state, intent('waiting_area', 1, 8, 0), 10, 1e9, NOW).code, 'FACILITY_QUEUE_BUSY');
  // Lazy completion: once finishAt passes, queue frees without any persisted transition.
  assert.equal(checkPlacement(catalog, state, intent('waiting_area', 1, 8, 0), 10, 1e9, NOW + 80000).code, null);
  assert.equal(activeConstruction(state.structures, NOW + 79999).structureId, ramp.structureId);
  assert.equal(activeConstruction(state.structures, NOW + 80000), undefined);
});

test('limit is reached after the last tier', () => {
  const s = [1, 2, 3].map(o => structure('waiting_area', o, o, 8, (o - 1) * 2, 0, NOW - 1e8));
  const state = validateFacilityState(stateDoc(s), CO, catalog);
  assert.equal(checkPlacement(catalog, state, intent('waiting_area', 4, 8, 8), 10, 1e9, NOW).code, 'FACILITY_LIMIT_REACHED');
  assert.equal(nextBuilds(catalog, state.structures, 10).find(r => r.structureType === 'waiting_area').limitReached, true);
});

test('capacity counts only effectively completed structures; fixed ramp is a loading dock', () => {
  const ramp = structure('extra_ramp', 1, 1, 6, 3, 0, NOW - 90000);  // finishes NOW
  const wait = structure('waiting_area', 1, 2, 8, 0, 0, NOW - 10000); // finishes NOW + 20000
  const state = validateFacilityState(stateDoc([ramp, wait]), CO, catalog);
  assert.deepEqual(facilityCapacity(catalog, state.structures, NOW - 1), { loadingDocks: 1, queueSlots: 0, storageUnits: 0 });
  assert.deepEqual(facilityCapacity(catalog, state.structures, NOW), { loadingDocks: 2, queueSlots: 0, storageUnits: 0 });
  assert.deepEqual(facilityCapacity(catalog, state.structures, NOW + 20000), { loadingDocks: 2, queueSlots: 2, storageUnits: 0 });
});

test('materialize sets completedAt to finishAt, never the materialize time', () => {
  const ramp = structure('extra_ramp', 1, 1, 6, 3, 0, NOW - 90000);
  const [done] = materialize([ramp], NOW + 5_000_000);
  assert.equal(done.status, 'completed');
  assert.equal(done.completedAt.toMillis(), ramp.finishAt.toMillis());
  assert.equal(materialize([ramp], NOW - 1)[0].status, 'under_construction');
  assert.ok(isEffectivelyCompleted(ramp, NOW));
  // Round-trips through the strict state schema.
  validateFacilityState(stateDoc([done]), CO, catalog);
});

test('state schema is strict and re-proves integrity', () => {
  const ramp = structure('extra_ramp', 1, 1, 6, 3, 0, NOW);
  const good = stateDoc([ramp]);
  validateFacilityState(good, CO, catalog);
  const bad = [
    d => { d.companyId = 'co_other'; },
    d => { d.catalogHash = '0'.repeat(64); },
    d => { d.extra = true; },
    d => { d.structures[0].price = 1; },
    d => { d.structures[0].structureId = '0'.repeat(64); },
    d => { d.structures[0].x = 8; },                          // outside zone
    d => { d.structures[0].finishAt = Timestamp.fromMillis(NOW + 1); },
    d => { d.structures[0].xpClaimed = true; },               // only after completion
    d => { d.structures[0].status = 'completed'; },           // missing completedAt
    d => { d.structures[0].ordinal = 2; },                    // ordinals must be 1..n
    d => { d.placementSeq = 0; },                             // seq beyond state counter
    d => { d.structures.push(d.structures[0]); },             // duplicate / overlap
  ];
  for (const mutate of bad) {
    const d = structuredClone({ ...good, structures: good.structures.map(s => ({ ...s })) });
    d.structures.forEach((s, i) => { s.placedAt = good.structures[i].placedAt; s.finishAt = good.structures[i].finishAt; });
    d.createdAt = good.createdAt; d.updatedAt = good.updatedAt;
    mutate(d);
    assert.throws(() => validateFacilityState(d, CO, catalog), { code: 'failed-precondition' }, mutate.toString());
  }
});

test('payload allowlists reject economic or identity fields', () => {
  assert.deepEqual(placePayload({ structureType: 'extra_ramp', ordinal: 1, x: 6, y: 3, rotation: 0 }), intent('extra_ramp', 1, 6, 3));
  for (const extra of ['price', 'durationMs', 'finishAt', 'level', 'companyId', 'uid', 'structureId', 'zone']) {
    assert.throws(() => placePayload({ structureType: 'extra_ramp', ordinal: 1, x: 6, y: 3, rotation: 0, [extra]: 1 }), { code: 'invalid-argument' });
  }
  for (const bad of [{ rotation: 45 }, { x: -1 }, { y: 1.5 }, { ordinal: 0 }, { structureType: 'helipad' }, { x: '6' }]) {
    assert.throws(() => placePayload({ structureType: 'extra_ramp', ordinal: 1, x: 6, y: 3, rotation: 0, ...bad }), { code: 'invalid-argument' });
  }
  const id = 'a'.repeat(64);
  assert.deepEqual(structureIdPayload({ structureId: id }), { structureId: id });
  for (const bad of [{}, { structureId: 'x' }, { structureId: id, refund: 1 }, { structureId: id.toUpperCase() }]) {
    assert.throws(() => structureIdPayload(bad), { code: 'invalid-argument' });
  }
});

test('cancel refund floors in BigInt', () => {
  assert.equal(cancelRefund(1500000, 10000), 1500000);
  assert.equal(cancelRefund(1500001, 5000), 750000);
  assert.equal(cancelRefund(9007199254740991, 9999), Number(9007199254740991n * 9999n / 10000n));
  assert.equal(cancelRefund(1500000, 0), 0);
});

test('nextBuilds shows lock, price strings and nonzero effects only', () => {
  const rows = nextBuilds(catalog, [], 1);
  const ramp = rows.find(r => r.structureType === 'extra_ramp');
  assert.deepEqual(ramp, { structureType: 'extra_ramp', nextOrdinal: 1, price: '1500000', durationMs: 90000, requiredLevel: 3, w: 2, h: 3,
    allowedRotations: [0, 180], zone: 'dock', locked: true, limitReached: false, effects: { loadingDocks: 1, rampLoadsPerHour: 6 } });
  assert.equal(rows.find(r => r.structureType === 'waiting_area').locked, false);
  assert.deepEqual(rows.find(r => r.structureType === 'storage_section').effects, { storageUnits: 50, feePerLoadBonus: '10000' });
});
