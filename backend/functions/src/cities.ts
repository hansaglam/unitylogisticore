// CITY_UNLOCK_CONTRACT §6 (city state), §6b unlockCity and §7 getMyCityState (Ş4). Prices, rings, levels and free
// neighbours come from cityUnlockModel (Ş2); the client sends only a city id.
import { DocumentData, FieldValue, Firestore, Timestamp, Transaction } from "firebase-admin/firestore";
import { CommandError, executeCommand, unexpectedReadError } from "./commands";
import { readFoundation } from "./company";
import { operationId, planEconomyMutation } from "./economy";
import { exact, invalid, safe } from "./economyModel";
import { requireUid, validateIdentityRequest } from "./identity";
import { assertRuntimeEnvironment } from "./runtimeEnvironment";
import { CompanyState } from "./logisticsContext";
import { CITY_UNLOCK_RULES_V1, cityTerms, cityTermsTable, freeNeighbourCityIds, levelAllowsUnlock, startCityIds } from "./cityUnlockModel";
import { canonicalCityId, RoadNetwork, trRoadNetwork } from "./roadNetworkModel";
import { clockTime, ServerClock, serverClock } from "./contractModel";
import { ensureContractOffers } from "./offerRefresh";
import { CITY_ACCESS_RULES_V3, CityAccess } from "./roadContractModel";
import { typicalCargoIds } from "./cityCargo";
import { cityAdPrice, isAdRewardId } from "./adRewardsModel";
import { readWatchedAd } from "./adRewardsState";
import { planGoldMutation, readGold } from "./gold";
import { STORE_CATALOG_V1 } from "./storeModel";
import { readHoldings } from "./storeState";

export const CITY_UNLOCK_REASON = "city_unlock";
export const CITY_BONUS_REASON = "city_first_delivery_bonus";
export const CITY_VISIT_REASON = "city_first_visit";
/** §9a (2 Jan 2027, plan 2.3): the first delivery into a city makes the company know it. XP only; each city once, the headquarters never. */
export const CITY_VISIT_V1 = { version: "city_visit_v1", xp: 15 } as const;
const bonusSource = (cityId: string) => `city_bonus_${cityId}`;
const visitSource = (cityId: string) => `city_first_visit_${cityId}`;
const CITY_ID = /^tr-\d{2}-[a-z]{2,32}$/;

/** goldCityIds: opened with Altın; packCityIds: what the active sales packs keep open (STORE_PURCHASE_CONTRACT §2, §5b). Both
 * are read from their own documents and never stored here. adCities: of the unlocked ones, those opened for less after an ad, with what
 * was paid (AD_REWARD_CONTRACT §6); the field is there only when there is one. */
export type AdCity = { cityId: string; paidMinor: number };
export type CityState = { headquartersCityId: string; freeNeighbourCityIds: string[]; unlockedCityIds: string[]; adCities?: AdCity[]; goldCityIds?: string[]; packCityIds?: string[] };

/** Strict §6 schema, re-proven on every read: free neighbours are recomputed, unlocked cities must be purchasable. */
export function validateCityState(data: DocumentData | undefined, network: RoadNetwork = trRoadNetwork()): CityState {
  const withAds = data !== undefined && "adCities" in data;
  exact(data, `schemaVersion,rulesVersion,headquartersCityId,freeNeighbourCityIds,unlockedCityIds,selectedAt,updatedAt${withAds ? ",adCities" : ""}`);
  if (data.schemaVersion !== 1 || data.rulesVersion !== CITY_UNLOCK_RULES_V1.version || typeof data.headquartersCityId !== "string" ||
      !Array.isArray(data.freeNeighbourCityIds) || !Array.isArray(data.unlockedCityIds) ||
      !(data.selectedAt instanceof Timestamp) || !(data.updatedAt instanceof Timestamp)) invalid();
  const headquartersCityId = cityTerms(network, data.headquartersCityId).cityId;
  const free = freeNeighbourCityIds(network, headquartersCityId);
  if (data.freeNeighbourCityIds.length !== free.length || data.freeNeighbourCityIds.some((id: unknown, i: number) => id !== free[i])) invalid();
  const unlocked = data.unlockedCityIds as unknown[];
  if (unlocked.length > cityTermsTable(network).size || new Set(unlocked).size !== unlocked.length) invalid();
  for (const id of unlocked) {
    if (typeof id !== "string" || cityTerms(network, id).start || id === headquartersCityId || free.includes(id)) invalid();
  }
  if (withAds) {
    if (!Array.isArray(data.adCities) || new Set(data.adCities.map((c: AdCity) => c?.cityId)).size !== data.adCities.length) invalid();
    for (const city of data.adCities as DocumentData[]) {
      exact(city, "cityId,paidMinor");
      const terms = unlocked.includes(city.cityId) ? cityTerms(network, city.cityId) : invalid();
      if (terms.start || safe(city.paidMinor) < 1 || city.paidMinor >= terms.priceMinor) invalid();
    }
  }
  return { headquartersCityId, freeNeighbourCityIds: free, unlockedCityIds: unlocked as string[], ...(withAds ? { adCities: data.adCities as AdCity[] } : {}) };
}

export function cityStateRef(state: CompanyState) {
  return state.companyRef.collection("state").doc("cities");
}

/** The company's city state, or null when no headquarters was selected (every player before Ş3). */
export async function readCityState(tx: Transaction, state: CompanyState): Promise<CityState | null> {
  const doc = await tx.get(cityStateRef(state));
  if (!doc.exists) return null;
  const cities = validateCityState(doc.data()), { gold, packs } = await readHoldings(tx, state);
  const own = new Set([cities.headquartersCityId, ...cities.freeNeighbourCityIds, ...cities.unlockedCityIds]), goldCityIds = gold.openedCities.map(c => c.cityId);
  // A city is opened once: Altın spent on one that is open anyway is a broken book, not a gift.
  if (goldCityIds.some(id => own.has(id))) invalid();
  return { ...cities, goldCityIds, packCityIds: packs.flatMap(p => p.entry.openedCityIds).filter(id => !own.has(id) && !goldCityIds.includes(id)) };
}

/** §6: start cities ∪ HQ ∪ free neighbours ∪ unlocked (LGC, Altın) ∪ the active sales packs'; only the start cities without an HQ. */
export function openCityIds(cities: CityState | null, network: RoadNetwork = trRoadNetwork()): Set<string> {
  const open = new Set(startCityIds(network));
  if (cities) for (const id of [cities.headquartersCityId, ...earnedCityIds(cities)]) open.add(id);
  return open;
}

/** The opened cities a first delivery can earn a bonus in (§8a, §9): free neighbours, bought ones, those opened with Altın, the packs'; in that order. */
function earnedCityIds(cities: CityState): string[] {
  return [...cities.freeNeighbourCityIds, ...cities.unlockedCityIds, ...(cities.goldCityIds ?? []), ...(cities.packCityIds ?? [])];
}

/** {cityId} with, for unlockCity only, the money to pay with or the number of a watched ad. A request without them stays as it was
 * sent, so the receipts of older requests still match. */
function cityPayload(payload: unknown, keys: readonly string[]): { cityId: string; payWith?: "lgc" | "gold"; adRewardId?: string } {
  if (typeof payload !== "object" || payload === null || Array.isArray(payload) || !keys.includes(Object.keys(payload).sort().join(","))) throw new CommandError("INVALID_ARGUMENT");
  const { cityId, payWith, adRewardId } = payload as { cityId: unknown; payWith?: unknown; adRewardId?: unknown };
  if (typeof cityId !== "string" || !CITY_ID.test(cityId)) throw new CommandError("INVALID_ARGUMENT");
  if ("adRewardId" in payload) {
    if (!isAdRewardId(adRewardId)) throw new CommandError("INVALID_ARGUMENT");
    return { cityId, adRewardId };
  }
  if (!("payWith" in payload)) return { cityId };
  if (payWith !== "lgc" && payWith !== "gold") throw new CommandError("INVALID_ARGUMENT");
  return { cityId, payWith };
}
export function validateUnlockCityPayload(payload: unknown) {
  return cityPayload(payload, ["cityId", "cityId,payWith", "adRewardId,cityId"]);
}

type UnlockCode = "CITY_NOT_FOUND" | "CITY_ALREADY_OPEN" | "HEADQUARTERS_REQUIRED" | "LEVEL_TOO_LOW" | "INSUFFICIENT_FUNDS";
/** §6b checks that hold for both kinds of money, in contract order; null when the city is locked and may be opened. Pure. */
function cityBlocker(cityId: string, cities: CityState | null, network: RoadNetwork): UnlockCode | null {
  const terms = cityTermsTable(network).get(cityId);
  if (!terms) return "CITY_NOT_FOUND";
  if (terms.start) return "CITY_ALREADY_OPEN";
  if (!cities) return "HEADQUARTERS_REQUIRED";
  return openCityIds(cities, network).has(cityId) ? "CITY_ALREADY_OPEN" : null;
}
/** §6b checks for LGC in contract order; null when the city may be bought now. `priceMinor`: the price after an ad. Pure. */
export function unlockBlocker(cityId: string, cities: CityState | null, level: number, balance: number,
  network: RoadNetwork = trRoadNetwork(), priceMinor?: number): UnlockCode | null {
  const blocker = cityBlocker(cityId, cities, network), terms = cityTermsTable(network).get(cityId);
  if (blocker || !terms || terms.start) return blocker;
  if (!levelAllowsUnlock(level, terms)) return "LEVEL_TOO_LOW";
  if (balance < (priceMinor ?? terms.priceMinor)) return "INSUFFICIENT_FUNDS";
  return null;
}

export function validateSelectHeadquartersPayload(payload: unknown): { cityId: string } {
  return cityPayload(payload, ["cityId"]);
}

/** selectHeadquarters (§6a): once per player, any of the 81 cities, free. The facility moves with it logically
 * (its city becomes the HQ: ramps, cold room, staff and queue stay in their documents). */
export async function selectHeadquartersCommand(db: Firestore, auth: { uid: string } | undefined, data: unknown,
  clock: ServerClock = serverClock) {
  const attempts = new WeakMap<Transaction, { state: CompanyState; exists: boolean }>();
  const out = await executeCommand(db, auth, data, {
    name: "selectHeadquarters",
    validate: validateSelectHeadquartersPayload,
    async resolveCompany(tx, uid) {
      const state = await readFoundation(tx, db, uid);
      if (!state.economy) invalid();
      attempts.set(tx, { state, exists: (await tx.get(cityStateRef(state))).exists });
      return state.companyId;
    },
    async apply(tx, _uid, payload) {
      const { state, exists } = attempts.get(tx)!;
      const network = trRoadNetwork();
      if (!cityTermsTable(network).has(payload.cityId)) throw new CommandError("CITY_NOT_FOUND");
      if (exists) throw new CommandError("HEADQUARTERS_ALREADY_SELECTED");
      const free = headquartersFreeNeighbours(network, payload.cityId);
      const timestamp = FieldValue.serverTimestamp();
      tx.create(cityStateRef(state), { schemaVersion: 1, rulesVersion: CITY_UNLOCK_RULES_V1.version, headquartersCityId: payload.cityId,
        freeNeighbourCityIds: free, unlockedCityIds: [], selectedAt: timestamp, updatedAt: timestamp });
      return { headquartersCityId: payload.cityId, freeNeighbourCityIds: free,
        openCityCount: openCityIds({ headquartersCityId: payload.cityId, freeNeighbourCityIds: free, unlockedCityIds: [] }, network).size };
    },
  });
  // CONTRACT_CONTRACT "Sunucunun kendi teklif üretimi" (owner decision 1, 22 Dec): the HQ is the last first-setup step, so the
  // first offer pool is built here, after the command committed; it never changes the result.
  await ensureContractOffers(db, auth!.uid, clock);
  return out;
}

/** §6b "Altınla açma": any locked city for the catalogue's Altın price, no level needed. No LGC moves and state/cities stays as it is. */
async function openWithGold(tx: Transaction, state: CompanyState, cities: CityState | null, cityId: string) {
  const blocker = cityBlocker(cityId, cities, trRoadNetwork()), goldPrice = STORE_CATALOG_V1.cityGoldPrice;
  if (blocker || !cities) throw new CommandError(blocker ?? "HEADQUARTERS_REQUIRED");
  const gold = await readGold(tx, state);
  if (gold.balance < goldPrice) throw new CommandError("INSUFFICIENT_GOLD");
  const wallet = planGoldMutation(tx, state, gold);
  wallet.openCity(cityId, goldPrice);
  // Write phase: no further reads.
  const { operationId } = wallet.apply()!;
  return { cityId, payWith: "gold", goldPrice, goldBalance: wallet.state.balance, operationId,
    openCityCount: openCityIds({ ...cities, goldCityIds: [...(cities.goldCityIds ?? []), cityId] }).size };
}

/** unlockCity (§6b). Financial: BACKEND-03 receipt idempotency, never retried by the client. */
export function unlockCityCommand(db: Firestore, auth: { uid: string } | undefined, data: unknown, clock: ServerClock = serverClock) {
  const attempts = new WeakMap<Transaction, { state: CompanyState; cities: CityState | null }>();
  return executeCommand(db, auth, data, {
    name: "unlockCity",
    validate: validateUnlockCityPayload,
    async resolveCompany(tx, uid) {
      const state = await readFoundation(tx, db, uid);
      if (!state.economy) invalid();
      attempts.set(tx, { state, cities: await readCityState(tx, state) });
      return state.companyId;
    },
    async apply(tx, _uid, payload) {
      const { state, cities } = attempts.get(tx)!;
      if (payload.payWith === "gold") return openWithGold(tx, state, cities, payload.cityId);
      const economy = state.economy!, adRewardId = payload.adRewardId;
      const blocker = unlockBlocker(payload.cityId, cities, economy.level, adRewardId ? Infinity : economy.balance);
      if (blocker) throw new CommandError(blocker);
      const terms = cityTerms(trRoadNetwork(), payload.cityId);
      if (terms.start || !cities) invalid();
      // AD_REWARD_CONTRACT §6: the number first, then the money, which only has to be enough for the lower price.
      const ad = adRewardId ? await readWatchedAd(tx, state, adRewardId, ["city_half_price"], clockTime(clock)) : null;
      const price = ad ? cityAdPrice(terms.priceMinor) : terms.priceMinor;
      if (economy.balance < price) throw new CommandError("INSUFFICIENT_FUNDS");
      const source = `city_unlock_${payload.cityId}`;
      const [claim, ledger] = await tx.getAll(state.companyRef.collection("claims").doc(source),
        state.companyRef.collection("ledger").doc(operationId(state.companyId, source)));
      // A permanent source: the same city is never paid twice, even if the city state were rewritten.
      if (claim!.exists || ledger!.exists) invalid();
      const spending = planEconomyMutation(tx, state, economy.config, source, -price, 0, CITY_UNLOCK_REASON);
      // Write phase: no further reads.
      const unlockedCityIds = [...cities.unlockedCityIds, payload.cityId];
      tx.update(cityStateRef(state), { unlockedCityIds, ...(ad ? { adCities: [...(cities.adCities ?? []), { cityId: payload.cityId, paidMinor: price }] } : {}),
        updatedAt: FieldValue.serverTimestamp() });
      ad?.spend(0);
      const paid = spending.apply();
      return { cityId: payload.cityId, price: String(price), ...(ad ? { listPrice: String(terms.priceMinor) } : {}), balance: paid.balance, currency: paid.currency, scale: paid.scale,
        operationId: paid.operationId, openCityCount: openCityIds({ ...cities, unlockedCityIds }).size };
    },
  });
}

/** §8a window over the pending cities: all of them when n ≤ 2, otherwise two consecutive ones starting at 2·epoch mod n
 * (consecutive pools move by two, so every pending city comes within ⌈n/2⌉ pools). */
export function bonusCityWindow(pending: readonly string[], epoch: number): string[] {
  const n = pending.length;
  if (n <= 2) return [...pending];
  const start = (2 * epoch) % n;
  return [pending[start]!, pending[(start + 1) % n]!];
}

/** §8a (owner option B, 22 Dec; v3 since the variety-slot move): the cityAccess pin for a new pool. Pending cities are free neighbours (stored order)
 * then bought cities (unlock order), those opened with Altın, then the sales packs', whose first-delivery bonus claim does not exist yet. */
export async function offerCityAccess(tx: Transaction, state: CompanyState, cities: CityState, epoch: number): Promise<CityAccess> {
  const candidates = earnedCityIds(cities);
  const claims = candidates.length ? await tx.getAll(...candidates.map(id => state.companyRef.collection("claims").doc(bonusSource(id)))) : [];
  const pending = candidates.filter((_, i) => !claims[i]!.exists);
  return { rulesVersion: CITY_ACCESS_RULES_V3, openCityIds: [...openCityIds(cities)].sort(), headquartersCityId: cities.headquartersCityId,
    bonusCityIds: bonusCityWindow(pending, epoch) };
}

/** §9a read phase: the destination when this company has never delivered there, else null. */
async function firstVisit(tx: Transaction, state: CompanyState, cities: CityState, destinationCityId: string): Promise<string | null> {
  const cityId = canonicalCityId(destinationCityId);
  if (cityId === cities.headquartersCityId || !cityTermsTable(trRoadNetwork()).has(cityId)) return null;
  const source = visitSource(cityId);
  const [claim, ledger] = await tx.getAll(state.companyRef.collection("claims").doc(source),
    state.companyRef.collection("ledger").doc(operationId(state.companyId, source)));
  if (claim!.exists !== ledger!.exists) invalid();
  return claim!.exists ? null : cityId;
}

/** §9 (Ş7) read phase of claimDeliveryReward: the first-delivery bonus due for this contract's destination city, and §9a its first visit.
 * Only offers made under the new rules (pinned cityAccess; decision 4). A city qualifies when it is a free neighbour, a
 * city opened with LGC, Altın or an active sales pack now and was open at offer time; never the HQ or a start city (decision 2). Each city is paid once. */
export async function prepareCityFirstDeliveryBonus(tx: Transaction, state: CompanyState,
  terms: { route: { originCityId: string; destinationCityId: string }; cityAccess?: CityAccess }) {
  const access = terms.cityAccess;
  if (!state.economy) return null;
  const cities = await readCityState(tx, state);
  // Before a headquarters no city is the company's own: neither the bonus nor the visit exists yet.
  if (!cities) { if (access) invalid(); return null; }
  const network = trRoadNetwork(), visit = await firstVisit(tx, state, cities, terms.route.destinationCityId);
  // Owner decision a (§9): only the destination earns the bonus; a newly opened origin does not.
  const candidates = !access ? [] : [canonicalCityId(terms.route.destinationCityId)]
    .filter(id => access.openCityIds.includes(id) && earnedCityIds(cities).includes(id));
  const due: { cityId: string; amount: number }[] = [];
  for (const cityId of candidates) {
    const source = bonusSource(cityId);
    const [claim, ledger] = await tx.getAll(state.companyRef.collection("claims").doc(source),
      state.companyRef.collection("ledger").doc(operationId(state.companyId, source)));
    if (claim!.exists !== ledger!.exists) invalid();
    if (claim!.exists) continue;
    const t = cityTerms(network, cityId);
    if (t.start) invalid();
    due.push({ cityId, amount: t.firstDeliveryBonusMinor });
  }
  /** Write phase, after the delivery payment: one separate ledger line per city (and one for its XP), chained on the paid state. */
  return { apply(paid: { balance: string; xp: number; level: number }) {
    let economy = { ...state.economy!, balance: Number(paid.balance), xp: paid.xp }, balance = paid.balance, level = paid.level;
    const bonuses: { cityId: string; bonus: string; operationId: string }[] = [];
    for (const { cityId, amount } of due) {
      const done = planEconomyMutation(tx, { ...state, economy }, economy.config, bonusSource(cityId), amount, 0, CITY_BONUS_REASON).apply();
      economy = { ...economy, balance: Number(done.balance) }; balance = done.balance;
      bonuses.push({ cityId, bonus: String(amount), operationId: done.operationId });
    }
    // A company at the XP cap keeps its delivery: the visit is then simply not due.
    const known = visit !== null && economy.xp + CITY_VISIT_V1.xp <= economy.config.maxXp;
    if (known) {
      const done = planEconomyMutation(tx, { ...state, economy }, economy.config, visitSource(visit), 0, CITY_VISIT_V1.xp, CITY_VISIT_REASON).apply();
      economy = { ...economy, xp: done.xp }; level = done.level;
    }
    return { bonuses, balance, xp: economy.xp, level, visit: known ? { cityId: visit, xp: CITY_VISIT_V1.xp } : null };
  } };
}

/** The free neighbours selectHeadquarters gives a headquarters; getMyCityState's preview uses the same function (§7). */
export function headquartersFreeNeighbours(network: RoadNetwork, cityId: string): string[] {
  return freeNeighbourCityIds(network, cityId);
}

/** The HQ screen's preview (§7 headquartersOptions): every catalogue city with the free neighbours it would get. */
export function headquartersOptions(network: RoadNetwork): { cityId: string; freeNeighbourCityIds: string[] }[] {
  return [...cityTermsTable(network).keys()].map(cityId => ({ cityId, freeNeighbourCityIds: headquartersFreeNeighbours(network, cityId) }));
}

/** getMyCityState (§7). Read-only; every number comes from cityUnlockModel. */
export async function readMyCityState(db: Firestore, auth: { uid: string } | undefined, data: unknown) {
  assertRuntimeEnvironment();
  const uid = requireUid(auth); validateIdentityRequest(data);
  try {
    const { state, cities, paid } = await db.runTransaction(async tx => {
      const state = await readFoundation(tx, db, uid);
      const cities = state.economy ? await readCityState(tx, state) : null;
      // §9: paid bonuses are their permanent claims; nothing can be paid before an HQ.
      const ids = cities ? [...cityTermsTable(trRoadNetwork()).values()].filter(t => !t.start).map(t => t.cityId) : [];
      const docs = ids.length ? await tx.getAll(...ids.map(id => state.companyRef.collection("claims").doc(bonusSource(id)))) : [];
      const paid = new Set(ids.filter((_, i) => docs[i]!.exists));
      return { state, cities, paid };
    }, { readOnly: true });
    const serverTime = new Date().toISOString();
    if (!state.economy) return { protocolVersion: 1, serverTime, result: { hasCompany: !!state.companyData, economyReady: false } };
    const network = trRoadNetwork(), open = openCityIds(cities, network);
    const free = new Set(cities?.freeNeighbourCityIds ?? []);
    const rows = [...cityTermsTable(network).values()].map(t => ({
      cityId: t.cityId, open: open.has(t.cityId), start: t.start, headquarters: t.cityId === cities?.headquartersCityId,
      freeNeighbour: free.has(t.cityId),
      ring: t.start ? null : t.ring, price: t.start ? null : String(t.priceMinor), adPrice: t.start ? null : String(cityAdPrice(t.priceMinor)),
      requiredLevel: t.start ? null : t.requiredLevel,
      firstDeliveryBonus: t.start ? null : String(t.firstDeliveryBonusMinor),
      firstDeliveryBonusPaid: t.start || t.cityId === cities?.headquartersCityId ? null : paid.has(t.cityId),
      typicalCargoIds: typicalCargoIds(t.cityId),
    }));
    return { protocolVersion: 1, serverTime, result: { hasCompany: true, economyReady: true, rulesVersion: CITY_UNLOCK_RULES_V1.version,
      headquartersCityId: cities?.headquartersCityId ?? null, currency: state.economy.config.currency, scale: state.economy.config.scale,
      openCityCount: open.size, cityGoldPrice: STORE_CATALOG_V1.cityGoldPrice, cities: rows, ...(cities ? {} : { headquartersOptions: headquartersOptions(network) }) } };
  } catch (error) {
    if (error instanceof CommandError) throw error;
    throw unexpectedReadError(error, "getMyCityState");
  }
}
