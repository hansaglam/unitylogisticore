// seed-emulator-offers: the pure epoch plan, and a fresh pool for the seeded test account with the REAL command code on
// the in-memory Firestore over the real dev world (devWorldDocuments). No emulator needed.
import test from 'node:test';
import assert from 'node:assert/strict';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { FakeFirestore } from './fakeFirestore.mjs';
import { runPlayerSeed, KEYS } from '../scripts/seed-emulator-player.mjs';
import { offerRefreshPlan, offersKey, runOfferRefresh, EPOCH_MS, MIN_REMAINING_MS, BOUNDARY_MARGIN_MS } from '../scripts/seed-emulator-offers.mjs';

test('plan: the current epoch while enough of it is left, else the next one after its boundary', () => {
  const start = 1497533 * EPOCH_MS;
  assert.deepEqual(offerRefreshPlan(start), { epoch: 1497533, waitMs: 0, expiresAt: start + EPOCH_MS });
  assert.deepEqual(offerRefreshPlan(start + EPOCH_MS - MIN_REMAINING_MS), { epoch: 1497533, waitMs: 0, expiresAt: start + EPOCH_MS });
  assert.deepEqual(offerRefreshPlan(start + EPOCH_MS - MIN_REMAINING_MS + 1),
    { epoch: 1497534, waitMs: MIN_REMAINING_MS - 1 + BOUNDARY_MARGIN_MS, expiresAt: start + 2 * EPOCH_MS });
  assert.equal(offersKey(1497534), 'devseed_offers_e1497534');
  assert.match(offersKey(Number.MAX_SAFE_INTEGER), /^[A-Za-z0-9_-]{1,128}$/);
});

test('flow: after the seeded pool expires, a fresh pool opens with open Ankara offers; a rerun replays; a seeded epoch is only reported', async () => {
  const saved = { ...process.env };
  Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
  try {
    const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
    const { readMyContracts } = await import('../functions/lib/contracts.js');
    const H = 3600000, clock = { now: Math.floor(1_800_000_000_000 / H) * H + 60000 };
    const db = new FakeFirestore(() => clock.now);
    for (const { path, data } of devWorldDocuments()) db.seed(path, data);
    const lines = [];
    const deps = { log: (...a) => lines.push(a.join(' ')), clock: () => clock.now, now: () => clock.now,
      sleep: async ms => { clock.now += ms; }, read: async p => db.get(p), create: async (p, d) => db.seed(p, d) };
    const seeded = await runPlayerSeed(db, deps);

    // While the seed's own epoch has time left, its pool is only reported (never a second pool for one epoch).
    const seedEpoch = Math.floor(clock.now / EPOCH_MS);
    if ((seedEpoch + 1) * EPOCH_MS - clock.now >= MIN_REMAINING_MS) {
      const same = await runOfferRefresh(db, deps);
      assert.equal(same.status, 'exists'); assert.equal(same.epoch, seedEpoch);
    }

    // Hours later (the owner's case): every seeded offer has expired, so the panels show no open jobs.
    clock.now = (seedEpoch + 25) * EPOCH_MS + 60000;
    const open = async () => (await readMyContracts(db, { uid: 'oVzAaTajRgPMQzwlFTFectt0Sypu' }, { protocolVersion: 1 }, deps.clock)).result.items
      .filter(c => c.status === 'offered' && !c.expired);
    assert.equal((await open()).length, 0);

    lines.length = 0;
    const fresh = await runOfferRefresh(db, deps);
    assert.equal(fresh.status, 'run'); assert.equal(fresh.epoch, seedEpoch + 25);
    assert.equal(fresh.contracts.length, 5);
    assert.ok(fresh.contracts.every(c => c.status === 'offered' && c.terms.configVersion === 'lc_dev_contract_v11'));
    const fromAnkara = fresh.contracts.filter(c => c.terms.route.originCityId === 'tr-06-ankara');
    assert.ok(fromAnkara.length >= 3, 'slots 0–2 leave Ankara (the facility city)');
    assert.ok(fresh.contracts.every(c => c.terms.warehouse), 'the backend priced the warehouse bonus');
    assert.equal((await open()).length, 5, 'getMyContracts shows them open');
    assert.ok(lines.some(l => l.startsWith('summary') && l.includes(new Date(fresh.expiresAt).toISOString())), lines.join('\n'));
    assert.ok(fresh.expiresAt - clock.now >= MIN_REMAINING_MS);

    const again = await runOfferRefresh(db, deps);
    assert.equal(again.status, 'replay'); assert.deepEqual(again.contracts.map(c => c.contractId), fresh.contracts.map(c => c.contractId));

    // Near the end of an epoch it waits for the next one, so the offers stay open long enough to test.
    clock.now = (seedEpoch + 31) * EPOCH_MS - 60000;
    const later = await runOfferRefresh(db, deps);
    assert.equal(later.epoch, seedEpoch + 31); assert.equal(later.status, 'run');
    assert.ok(later.expiresAt - clock.now >= MIN_REMAINING_MS);
    // The wallet is untouched: offers are free.
    assert.equal(db.get(`v2Companies/${seeded.companyId}/state/finance`).balance, seeded.balance);
  } finally {
    for (const key of Object.keys(process.env)) if (!(key in saved)) delete process.env[key];
    Object.assign(process.env, saved);
  }
});

test('optional seed HQ (tr-42-konya): selected last with the real command, same seeded jobs; later pools only between open cities', async () => {
  const saved = { ...process.env };
  Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
  try {
    const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
    const { freeNeighbourCityIds, startCityIds } = await import('../functions/lib/cityUnlockModel.js');
    const { trRoadNetwork } = await import('../functions/lib/roadNetworkModel.js');
    const H = 3600000, clock = { now: Math.floor(1_800_000_000_000 / H) * H + 60000 };
    const db = new FakeFirestore(() => clock.now);
    for (const { path, data } of devWorldDocuments()) db.seed(path, data);
    const lines = [];
    const deps = { log: (...a) => lines.push(a.join(' ')), clock: () => clock.now, now: () => clock.now,
      sleep: async ms => { clock.now += ms; }, read: async p => db.get(p), create: async (p, d) => db.seed(p, d) };
    const seeded = await runPlayerSeed(db, { ...deps, headquartersCityId: 'tr-42-konya' });
    const root = `v2Companies/${seeded.companyId}`, network = trRoadNetwork();
    assert.equal(seeded.headquartersCityId, 'tr-42-konya'); assert.equal(seeded.statuses[KEYS.headquarters], 'run');
    // The HQ comes last: the seeded Ankara jobs, wallet and XP are those of the default run (seedEmulatorPlayer flow test).
    assert.equal(seeded.balance, 151115); assert.equal(seeded.xp, 278);
    assert.equal(db.get(`${root}/contracts/${seeded.contracts.deliver}`).terms.cityAccess, undefined);
    const free = freeNeighbourCityIds(network, 'tr-42-konya');
    assert.deepEqual(db.get(`${root}/state/cities`).freeNeighbourCityIds, free);
    assert.ok(lines.some(l => l.includes('select headquarters tr-42-konya') && l.includes(free.join(', '))), lines.join('\n'));

    const again = await runPlayerSeed(db, { ...deps, headquartersCityId: 'tr-42-konya' });
    assert.equal(again.statuses[KEYS.headquarters], 'replay'); assert.equal(again.balance, 151115);
    await assert.rejects(runPlayerSeed(db, { ...deps, headquartersCityId: 'tr-34-istanbul' }), /already tr-42-konya/);
    assert.equal(db.get(`${root}/state/cities`).headquartersCityId, 'tr-42-konya');
    // Without the option a rerun leaves the HQ alone (no new command).
    const plain = await runPlayerSeed(db, deps);
    assert.equal(plain.statuses[KEYS.headquarters], undefined); assert.equal(plain.headquartersCityId, 'tr-42-konya');

    clock.now = (Math.floor(clock.now / EPOCH_MS) + 25) * EPOCH_MS + 60000;
    const fresh = await runOfferRefresh(db, deps);
    assert.equal(fresh.status, 'run'); assert.equal(fresh.contracts.length, 5);
    const open = new Set([...startCityIds(network), 'tr-42-konya', ...free]);
    for (const c of fresh.contracts) {
      assert.deepEqual(c.terms.cityAccess.openCityIds, [...open].sort(), c.contractId);
      for (const id of [c.terms.route.originCityId, c.terms.route.destinationCityId]) assert.ok(open.has(id), `${c.contractId}: ${id} is open`);
    }
  } finally {
    for (const key of Object.keys(process.env)) if (!(key in saved)) delete process.env[key];
    Object.assign(process.env, saved);
  }
});

test('refuses an account that was never seeded', async () => {
  const db = new FakeFirestore(() => 1_800_000_000_000);
  await assert.rejects(runOfferRefresh(db, { read: async p => db.get(p), log: () => {}, now: () => 1_800_000_000_000, sleep: async () => {} }),
    /seed:emulator-player first/);
});
