import { readMyWorldEvents } from "./liveOps";
import { claimLoginRewardCommand, claimQuestRewardCommand, readMyDailyState } from "./dailyQuests";
import { readMyAchievements } from "./achievements";
import { readMyFacilityMoments, resolveFacilityMomentCommand } from "./facilityMoments";
import { cancelConstructionCommand, claimStructureCompletionCommand, placeStructureCommand, provisionCompanyStarterFacilityCommand, readMyFacilityState } from "./facility";
import { claimOfflineEarningsCommand, readMyOfflineEarnings } from "./offlineEarnings";
import { fireStaffCommand, hireStaffCommand, readMyStaff, readStaffHiringOptions } from "./staff";
import { readMyMarketState } from "./market";
import { acquisitionCommand, readMyAcquisitionOffers } from "./commerce";
import { refreshMyAcquisitionOffersCommand } from "./acquisitionOffers";
import { bankCommand, readMyBankState } from "./bank";
import { startDeliveryCommand, claimDeliveryRewardCommand, readMyDeliveries, readMyRoadEvents, rerouteDeliveryCommand, resolveRoadMomentCommand } from "./deliveries";
import { Firestore } from "firebase-admin/firestore";
import { CallableOptions, HttpsError, HttpsOptions, onCall, onRequest } from "firebase-functions/v2/https";
import { openDatabase } from "./database";
import { doorHandler, DoorCalls } from "./gameDoor";
import { initializeIdentity } from "./identity";
import { readyForPlayers } from "./liveCatalogs";
import { LIVE_MAX_INSTANCES } from "./liveCallables";
import { liveSecrets, staysAwake } from "./liveBuild";
import { assertLocalEnvironment } from "./localEnvironment";
import { isLive } from "./runtimeEnvironment";
import { extendOffersForNewTruck } from "./offerRefresh";
import { acceptContractCommand, readMyContracts } from "./contracts";
import { generateCompanyContractOffersCommand } from "./devContract";
import { provisionCompanyStarterFleetCommand } from "./fleet";
import { readMyFleetState, readMyWarehouseState } from "./logisticsReads";
import { initializeCompanyEconomyCommand, readMyEconomyState } from "./economy";
import { createCompanyCommand, readMyCompanyState } from "./company";
import { renameCompanyCommand } from "./companyName";
import { claimTeamGiftCommand } from "./teamGift";
import { enforceCommandRate, enforceRequestSize, ReadRateLimiter } from "./rateLimit";
import { readMyStart } from "./start";
import { unexpectedReadError } from "./commands";
import { deleteMyAccountCommand } from "./account";
import { clearMyPushTokenCommand, registerMyPushTokenCommand } from "./pushTokens";
import { readMyCityState, selectHeadquartersCommand, unlockCityCommand } from "./cities";
import { checkStore, claimStorePurchaseCommand, readMyStore } from "./store";
import { beginAdRewardCommand, claimAdRewardCommand, readMyAdRewards, receiveAdMessage } from "./adRewards";

// Every callable of the game, the same code for both entry points: index.ts (local emulator, all of them) and live.ts (the
// live project, only the names in liveCallables.ts). Loading this module anywhere else fails in openDatabase.
const database = openDatabase();

type Auth = { uid: string } | undefined;
type Handler = (db: Firestore, auth: Auth, data: unknown) => unknown;

// maxInstances stays 1 on the emulator: more instances make it start extra workers, and their cold start exceeded the
// emulator tests' 20 s request timeout. The live value (10, 10 Dec decision) is LIVE_MAX_INSTANCES in liveCallables.ts.
const LOCAL_OPTIONS: CallableOptions = { region: "us-central1", maxInstances: 1, enforceAppCheck: false };
/** The live server stands beside its database (Firestore eur3; owner, 1 Jan 2027): every read and write would cross the ocean
 * otherwise. The game names the same region (ClientProtocol.LiveFunctionsRegion); changing it needs a new version of the game. */
const LIVE_REGION = "europe-west1";
/** One place for every callable's options (SECURITY_AUDIT_V2). App Check arrives with v2.1 (10 Dec decision): it is turned on
 * here, for every callable at once, after the client sends App Check tokens. */
const CALLABLE_OPTIONS: CallableOptions = !isLive() ? LOCAL_OPTIONS :
  { region: LIVE_REGION, maxInstances: LIVE_MAX_INSTANCES, concurrency: 80, cpu: 1, memory: "512MiB", timeoutSeconds: 60, enforceAppCheck: false, secrets: liveSecrets(), ...(staysAwake() ? { minInstances: 1 } : {}) };

/** Read callable: no idempotency key, no Firestore rate counter. Order: body size (D-7), the in-memory per-UID read limit (D-3),
 * then the handler. An unexpected non-HttpsError is logged with redacted fields (D-6) and returned as INTERNAL.
 */
function read(name: string, handler: Handler) {
  const limiter = new ReadRateLimiter();
  return onCall(CALLABLE_OPTIONS, async request => {
    enforceRequestSize(request.rawRequest);
    limiter.enforce(request.auth);
    try {
      await readyForPlayers(database);
      return await handler(database, request.auth, request.data);
    } catch (error) {
      if (error instanceof HttpsError) throw error;
      throw unexpectedReadError(error, name);
    }
  });
}
/** State-changing callable: body size first (D-7), then the per-UID command rate limit; over either limit the command is not executed. */
function command(handler: Handler) {
  return onCall(CALLABLE_OPTIONS, async request => {
    enforceRequestSize(request.rawRequest);
    await enforceCommandRate(database, request.auth);
    await readyForPlayers(database);
    return handler(database, request.auth, request.data);
  });
}
/** GAME_DOOR_CONTRACT (31 Dec): one function in front of the callables below, so that a player waits for one server to start and not
 * for one per call. Whatever a call passes on its own it passes here too: the door runs the callable itself. */
export function openDoor(calls: DoorCalls) {
  return onCall(CALLABLE_OPTIONS, doorHandler(database, calls));
}

export const getMyWorldEvents = read("getMyWorldEvents", readMyWorldEvents);
export const getMyMarketState = read("getMyMarketState", readMyMarketState);
export const getMyBankState = read("getMyBankState", readMyBankState);
export const quoteCompanyLoan = command((db, auth, data) => bankCommand(db, auth, data, "quoteCompanyLoan"));
export const cancelCompanyLoanQuote = command((db, auth, data) => bankCommand(db, auth, data, "cancelCompanyLoanQuote"));
export const takeCompanyLoan = command((db, auth, data) => bankCommand(db, auth, data, "takeCompanyLoan"));
export const repayCompanyLoan = command((db, auth, data) => bankCommand(db, auth, data, "repayCompanyLoan"));
// Identity bootstrap is an idempotent read-like call without an idempotency key; it is not rate-counted.
export const ensurePlayerIdentity = read("ensurePlayerIdentity", initializeIdentity);
// GAME_DOOR_CONTRACT §3: the four reads of every start in one answer.
export const getMyStart = read("getMyStart", readMyStart);

// ACCOUNT_CONTRACT: rate-counted like a command; it carries no idempotency key (its receipts are deleted with the player).
export const deleteMyAccount = command((db, auth, data) => deleteMyAccountCommand(db, auth, data));
// PUSH_TOKEN_CONTRACT (B2): bind this device's FCM token to the trusted user, or forget it.
export const registerMyPushToken = command((db, auth, data) => registerMyPushTokenCommand(db, auth, data));
export const clearMyPushToken = command((db, auth, data) => clearMyPushTokenCommand(db, auth, data));
// CITY_UNLOCK_CONTRACT §6b/§7 (Ş4): buy a city with LGC; read the 81 cities' open state and terms.
// CITY_UNLOCK_CONTRACT §6a (Ş3): choose the headquarters once; the facility moves there.
export const selectHeadquarters = command((db, auth, data) => selectHeadquartersCommand(db, auth, data));
export const unlockCity = command((db, auth, data) => unlockCityCommand(db, auth, data));
export const getMyCityState = read("getMyCityState", (db, auth, data) => readMyCityState(db, auth, data));
// STORE_PURCHASE_CONTRACT (25 Dec): packs and Altın; on the emulator only the pretend store can answer.
export const getMyStore = read("getMyStore", (db, auth, data) => readMyStore(db, auth, data));
export const claimStorePurchase = command((db, auth, data) => claimStorePurchaseCommand(db, auth, data));

// AD_REWARD_CONTRACT (29 Dec): one rewarded ad a day in three places; on the emulator only the pretend ad network can answer.
export const getMyAdRewards = read("getMyAdRewards", (db, auth, data) => readMyAdRewards(db, auth, data));
export const beginAdReward = command((db, auth, data) => beginAdRewardCommand(db, auth, data));
export const claimAdReward = command((db, auth, data) => claimAdRewardCommand(db, auth, data));
/** The only address anybody may call: the ad network's, not the player's (AD_REWARD_CONTRACT §7). It answers with a status and no
 * words, reads the query as it was sent (the signature is over it), and few instances are enough for it. */
const AD_MESSAGE_OPTIONS: HttpsOptions = !isLive() ? { region: "us-central1", maxInstances: 1 } :
  { region: LIVE_REGION, maxInstances: 2, concurrency: 80, cpu: 1, memory: "256MiB", timeoutSeconds: 30, invoker: "public" };
export const adRewardCallback = onRequest(AD_MESSAGE_OPTIONS, async (request, response) => {
  const at = request.originalUrl.indexOf("?");
  response.status(await receiveAdMessage(database, request.method, at < 0 ? "" : request.originalUrl.slice(at + 1))).end();
});

export const createCompany = command(createCompanyCommand);
// COMPANY_CONTRACT "renameCompany" (2 Jan 2027): once free, then for LGC.
export const renameCompany = command((db, auth, data) => renameCompanyCommand(db, auth, data));
// FLEET_CONTRACT "İkinci tır hediyesi" (2 Jan 2027): a second truck with its driver, once, from level 2.
// Like a bought truck it brings its own jobs to the open list (CONTRACT_CONTRACT "Yeni tır, açık havuz").
export const claimTeamGift = command(async (db, auth, data) => {
  const result = await claimTeamGiftCommand(db, auth, data);
  await extendOffersForNewTruck(db, auth!.uid);
  return result;
});
export const getMyCompanyState = read("getMyCompanyState", (db, auth, data) => readMyCompanyState(db, auth, data));

export const localHealth = onCall(CALLABLE_OPTIONS, (request) => {
  enforceRequestSize(request.rawRequest);
  assertLocalEnvironment(process.env, true);
  // Emulator token decoding can produce an auth object without a UID for malformed tokens.
  if (typeof request.auth?.uid !== "string" || request.auth.uid.length === 0) {
    throw new HttpsError("unauthenticated", "Authentication required.", {
      code: "UNAUTHENTICATED", messageKey: "errors.unauthenticated",
    });
  }
  const data: unknown = request.data;
  if (typeof data !== "object" || data === null || Array.isArray(data) ||
      Object.keys(data).length !== 1 || !("protocolVersion" in data) || data.protocolVersion !== 1) {
    throw new HttpsError("invalid-argument", "Expected protocolVersion 1 only.", {
      code: "INVALID_ARGUMENT", messageKey: "errors.invalid_argument",
    });
  }
  // No database access, gameplay writes, identity echo, or idempotency record is needed.
  return { protocolVersion: 1, serverTime: new Date().toISOString(), result: { status: "ok" } };
});

export const getMyEconomyState = read("getMyEconomyState", readMyEconomyState);
export const initializeCompanyEconomy = command(initializeCompanyEconomyCommand);
export const provisionCompanyStarterFleet = command(provisionCompanyStarterFleetCommand);
export const getMyFleetState = read("getMyFleetState", readMyFleetState);
export const getMyWarehouseState = read("getMyWarehouseState", readMyWarehouseState);

export const generateCompanyContractOffers = command((db, auth, data) => generateCompanyContractOffersCommand(db, auth, data));
export const acceptContract = command((db, auth, data) => acceptContractCommand(db, auth, data));
export const getMyContracts = read("getMyContracts", (db, auth, data) => readMyContracts(db, auth, data));

export const startDelivery = command((db, auth, data) => startDeliveryCommand(db, auth, data));
// STORE_PURCHASE_CONTRACT §7: a changed client could skip getMyStore, but not the pay, so a due refund check runs here too.
export const claimDeliveryReward = command(async (db, auth, data) => {
  await checkStore(db, auth);
  return claimDeliveryRewardCommand(db, auth, data);
});
export const getMyDeliveries = read("getMyDeliveries", (db, auth, data) => readMyDeliveries(db, auth, data));
export const rerouteDelivery = command((db, auth, data) => rerouteDeliveryCommand(db, auth, data));
export const resolveRoadMoment = command((db, auth, data) => resolveRoadMomentCommand(db, auth, data));
export const getMyRoadEvents = read("getMyRoadEvents", (db, auth, data) => readMyRoadEvents(db, auth, data));

/** CONTRACT_CONTRACT "Tır sayısıyla büyüyen havuz eki": the open job list grows with the new truck; the purchase result never changes. */
const truckPurchase = async (db: Firestore, auth: { uid: string } | undefined, data: unknown, kind: "buyVehicle" | "buyTruckWithDriver") => {
  const result = await acquisitionCommand(db, auth, data, kind);
  await extendOffersForNewTruck(db, auth!.uid);
  return result;
};
export const buyVehicle = command((db, auth, data) => truckPurchase(db, auth, data, "buyVehicle"));
export const buyTruckWithDriver = command((db, auth, data) => truckPurchase(db, auth, data, "buyTruckWithDriver"));
export const refreshMyAcquisitionOffers = command((db, auth, data) => refreshMyAcquisitionOffersCommand(db, auth, data));
export const hireDriver = command((db, auth, data) => acquisitionCommand(db, auth, data, "hireDriver"));
export const acquireTrailer = command((db, auth, data) => acquisitionCommand(db, auth, data, "acquireTrailer"));
export const openWarehouse = command((db, auth, data) => acquisitionCommand(db, auth, data, "openWarehouse"));
export const upgradeWarehouse = command((db, auth, data) => acquisitionCommand(db, auth, data, "upgradeWarehouse"));
export const getMyAcquisitionOffers = read("getMyAcquisitionOffers", (db, auth, data) => readMyAcquisitionOffers(db, auth, data));

export const provisionCompanyStarterFacility = command((db, auth, data) => provisionCompanyStarterFacilityCommand(db, auth, data));
export const placeStructure = command((db, auth, data) => placeStructureCommand(db, auth, data));
export const cancelConstruction = command((db, auth, data) => cancelConstructionCommand(db, auth, data));
export const claimStructureCompletion = command((db, auth, data) => claimStructureCompletionCommand(db, auth, data));
export const getMyFacilityState = read("getMyFacilityState", (db, auth, data) => readMyFacilityState(db, auth, data));
export const claimOfflineEarnings = command((db, auth, data) => claimOfflineEarningsCommand(db, auth, data));
export const getMyOfflineEarnings = read("getMyOfflineEarnings", (db, auth, data) => readMyOfflineEarnings(db, auth, data));
export const hireStaff = command((db, auth, data) => hireStaffCommand(db, auth, data));
export const fireStaff = command((db, auth, data) => fireStaffCommand(db, auth, data));
export const getMyStaff = read("getMyStaff", (db, auth, data) => readMyStaff(db, auth, data));
export const getStaffHiringOptions = read("getStaffHiringOptions", (db, auth, data) => readStaffHiringOptions(db, auth, data));
export const getMyDailyState = read("getMyDailyState", (db, auth, data) => readMyDailyState(db, auth, data));
export const claimLoginReward = command((db, auth, data) => claimLoginRewardCommand(db, auth, data));
export const claimQuestReward = command((db, auth, data) => claimQuestRewardCommand(db, auth, data));
export const getMyAchievements = read("getMyAchievements", (db, auth, data) => readMyAchievements(db, auth, data));
export const getMyFacilityMoments = read("getMyFacilityMoments", (db, auth, data) => readMyFacilityMoments(db, auth, data));
export const resolveFacilityMoment = command((db, auth, data) => resolveFacilityMomentCommand(db, auth, data));
