// Opens a fresh contract offer pool for the approved emulator test account, against the LOCAL emulators only.
// Why: İ6/İ6b/FB8/FB11/FB12/İ10/city character/growing pools (lc_dev_contract_v11, same timing as v4–v9) last one 20-minute epoch, and the client never generates offers
// (generateCompanyContractOffers is a dev command outside the client catalog; client commands stay LIVE_HOLD). So some
// minutes after seed:emulator-player the city panel and the Contracts panel show no open jobs. Run this right before a
// Unity emulator test: it runs the REAL dev command (generateCompanyContractOffersCommand) for the current epoch.
// When less than MIN_REMAINING_MS of the epoch is left it waits for the next epoch first, so the offers stay open
// for at least that long. Usage (after seed:emulator and seed:emulator-player):
//   FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 FIREBASE_AUTH_EMULATOR_HOST=127.0.0.1:9099 npm run seed:emulator-offers
// Idempotent per epoch: the idempotency key names the epoch, so a rerun in the same epoch replays (no second pool); a pool
// that already exists for the epoch (for example the one seed:emulator-player opened) is only reported. No password needed.
import { pathToFileURL } from 'node:url';
import { assertPlayerSeedEnvironment, PLAYER_UID } from './seed-emulator-player.mjs';
import { LOCAL_ENDPOINTS, LOCAL_PROJECT } from '../functions/lib/localEnvironment.js';

/** İ6 pool length (DEV_CONTRACT_V4_POOL.epochDurationMs); checked against the backend constant at run time. */
export const EPOCH_MS = 1200000;
/** The offers must stay open at least this long after the script ends. */
export const MIN_REMAINING_MS = 5 * 60000;
/** After an epoch boundary, wait this much more so the server clock is surely in the new epoch. */
export const BOUNDARY_MARGIN_MS = 2000;

/** Pure: which epoch to open and how long to wait first. */
export function offerRefreshPlan(now, epochMs = EPOCH_MS, minRemainingMs = MIN_REMAINING_MS) {
  const epoch = Math.floor(now / epochMs), end = (epoch + 1) * epochMs;
  if (end - now >= minRemainingMs) return { epoch, waitMs: 0, expiresAt: end };
  return { epoch: epoch + 1, waitMs: end - now + BOUNDARY_MARGIN_MS, expiresAt: end + epochMs };
}

/** Fixed per epoch: a rerun in the same epoch replays the receipt instead of making another pool. */
export const offersKey = epoch => `devseed_offers_e${epoch}`;

const lgc = minor => (Number(minor) / 100).toFixed(2);

/**
 * The refresh with the real command code. `read` is a plain document accessor; clock (optional) is passed to the command;
 * now/sleep drive the wait for the next epoch. Returns the epoch, whether the pool was created, replayed or already there,
 * and the open offers of the pool.
 */
export async function runOfferRefresh(db, { read, log, clock, now, sleep }) {
  const { companyIdForUid } = await import('../functions/lib/company.js');
  const { generateCompanyContractOffersCommand, DEV_CONTRACT_V4_POOL } = await import('../functions/lib/devContract.js');
  const { contractIdFor } = await import('../functions/lib/contractModel.js');
  if (DEV_CONTRACT_V4_POOL.epochDurationMs !== EPOCH_MS) throw new Error('The İ6 pool length changed; update seed-emulator-offers.');
  const cid = companyIdForUid(PLAYER_UID), root = `v2Companies/${cid}`;
  if (!(await read(`${root}/facility/state`))) throw new Error('The test account has no company/facility: run npm run seed:emulator-player first.');

  const plan = offerRefreshPlan(now());
  if (plan.waitMs > 0) {
    log('waiting', 'next offer epoch', `${Math.ceil(plan.waitMs / 1000)} s, so the offers stay open at least ${MIN_REMAINING_MS / 60000} min`);
    await sleep(plan.waitMs);
  }
  const key = offersKey(plan.epoch);
  const receipt = await read(`v2Players/${PLAYER_UID}/commands/${key}`) !== undefined;
  const pool = await read(`${root}/contractPools/epoch_${plan.epoch}`) !== undefined;
  let status;
  if (pool && !receipt) {
    status = 'exists';
    log('exists', 'contract offers', `epoch ${plan.epoch} already has a pool`);
  } else {
    const out = await generateCompanyContractOffersCommand(db, { uid: PLAYER_UID }, { protocolVersion: 1, idempotencyKey: key, payload: {} }, clock);
    if (out.result.epoch !== plan.epoch) throw new Error(`The server clock is in epoch ${out.result.epoch}, not ${plan.epoch}; rerun.`);
    status = receipt ? 'replay' : 'run';
    log(receipt ? 'replayed' : 'done', 'contract offers', `epoch ${plan.epoch}, ${out.result.contractIds.length} offers`);
  }
  const contracts = [];
  for (let slot = 0; slot < 5; slot++) {
    const contract = await read(`${root}/contracts/${contractIdFor(cid, plan.epoch, slot)}`);
    if (!contract) continue;
    contracts.push(contract);
    const t = contract.terms;
    log('offer', `slot ${slot} ${contract.status}`, `${t.route.originCityId} -> ${t.route.destinationCityId}${t.coldChain ? ' (cold chain)' : ''}, ` +
      `${t.routeChoice?.options?.length ?? 1} route(s), net ${lgc(t.settlement?.netReward ?? 0)} LGC`);
  }
  log('summary', 'offers open until', `${new Date(plan.expiresAt).toISOString()} (then run this again)`);
  return { epoch: plan.epoch, status, expiresAt: plan.expiresAt, contracts };
}

async function main() {
  assertPlayerSeedEnvironment(process.env, process.argv.slice(2));
  Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, FUNCTIONS_EMULATOR: 'true',
    FUNCTIONS_EMULATOR_HOST: LOCAL_ENDPOINTS.FUNCTIONS_EMULATOR_HOST, FIRESTORE_ENABLE_TRACING: 'off' });
  const log = (status, step, detail = '') => console.log(`${status.padEnd(9)} ${step}${detail ? `: ${detail}` : ''}`);
  // The guard ran above; only now load the emulator-only Firestore client.
  const { createLocalFirestore } = await import('../functions/lib/identity.js');
  const db = createLocalFirestore();
  try {
    await runOfferRefresh(db, { log, now: () => Date.now(), sleep: ms => new Promise(resolve => setTimeout(resolve, ms)),
      read: async p => (await db.doc(p).get()).data() });
  } finally {
    await db.terminate();
  }
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  main().catch(error => { console.error(`failed: ${error?.details?.code ?? error?.message ?? String(error)}`); process.exitCode = 1; });
}
