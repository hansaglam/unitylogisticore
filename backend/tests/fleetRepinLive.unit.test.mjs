// İ9 3.11 (owner, 22 Dec): the server's own starter-fleet repin (auto_repin_fleet_v2, offerRefresh.ts) stays on live, under
// four conditions, one test each: idempotent, in one transaction, recorded (operation record and an ID-free log line),
// and working on a pre-v2 player's stored starter fleet (tests/preV2Fleet.fixtures.mjs). REAL commands, in-memory
// Firestore, real dev world.
import test from 'node:test';
import assert from 'node:assert/strict';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { FakeFirestore } from './fakeFirestore.mjs';
import { preV2StarterFleet, PRE_V2_FLEET_VERSION } from './preV2Fleet.fixtures.mjs';

Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand } = await import('../functions/lib/company.js');
const { initializeCompanyEconomyCommand } = await import('../functions/lib/economy.js');
const F = await import('../functions/lib/facility.js');
const C = await import('../functions/lib/cities.js');
const { readMyContracts } = await import('../functions/lib/contracts.js');
const { DEV_CONTRACT_V4_POOL } = await import('../functions/lib/devContract.js');
const { ensureContractOffers, AUTO_REPIN_KEY } = await import('../functions/lib/offerRefresh.js');
const { repinCompanyLogisticsCatalogCommand, LOGISTICS_REPIN_MARKER } = await import('../functions/lib/repinCatalog.js');
const { digest } = await import('../functions/lib/logisticsModel.js');
const { LOCAL_DEV_FLEET_V2 } = await import('../functions/lib/devFleetCatalog.js');

const EPOCH = DEV_CONTRACT_V4_POOL.epochDurationMs;
const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
const world = devWorldDocuments();
const catalogHash = version => digest(world.find(d => d.path === `v2LogisticsCatalog/${version}`).data);
let n = 0;

/** A company whose starter fleet is the pre-v2 fixture (never provisioned by today's command, never repinned). */
async function oldPlayer({ truckAssignmentId = null, hq = true } = {}) {
  const clock = { now: (Math.floor(Date.parse('2027-01-11T06:00:00Z') / EPOCH) + 1) * EPOCH + 60000 }, tick = () => clock.now;
  const db = new FakeFirestore(tick);
  for (const { path, data } of world) db.seed(path, data);
  const uid = `synthetic-repin-${++n}`, auth = { uid }, co = companyIdForUid(uid), root = `v2Companies/${co}`;
  await initializeIdentity(db, auth, { protocolVersion: 1 });
  await createCompanyCommand(db, auth, req('company', { name: 'Eski Oyuncu' }));
  await initializeCompanyEconomyCommand(db, auth, req('economy'));
  for (const [path, data] of preV2StarterFleet({ companyId: co, catalogHash: catalogHash(PRE_V2_FLEET_VERSION), truckAssignmentId })) db.seed(path, data);
  await F.provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);
  // The HQ is written directly so selectHeadquarters' own generation does not run before the test looks.
  if (hq) {
    const free = C.headquartersFreeNeighbours((await import('../functions/lib/roadNetworkModel.js')).trRoadNetwork(), 'tr-01-adana');
    db.seed(`${root}/state/cities`, { schemaVersion: 1, rulesVersion: 'city_unlock_v1', headquartersCityId: 'tr-01-adana', freeNeighbourCityIds: free,
      unlockedCityIds: [], selectedAt: db.get(`${root}/provisioning/starterFleet`).committedAt, updatedAt: db.get(`${root}/provisioning/starterFleet`).committedAt });
  }
  const s = { db, clock, tick, auth, uid, root,
    snapshot: () => new Map([...db.docs].filter(([p]) => p.startsWith(`${root}/`) || p.startsWith(`v2Players/${uid}/`)).map(([p, d]) => [p, JSON.stringify(d)])),
    asset: id => db.get(`${root}/assets/${id}`),
    marker: () => db.get(`${root}/provisioning/${LOGISTICS_REPIN_MARKER}`),
    next: () => { clock.now = (Math.floor(clock.now / EPOCH) + 1) * EPOCH + 30000; },
  };
  return s;
}
/** Every JSON log line written while `fn` runs (firebase-functions logger -> console -> stdout/stderr). */
async function captureLogs(fn) {
  const lines = [], out = process.stdout.write, err = process.stderr.write;
  const grab = chunk => { for (const l of String(chunk).split('\n')) if (l.startsWith('{')) lines.push(JSON.parse(l)); return true; };
  process.stdout.write = grab; process.stderr.write = grab;
  try { await fn(); } finally { process.stdout.write = out; process.stderr.write = err; }
  return lines;
}

test('fixture: the pre-v2 fleet is what the old provisioning stored (v1 pin, no plate, no repin marker)', async () => {
  const s = await oldPlayer();
  assert.equal(s.asset('starter_truck').catalogVersion, 'lc_dev_fleet_v1');
  assert.equal('plate' in s.asset('starter_truck'), false);
  assert.equal(s.marker(), undefined);
});

test('pre-v2 player: the first offers read repins the fleet to v2 and builds the pool; the repin is recorded once, without IDs', async () => {
  const s = await oldPlayer();
  let result;
  const logs = await captureLogs(async () => { result = await readMyContracts(s.db, s.auth, { protocolVersion: 1 }, s.tick); });
  assert.equal(result.result.items.filter(i => i.status === 'offered' && !i.expired).length, 5);
  for (const id of ['starter_truck', 'starter_driver']) {
    assert.equal(s.asset(id).catalogVersion, LOCAL_DEV_FLEET_V2);
    assert.equal(s.asset(id).catalogHash, catalogHash(LOCAL_DEV_FLEET_V2));
  }
  assert.equal('plate' in s.asset('starter_truck'), false, 'nothing else on the old asset changes');
  // Operation record: the marker (from/to version and hash, commit time) and the command receipt.
  const m = s.marker();
  assert.deepEqual({ ...m, committedAt: typeof m.committedAt }, { schemaVersion: 1, companyId: s.root.split('/')[1], fromVersion: PRE_V2_FLEET_VERSION,
    fromHash: catalogHash(PRE_V2_FLEET_VERSION), toVersion: LOCAL_DEV_FLEET_V2, toHash: catalogHash(LOCAL_DEV_FLEET_V2), packageVersion: 'lc_starter_pkg_v1',
    committedAt: 'object' });
  assert.ok(s.db.get(`v2Players/${s.uid}/commands/${AUTO_REPIN_KEY}`));
  // Log line: exactly one, and no UID, company id or idempotency key in it.
  const applied = logs.filter(l => l.event === 'fleet_repin_applied');
  assert.equal(applied.length, 1);
  const text = JSON.stringify(applied[0]);
  for (const secret of [s.uid, s.root.split('/')[1], AUTO_REPIN_KEY]) assert.equal(text.includes(secret), false, secret);
  assert.deepEqual(logs.filter(l => l.event === 'offer_refresh_failed'), []);
});

test('idempotent: two runs leave the same state; the same key replays the same receipt; another key is refused and writes nothing', async () => {
  const s = await oldPlayer();
  assert.equal(await ensureContractOffers(s.db, s.uid, s.tick), 'generated');
  const after = s.snapshot();
  // A second automatic run (next epoch) does not repin again: only the new pool, its receipt and the list history change.
  s.next();
  const logs = await captureLogs(async () => assert.equal(await ensureContractOffers(s.db, s.uid, s.tick), 'generated'));
  assert.deepEqual(logs.filter(l => l.event === 'fleet_repin_applied'), []);
  const later = s.snapshot();
  for (const [path, json] of after) if (!path.endsWith('/state/offerHistory')) assert.equal(later.get(path), json, path);
  // The repin command itself, twice with the automatic key: one effect, identical receipt.
  const first = await repinCompanyLogisticsCatalogCommand(s.db, s.auth, req(AUTO_REPIN_KEY));
  const again = await repinCompanyLogisticsCatalogCommand(s.db, s.auth, req(AUTO_REPIN_KEY));
  assert.deepEqual(again, first);
  const commits = s.db.commits, before = s.snapshot();
  await assert.rejects(repinCompanyLogisticsCatalogCommand(s.db, s.auth, req('another_key')), e => e.details?.code === 'FAILED_PRECONDITION');
  assert.deepEqual(s.snapshot(), before, 'a refused repin writes nothing');
  assert.equal(s.db.commits, commits);
});

test('one transaction: the repin is a single commit holding both assets, the fleet marker, the repin record and the receipt', async () => {
  const s = await oldPlayer({ hq: false });
  const before = s.snapshot(), commits = s.db.commits;
  await repinCompanyLogisticsCatalogCommand(s.db, s.auth, req(AUTO_REPIN_KEY));
  assert.equal(s.db.commits, commits + 1);
  const after = s.snapshot();
  const changed = [...after.keys()].filter(p => before.get(p) !== after.get(p)).map(p => p.replace(s.root, 'company').replace(`v2Players/${s.uid}`, 'player')).sort();
  assert.deepEqual(changed, ['company/assets/starter_driver', 'company/assets/starter_truck', `company/provisioning/${LOGISTICS_REPIN_MARKER}`,
    'company/provisioning/starterFleet', `player/commands/${AUTO_REPIN_KEY}`].sort());
});

test('pre-v2 player with the truck on an old delivery: no repin, no write, the read still answers; once the truck is free it repins', async () => {
  const s = await oldPlayer({ truckAssignmentId: 'a'.repeat(64) });
  const before = s.snapshot();
  let result;
  const logs = await captureLogs(async () => { result = await readMyContracts(s.db, s.auth, { protocolVersion: 1 }, s.tick); });
  assert.ok(Array.isArray(result.result.items));
  assert.deepEqual(logs.filter(l => l.event === 'offer_refresh_failed').map(l => [l.step, l.code]), [['repin', 'FAILED_PRECONDITION']]);
  assert.deepEqual(s.snapshot(), before, 'a failed repin leaves the old fleet exactly as it was');
  s.db.seed(`${s.root}/assets/starter_truck`, { ...s.asset('starter_truck'), assignmentId: null });
  assert.equal(await ensureContractOffers(s.db, s.uid, s.tick), 'generated');
  assert.equal(s.asset('starter_truck').catalogVersion, LOCAL_DEV_FLEET_V2);
});
