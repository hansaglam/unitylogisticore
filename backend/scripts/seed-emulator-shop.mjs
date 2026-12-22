// Publishes the shop's offers for the approved emulator test account, against the LOCAL emulators only: the REAL
// refreshMyAcquisitionOffersCommand (COMMERCE_CONTRACT "Mağaza eki"). Offers that can still be bought are kept, so a rerun
// writes no second offer. Usage (after seed:emulator and seed:emulator-player):
//   FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 FIREBASE_AUTH_EMULATOR_HOST=127.0.0.1:9099 npm run seed:emulator-shop
import { pathToFileURL } from 'node:url';
import { assertPlayerSeedEnvironment, PLAYER_UID } from './seed-emulator-player.mjs';
import { LOCAL_ENDPOINTS, LOCAL_PROJECT } from '../functions/lib/localEnvironment.js';

export async function runShopRefresh(db, { log, now, clock }) {
  const { refreshMyAcquisitionOffersCommand } = await import('../functions/lib/acquisitionOffers.js');
  const out = await refreshMyAcquisitionOffersCommand(db, { uid: PLAYER_UID },
    { protocolVersion: 1, idempotencyKey: `devseed_shop_${now()}`, payload: {} }, clock);
  log(out.result.created > 0 ? 'done' : 'exists', 'shop offers', `${out.result.created} new`);
  for (const o of out.result.offers) log('offer', o.kind, `${o.itemId}, until ${o.expiresAt}`);
  return out.result;
}

async function main() {
  assertPlayerSeedEnvironment(process.env, process.argv.slice(2));
  Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, FUNCTIONS_EMULATOR: 'true',
    FUNCTIONS_EMULATOR_HOST: LOCAL_ENDPOINTS.FUNCTIONS_EMULATOR_HOST, FIRESTORE_ENABLE_TRACING: 'off' });
  // The guard ran above; only now load the emulator-only Firestore client.
  const { createLocalFirestore } = await import('../functions/lib/identity.js');
  const db = createLocalFirestore();
  try {
    await runShopRefresh(db, { now: () => Date.now(), log: (status, step, detail = '') => console.log(`${status.padEnd(9)} ${step}${detail ? `: ${detail}` : ''}`) });
  } finally {
    await db.terminate();
  }
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  main().catch(error => { console.error(`failed: ${error?.details?.code ?? error?.message ?? String(error)}`); process.exitCode = 1; });
}
