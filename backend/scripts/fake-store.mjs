// The pretend store's own book (STORE_PURCHASE_CONTRACT §6), against the LOCAL emulators only: pays for a product as the App
// Store or Google Play would, or approves and refunds one. The evidence it prints is what a phone would send with
// claimStorePurchase; nothing is given to the player here. Unity's editor-only pretend store (FakeStoreFront) runs it.
// Usage (from backend/, after npm run build):
//   FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 FIREBASE_AUTH_EMULATOR_HOST=127.0.0.1:9099 \
//     node scripts/fake-store.mjs buy <productId> [apple|google] [purchased|pending]
//     node scripts/fake-store.mjs set <apple|google> <transactionId> <purchased|pending|refunded> [refundMilli]
import { pathToFileURL } from 'node:url';
import { assertPlayerSeedEnvironment } from './seed-emulator-player.mjs';
import { LOCAL_ENDPOINTS, LOCAL_PROJECT } from '../functions/lib/localEnvironment.js';

const STORES = ['apple', 'google'], STATES = ['purchased', 'pending', 'refunded'];

/** Strict: anything it does not know refuses to run. */
export function parseArguments(argv) {
  const [action, ...rest] = argv;
  if (action === 'buy') {
    const [productId, store = 'apple', state = 'purchased', ...more] = rest;
    if (/^[a-z][a-z0-9_]{2,63}$/.test(productId ?? '') && STORES.includes(store) && state !== 'refunded' && STATES.includes(state) && !more.length) return { action, productId, store, state };
  }
  if (action === 'set') {
    const [store, transactionId, state, refund = '0', ...more] = rest;
    if (STORES.includes(store) && /^\d{12}$/.test(transactionId ?? '') && STATES.includes(state) && /^(?:0|[1-9]\d{0,4}|100000)$/.test(refund) && !more.length) {
      return { action, store, transactionId, state, refundMilli: Number(refund) };
    }
  }
  throw new Error('usage: fake-store.mjs buy <productId> [apple|google] [purchased|pending] | set <apple|google> <transactionId> <purchased|pending|refunded> [refundMilli]');
}

async function main() {
  const request = parseArguments(process.argv.slice(2));
  assertPlayerSeedEnvironment(process.env);
  Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, FUNCTIONS_EMULATOR: 'true',
    FUNCTIONS_EMULATOR_HOST: LOCAL_ENDPOINTS.FUNCTIONS_EMULATOR_HOST, FIRESTORE_ENABLE_TRACING: 'off' });
  // The guard ran above; only now load the emulator-only Firestore client.
  const { createLocalFirestore } = await import('../functions/lib/identity.js');
  const { fakeStoreBuy, fakeStoreSet } = await import('../functions/lib/storeFake.js');
  const db = createLocalFirestore();
  try {
    if (request.action === 'buy') console.log(JSON.stringify(await fakeStoreBuy(db, request)));
    else {
      await fakeStoreSet(db, request.store, request.transactionId, request.state, request.refundMilli);
      console.log(JSON.stringify({ store: request.store, transactionId: request.transactionId, state: request.state }));
    }
  } finally {
    await db.terminate();
  }
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  main().catch(error => { console.error(`failed: ${error?.message ?? String(error)}`); process.exitCode = 1; });
}
