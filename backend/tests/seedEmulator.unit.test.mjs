// Emulator seed script: document building, immutability plan and environment guard (no emulator needed).
import test from 'node:test';
import assert from 'node:assert/strict';
import { assertSeedEnvironment, buildSeedDocuments, planSeed, ECONOMY_PATH } from '../scripts/seed-emulator.mjs';
import { validateConfig } from '../functions/lib/economyModel.js';
import { validateFacilityCatalog } from '../functions/lib/facilityModel.js';
import { validateStaffCatalog, staffCatalogHash } from '../functions/lib/staffModel.js';
import { validateOfflineRules } from '../functions/lib/offlineEarningsModel.js';

const economyDoc = {
  schemaVersion: 1, version: 'lc_dev_economy_v1', approval: 'synthetic_emulator_only', currency: 'LGC', scale: 2,
  maxBalance: 100000000000, startingBalance: 1500000, maxXp: 1000000, initialXp: 0,
  thresholds: [0, 100, 250, 500, 850, 1300, 1900, 2600, 3500, 4600], rulesVersion: 'synthetic_v1',
};

test('builds the four pinned documents from the seeded economy config', () => {
  assert.equal(ECONOMY_PATH, 'v2WorldConfig/lc_dev_economy_v1');
  const docs = buildSeedDocuments(economyDoc);
  assert.deepEqual(docs.map(d => d.path), ['v2FacilityCatalog/lc_dev_facility_v2', 'v2StaffCatalog/lc_dev_staff_v1',
    'v2OfflineEarningsRules/lc_dev_offline_v2', 'v2OfflineEarningsRules/lc_dev_offline_v3']);
  const economy = validateConfig(economyDoc, 'lc_dev_economy_v1');
  const facility = validateFacilityCatalog(docs[0].data, 'lc_dev_facility_v2', economy);
  const staff = validateStaffCatalog(docs[1].data, 'lc_dev_staff_v1', economy, facility);
  assert.equal(validateOfflineRules(docs[2].data, 'lc_dev_offline_v2', economy, facility).staffCatalogVersion, null);
  const v3 = validateOfflineRules(docs[3].data, 'lc_dev_offline_v3', economy, facility);
  assert.equal(v3.staffCatalogVersion, 'lc_dev_staff_v1'); assert.equal(v3.staffCatalogHash, staffCatalogHash(staff));
  assert.deepEqual(buildSeedDocuments(economyDoc), docs); // deterministic
  // Firestore-safe: plain JSON only (no undefined, Date or class instances).
  for (const d of docs) assert.deepEqual(JSON.parse(JSON.stringify(d.data)), d.data);
});

test('refuses an invalid or too-short economy config instead of inventing one', () => {
  assert.throws(() => buildSeedDocuments({ ...economyDoc, extra: 1 }));
  assert.throws(() => buildSeedDocuments({ ...economyDoc, version: 'other' }));
  // Facility tiers unlock at level 9: fewer thresholds cannot hold the catalog.
  assert.throws(() => buildSeedDocuments({ ...economyDoc, thresholds: [0, 100, 250] }));
});

test('plan creates missing, keeps identical, refuses changed versions', () => {
  const docs = buildSeedDocuments(economyDoc);
  assert.deepEqual(planSeed(docs, new Map()).map(p => p.action), ['create', 'create', 'create', 'create']);
  const existing = new Map([[docs[0].path, structuredClone(docs[0].data)], [docs[1].path, structuredClone(docs[1].data)]]);
  assert.deepEqual(planSeed(docs, existing).map(p => p.action), ['unchanged', 'unchanged', 'create', 'create']);
  const changed = structuredClone(docs[1].data); changed.maxStaffTotal = 1;
  assert.throws(() => planSeed(docs, new Map([[docs[1].path, changed]])), /Immutable version/);
});

test('environment guard: demo project and local Firestore emulator only', () => {
  const ok = { FIRESTORE_EMULATOR_HOST: '127.0.0.1:8080' };
  assert.doesNotThrow(() => assertSeedEnvironment(ok));
  assert.doesNotThrow(() => assertSeedEnvironment({ ...ok, GCLOUD_PROJECT: 'demo-logisticore-local' }));
  for (const env of [{}, { FIRESTORE_EMULATOR_HOST: 'firestore.googleapis.com:443' }, { FIRESTORE_EMULATOR_HOST: '127.0.0.1:9999' },
    { ...ok, GCLOUD_PROJECT: 'logisticore-prod' }, { ...ok, GOOGLE_CLOUD_PROJECT: 'real-project' }, { ...ok, FIREBASE_PROJECT_ID: 'x' },
    { ...ok, GOOGLE_APPLICATION_CREDENTIALS: '/tmp/key.json' }, { ...ok, FIREBASE_TOKEN: 't' },
    { ...ok, FIREBASE_CONFIG: JSON.stringify({ projectId: 'real' }) }]) {
    assert.throws(() => assertSeedEnvironment(env), Error, JSON.stringify(env));
  }
  assert.throws(() => assertSeedEnvironment(ok, ['--project', 'real']), /no arguments/);
});
