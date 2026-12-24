// Seeds the full v2.0 dev world into the LOCAL Firestore emulator only, so a fresh emulator is playable from Unity:
// economy, logistics catalogs (fleet v1 + v2), route network v2, operating cost catalog, contract catalog (warehouse bonus,
// cold chain), delivery rules, the İ2 Türkiye road network with its v2 cost/contract/delivery documents (lc_dev_contract_v2),
// the İ3 route-choice catalog and its delivery rules (lc_dev_contract_v3), the İ6 economy catalog
// (lc_dev_operating_cost_v3, lc_dev_contract_v4 and its delivery rules), the owner-approved İ6b catalog (lc_dev_contract_v5 and
// its delivery rules), the first commerce catalog (lc_dev_commerce_v1: 2nd–4th truck and driver prices),
// facility v3.1 catalog (lc_dev_facility_v4, ankara), staff catalog, offline earnings rules and the daily quest rules
// (lc_dev_daily_quests_v1 and the İ6b lc_dev_daily_quests_v2), the FB8 catalog (lc_dev_contract_v6: route_choice_v3, and
// its delivery rules), the FB11 catalog (lc_dev_contract_v7: single-route jobs in every slot, and its delivery rules) and the FB12
// catalog (lc_dev_contract_v8: varied cargo type and weight per offer, and its delivery rules) and the İ10 catalog
// (lc_dev_contract_v9: v8 under road_events_v3 with clear roads on motorways, and its delivery rules), then the İ10 daily quest rules
// (lc_dev_daily_quests_v3: v2 + road and facility quests) and the city character catalog (lc_dev_contract_v10: v9 with each city's
// typical cargo and dry food, and its delivery rules).
// Usage (emulator already running): FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 npm run seed:emulator
// Refuses any project other than demo-logisticore-local, any credential variable and a missing/non-local emulator host.
// Versions are immutable: an existing document with different content is never overwritten (conflict, nothing written).
import { pathToFileURL } from 'node:url';
import { assertSafeOverrides, LOCAL_ENDPOINTS, LOCAL_PROJECT } from '../functions/lib/localEnvironment.js';
import { canonicalJson } from '../functions/lib/commands.js';
import { LOCAL_DEV_ECONOMY_VERSION } from '../functions/lib/economy.js';
import { devWorldDocuments } from '../functions/lib/devWorld.js';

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

/** Pure: builds and self-validates every dev-world document. Order = write order (dependencies first). */
export function buildSeedDocuments() {
  return devWorldDocuments();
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
  // Emulator-safe client (same pattern as the emulator tests): a plain Firestore pointed at the local emulator,
  // no firebase-admin app and no credential object, so ADC or cloud credentials are never discovered.
  process.env.FIRESTORE_ENABLE_TRACING = 'off';
  const { Firestore } = await import('@google-cloud/firestore');
  const db = new Firestore({ projectId: LOCAL_PROJECT, host: LOCAL_ENDPOINTS.FIRESTORE_EMULATOR_HOST, ssl: false });
  const documents = buildSeedDocuments();
  const existing = new Map();
  for (const { path } of documents) {
    const snapshot = await db.doc(path).get();
    if (snapshot.exists) existing.set(path, snapshot.data());
  }
  // planSeed throws on any conflict before the first write, so a conflict writes nothing.
  for (const step of planSeed(documents, existing)) {
    if (step.action === 'create') await db.doc(step.path).create(step.data);
    console.log(`${step.action.padEnd(9)} ${step.path}`);
  }
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  main().catch(error => { console.error(error.message); process.exitCode = 1; });
}
