// The pretend ad network's own message (AD_REWARD_CONTRACT §9), against the LOCAL emulators only: reports one ad as watched to its
// end, as Google would call our address. Nothing is given to the player here. Unity's editor-only pretend ad (FakeRewardedAds) runs it.
// Usage (from backend/, after npm run build):
//   FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 FIREBASE_AUTH_EMULATOR_HOST=127.0.0.1:9099 node scripts/fake-ad.mjs <adRewardId>
import { pathToFileURL } from 'node:url';
import { assertPlayerSeedEnvironment } from './seed-emulator-player.mjs';
import { LOCAL_ENDPOINTS, LOCAL_PROJECT } from '../functions/lib/localEnvironment.js';

/** Strict: anything but one number refuses to run. */
export function parseArguments(argv) {
  if (argv.length === 1 && /^[a-f0-9]{32}$/.test(argv[0])) return { adRewardId: argv[0] };
  throw new Error('usage: fake-ad.mjs <adRewardId>');
}

async function main() {
  const { adRewardId } = parseArguments(process.argv.slice(2));
  assertPlayerSeedEnvironment(process.env);
  Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, FUNCTIONS_EMULATOR: 'true',
    FUNCTIONS_EMULATOR_HOST: LOCAL_ENDPOINTS.FUNCTIONS_EMULATOR_HOST, FIRESTORE_ENABLE_TRACING: 'off' });
  // The guard ran above; only now load the emulator-only Firestore client.
  const { createLocalFirestore } = await import('../functions/lib/identity.js');
  const { fakeAdNetwork } = await import('../functions/lib/adFake.js');
  const db = createLocalFirestore();
  try {
    const query = (await fakeAdNetwork(db)).watched(adRewardId);
    const response = await fetch(`http://${LOCAL_ENDPOINTS.FUNCTIONS_EMULATOR_HOST}/${LOCAL_PROJECT}/us-central1/adRewardCallback?${query}`, { redirect: 'error', signal: AbortSignal.timeout(30000) });
    console.log(JSON.stringify({ status: response.status }));
    if (response.status !== 200) process.exitCode = 1;
  } finally {
    await db.terminate();
  }
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  main().catch(error => { console.error(`failed: ${error?.message ?? String(error)}`); process.exitCode = 1; });
}
