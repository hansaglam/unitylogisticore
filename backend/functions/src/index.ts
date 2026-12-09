import { readMyWorldEvents } from "./liveOps";
import { claimLoginRewardCommand, claimQuestRewardCommand, readMyDailyState } from "./dailyQuests";
import { cancelConstructionCommand, claimStructureCompletionCommand, placeStructureCommand, provisionCompanyStarterFacilityCommand, readMyFacilityState } from "./facility";
import { claimOfflineEarningsCommand, readMyOfflineEarnings } from "./offlineEarnings";
import { fireStaffCommand, hireStaffCommand, readMyStaff, readStaffHiringOptions } from "./staff";
import { readMyMarketState } from "./market";
import { acquisitionCommand, readMyAcquisitionOffers } from "./commerce";
import { bankCommand, readMyBankState } from "./bank";
import { startDeliveryCommand, claimDeliveryRewardCommand, readMyDeliveries } from "./deliveries";
import { initializeApp } from "firebase-admin/app";
import { Firestore } from "firebase-admin/firestore";
import { CallableOptions, HttpsError, onCall } from "firebase-functions/v2/https";
import { assertLocalEnvironment, LOCAL_PROJECT } from "./localEnvironment";
import { createLocalFirestore, initializeIdentity } from "./identity";
import { acceptContractCommand, readMyContracts } from "./contracts";
import { generateCompanyContractOffersCommand } from "./devContract";
import { provisionCompanyStarterFleetCommand } from "./fleet";
import { readMyFleetState, readMyWarehouseState } from "./logisticsReads";
import { initializeCompanyEconomyCommand, readMyEconomyState } from "./economy";
import { createCompanyCommand, readMyCompanyState } from "./company";
import { enforceCommandRate } from "./rateLimit";

// Fail before exporting a function or initializing any SDK outside the local environment.
assertLocalEnvironment(process.env, true);

// Explicit emulator-only credential: never discover ADC or a developer's cloud credentials.
initializeApp({
  projectId: LOCAL_PROJECT,
  credential: {
    getAccessToken: async () => ({ access_token: "owner", expires_in: 3600 }),
  },
});

const localFirestore = createLocalFirestore();

type Auth = { uid: string } | undefined;
type Handler = (db: Firestore, auth: Auth, data: unknown) => unknown;

/** One place for every callable's options (SECURITY_AUDIT_V2). App Check stays off on the emulator;
 * the live launch turns enforceAppCheck on here, for every callable at once, after the client sends App Check tokens.
 */
const CALLABLE_OPTIONS: CallableOptions = { region: "us-central1", maxInstances: 1, enforceAppCheck: false };

/** Read callable: no idempotency key, not rate-counted. */
function read(handler: Handler) {
  return onCall(CALLABLE_OPTIONS, request => handler(localFirestore, request.auth, request.data));
}
/** State-changing callable: the per-UID command rate limit runs first; over the limit the command is not executed. */
function command(handler: Handler) {
  return onCall(CALLABLE_OPTIONS, async request => {
    await enforceCommandRate(localFirestore, request.auth);
    return handler(localFirestore, request.auth, request.data);
  });
}

export const getMyWorldEvents = read(readMyWorldEvents);
export const getMyMarketState = read(readMyMarketState);
export const getMyBankState = read(readMyBankState);
export const quoteCompanyLoan = command((db, auth, data) => bankCommand(db, auth, data, "quoteCompanyLoan"));
export const cancelCompanyLoanQuote = command((db, auth, data) => bankCommand(db, auth, data, "cancelCompanyLoanQuote"));
export const takeCompanyLoan = command((db, auth, data) => bankCommand(db, auth, data, "takeCompanyLoan"));
export const repayCompanyLoan = command((db, auth, data) => bankCommand(db, auth, data, "repayCompanyLoan"));
// Identity bootstrap is an idempotent read-like call without an idempotency key; it is not rate-counted.
export const ensurePlayerIdentity = read(initializeIdentity);

export const createCompany = command(createCompanyCommand);
export const getMyCompanyState = read((db, auth, data) => readMyCompanyState(db, auth, data));

export const localHealth = onCall(CALLABLE_OPTIONS, (request) => {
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

export const getMyEconomyState = read(readMyEconomyState);
export const initializeCompanyEconomy = command(initializeCompanyEconomyCommand);
export const provisionCompanyStarterFleet = command(provisionCompanyStarterFleetCommand);
export const getMyFleetState = read(readMyFleetState);
export const getMyWarehouseState = read(readMyWarehouseState);

export const generateCompanyContractOffers = command((db, auth, data) => generateCompanyContractOffersCommand(db, auth, data));
export const acceptContract = command((db, auth, data) => acceptContractCommand(db, auth, data));
export const getMyContracts = read((db, auth, data) => readMyContracts(db, auth, data));

export const startDelivery = command((db, auth, data) => startDeliveryCommand(db, auth, data));
export const claimDeliveryReward = command((db, auth, data) => claimDeliveryRewardCommand(db, auth, data));
export const getMyDeliveries = read((db, auth, data) => readMyDeliveries(db, auth, data));

export const buyVehicle = command((db, auth, data) => acquisitionCommand(db, auth, data, "buyVehicle"));
export const hireDriver = command((db, auth, data) => acquisitionCommand(db, auth, data, "hireDriver"));
export const acquireTrailer = command((db, auth, data) => acquisitionCommand(db, auth, data, "acquireTrailer"));
export const openWarehouse = command((db, auth, data) => acquisitionCommand(db, auth, data, "openWarehouse"));
export const upgradeWarehouse = command((db, auth, data) => acquisitionCommand(db, auth, data, "upgradeWarehouse"));
export const getMyAcquisitionOffers = read((db, auth, data) => readMyAcquisitionOffers(db, auth, data));

export const provisionCompanyStarterFacility = command((db, auth, data) => provisionCompanyStarterFacilityCommand(db, auth, data));
export const placeStructure = command((db, auth, data) => placeStructureCommand(db, auth, data));
export const cancelConstruction = command((db, auth, data) => cancelConstructionCommand(db, auth, data));
export const claimStructureCompletion = command((db, auth, data) => claimStructureCompletionCommand(db, auth, data));
export const getMyFacilityState = read((db, auth, data) => readMyFacilityState(db, auth, data));
export const claimOfflineEarnings = command((db, auth, data) => claimOfflineEarningsCommand(db, auth, data));
export const getMyOfflineEarnings = read((db, auth, data) => readMyOfflineEarnings(db, auth, data));
export const hireStaff = command((db, auth, data) => hireStaffCommand(db, auth, data));
export const fireStaff = command((db, auth, data) => fireStaffCommand(db, auth, data));
export const getMyStaff = read((db, auth, data) => readMyStaff(db, auth, data));
export const getStaffHiringOptions = read((db, auth, data) => readStaffHiringOptions(db, auth, data));
export const getMyDailyState = read((db, auth, data) => readMyDailyState(db, auth, data));
export const claimLoginReward = command((db, auth, data) => claimLoginRewardCommand(db, auth, data));
export const claimQuestReward = command((db, auth, data) => claimQuestRewardCommand(db, auth, data));
