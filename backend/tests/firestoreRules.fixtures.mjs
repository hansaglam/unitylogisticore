// İ9 (21 Dec 2026): inventory of every Firestore collection and query the Cloud Functions use.
// Shared by tests/firestoreRules.unit.test.mjs (static: the source matches this inventory) and
// tests/firestoreRules.emulators.test.mjs (rules matrix on the emulator). No Firebase SDK import here.
import { createHash } from 'node:crypto';

export const OWNER_UID = 'synthetic-owner';
export const OTHER_UID = 'synthetic-other';
export const companyIdFor = uid => `co_${createHash('sha256').update(uid).digest('hex')}`;

// Collection name -> where it lives. 'root' collections hold catalogs/config or per-uid documents.
export const COLLECTIONS = Object.freeze({
  // Root catalogs and config (shared, no player data).
  v2WorldConfig: 'root', v2BankCatalog: 'root', v2CommerceCatalog: 'root', v2ContractCatalog: 'root',
  v2DeliveryRules: 'root', v2FacilityCatalog: 'root', v2LiveOpsCatalog: 'root', v2LogisticsCatalog: 'root',
  v2MarketCatalog: 'root', v2MarketSelection: 'root', v2OfflineEarningsRules: 'root', v2OperatingCostCatalog: 'root',
  v2StaffCatalog: 'root', v2RoadNetworkCatalog: 'root', v2RouteNetworkCatalog: 'root', v2DailyQuestRules: 'root',
  // Root per-player documents (document id = uid or company id).
  v2Players: 'root-uid', v2MigrationRecords: 'root-uid', users: 'root-uid', v2Companies: 'root-company',
  // Root per-device documents (document id = sha256 of an FCM token; PUSH_TOKEN_CONTRACT).
  v2PushTokens: 'root',
  // Root store purchases (document id = sha256 of the store's number; no player in it) and the emulator's pretend store (STORE_PURCHASE_CONTRACT §5a, §6).
  v2StorePurchases: 'root', v2FakeStore: 'root',
  // Root ad numbers (document id = random; AD_REWARD_CONTRACT §8) and the emulator's pretend ad network (§9).
  v2AdRewards: 'root', v2FakeAds: 'root',
  // Root counts of the answers to road moments (no player in them; ROAD_MOMENTS_CONTRACT §5a).
  v2RoadMomentCrowd: 'root',
  // Under v2Players/{uid}.
  commands: 'player', rateLimits: 'player', push: 'player',
  // Under users/{uid} (the old game's record).
  serverState: 'legacyUser',
  // Under v2Companies/{companyId}/loans/{loanId}.
  repayments: 'loan',
  // Under v2Companies/{companyId}.
  acquisitionOffers: 'company', assets: 'company', assignments: 'company', bank: 'company', bankJournals: 'company',
  claims: 'company', contractPools: 'company', contracts: 'company', dailyQuests: 'company', deliveries: 'company',
  entitlements: 'company', facility: 'company', facilityMoments: 'company', roadMoments: 'company', ledger: 'company', loanOffers: 'company',
  loans: 'company', offlineSettlements: 'company', provisioning: 'company', scoreLedger: 'company',
  scoreWeeks: 'company', settlementJournals: 'company', staff: 'company', state: 'company', warehouses: 'company',
  goldClaims: 'company', goldLedger: 'company', storePurchases: 'company',
});

// Collection-name constants the source uses instead of string literals.
export const COLLECTION_CONSTANTS = Object.freeze({
  ROAD_NETWORK_COLLECTION: 'v2RoadNetworkCatalog',
  ROUTE_NETWORK_COLLECTION: 'v2RouteNetworkCatalog',
  DAILY_QUEST_RULES_COLLECTION: 'v2DailyQuestRules',
});

// One concrete document path per collection, for the given uid.
export function documentPath(name, uid) {
  const company = `v2Companies/${companyIdFor(uid)}`;
  switch (COLLECTIONS[name]) {
    case 'root': return `${name}/synthetic`;
    case 'root-uid': return `${name}/${uid}`;
    case 'root-company': return company;
    case 'player': return `v2Players/${uid}/${name}/synthetic`;
    case 'legacyUser': return `users/${uid}/${name}/current`;
    case 'loan': return `${company}/loans/synthetic-loan/${name}/synthetic`;
    case 'company': return `${company}/${name}/synthetic`;
    default: throw new Error(`Unknown collection ${name}`);
  }
}

// Every query the functions run (where/orderBy/startAfter/limit on a collection, recursiveDelete).
// `calls` are the query methods the source calls for it; `index` says which Firestore index serves it. Composite indexes needed today: none.
// A new query in functions/src fails tests/firestoreRules.unit.test.mjs until it is added here with its index.
export const QUERIES = Object.freeze([
  { file: 'commerce.ts', collection: 'acquisitionOffers', shape: 'orderBy(__name__) startAfter limit', calls: ['orderBy', 'startAfter'], index: 'built-in __name__ (no index entry)' },
  { file: 'contracts.ts', collection: 'contracts', shape: 'orderBy(__name__) startAfter limit', calls: ['orderBy', 'startAfter'], index: 'built-in __name__ (no index entry)' },
  { file: 'contracts.ts', collection: 'contracts', shape: 'where(status ==) limit', calls: ['where'], index: 'automatic single-field index on status' },
  { file: 'deliveries.ts', collection: 'deliveries', shape: 'orderBy(__name__) startAfter limit', calls: ['orderBy', 'startAfter'], index: 'built-in __name__ (no index entry)' },
  { file: 'deliveries.ts', collection: 'deliveries', shape: 'where(status ==) limit', calls: ['where'], index: 'automatic single-field index on status' },
  { file: 'deliveries.ts', collection: 'deliveries', shape: 'where(status ==) limit (getMyDeliveries)', calls: ['where'], index: 'automatic single-field index on status' },
  { file: 'logisticsReads.ts', collection: 'assets | warehouses', shape: 'orderBy(__name__) startAfter limit', calls: ['orderBy', 'startAfter'], index: 'built-in __name__ (no index entry)' },
  { file: 'fleet.ts', collection: 'assets', shape: 'where(kind ==) limit', calls: ['where'], index: 'automatic single-field index on kind' },
  { file: 'offerRefresh.ts', collection: 'assets', shape: 'where(kind ==) limit', calls: ['where'], index: 'automatic single-field index on kind' },
  { file: 'store.ts', collection: 'storePurchases', shape: 'orderBy(__name__) startAfter limit', calls: ['orderBy', 'startAfter'], index: 'built-in __name__ (no index entry)' },
  { file: 'account.ts', collection: 'v2Companies, users, v2MigrationRecords, v2Players trees', shape: 'recursiveDelete', calls: ['recursiveDelete'], index: 'built-in __name__ (no index entry)' },
]);

// The fields equality filters run on: a fieldOverride must never remove their single-field index.
export const QUERIED_FIELDS = Object.freeze([
  { collectionGroup: 'contracts', fieldPath: 'status' },
  { collectionGroup: 'deliveries', fieldPath: 'status' },
  { collectionGroup: 'assets', fieldPath: 'kind' },
]);
