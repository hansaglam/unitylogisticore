// CITY_UNLOCK_CONTRACT §6a selectHeadquarters (Ş3) against the in-memory Firestore: once per player; a legacy player's
// facility (ramps, cold room, staff, offline earnings) moves to the HQ unchanged; a new player's starter facility is at the HQ.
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
const C = await import('../functions/lib/cities.js');
const { readFoundation } = await import('../functions/lib/company.js');
const { freeNeighbourCityIds } = await import('../functions/lib/cityUnlockModel.js');
const { trRoadNetwork } = await import('../functions/lib/roadNetworkModel.js');

const UID = 'synthetic-hq-player';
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


const select = (s, cityId, key = `hq_${cityId}`) => s.cmd(C.selectHeadquartersCommand, key, { cityId });
const facts = s => s.db.runTransaction(async tx => {
  const state = await readFoundation(tx, s.db, UID);
  return F.warehouseInputs(await F.readFacility(tx, s.db, state), (await C.readCityState(tx, state))?.headquartersCityId ?? null);
});

test('selectHeadquarters: creates the city state with the two free neighbours; replay returns the receipt', async () => {
  const s = await setup({ provision: false });
  const out = await select(s, 'tr-50-nevsehir', 'hq');
  assert.deepEqual(out.result, { headquartersCityId: 'tr-50-nevsehir', freeNeighbourCityIds: ['tr-68-aksaray', 'tr-38-kayseri'], openCityCount: 11 });
  const doc = s.db.get(`v2Companies/${CO}/state/cities`);
  assert.deepEqual(C.validateCityState(doc), { headquartersCityId: 'tr-50-nevsehir', freeNeighbourCityIds: ['tr-68-aksaray', 'tr-38-kayseri'], unlockedCityIds: [] });
  assert.deepEqual(await select(s, 'tr-50-nevsehir', 'hq'), out, 'same key: original result');
  const balance = s.balance();
  assert.equal(balance, 100000000, 'free');
  // A start city is a valid HQ: open set stays 8 + 2.
  const ankara = await setup({ provision: false });
  assert.deepEqual((await select(ankara, 'tr-06-ankara')).result,
    { headquartersCityId: 'tr-06-ankara', freeNeighbourCityIds: freeNeighbourCityIds(trRoadNetwork(), 'tr-06-ankara'), openCityCount: 10 });
});

test('selectHeadquarters: once per player; refusals write nothing', async () => {
  const s = await setup({ provision: false });
  await select(s, 'tr-50-nevsehir');
  const before = new Map(s.db.docs);
  await assert.rejects(select(s, 'tr-34-istanbul', 'second'), code('HEADQUARTERS_ALREADY_SELECTED'));
  await assert.rejects(select(s, 'tr-50-nevsehir', 'same_city_new_key'), code('HEADQUARTERS_ALREADY_SELECTED'));
  await assert.rejects(select(s, 'tr-99-nowhere', 'unknown'), code('CITY_NOT_FOUND'));
  assert.deepEqual(new Map(s.db.docs), before);
  for (const payload of [{}, { cityId: 'ankara' }, { cityId: 'tr-50-nevsehir', free: true }]) {
    await assert.rejects(s.cmd(C.selectHeadquartersCommand, `bad_${JSON.stringify(payload).length}`, payload), code('INVALID_ARGUMENT'));
  }
  await assert.rejects(C.selectHeadquartersCommand(s.db, undefined, { protocolVersion: 1, idempotencyKey: 'anon', payload: { cityId: 'tr-50-nevsehir' } }),
    code('UNAUTHENTICATED'));
  // Concurrent first selections: exactly one wins.
  const race = await setup({ provision: false });
  const results = await Promise.allSettled(['tr-50-nevsehir', 'tr-35-izmir', 'tr-04-agri'].map(c => select(race, c)));
  assert.equal(results.filter(r => r.status === 'fulfilled').length, 1);
});

test('legacy player: ramps, cold room, staff and offline state move to the HQ unchanged; no Ankara depot remains', async () => {
  const s = await setup();
  const ramp = await s.cmd(F.placeStructureCommand, 'p1', { structureType: 'extra_ramp', ordinal: 1 });
  s.clock.now = Date.parse(ramp.result.finishAt);
  await s.cmd(F.claimStructureCompletionCommand, 'k1', { structureId: ramp.result.structureId });
  const room = await s.cmd(F.placeStructureCommand, 'p2', { structureType: 'cold_room', ordinal: 1 });
  s.clock.now = Date.parse(room.result.finishAt);
  await s.cmd(F.claimStructureCompletionCommand, 'k2', { structureId: room.result.structureId });
  await s.hire('warehouse_worker');
  assert.deepEqual(await facts(s), { facilityCityId: 'ankara', loadingDocks: 3, coldRoom: true });
  const facilityBefore = s.db.get(`v2Companies/${CO}/facility/state`), staffBefore = s.roster(), offlineBefore = s.offline();
  const readBefore = (await s.read(F.readMyFacilityState)).result;
  assert.equal(readBefore.facilityCityId, 'ankara');
  await select(s, 'tr-50-nevsehir');
  assert.deepEqual(await facts(s), { facilityCityId: 'tr-50-nevsehir', loadingDocks: 3, coldRoom: true });
  assert.deepEqual(s.db.get(`v2Companies/${CO}/facility/state`), facilityBefore, 'facility document untouched');
  assert.deepEqual(s.roster(), staffBefore); assert.deepEqual(s.offline(), offlineBefore);
  const readAfter = (await s.read(F.readMyFacilityState)).result;
  assert.deepEqual({ ...readAfter, facilityCityId: 'ankara' }, readBefore, 'only the city changed');
  assert.equal(readAfter.facilityCityId, 'tr-50-nevsehir');
  // The facility keeps working at the HQ: the next build is accepted.
  await s.cmd(F.placeStructureCommand, 'p3', { structureType: 'extra_ramp', ordinal: 2 });
});

test('new player: HQ first, then the 2-ramp starter facility is at the HQ (either order)', async () => {
  for (const hqFirst of [true, false]) {
    const s = await setup({ provision: false });
    if (hqFirst) await select(s, 'tr-35-izmir');
    await s.cmd(F.provisionCompanyStarterFacilityCommand, 'prov', {});
    if (!hqFirst) await select(s, 'tr-35-izmir');
    assert.deepEqual(await facts(s), { facilityCityId: 'izmir', loadingDocks: 2, coldRoom: false }, `hqFirst=${hqFirst}`);
    assert.equal((await s.read(F.readMyFacilityState)).result.facilityCityId, 'izmir');
  }
});

test('getMyCityState headquartersOptions: the preview equals selectHeadquarters for all 81 cities; absent after an HQ', async () => {
  const preview = (await (await setup({ provision: false })).read(C.readMyCityState)).result;
  assert.equal(preview.headquartersCityId, null);
  const options = preview.headquartersOptions;
  assert.equal(options.length, 81);
  assert.deepEqual(options.map(o => o.cityId), preview.cities.map(c => c.cityId), 'every catalogue city, in cityId order');
  for (const o of options) assert.deepEqual(Object.keys(o), ['cityId', 'freeNeighbourCityIds']);
  for (const { cityId, freeNeighbourCityIds: shown } of options) {
    const s = await setup({ provision: false });
    assert.deepEqual((await s.read(C.readMyCityState)).result.headquartersOptions, options, 'same preview for every player');
    const out = (await select(s, cityId)).result;
    assert.deepEqual(out.freeNeighbourCityIds, shown, `${cityId}: preview == selectHeadquarters`);
    assert.deepEqual(C.validateCityState(s.db.get(`v2Companies/${CO}/state/cities`)).freeNeighbourCityIds, shown, `${cityId}: stored`);
    const after = (await s.read(C.readMyCityState)).result;
    assert.equal(after.headquartersCityId, cityId);
    assert.equal('headquartersOptions' in after, false, `${cityId}: absent once the HQ exists`);
    assert.deepEqual(after.cities.filter(c => c.freeNeighbour).map(c => c.cityId).sort(), [...shown].sort(), `${cityId}: rows agree`);
  }
  assert.deepEqual(options.find(o => o.cityId === 'tr-50-nevsehir').freeNeighbourCityIds, ['tr-68-aksaray', 'tr-38-kayseri']);
  assert.deepEqual(options.find(o => o.cityId === 'tr-01-adana').freeNeighbourCityIds, ['tr-33-mersin', 'tr-80-osmaniye'], 'contract example');
});

test('getMyCityState headquartersOptions: not shown before the economy is ready', async () => {
  const s = await setup({ provision: false });
  s.db.docs.delete(`v2Companies/${CO}/state/finance`);
  const r = await s.read(C.readMyCityState).then(x => x.result, e => e);
  assert.equal(r?.headquartersOptions, undefined);
});
