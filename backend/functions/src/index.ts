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
import { HttpsError, onCall } from "firebase-functions/v2/https";
import { assertLocalEnvironment, LOCAL_PROJECT } from "./localEnvironment";
import { createLocalFirestore, initializeIdentity } from "./identity";
import { acceptContractCommand, readMyContracts } from "./contracts";
import { generateCompanyContractOffersCommand } from "./devContract";
import { provisionCompanyStarterFleetCommand } from "./fleet";
import { readMyFleetState, readMyWarehouseState } from "./logisticsReads";
import { initializeCompanyEconomyCommand, readMyEconomyState } from "./economy";
import { createCompanyCommand, readMyCompanyState } from "./company";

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
export const getMyWorldEvents = onCall({region:"us-central1",maxInstances:1},r=>readMyWorldEvents(localFirestore,r.auth,r.data));
export const getMyMarketState = onCall({region:"us-central1",maxInstances:1},r=>readMyMarketState(localFirestore,r.auth,r.data));
export const getMyBankState = onCall({ region: "us-central1", maxInstances: 1 }, r => readMyBankState(localFirestore,r.auth,r.data));
export const quoteCompanyLoan = onCall({ region: "us-central1", maxInstances: 1 }, r => bankCommand(localFirestore,r.auth,r.data,"quoteCompanyLoan"));
export const cancelCompanyLoanQuote = onCall({ region: "us-central1", maxInstances: 1 }, r => bankCommand(localFirestore,r.auth,r.data,"cancelCompanyLoanQuote"));
export const takeCompanyLoan = onCall({ region: "us-central1", maxInstances: 1 }, r => bankCommand(localFirestore,r.auth,r.data,"takeCompanyLoan"));
export const repayCompanyLoan = onCall({ region: "us-central1", maxInstances: 1 }, r => bankCommand(localFirestore,r.auth,r.data,"repayCompanyLoan"));
export const ensurePlayerIdentity = onCall({ region: "us-central1", maxInstances: 1 }, (request) =>
  initializeIdentity(localFirestore, request.auth, request.data));

export const createCompany = onCall({ region: "us-central1", maxInstances: 1 }, (request) =>
  createCompanyCommand(localFirestore, request.auth, request.data));

export const getMyCompanyState = onCall({ region: "us-central1", maxInstances: 1 }, (request) =>
  readMyCompanyState(localFirestore, request.auth, request.data));

export const localHealth = onCall({ region: "us-central1", maxInstances: 1 }, (request) => {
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

export const getMyEconomyState = onCall({ region: "us-central1", maxInstances: 1 }, (request) =>
  readMyEconomyState(localFirestore, request.auth, request.data));

export const initializeCompanyEconomy = onCall({ region: "us-central1", maxInstances: 1 }, (request) =>
  initializeCompanyEconomyCommand(localFirestore, request.auth, request.data));

export const provisionCompanyStarterFleet = onCall({ region: "us-central1", maxInstances: 1 }, (request) =>
  provisionCompanyStarterFleetCommand(localFirestore, request.auth, request.data));

export const getMyFleetState = onCall({ region: "us-central1", maxInstances: 1 }, request =>
  readMyFleetState(localFirestore, request.auth, request.data));
export const getMyWarehouseState = onCall({ region: "us-central1", maxInstances: 1 }, request =>
  readMyWarehouseState(localFirestore, request.auth, request.data));

export const generateCompanyContractOffers = onCall({ region: "us-central1", maxInstances: 1 }, request =>
  generateCompanyContractOffersCommand(localFirestore, request.auth, request.data));
export const acceptContract = onCall({ region: "us-central1", maxInstances: 1 }, request =>
  acceptContractCommand(localFirestore, request.auth, request.data));
export const getMyContracts = onCall({ region: "us-central1", maxInstances: 1 }, request =>
  readMyContracts(localFirestore, request.auth, request.data));

export const startDelivery = onCall({ region: "us-central1", maxInstances: 1 }, request =>
  startDeliveryCommand(localFirestore, request.auth, request.data));
export const claimDeliveryReward = onCall({ region: "us-central1", maxInstances: 1 }, request =>
  claimDeliveryRewardCommand(localFirestore, request.auth, request.data));
export const getMyDeliveries = onCall({ region: "us-central1", maxInstances: 1 }, request =>
  readMyDeliveries(localFirestore, request.auth, request.data));

export const buyVehicle = onCall({ region: "us-central1", maxInstances: 1 }, request => acquisitionCommand(localFirestore, request.auth, request.data, "buyVehicle"));

export const hireDriver = onCall({ region: "us-central1", maxInstances: 1 }, request => acquisitionCommand(localFirestore, request.auth, request.data, "hireDriver"));

export const acquireTrailer = onCall({ region: "us-central1", maxInstances: 1 }, request => acquisitionCommand(localFirestore, request.auth, request.data, "acquireTrailer"));

export const openWarehouse = onCall({ region: "us-central1", maxInstances: 1 }, request => acquisitionCommand(localFirestore, request.auth, request.data, "openWarehouse"));

export const upgradeWarehouse = onCall({ region: "us-central1", maxInstances: 1 }, request => acquisitionCommand(localFirestore, request.auth, request.data, "upgradeWarehouse"));
export const getMyAcquisitionOffers = onCall({ region: "us-central1", maxInstances: 1 }, request => readMyAcquisitionOffers(localFirestore, request.auth, request.data));

export const provisionCompanyStarterFacility = onCall({ region: "us-central1", maxInstances: 1 }, request =>
  provisionCompanyStarterFacilityCommand(localFirestore, request.auth, request.data));
export const placeStructure = onCall({ region: "us-central1", maxInstances: 1 }, request =>
  placeStructureCommand(localFirestore, request.auth, request.data));
export const cancelConstruction = onCall({ region: "us-central1", maxInstances: 1 }, request =>
  cancelConstructionCommand(localFirestore, request.auth, request.data));
export const claimStructureCompletion = onCall({ region: "us-central1", maxInstances: 1 }, request =>
  claimStructureCompletionCommand(localFirestore, request.auth, request.data));
export const getMyFacilityState = onCall({ region: "us-central1", maxInstances: 1 }, request =>
  readMyFacilityState(localFirestore, request.auth, request.data));
export const claimOfflineEarnings = onCall({ region: "us-central1", maxInstances: 1 }, request =>
  claimOfflineEarningsCommand(localFirestore, request.auth, request.data));
export const getMyOfflineEarnings = onCall({ region: "us-central1", maxInstances: 1 }, request =>
  readMyOfflineEarnings(localFirestore, request.auth, request.data));
export const hireStaff = onCall({ region: "us-central1", maxInstances: 1 }, request =>
  hireStaffCommand(localFirestore, request.auth, request.data));
export const fireStaff = onCall({ region: "us-central1", maxInstances: 1 }, request =>
  fireStaffCommand(localFirestore, request.auth, request.data));
export const getMyStaff = onCall({ region: "us-central1", maxInstances: 1 }, request =>
  readMyStaff(localFirestore, request.auth, request.data));
export const getStaffHiringOptions = onCall({ region: "us-central1", maxInstances: 1 }, request =>
  readStaffHiringOptions(localFirestore, request.auth, request.data));
export const getMyDailyState = onCall({ region: "us-central1", maxInstances: 1 }, request =>
  readMyDailyState(localFirestore, request.auth, request.data));
export const claimLoginReward = onCall({ region: "us-central1", maxInstances: 1 }, request =>
  claimLoginRewardCommand(localFirestore, request.auth, request.data));
export const claimQuestReward = onCall({ region: "us-central1", maxInstances: 1 }, request =>
  claimQuestRewardCommand(localFirestore, request.auth, request.data));
