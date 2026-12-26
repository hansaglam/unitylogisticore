// Plays the approved emulator test account forward with the REAL command code, against the LOCAL emulators only,
// so Unity (client commands LIVE_HOLD) can read real data: company, economy, starter fleet (repinned to fleet v2),
// facility v3.1 (lc_dev_facility_v4) in ankara, contract offers (lc_dev_contract_v12 = v11 with road_events_v5; v11 = v10 with offer_pool_v1; v10 = İ10 lc_dev_contract_v9 with cargo_draw_v2 = FB12 lc_dev_contract_v8 under road_events_v3 = İ6b lc_dev_contract_v5 pay and XP under route_choice_v3, 20-minute pools, 1–3 routes per offer on
// the 81-province road network: every slot may show one route; each offer has its own cargo type and weight), two accepted contracts from Ankara (one cold chain, so the warehouse bonus shows), one completed delivery
// with a settlement breakdown (two when the first job's net cannot pay for the worker and the ramp, three when the cold job is short too), one warehouse worker
// and one extra ramp. The delivery claim and the ramp completion claim
// write the Company Score (COMPANY_SCORE_CONTRACT), so the account shows a non-zero score. The same commands move today's
// daily quests (DAILY_QUESTS_CONTRACT §10): the easy delivery quest shows in progress; the login reward is left claimable.
// Run after seed:emulator. Usage:
//   FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 FIREBASE_AUTH_EMULATOR_HOST=127.0.0.1:9099 npm run seed:emulator-player
// Password: only needed when the Auth account does not exist yet; read from LOGISTICORE_EMU_AUTH_PASSWORD or the file
// named by LOGISTICORE_EMU_AUTH_FILE (absolute, outside the repository), the same variables Unity uses. Never logged.
// Optional HQ (CITY_UNLOCK_CONTRACT §6a/§8): LOGISTICORE_SEED_HQ=tr-NN-ad (e.g. tr-42-konya) selects that headquarters with the
// real selectHeadquarters command as the last step, after the Ankara deliveries, so later offer pools (seed:emulator-offers) run
// between open cities only. Unset (the default) = no HQ, exactly as before. Once selected it cannot change (one HQ per player).
// Idempotent: every command uses a fixed idempotency key and a fixed payload, so a rerun replays receipts (no double
// charge) and reports what already exists. The only direct write is the synthetic entitlement (ECONOMY_CONTRACT Gün 5).
import { existsSync, readFileSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { assertSafeOverrides, LOCAL_ENDPOINTS, LOCAL_PROJECT } from '../functions/lib/localEnvironment.js';
import { canonicalJson } from '../functions/lib/commands.js';

/** Public constants of the approved emulator test account (EmulatorAuthTestGate.ExpectedUid, ClientEmulatorAuthCredentials.Email). */
export const PLAYER_UID = 'oVzAaTajRgPMQzwlFTFectt0Sypu';
export const PLAYER_EMAIL = 'logisticore-editor-integration@example.test';
export const PASSWORD_ENV = 'LOGISTICORE_EMU_AUTH_PASSWORD';
export const PASSWORD_FILE_ENV = 'LOGISTICORE_EMU_AUTH_FILE';
export const COMPANY_NAME = 'LogistiCore Dev';
export const ENTITLEMENT_ID = 'dev_player_level3_v1';
export const START_CITY = 'ankara';
/** İ2/İ3: network offers (lc_dev_contract_v2/v3) name the start city by its network id; the facility keeps the legacy id. */
export const START_CITY_ID = 'tr-06-ankara';
/** lc_dev_contract_v12 slots (near Ankara, Ankara cold). */
export const DELIVER_TEMPLATE = 'lc_tr_job_near_ankara_v12';
export const COLD_TEMPLATE = 'lc_tr_job_regional_ankara_cold_v12';
/** An emulator seeded before the city character replays its lc_dev_contract_v9 offers (same idempotency key): accept those too. */
export const V9_TEMPLATES = { deliver: 'lc_tr_job_near_ankara_v9', cold: 'lc_tr_job_regional_ankara_cold_v9', city: START_CITY_ID };
/** An emulator seeded before İ10 replays its lc_dev_contract_v8 offers (same idempotency key): accept those too. */
export const V8_TEMPLATES = { deliver: 'lc_tr_job_near_ankara_v8', cold: 'lc_tr_job_regional_ankara_cold_v8', city: START_CITY_ID };
/** An emulator seeded before FB12 replays its lc_dev_contract_v7 offers (same idempotency key): accept those too. */
export const V7_TEMPLATES = { deliver: 'lc_tr_job_near_ankara_v7', cold: 'lc_tr_job_regional_ankara_cold_v7', city: START_CITY_ID };
/** An emulator seeded before FB11 replays its lc_dev_contract_v6 offers (same idempotency key): accept those too. */
export const V6_TEMPLATES = { deliver: 'lc_tr_job_near_ankara_v6', cold: 'lc_tr_job_regional_ankara_cold_v6', city: START_CITY_ID };
/** An emulator seeded before FB8 replays its lc_dev_contract_v5 offers (same idempotency key): accept those too. */
export const V5_TEMPLATES = { deliver: 'lc_tr_job_near_ankara_v5', cold: 'lc_tr_job_regional_ankara_cold_v5', city: START_CITY_ID };
/** An emulator seeded before İ6b replays its lc_dev_contract_v4 offers (same idempotency key): accept those too. */
export const V4_TEMPLATES = { deliver: 'lc_tr_job_near_ankara_v4', cold: 'lc_tr_job_regional_ankara_cold_v4', city: START_CITY_ID };
/** An emulator seeded before İ6 replays its lc_dev_contract_v2/v3 offers (same idempotency key): accept those too. */
export const NETWORK_V1_TEMPLATES = { deliver: 'lc_tr_job_regional_ankara_v1', cold: 'lc_tr_job_regional_ankara_cold_v1', city: START_CITY_ID };
/** An emulator seeded before İ2 replays its lc_dev_contract_v1 offers (same idempotency key): accept those too. */
export const LEGACY_TEMPLATES = { deliver: 'lc_dev_job_ankara_bursa_v1', cold: 'lc_dev_job_ankara_antalya_cold_v1', city: 'ankara' };
const REPO_ROOT = fileURLToPath(new URL('../../', import.meta.url));
const AUTH = `http://${LOCAL_ENDPOINTS.FIREBASE_AUTH_EMULATOR_HOST}/identitytoolkit.googleapis.com/v1/projects/${LOCAL_PROJECT}`;

/** Fixed idempotency keys, in run order. Changing one would make a rerun a new command: never do that. */
export const KEYS = {
  company: 'devseed_create_company', economy: 'devseed_init_economy', fleet: 'devseed_starter_fleet', repin: 'devseed_repin_fleet_v2',
  facility: 'devseed_starter_facility', level: 'devseed_level3_entitlement', offers: 'devseed_contract_offers',
  acceptDeliver: 'devseed_accept_ankara_bursa', acceptCold: 'devseed_accept_ankara_antalya_cold', start: 'devseed_start_delivery',
  claim: 'devseed_claim_delivery', hire: 'devseed_hire_worker', place: 'devseed_place_extra_ramp_1', complete: 'devseed_complete_extra_ramp_1',
  startCold: 'devseed_start_cold_delivery', claimCold: 'devseed_claim_cold_delivery', headquarters: 'devseed_select_headquarters',
  acceptTopUp: 'devseed_accept_top_up', startTopUp: 'devseed_start_top_up_delivery', claimTopUp: 'devseed_claim_top_up_delivery',
};
/** Worker (3000 LGC) + extra ramp #1 (15500 LGC), in minor units: what the seed spends after its deliveries. */
export const FACILITY_SPEND_MINOR = 1850000;
/** Pure: İ3 offers can be short (the pair needs 2+ routes), so when the first job's pinned paid net cannot cover the worker and
 * the ramp, the cold-chain offer is delivered too. Decided from the pinned terms, so a rerun takes the same branch. */
export function needsColdDelivery(startingBalance, deliver) {
  const paid = deliver.terms.settlement.netReward + (deliver.terms.warehouse?.bonus ?? 0);
  return startingBalance + paid < FACILITY_SPEND_MINOR;
}
/** Pinned paid net of an offer (shortest route: cost net + warehouse bonus, no speed premium). */
const pinnedPaid = c => c.terms.settlement.netReward + (c.terms.warehouse?.bonus ?? 0);
/** Pure, FB11: every lc_dev_contract_v7 (and v8, v9) slot may draw a short single-route job, so the near job and the cold job together can
 * still miss the worker + ramp. Then a third offer is delivered: the best-paying other general-cargo offer from the start city
 * (the long Ankara slot, 400–900 km). Decided from the pinned terms, so a rerun takes the same branch; null when not needed. */
export function chooseTopUp(startingBalance, contracts, deliver, cold) {
  if (!needsColdDelivery(startingBalance, deliver) || startingBalance + pinnedPaid(deliver) + pinnedPaid(cold) >= FACILITY_SPEND_MINOR) return null;
  const others = contracts.filter(c => c.contractId !== deliver.contractId && c.contractId !== cold.contractId &&
    c.terms?.route?.originCityId === deliver.terms.route.originCityId && c.terms.coldChain === false)
    .sort((a, b) => pinnedPaid(b) - pinnedPaid(a) || (a.contractId < b.contractId ? -1 : 1));
  if (!others.length || startingBalance + pinnedPaid(deliver) + pinnedPaid(cold) + pinnedPaid(others[0]) < FACILITY_SPEND_MINOR) {
    throw new Error('The offered jobs cannot pay for the worker and the ramp; run seed:emulator-offers in the next epoch and retry.');
  }
  return others[0];
}

/** Pure: İ3/İ6 road events can extend an active delivery after startDelivery, so the arrival it returned (and the stored
 * expectedArrivalAt) is only a lower bound. Waits on the backend's own view (getMyDeliveries: expectedArrivalAt with the
 * events known now, arrivalReady once the full arrival has passed), re-reading after each wait until the delivery is
 * ready or no longer active. Capped: throws after maxRounds reads or maxWaitMs of waiting. Returns the rounds used. */
export const ARRIVAL_MARGIN_MS = 1500;
export const ARRIVAL_MAX_ROUNDS = 12;
export const ARRIVAL_MAX_WAIT_MS = 20 * 60000;
export async function waitForArrival(readView, { now, sleep, log, label, marginMs = ARRIVAL_MARGIN_MS, maxRounds = ARRIVAL_MAX_ROUNDS,
  maxWaitMs = ARRIVAL_MAX_WAIT_MS }) {
  let waited = 0;
  for (let round = 1; round <= maxRounds; round++) {
    const view = await readView();
    if (!view || view.status !== 'active' || view.arrivalReady) return round;
    const wait = Math.max(Date.parse(view.expectedArrivalAt) - now() + marginMs, 1000);
    if (waited + wait > maxWaitMs) break;
    log('waiting', label, `${Math.ceil(wait / 1000)} s (backend arrival ${view.expectedArrivalAt})`);
    await sleep(wait); waited += wait;
  }
  throw new Error(`${label}: the delivery has not arrived after ${Math.ceil(waited / 1000)} s of waiting; rerun the seed later.`);
}
/** Claims after waitForArrival; a DELIVERY_NOT_ARRIVED refusal writes nothing (no receipt), so the same fixed key is safe
 * to send again after re-reading the backend arrival. At most maxAttempts claims. */
export async function claimWhenArrived(claim, wait, maxAttempts = 3) {
  for (let attempt = 1; ; attempt++) {
    await wait();
    try { return await claim(); }
    catch (error) { if (error?.details?.code !== 'DELIVERY_NOT_ARRIVED' || attempt >= maxAttempts) throw error; }
  }
}

/** Throws unless this process can only reach the local emulators of the demo project. No arguments. */
export function assertPlayerSeedEnvironment(env, argv = []) {
  if (argv.length !== 0) throw new Error('seed-emulator-player takes no arguments.');
  assertSafeOverrides(env);
  for (const key of ['FIRESTORE_EMULATOR_HOST', 'FIREBASE_AUTH_EMULATOR_HOST']) {
    if (env[key] !== LOCAL_ENDPOINTS[key]) throw new Error(`${key}=${LOCAL_ENDPOINTS[key]} is required; refusing to run.`);
  }
}

export const HQ_ENV = 'LOGISTICORE_SEED_HQ';
/** The optional seed HQ from LOGISTICORE_SEED_HQ: null when unset or empty; a tr-NN-ad id; anything else refuses to run. */
export function seedHeadquarters(env) {
  const value = env[HQ_ENV];
  if (value === undefined || value === '') return null;
  if (!/^tr-\d{2}-[a-z]{2,32}$/.test(value)) throw new Error(`${HQ_ENV} must be a city id like tr-42-konya; refusing to run.`);
  return value;
}

/** Password for creating the Auth account: env var first, then an owner file outside the repository. Never logged. */
export function loadPassword(env, read = p => readFileSync(p, 'utf8'), exists = existsSync, repoRoot = REPO_ROOT) {
  const fromEnv = env[PASSWORD_ENV];
  if (fromEnv) {
    if (fromEnv.length < 12) throw new Error(`${PASSWORD_ENV} must be at least 12 characters.`);
    return fromEnv;
  }
  const file = env[PASSWORD_FILE_ENV];
  if (!file) throw new Error(`The Auth account does not exist yet: set ${PASSWORD_ENV} or ${PASSWORD_FILE_ENV} (owner secret).`);
  const resolved = path.resolve(file), root = path.resolve(repoRoot);
  if (!path.isAbsolute(file) || resolved === root || resolved.startsWith(root + path.sep) || file.includes('/LogistiCore/')) {
    throw new Error(`${PASSWORD_FILE_ENV} must be an absolute path outside the repository.`);
  }
  if (!exists(resolved)) throw new Error(`${PASSWORD_FILE_ENV} does not exist.`);
  const password = read(resolved).trim();
  if (password.length < 12) throw new Error(`${PASSWORD_FILE_ENV} must hold at least 12 characters.`);
  return password;
}

/** Pure: the receipt for our fixed key wins (replay); otherwise existing state means it was done elsewhere. */
export function stepStatus(receiptExists, effectExists) {
  return receiptExists ? 'replay' : effectExists ? 'exists' : 'run';
}

/** Pure: picks the delivery contract (plain R1 from the start city) and the cold-chain contract from the offered pool. */
export function chooseContracts(contracts) {
  const has = id => contracts.some(c => c.terms?.templateId === id);
  const set = has(LEGACY_TEMPLATES.deliver) ? LEGACY_TEMPLATES : has(NETWORK_V1_TEMPLATES.deliver) ? NETWORK_V1_TEMPLATES
    : has(V4_TEMPLATES.deliver) ? V4_TEMPLATES : has(V5_TEMPLATES.deliver) ? V5_TEMPLATES
    : has(V6_TEMPLATES.deliver) ? V6_TEMPLATES : has(V7_TEMPLATES.deliver) ? V7_TEMPLATES
    : has(V8_TEMPLATES.deliver) ? V8_TEMPLATES : has(V9_TEMPLATES.deliver) ? V9_TEMPLATES : { deliver: DELIVER_TEMPLATE, cold: COLD_TEMPLATE, city: START_CITY_ID };
  const [deliverId, coldId, city] = [set.deliver, set.cold, set.city];
  const pick = templateId => {
    const found = contracts.filter(c => c.terms?.templateId === templateId);
    if (found.length !== 1) throw new Error(`Expected exactly one offer for ${templateId}; is the dev world seeded (npm run seed:emulator)?`);
    return found[0];
  };
  const deliver = pick(deliverId), cold = pick(coldId);
  if (deliver.terms.route.originCityId !== city || deliver.terms.coldChain !== false) throw new Error('Unexpected delivery offer.');
  if (cold.terms.route.originCityId !== city || cold.terms.coldChain !== true) throw new Error('Unexpected cold-chain offer.');
  return { deliver, cold };
}

/** Pure: the account's facility must be the current layout in the start city. An emulator that still holds an older
 * facility (for example the day-5 izmir v3 one) cannot be migrated: restart the emulators (data is not persistent). */
export function assertCurrentFacility(state, version) {
  if (!state) throw new Error('The starter facility is missing after provisioning.');
  if (state.catalogVersion !== version || state.facilityCityId !== START_CITY) {
    throw new Error(`This emulator holds an older facility (${state.catalogVersion}, ${state.facilityCityId}); restart the emulators, ` +
      'then run npm run seed:emulator and npm run seed:emulator-player again.');
  }
}

/** Pure: the immutable synthetic XP-only entitlement (ECONOMY_CONTRACT Gün 5). */
export function entitlementDocument(companyId, economy, economyHash) {
  return { schemaVersion: 1, approval: 'synthetic_emulator_only', ownerUid: PLAYER_UID, companyId, configVersion: economy.version,
    configHash: economyHash, currency: economy.currency, scale: economy.scale, delta: 0, xpDelta: economy.thresholds[2], reason: 'synthetic_reward' };
}

async function authCall(pathname, body) {
  const response = await fetch(`${AUTH}${pathname}`, { method: 'POST', redirect: 'error', signal: AbortSignal.timeout(15000),
    headers: { 'Content-Type': 'application/json', Authorization: 'Bearer owner' }, body: JSON.stringify(body) });
  const json = await response.json();
  if (!response.ok) throw new Error(`Auth emulator refused (${json?.error?.message ?? response.status}).`);
  return json;
}

/** Creates the approved account with its fixed UID if missing; refuses an account with another email. */
async function ensureAuthAccount(env, log) {
  const found = (await authCall('/accounts:lookup', { localId: [PLAYER_UID] })).users ?? [];
  if (found.length) {
    if (found[0].email !== PLAYER_EMAIL) throw new Error('The approved UID exists with another email; refusing.');
    log('exists', 'auth account', PLAYER_EMAIL);
    return;
  }
  const created = await authCall('/accounts', { localId: PLAYER_UID, email: PLAYER_EMAIL, password: loadPassword(env), emailVerified: false });
  if (created.localId !== PLAYER_UID) throw new Error('Auth emulator returned another UID.');
  log('created', 'auth account', PLAYER_EMAIL);
}

const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));
const errorCode = error => error?.details?.code ?? error?.message ?? String(error);
const lgc = minor => (Number(minor) / 100).toFixed(2);

async function main() {
  assertPlayerSeedEnvironment(process.env, process.argv.slice(2));
  const headquartersCityId = seedHeadquarters(process.env);
  Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, FUNCTIONS_EMULATOR: 'true',
    FUNCTIONS_EMULATOR_HOST: LOCAL_ENDPOINTS.FUNCTIONS_EMULATOR_HOST, FIRESTORE_ENABLE_TRACING: 'off' });
  const log = (status, step, detail = '') => console.log(`${status.padEnd(9)} ${step}${detail ? `: ${detail}` : ''}`);
  await ensureAuthAccount(process.env, log);
  // The guard ran above; only now load the emulator-only Firestore client.
  const { createLocalFirestore } = await import('../functions/lib/identity.js');
  const db = createLocalFirestore();
  try {
    await runPlayerSeed(db, { log, sleep, now: () => Date.now(), headquartersCityId,
      read: async p => (await db.doc(p).get()).data(), create: (p, data) => db.doc(p).create(data) });
  } finally {
    await db.terminate();
  }
}

/**
 * The account flow with the real command code. `db` is the Firestore the commands use; read/create are plain document
 * accessors; clock (optional) is passed to every command that accepts one, now/sleep drive the arrival wait (on the backend's
 * getMyDeliveries view, so road events that extend a delivery after its start are waited for too).
 */
export async function runPlayerSeed(db, { read, create, log, clock, now, sleep, headquartersCityId = null }) {
  const { initializeIdentity } = await import('../functions/lib/identity.js');
  const { companyIdForUid, createCompanyCommand } = await import('../functions/lib/company.js');
  const { initializeCompanyEconomyCommand, runEconomyCommand, LOCAL_DEV_ECONOMY_VERSION } = await import('../functions/lib/economy.js');
  const { configHash, validateConfig } = await import('../functions/lib/economyModel.js');
  const { provisionCompanyStarterFleetCommand, STARTER_TRUCK, STARTER_DRIVER } = await import('../functions/lib/fleet.js');
  const { repinCompanyLogisticsCatalogCommand, LOGISTICS_REPIN_MARKER } = await import('../functions/lib/repinCatalog.js');
  const F = await import('../functions/lib/facility.js');
  const { generateCompanyContractOffersCommand } = await import('../functions/lib/devContract.js');
  const { acceptContractCommand } = await import('../functions/lib/contracts.js');
  const { startDeliveryCommand, claimDeliveryRewardCommand, readMyDeliveries } = await import('../functions/lib/deliveries.js');
  const { deliveryIdFor } = await import('../functions/lib/deliveryModel.js');
  const { hireStaffCommand } = await import('../functions/lib/staff.js');
  const { readMyDailyState } = await import('../functions/lib/dailyQuests.js');
  const { selectHeadquartersCommand } = await import('../functions/lib/cities.js');

  const auth = { uid: PLAYER_UID }, cid = companyIdForUid(PLAYER_UID), root = `v2Companies/${cid}`;
  const request = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
  const has = async p => (await read(p)) !== undefined;
  const statuses = {};
  /** Runs one real command with its fixed key unless it was done elsewhere. Returns the result, or null when skipped. */
  async function step(name, key, effectExists, run, describe = () => '') {
    const status = stepStatus(await has(`v2Players/${PLAYER_UID}/commands/${key}`), await effectExists());
    statuses[key] = status;
    if (status === 'exists') { log('exists', name, 'already present (not created by this script)'); return null; }
    const out = await run(request(key));
    log(status === 'replay' ? 'replayed' : 'done', name, describe(out.result));
    return out.result;
  }
  const economyDoc = await read(`v2WorldConfig/${LOCAL_DEV_ECONOMY_VERSION}`);
  if (!economyDoc) throw new Error('The dev world is not seeded: run npm run seed:emulator first.');
  const economy = validateConfig(economyDoc, LOCAL_DEV_ECONOMY_VERSION);

  await initializeIdentity(db, auth, { protocolVersion: 1 });
  log('done', 'player identity');
  await step('company', KEYS.company, () => has(root), r => createCompanyCommand(db, auth, { ...r, payload: { name: COMPANY_NAME } }), () => COMPANY_NAME);
  await step('economy', KEYS.economy, () => has(`${root}/claims/initialization`), r => initializeCompanyEconomyCommand(db, auth, r),
    () => `${lgc(economy.startingBalance)} ${economy.currency}`);
  await step('starter fleet (lc_dev_fleet_v1)', KEYS.fleet, () => has(`${root}/provisioning/starterFleet`), r => provisionCompanyStarterFleetCommand(db, auth, r));
  // lc_dev_contract_v1/v2 need fleet v2: the real internal repin command (not a callable), run once here.
  await step('repin starter fleet to lc_dev_fleet_v2', KEYS.repin, () => has(`${root}/provisioning/${LOGISTICS_REPIN_MARKER}`),
    r => repinCompanyLogisticsCatalogCommand(db, auth, r));
  await step('starter facility (v3.1)', KEYS.facility, () => has(`${root}/provisioning/starterFacility`),
    r => F.provisionCompanyStarterFacilityCommand(db, auth, r, clock), out => `${out.catalogVersion}, ${out.facilityCityId}`);
  assertCurrentFacility(await read(`${root}/facility/state`), F.LOCAL_DEV_FACILITY_VERSION);

  const entitlementPath = `${root}/entitlements/${ENTITLEMENT_ID}`, wanted = entitlementDocument(cid, economy, configHash(economy));
  const current = await read(entitlementPath);
  if (current === undefined) { await create(entitlementPath, wanted); log('created', 'level 3 entitlement', `+${wanted.xpDelta} XP, 0 LGC`); }
  else if (canonicalJson(current, 65536) !== canonicalJson(wanted, 65536)) throw new Error('The dev entitlement exists with other content; refusing.');
  else log('exists', 'level 3 entitlement');
  await step('consume level 3 entitlement', KEYS.level, () => has(`${root}/claims/entitlement_${ENTITLEMENT_ID}`),
    r => runEconomyCommand(db, auth, r, { kind: 'entitlement', id: ENTITLEMENT_ID }));

  const offers = await step('contract offers', KEYS.offers, async () => false, r => generateCompanyContractOffersCommand(db, auth, r, clock),
    out => `epoch ${out.epoch}, ${out.contractIds.length} offers`);
  const contracts = await Promise.all(offers.contractIds.map(id => read(`${root}/contracts/${id}`)));
  const { deliver, cold } = chooseContracts(contracts);
  const topUp = chooseTopUp(economy.startingBalance, contracts, deliver, cold);
  const accepted = c => async () => c.status !== 'offered';
  const describeAccept = out => `${out.contractId}, coldChain ${out.coldChain}, bonus ${out.settlement.warehouseBonusBps} bps = ${lgc(out.settlement.warehouseBonus)} LGC, net ${lgc(out.settlement.netReward)} LGC`;
  const leg = c => `${c.terms.route.originCityId}-${c.terms.route.destinationCityId}`;
  await step(`accept ${leg(deliver)}`, KEYS.acceptDeliver, accepted(deliver),
    r => acceptContractCommand(db, auth, { ...r, payload: { contractId: deliver.contractId } }, clock), describeAccept);
  await step(`accept ${leg(cold)} (cold chain)`, KEYS.acceptCold, accepted(cold),
    r => acceptContractCommand(db, auth, { ...r, payload: { contractId: cold.contractId } }, clock), describeAccept);

  /** The backend's current view of one delivery (getMyDeliveries, paged), or null. */
  async function deliveryView(id) {
    for (let after; ;) {
      const page = (await readMyDeliveries(db, auth, { protocolVersion: 1, ...(after ? { after } : {}) }, clock)).result;
      const found = page.items.find(d => d.deliveryId === id);
      if (found || !page.nextCursor) return found ?? null;
      after = page.nextCursor;
    }
  }
  const arrival = (id, label) => waitForArrival(() => deliveryView(id), { now, sleep, log, label });
  const deliveryId = deliveryIdFor(cid, deliver.contractId), deliveryPath = `${root}/deliveries/${deliveryId}`;
  await step(`start delivery ${leg(deliver)}`, KEYS.start, () => has(deliveryPath),
    r => startDeliveryCommand(db, auth, { ...r, payload: { contractId: deliver.contractId, truckId: STARTER_TRUCK, driverId: STARTER_DRIVER } }, clock),
    out => `arrives ${out.expectedArrivalAt}`);
  await step('claim delivery', KEYS.claim, async () => (await read(deliveryPath))?.status === 'completed',
    r => claimWhenArrived(() => claimDeliveryRewardCommand(db, auth, { ...r, payload: { deliveryId } }, clock), () => arrival(deliveryId, 'delivery arrival')),
    out => `net ${lgc(out.settlement.netReward)} LGC incl. warehouse bonus ${lgc(out.settlement.warehouseBonus)} LGC (${out.settlement.warehouseBonusBps} bps), ` +
      `company score +${out.companyScore.delta}`);

  if (needsColdDelivery(economy.startingBalance, deliver)) {
    const coldId = deliveryIdFor(cid, cold.contractId), coldPath = `${root}/deliveries/${coldId}`;
    await step(`start delivery ${leg(cold)} (cold chain)`, KEYS.startCold, () => has(coldPath),
      r => startDeliveryCommand(db, auth, { ...r, payload: { contractId: cold.contractId, truckId: STARTER_TRUCK, driverId: STARTER_DRIVER } }, clock),
      out => `arrives ${out.expectedArrivalAt}`);
    await step('claim cold delivery', KEYS.claimCold, async () => (await read(coldPath))?.status === 'completed',
      r => claimWhenArrived(() => claimDeliveryRewardCommand(db, auth, { ...r, payload: { deliveryId: coldId } }, clock),
        () => arrival(coldId, 'cold delivery arrival')),
      out => `net ${lgc(out.settlement.netReward)} LGC incl. warehouse bonus ${lgc(out.settlement.warehouseBonus)} LGC (${out.settlement.warehouseBonusBps} bps)`);
  }
  if (topUp) {
    const topUpId = deliveryIdFor(cid, topUp.contractId), topUpPath = `${root}/deliveries/${topUpId}`;
    await step(`accept ${leg(topUp)} (top-up)`, KEYS.acceptTopUp, accepted(topUp),
      r => acceptContractCommand(db, auth, { ...r, payload: { contractId: topUp.contractId } }, clock), describeAccept);
    await step(`start delivery ${leg(topUp)} (top-up)`, KEYS.startTopUp, () => has(topUpPath),
      r => startDeliveryCommand(db, auth, { ...r, payload: { contractId: topUp.contractId, truckId: STARTER_TRUCK, driverId: STARTER_DRIVER } }, clock),
      out => `arrives ${out.expectedArrivalAt}`);
    await step('claim top-up delivery', KEYS.claimTopUp, async () => (await read(topUpPath))?.status === 'completed',
      r => claimWhenArrived(() => claimDeliveryRewardCommand(db, auth, { ...r, payload: { deliveryId: topUpId } }, clock),
        () => arrival(topUpId, 'top-up delivery arrival')),
      out => `net ${lgc(out.settlement.netReward)} LGC incl. warehouse bonus ${lgc(out.settlement.warehouseBonus)} LGC (${out.settlement.warehouseBonusBps} bps)`);
  }
  // Worker first: after the deliveries the wallet covers worker (3000) + ramp #1 (15500) in this order, with the bonus.
  const staff = await read(`${root}/staff/state`);
  await step('hire warehouse worker', KEYS.hire, async () => (staff?.employees ?? []).some(e => e.role === 'warehouse_worker'),
    r => hireStaffCommand(db, auth, { ...r, payload: { role: 'warehouse_worker', level: 1, staffSeq: 0 } }, clock), out => `${out.staffId}, ${lgc(out.hirePrice)} LGC`);
  const facility = await read(`${root}/facility/state`);
  const placed = await step('place extra ramp #1', KEYS.place, async () => (facility?.structures ?? []).some(s => s.type === 'extra_ramp'),
    r => F.placeStructureCommand(db, auth, { ...r, payload: { structureType: 'extra_ramp', ordinal: 1 } }, clock), out => `slot ${out.slot}, finishes ${out.finishAt}`);
  if (placed) {
    if (now() >= Date.parse(placed.finishAt)) {
      await step('claim extra ramp #1 completion', KEYS.complete, async () => false,
        r => F.claimStructureCompletionCommand(db, auth, { ...r, payload: { structureId: placed.structureId } }, clock), out => `+${out.xp} XP, company score +${out.companyScore.delta}`);
    } else log('pending', 'extra ramp #1', `under construction until ${placed.finishAt}; rerun after that to claim its XP`);
  }
  if (headquartersCityId !== null) {
    // Last, so the seeded Ankara jobs and their warehouse bonus stay as without an HQ; only later pools see the open cities.
    const existing = (await read(`${root}/state/cities`))?.headquartersCityId;
    if (existing !== undefined && existing !== headquartersCityId) {
      throw new Error(`The seed player's HQ is already ${existing}; an HQ is selected once and cannot change to ${headquartersCityId}.`);
    }
    await step(`select headquarters ${headquartersCityId}`, KEYS.headquarters, async () => existing !== undefined,
      r => selectHeadquartersCommand(db, auth, { ...r, payload: { cityId: headquartersCityId } }),
      out => `free neighbours ${out.freeNeighbourCityIds.join(', ')}, ${out.openCityCount} open cities`);
  }
  const finance = await read(`${root}/state/finance`), progression = await read(`${root}/state/progression`);
  log('summary', 'wallet', `${lgc(finance.balance)} ${economy.currency}, XP ${progression.xp}, level ${progression.level}`);
  const score = await read(`${root}/state/companyScore`);
  log('summary', 'company score', score ? `total ${score.total}, week ${score.weekKey} ${score.weekly}` : 'none yet');
  // Read-only: the seed never claims the login reward or a quest, so both stay claimable for the client.
  const daily = (await readMyDailyState(db, auth, { protocolVersion: 1 }, clock)).result;
  if (daily.dailyReady) {
    log('summary', 'daily', `${daily.dayKey} login day ${daily.login.todayDay} ${daily.login.claimableToday ? 'claimable' : 'claimed'}, quests ` +
      daily.quests.map(q => `${q.slot} ${q.questId} ${q.progress}/${q.target}`).join(', '));
  } else log('summary', 'daily', 'not ready (run npm run seed:emulator)');
  return { companyId: cid, statuses, headquartersCityId: (await read(`${root}/state/cities`))?.headquartersCityId ?? null, balance: finance.balance, xp: progression.xp, companyScore: score?.total ?? 0, deliveryId, daily,
    contracts: { deliver: deliver.contractId, cold: cold.contractId, ...(topUp ? { topUp: topUp.contractId } : {}) } };
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  main().catch(error => { console.error(`failed: ${errorCode(error)}`); process.exitCode = 1; });
}
