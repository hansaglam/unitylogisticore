// Seeds the v2.0 facility catalog, offline earnings rules and staff catalog into the LOCAL Firestore emulator only.
// Usage (emulator already running): FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 npm run seed:emulator
// Refuses any project other than demo-logisticore-local, any credential variable and a missing/non-local emulator host.
// Versions are immutable: an existing document with different content is never overwritten.
import { pathToFileURL } from 'node:url';
import { assertSafeOverrides, LOCAL_ENDPOINTS, LOCAL_PROJECT } from '../functions/lib/localEnvironment.js';
import { canonicalJson } from '../functions/lib/commands.js';
import { validateConfig } from '../functions/lib/economyModel.js';
import { LOCAL_DEV_ECONOMY_VERSION } from '../functions/lib/economy.js';
import { validateFacilityCatalog } from '../functions/lib/facilityModel.js';
import { validateOfflineRules } from '../functions/lib/offlineEarningsModel.js';
import { validateStaffCatalog } from '../functions/lib/staffModel.js';
import { devFacilityCatalogDocument, devOfflineRulesDocument } from '../functions/lib/devFacilityCatalog.js';
import { devStaffCatalogDocument } from '../functions/lib/devStaffCatalog.js';
import {
  LOCAL_DEV_FACILITY_VERSION, LOCAL_DEV_OFFLINE_RULES_V2, LOCAL_DEV_OFFLINE_RULES_VERSION, LOCAL_DEV_STAFF_VERSION,
} from '../functions/lib/facility.js';

export const ECONOMY_PATH = `v2WorldConfig/${LOCAL_DEV_ECONOMY_VERSION}`;

/** Throws unless this process can only reach the local emulator of the demo project. */
export function assertSeedEnvironment(env, argv = []) {
  if (argv.length !== 0) throw new Error('seed-emulator takes no arguments.');
  assertSafeOverrides(env);
  if (env.FIRESTORE_EMULATOR_HOST !== LOCAL_ENDPOINTS.FIRESTORE_EMULATOR_HOST) {
    throw new Error(`FIRESTORE_EMULATOR_HOST=${LOCAL_ENDPOINTS.FIRESTORE_EMULATOR_HOST} is required; refusing to run.`);
  }
  for (const key of ['GCLOUD_PROJECT', 'GOOGLE_CLOUD_PROJECT', 'GCP_PROJECT', 'FIREBASE_PROJECT_ID']) {
    if (env[key] !== undefined && env[key] !== LOCAL_PROJECT) throw new Error(`Refusing non-demo project in ${key}.`);
  }
}

/** Pure: builds and self-validates every document from the seeded economy config. Order = write order. */
export function buildSeedDocuments(economyData) {
  const economy = validateConfig(economyData, LOCAL_DEV_ECONOMY_VERSION);
  const facilityDoc = devFacilityCatalogDocument(economy);
  const facility = validateFacilityCatalog(facilityDoc, LOCAL_DEV_FACILITY_VERSION, economy);
  const staffDoc = devStaffCatalogDocument(economy, facility);
  const staff = validateStaffCatalog(staffDoc, LOCAL_DEV_STAFF_VERSION, economy, facility);
  const rulesV2 = devOfflineRulesDocument(economy, facility);
  const rulesV3 = devOfflineRulesDocument(economy, facility, staff);
  validateOfflineRules(rulesV2, LOCAL_DEV_OFFLINE_RULES_V2, economy, facility);
  validateOfflineRules(rulesV3, LOCAL_DEV_OFFLINE_RULES_VERSION, economy, facility);
  return [
    { path: `v2FacilityCatalog/${LOCAL_DEV_FACILITY_VERSION}`, data: facilityDoc },
    { path: `v2StaffCatalog/${LOCAL_DEV_STAFF_VERSION}`, data: staffDoc },
    { path: `v2OfflineEarningsRules/${LOCAL_DEV_OFFLINE_RULES_V2}`, data: rulesV2 },
    { path: `v2OfflineEarningsRules/${LOCAL_DEV_OFFLINE_RULES_VERSION}`, data: rulesV3 },
  ];
}

/** Pure: create missing documents, keep identical ones, refuse to touch a version whose content differs. */
export function planSeed(documents, existing) {
  const plan = documents.map(({ path, data }) => {
    const current = existing.get(path);
    if (current === undefined) return { path, data, action: 'create' };
    return { path, data, action: canonicalJson(current, 65536) === canonicalJson(data, 65536) ? 'unchanged' : 'conflict' };
  });
  const conflicts = plan.filter(p => p.action === 'conflict').map(p => p.path);
  if (conflicts.length) throw new Error(`Immutable version already seeded with different content: ${conflicts.join(', ')}. Restart the emulator.`);
  return plan;
}

async function main() {
  assertSeedEnvironment(process.env, process.argv.slice(2));
  Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT });
  const { initializeApp } = await import('firebase-admin/app');
  const { getFirestore } = await import('firebase-admin/firestore');
  // Emulator-only credential: never discover ADC or a developer's cloud credentials.
  const app = initializeApp({ projectId: LOCAL_PROJECT,
    credential: { getAccessToken: async () => ({ access_token: 'owner', expires_in: 3600 }) } }, 'logisticore-seed');
  const db = getFirestore(app);
  const economy = await db.doc(ECONOMY_PATH).get();
  if (!economy.exists) throw new Error(`${ECONOMY_PATH} is missing in the emulator; seed the economy config first.`);
  const documents = buildSeedDocuments(economy.data());
  const existing = new Map();
  for (const { path } of documents) {
    const snapshot = await db.doc(path).get();
    if (snapshot.exists) existing.set(path, snapshot.data());
  }
  for (const step of planSeed(documents, existing)) {
    if (step.action === 'create') await db.doc(step.path).create(step.data);
    console.log(`${step.action.padEnd(9)} ${step.path}`);
  }
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  main().catch(error => { console.error(error.message); process.exitCode = 1; });
}
