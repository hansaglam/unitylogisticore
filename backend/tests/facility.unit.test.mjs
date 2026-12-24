import test from 'node:test';
import assert from 'node:assert/strict';
import { Timestamp } from 'firebase-admin/firestore';
import { validateConfig } from '../functions/lib/economyModel.js';
import {
  validateFacilityCatalog, facilityCatalogHash, checkPlacement, facilityCapacity, isClaimed, materialize, validateFacilityState, structureSlot,
  structureIdFor, placePayload, structureIdPayload, cancelRefund, nextBuilds, structureRecord, isEffectivelyCompleted, activeConstruction,
  overlaps, contains, STRUCTURE_TYPES, EFFECT_KEYS,
} from '../functions/lib/facilityModel.js';
import { devFacilityCatalogDocument, DELIVERY_NET_UNIT_MINOR } from '../functions/lib/devFacilityCatalog.js';
import { cancelPayload, utcDay } from '../functions/lib/facilityModel.js';
import { warehouseBonusBps } from '../functions/lib/warehouseBonus.js';

const economy = validateConfig({
  schemaVersion: 1, version: 'synthetic_economy_v1', approval: 'synthetic_emulator_only', currency: 'LGC', scale: 2,
  maxBalance: 100000000000, startingBalance: 1500000, maxXp: 1000000, initialXp: 0,
  thresholds: [0, 100, 300, 600, 1000, 1500, 2100, 2800, 3600, 4500], rulesVersion: 'synthetic_v1',
}, 'synthetic_economy_v1');
const V = 'lc_dev_facility_v4';
const doc = () => structuredClone(devFacilityCatalogDocument(economy));
const catalog = validateFacilityCatalog(doc(), V, economy);
const CO = 'co_synthetic';
const NOW = 1_800_000_000_000;

function structure(type, ordinal, seq, placedMs, extra = {}) {
  const tier = catalog.structures.find(s => s.type === type).tiers[ordinal - 1];
  const structureId = structureIdFor(CO, type, ordinal, seq);
  return { structureId, placementSeq: seq, type, ordinal, status: 'under_construction', price: tier.price,
    durationMs: tier.durationMs, placedAt: Timestamp.fromMillis(placedMs), finishAt: Timestamp.fromMillis(placedMs + tier.durationMs),
    completedAt: null, xpClaimed: false, sourceId: `facility_build_${structureId}`, ...extra };
}
function stateDoc(structures, placementSeq = structures.length) {
  return { schemaVersion: 2, companyId: CO, catalogVersion: catalog.version, catalogHash: facilityCatalogHash(catalog),
    layoutVersion: catalog.version, facilityCityId: 'ankara', placementSeq, structures: structures.map(structureRecord),
    createdAt: Timestamp.fromMillis(NOW - 1e6), updatedAt: Timestamp.fromMillis(NOW - 1e6) };
}
const intent = (structureType, ordinal) => ({ structureType, ordinal });

test('dev catalog validates and pins the canonical economy; hash is stable', () => {
  assert.deepEqual(STRUCTURE_TYPES, ['extra_ramp', 'cold_room']);
  assert.deepEqual(EFFECT_KEYS, ['loadingDocks', 'queueSlots', 'coldRoom']);
  assert.equal(catalog.structures.map(s => s.type).join(','), 'extra_ramp,cold_room');
  assert.equal(facilityCatalogHash(catalog), facilityCatalogHash(validateFacilityCatalog(doc(), V, economy)));
  assert.match(facilityCatalogHash(catalog), /^[a-f0-9]{64}$/);
  const otherEconomy = validateConfig({ ...economy, startingBalance: 1 }, economy.version);
  assert.throws(() => validateFacilityCatalog(doc(), V, otherEconomy), { code: 'failed-precondition' });
});

test('v3.1 geometry matches FACILITY_CONTRACT §0.3 exactly', () => {
  assert.equal(catalog.schemaVersion, 3);
  assert.equal(catalog.plotId, 'starter_46x24');
  assert.deepEqual(catalog.grid, { width: 46, height: 24 });
  assert.equal(catalog.cellMeters, 2);
  assert.equal(catalog.starterCityId, 'ankara');
  assert.deepEqual(catalog.building, { x: 17, y: 1, w: 12, h: 8 }); // 24 x 16 m
  assert.equal(catalog.dockFace, 'south');
  assert.deepEqual(catalog.gate, { x: 0, y: 19, w: 1, h: 4 });
  assert.deepEqual(catalog.coldRoomSlot, { x: 13, y: 2, w: 4, h: 6 });
  assert.deepEqual(catalog.closedZones, [
    { zoneId: 'entry_lane', x: 0, y: 19, w: 45, h: 2 },
    { zoneId: 'exit_lane', x: 0, y: 21, w: 45, h: 2 },
    { zoneId: 'waiting_yard', x: 2, y: 11, w: 18, h: 8 },
    { zoneId: 'dock_apron', x: 20, y: 11, w: 25, h: 8 },
  ]);
  assert.deepEqual(catalog.dockSlots.map(d => [d.slot, d.ramp.x, d.ramp.y, d.bay.x, d.bay.y, d.waiting.x, d.waiting.y, d.fixed]), [
    [1, 22, 9, 22, 11, 18, 11, true], [2, 26, 9, 26, 11, 14, 11, true], [3, 30, 9, 30, 11, 10, 11, false],
    [4, 34, 9, 34, 11, 6, 11, false], [5, 38, 9, 38, 11, 2, 11, false]]);
  assert.deepEqual(catalog.dockSlots.map(d => d.wing), [null, null,
    { x: 29, y: 3, w: 4, h: 6 }, { x: 33, y: 3, w: 4, h: 6 }, { x: 37, y: 3, w: 4, h: 6 }]);
  for (const d of catalog.dockSlots) {
    assert.deepEqual([d.ramp.w, d.ramp.h, d.bay.w, d.bay.h, d.waiting.w, d.waiting.h], [2, 2, 2, 8, 2, 8]);
    assert.ok(!catalog.closedZones.some(z => overlaps(z, d.ramp)), 'ramp outside closed zones');
    assert.ok(catalog.closedZones.some(z => contains(z, d.bay)) && catalog.closedZones.some(z => contains(z, d.waiting)));
  }
  // Ramp pitch 4 cells: 2-cell ramps with 2-cell (4 m) gaps; waiting slots keep the same 4 m safe gap.
  for (let i = 1; i < 5; i++) {
    assert.equal(catalog.dockSlots[i].ramp.x - catalog.dockSlots[i - 1].ramp.x, 4);
    assert.equal(catalog.dockSlots[i - 1].waiting.x - catalog.dockSlots[i].waiting.x, 4);
  }
  assert.ok(!catalog.closedZones.some(z => overlaps(z, catalog.coldRoomSlot)));
  assert.ok(!overlaps(catalog.building, catalog.coldRoomSlot));
});

test('catalog rejects extra/missing fields, removed types, wrong effects, overlaps with closed zones', () => {
  const mutations = [
    d => { d.extra = 1; },
    d => { delete d.cancelRefundBps; },
    d => { d.schemaVersion = 2; },
    d => { d.version = 'other'; },
    d => { d.grid.width = 65; },
    d => { d.grid.width = 15.5; },
    d => { d.cellMeters = 3; },
    d => { d.dockFace = 'north'; },
    d => { d.starterCityId = 'bad id'; },
    d => { d.cancelRefundBps = 10001; },
    d => { d.maxConstructionQueue = 2; },
    d => { d.structures[0].tiers[0].price = 0; },
    d => { d.structures[0].tiers[0].price = '1550000'; },
    d => { d.structures[0].tiers[0].durationMs = 999; },
    d => { d.structures[0].tiers[0].requiredLevel = 11; },
    d => { d.structures[0].tiers[1].ordinal = 3; },
    d => { d.structures[0].tiers.pop(); },                  // ramp tiers must fill the 3 free dock slots
    d => { d.structures[1].tiers.push({ ...d.structures[1].tiers[0], ordinal: 2 }); }, // cold room is single
    d => { d.structures[0].type = 'waiting_area'; },
    d => { d.structures[1].type = 'storage_section'; },
    d => { d.structures.reverse(); },
    d => { d.structures[0].effects.loadingDocks = 2; },
    d => { d.structures[0].effects.queueSlots = 0; },      // ramp count must equal queue slots
    d => { d.structures[1].effects.coldRoom = 0; },
    d => { d.structures[0].effects.storageUnits = 0; },
    d => { d.structures[0].footprint = { w: 2, h: 2 }; },
    d => { d.structures.pop(); },
    d => { d.dockSlots.pop(); },
    d => { d.dockSlots[1].slot = 3; },
    d => { d.dockSlots[2].fixed = true; d.dockSlots[1].fixed = false; },
    d => { d.dockSlots[0].ramp.y = 10; },                   // not on the dock face
    d => { d.dockSlots[0].bay.x = 7; },                     // bay must sit under its ramp
    d => { d.dockSlots[4].waiting = { x: 0, y: 11, w: 2, h: 8 }; }, // waiting outside a closed zone
    d => { d.dockSlots[1].waiting = d.dockSlots[0].waiting; },      // two trucks on one waiting cell
    d => { d.coldRoomSlot = { x: 13, y: 5, w: 4, h: 7 }; }, // on the waiting yard
    d => { d.coldRoomSlot = { x: 1, y: 2, w: 4, h: 4 }; },  // not attached to the building
    d => { d.closedZones = d.closedZones.filter(z => z.zoneId !== 'entry_lane'); },
    d => { d.closedZones = d.closedZones.filter(z => z.zoneId !== 'exit_lane'); },
    d => { d.closedZones.push({ zoneId: 'kiosk', x: 22, y: 9, w: 1, h: 1 }); }, // closes a ramp cell
    d => { d.closedZones.push({ zoneId: 'kiosk', x: 30, y: 5, w: 1, h: 1 }); }, // closes a wing cell
    d => { d.closedZones[1].zoneId = 'entry_lane'; },
    d => { delete d.gate; },
    d => { d.gate = { x: 1, y: 19, w: 1, h: 4 }; },             // not on the plot edge
    d => { d.gate = { x: 0, y: 19, w: 1, h: 2 }; },             // the exit lane must end in the gate too
    d => { d.gate = { x: 0, y: 17, w: 1, h: 6 }; },             // gate cells off the lanes
    d => { d.dockSlots[0].wing = { x: 29, y: 3, w: 4, h: 6 }; },  // fixed slots have no wing
    d => { d.dockSlots[2].wing = null; },                       // every extra slot grows the building
    d => { delete d.dockSlots[2].wing; },
    d => { d.dockSlots[2].wing = { x: 30, y: 3, w: 4, h: 6 }; },  // wing detached from the building
    d => { d.dockSlots[3].wing = { x: 33, y: 3, w: 4, h: 5 }; },  // wing not flush with the dock face
    d => { d.dockSlots[2].ramp.x = 28; d.dockSlots[2].bay.x = 28; },  // ramp off its wing
    d => { d.dockSlots[1].ramp.x = 25; d.dockSlots[1].bay.x = 25; },  // ramp gap below one truck width
    d => { d.dockSlots[0].waiting = { x: 19, y: 11, w: 2, h: 8 }; },  // no safe gap between parked trucks
    d => { d.dockSlots[1].waiting = { x: 16, y: 11, w: 2, h: 8 }; },  // waiting slots touching
    d => { d.approval = 'production'; },
    d => { delete d.plotId; },
    d => { d.adCancelRefund.refundBps = 4999; },
  ];
  for (const mutate of mutations) {
    const d = doc(); mutate(d);
    assert.throws(() => validateFacilityCatalog(d, V, economy), { code: 'failed-precondition' }, mutate.toString());
  }
});

test('server assigns slots: extra ramp n -> dock slot 2+n, cold room -> its slot', () => {
  assert.deepEqual(structureSlot(catalog, 'extra_ramp', 1), { slot: 3, rect: { x: 30, y: 9, w: 2, h: 2 } });
  assert.deepEqual(structureSlot(catalog, 'extra_ramp', 3), { slot: 5, rect: { x: 38, y: 9, w: 2, h: 2 } });
  assert.deepEqual(structureSlot(catalog, 'cold_room', 1), { slot: null, rect: { x: 13, y: 2, w: 4, h: 6 } });
  assert.throws(() => structureSlot(catalog, 'extra_ramp', 4), { code: 'failed-precondition' });
});

test('placement checks follow contract order and return fixed public codes', () => {
  const empty = validateFacilityState(stateDoc([]), CO, catalog);
  const ok = (i, level = 10, balance = 1e9) => checkPlacement(catalog, empty, i, level, balance, NOW);
  assert.equal(ok(intent('extra_ramp', 1)).code, null);
  assert.equal(ok(intent('extra_ramp', 1)).tier.price, 1550000);
  assert.equal(ok(intent('extra_ramp', 1)).slot, 3);
  assert.equal(ok(intent('extra_ramp', 2)).code, 'FACILITY_STALE');
  assert.equal(ok(intent('extra_ramp', 1), 2).code, 'FACILITY_LOCKED');
  assert.equal(ok(intent('cold_room', 1), 3).code, 'FACILITY_LOCKED');
  assert.equal(ok(intent('cold_room', 1), 4).code, null);
  assert.equal(ok(intent('extra_ramp', 1), 10, 1549999).code, 'INSUFFICIENT_FUNDS');
  assert.equal(ok(intent('extra_ramp', 1), 10, 1550000).code, null);
});

test('all three ramps and the cold room fit at once; 5 ramps == 5 queue slots', () => {
  let placed = [], seq = 0;
  for (const def of catalog.structures) def.tiers.forEach((tier, i) => {
    const state = validateFacilityState(stateDoc(placed, seq), CO, catalog);
    assert.equal(checkPlacement(catalog, state, intent(def.type, i + 1), 10, 1e12, NOW + 1e9).code, null, `${def.type} #${i + 1}`);
    placed = [...placed, structure(def.type, i + 1, ++seq, NOW - 1e8)];
  });
  const claimedAll = materialize(validateFacilityState(stateDoc(placed, seq), CO, catalog).structures, NOW).map(x => ({ ...x, xpClaimed: true }));
  const state = validateFacilityState(stateDoc(claimedAll, seq), CO, catalog);
  assert.equal(placed.length, 4);
  assert.deepEqual(facilityCapacity(catalog, state.structures), { loadingDocks: 5, queueSlots: 5, coldRoom: true });
  assert.equal(checkPlacement(catalog, state, intent('extra_ramp', 4), 10, 1e12, NOW).code, 'FACILITY_LIMIT_REACHED');
  assert.equal(checkPlacement(catalog, state, intent('cold_room', 2), 10, 1e12, NOW).code, 'FACILITY_LIMIT_REACHED');
  assert.ok(nextBuilds(catalog, state.structures, 10).every(r => r.limitReached && r.slot === null));
});

test('prices are whole multiples of one early-game delivery net (R1 3100 LGC); durations 3/15/45 min and 20 min', () => {
  assert.equal(DELIVERY_NET_UNIT_MINOR, 310000);
  const ramp = catalog.structures[0].tiers, cold = catalog.structures[1].tiers;
  assert.deepEqual(ramp.map(t => [t.requiredLevel, t.price, t.durationMs, t.xp]),
    [[3, 1550000, 180000, 30], [6, 3100000, 900000, 30], [9, 4650000, 2700000, 30]]);
  assert.deepEqual(cold.map(t => [t.requiredLevel, t.price, t.durationMs, t.xp]), [[4, 2480000, 1200000, 30]]);
  assert.equal(catalog.cancelRefundBps, 5000);
  assert.deepEqual(catalog.adCancelRefund, { refundBps: 10000, dailyLimit: 3 });
  for (const d of catalog.structures) for (const t of d.tiers) assert.equal(t.price % DELIVERY_NET_UNIT_MINOR, 0);
});

test('cancel payload allows only structureId and an optional server-verifiable adRewardId', () => {
  const id = 'b'.repeat(64);
  assert.deepEqual(cancelPayload({ structureId: id }), { structureId: id });
  assert.deepEqual(cancelPayload({ structureId: id, adRewardId: 'ad_1' }), { structureId: id, adRewardId: 'ad_1' });
  for (const bad of [{ structureId: id, adWatched: true }, { structureId: id, adRewardId: '' }, { structureId: id, adRewardId: 'a/b' },
    { structureId: id, adRewardId: 'x'.repeat(129) }, { structureId: id, adRewardId: 'ad', refundBps: 10000 }, { adRewardId: 'ad' }]) {
    assert.throws(() => cancelPayload(bad), { code: 'invalid-argument' });
  }
  assert.equal(utcDay(Date.UTC(2026, 11, 8, 23, 59, 59, 999)), '2026-12-08');
  assert.equal(utcDay(Date.UTC(2026, 11, 9)), '2026-12-09');
});

test('a structure under construction blocks the single queue until finishAt (lazy completion)', () => {
  const ramp = structure('extra_ramp', 1, 1, NOW - 10000); // finishes NOW + 170000
  const state = validateFacilityState(stateDoc([ramp]), CO, catalog);
  assert.equal(checkPlacement(catalog, state, intent('extra_ramp', 1), 10, 1e9, NOW).code, 'FACILITY_STALE');
  assert.equal(checkPlacement(catalog, state, intent('cold_room', 1), 10, 1e9, NOW).code, 'FACILITY_QUEUE_BUSY');
  assert.equal(checkPlacement(catalog, state, intent('cold_room', 1), 10, 1e9, NOW + 170000).code, null);
  assert.equal(activeConstruction(state.structures, NOW + 169999).structureId, ramp.structureId);
  assert.equal(activeConstruction(state.structures, NOW + 170000), undefined);
});

test('capacity counts only claimed structures; a finished but unclaimed ramp or cold room is still a construction site', () => {
  const ramp = structure('extra_ramp', 1, 1, NOW - 180000);  // finishes NOW
  const cold = structure('cold_room', 1, 2, NOW - 1180000);  // finishes NOW + 20000
  const building = validateFacilityState(stateDoc([ramp, cold]), CO, catalog);
  assert.deepEqual(facilityCapacity(catalog, []), { loadingDocks: 2, queueSlots: 2, coldRoom: false });
  assert.deepEqual(facilityCapacity(catalog, building.structures), { loadingDocks: 2, queueSlots: 2, coldRoom: false });
  // Both finished (and even materialized) but not claimed: still nothing counts.
  const finished = materialize(building.structures, NOW + 20000);
  assert.ok(finished.every(x => x.status === 'completed' && !x.xpClaimed));
  assert.deepEqual(facilityCapacity(catalog, finished), { loadingDocks: 2, queueSlots: 2, coldRoom: false });
  // Claimed one by one: each starts counting at its own claim.
  const rampClaimed = finished.map(x => x.type === 'extra_ramp' ? { ...x, xpClaimed: true } : x);
  assert.deepEqual(facilityCapacity(catalog, rampClaimed), { loadingDocks: 3, queueSlots: 3, coldRoom: false });
  const bothClaimed = rampClaimed.map(x => ({ ...x, xpClaimed: true }));
  assert.deepEqual(facilityCapacity(catalog, bothClaimed), { loadingDocks: 3, queueSlots: 3, coldRoom: true });
  assert.equal(isClaimed(finished[0]), false); assert.equal(isClaimed(bothClaimed[0]), true);
});

test('materialize sets completedAt to finishAt, never the materialize time', () => {
  const ramp = structure('extra_ramp', 1, 1, NOW - 180000);
  const [done] = materialize([ramp], NOW + 5_000_000);
  assert.equal(done.status, 'completed');
  assert.equal(done.completedAt.toMillis(), ramp.finishAt.toMillis());
  assert.equal(materialize([ramp], NOW - 1)[0].status, 'under_construction');
  assert.ok(isEffectivelyCompleted(ramp, NOW));
  validateFacilityState(stateDoc([done]), CO, catalog);
});

test('state schema is strict and re-proves integrity', () => {
  const ramp = structure('extra_ramp', 1, 1, NOW);
  const good = stateDoc([ramp]);
  const valid = validateFacilityState(good, CO, catalog);
  assert.equal(valid.facilityCityId, 'ankara');
  const bad = [
    d => { d.schemaVersion = 1; },
    d => { d.companyId = 'co_other'; },
    d => { d.catalogHash = '0'.repeat(64); },
    d => { d.facilityCityId = 'izmir'; },                   // must be the catalog's starter city
    d => { delete d.facilityCityId; },
    d => { d.extra = true; },
    d => { d.structures[0].price = 1; },
    d => { d.structures[0].structureId = '0'.repeat(64); },
    d => { d.structures[0].x = 10; },                        // v3 has no cell fields
    d => { d.structures[0].type = 'waiting_area'; },
    d => { d.structures[0].finishAt = Timestamp.fromMillis(NOW + 1); },
    d => { d.structures[0].xpClaimed = true; },
    d => { d.structures[0].status = 'completed'; },
    d => { d.structures[0].ordinal = 2; },
    d => { d.placementSeq = 0; },
    d => { d.structures.push(d.structures[0]); },
  ];
  for (const mutate of bad) {
    const d = structuredClone({ ...good, structures: good.structures.map(s => ({ ...s })) });
    d.structures.forEach((s, i) => { s.placedAt = good.structures[i].placedAt; s.finishAt = good.structures[i].finishAt; });
    d.createdAt = good.createdAt; d.updatedAt = good.updatedAt;
    mutate(d);
    assert.throws(() => validateFacilityState(d, CO, catalog), { code: 'failed-precondition' }, mutate.toString());
  }
});

test('place payload is exactly {structureType, ordinal}; cells, removed types and economics are rejected', () => {
  assert.deepEqual(placePayload({ structureType: 'extra_ramp', ordinal: 1 }), intent('extra_ramp', 1));
  assert.deepEqual(placePayload({ structureType: 'cold_room', ordinal: 1 }), intent('cold_room', 1));
  for (const extra of ['x', 'y', 'rotation', 'slot', 'price', 'durationMs', 'finishAt', 'level', 'companyId', 'uid', 'structureId']) {
    assert.throws(() => placePayload({ structureType: 'extra_ramp', ordinal: 1, [extra]: 1 }), { code: 'invalid-argument' }, extra);
  }
  for (const bad of [{ ordinal: 0 }, { ordinal: 1.5 }, { ordinal: '1' }, { structureType: 'waiting_area' }, { structureType: 'storage_section' }]) {
    assert.throws(() => placePayload({ structureType: 'extra_ramp', ordinal: 1, ...bad }), { code: 'invalid-argument' });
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

test('nextBuilds shows slot, lock, price strings and nonzero effects only', () => {
  const rows = nextBuilds(catalog, [], 1);
  assert.deepEqual(rows, [
    { structureType: 'extra_ramp', nextOrdinal: 1, slot: 3, price: '1550000', durationMs: 180000, requiredLevel: 3,
      locked: true, limitReached: false, effects: { loadingDocks: 1, queueSlots: 1 },
      depotBonus: { standard: { fromBps: 1500, toBps: 1700 }, coldChain: { fromBps: 500, toBps: 700 } } },
    { structureType: 'cold_room', nextOrdinal: 1, slot: null, price: '2480000', durationMs: 1200000, requiredLevel: 4,
      locked: true, limitReached: false, effects: { coldRoom: 1 },
      depotBonus: { standard: { fromBps: 1500, toBps: 1500 }, coldChain: { fromBps: 500, toBps: 1500 } } },
  ]);
  assert.equal(nextBuilds(catalog, [{ type: 'extra_ramp' }], 6)[0].slot, 4);
});

test('nextBuilds depotBonus equals the settlement rule before and after the build, for every order of building', () => {
  for (let ramps = 0; ramps <= 3; ramps++) for (const cold of [false, true]) {
    const placed = [...Array(ramps).fill({ type: 'extra_ramp' }), ...(cold ? [{ type: 'cold_room' }] : [])];
    const bps = (docks, coldRoom, coldChain) => warehouseBonusBps({ facilityCityId: 'ankara', loadingDocks: docks, coldRoom }, 'ankara', coldChain);
    const change = (docks, coldRoom) => Object.fromEntries([['standard', false], ['coldChain', true]].map(([k, chain]) =>
      [k, { fromBps: bps(2 + ramps, cold, chain), toBps: bps(docks, coldRoom, chain) }]));
    const [ramp, room] = nextBuilds(catalog, placed, 10);
    assert.deepEqual(ramp.depotBonus, ramps === 3 ? null : change(3 + ramps, cold));
    assert.deepEqual(room.depotBonus, cold ? null : change(2 + ramps, true));
  }
});
