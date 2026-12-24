// CITY_UNLOCK_CONTRACT §6 (city state), §6b unlockCity and §7 getMyCityState (Ş4). Prices, rings, levels and free
// neighbours come from cityUnlockModel (Ş2); the client sends only a city id.
import { DocumentData, FieldValue, Firestore, Timestamp, Transaction } from "firebase-admin/firestore";
import { CommandError, executeCommand, unexpectedReadError } from "./commands";
import { readFoundation } from "./company";
import { operationId, planEconomyMutation } from "./economy";
import { exact, invalid } from "./economyModel";
import { requireUid, validateIdentityRequest } from "./identity";
import { assertLocalEnvironment } from "./localEnvironment";
import { CompanyState } from "./logisticsContext";
import { CITY_UNLOCK_RULES_V1, cityTerms, cityTermsTable, freeNeighbourCityIds, levelAllowsUnlock, startCityIds } from "./cityUnlockModel";
import { canonicalCityId, RoadNetwork, trRoadNetwork } from "./roadNetworkModel";
import { ServerClock, serverClock } from "./contractModel";
import { ensureContractOffers } from "./offerRefresh";
import { CITY_ACCESS_RULES_V3, CityAccess } from "./roadContractModel";
import { typicalCargoIds } from "./cityCargo";

export const CITY_UNLOCK_REASON = "city_unlock";
export const CITY_BONUS_REASON = "city_first_delivery_bonus";
const bonusSource = (cityId: string) => `city_bonus_${cityId}`;
const CITY_ID = /^tr-\d{2}-[a-z]{2,32}$/;

export type CityState = { headquartersCityId: string; freeNeighbourCityIds: string[]; unlockedCityIds: string[] };

/** Strict §6 schema, re-proven on every read: free neighbours are recomputed, unlocked cities must be purchasable. */
export function validateCityState(data: DocumentData | undefined, network: RoadNetwork = trRoadNetwork()): CityState {
  exact(data, "schemaVersion,rulesVersion,headquartersCityId,freeNeighbourCityIds,unlockedCityIds,selectedAt,updatedAt");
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
  return { headquartersCityId, freeNeighbourCityIds: free, unlockedCityIds: unlocked as string[] };
}

export function cityStateRef(state: CompanyState) {
  return state.companyRef.collection("state").doc("cities");
}

/** The company's city state, or null when no headquarters was selected (every player before Ş3). */
export async function readCityState(tx: Transaction, state: CompanyState): Promise<CityState | null> {
  const doc = await tx.get(cityStateRef(state));
  return doc.exists ? validateCityState(doc.data()) : null;
}

/** §6: start cities ∪ HQ ∪ free neighbours ∪ unlocked; only the start cities without an HQ. */
export function openCityIds(cities: CityState | null, network: RoadNetwork = trRoadNetwork()): Set<string> {
  const open = new Set(startCityIds(network));
  if (cities) for (const id of [cities.headquartersCityId, ...cities.freeNeighbourCityIds, ...cities.unlockedCityIds]) open.add(id);
  return open;
}

export function validateUnlockCityPayload(payload: unknown): { cityId: string } {
  if (typeof payload !== "object" || payload === null || Array.isArray(payload) || Object.keys(payload).join(",") !== "cityId" ||
      typeof (payload as { cityId: unknown }).cityId !== "string" || !CITY_ID.test((payload as { cityId: string }).cityId)) {
    throw new CommandError("INVALID_ARGUMENT");
  }
  return { cityId: (payload as { cityId: string }).cityId };
}

type UnlockCode = "CITY_NOT_FOUND" | "CITY_ALREADY_OPEN" | "HEADQUARTERS_REQUIRED" | "LEVEL_TOO_LOW" | "INSUFFICIENT_FUNDS";
/** §6b checks in contract order; null when the city may be bought now. Pure. */
export function unlockBlocker(cityId: string, cities: CityState | null, level: number, balance: number,
  network: RoadNetwork = trRoadNetwork()): UnlockCode | null {
  const terms = cityTermsTable(network).get(cityId);
  if (!terms) return "CITY_NOT_FOUND";
  if (terms.start) return "CITY_ALREADY_OPEN";
  if (!cities) return "HEADQUARTERS_REQUIRED";
  if (openCityIds(cities, network).has(cityId)) return "CITY_ALREADY_OPEN";
  if (!levelAllowsUnlock(level, terms)) return "LEVEL_TOO_LOW";
  if (balance < terms.priceMinor) return "INSUFFICIENT_FUNDS";
  return null;
}

export function validateSelectHeadquartersPayload(payload: unknown): { cityId: string } {
  return validateUnlockCityPayload(payload);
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

/** unlockCity (§6b). Financial: BACKEND-03 receipt idempotency, never retried by the client. */
export function unlockCityCommand(db: Firestore, auth: { uid: string } | undefined, data: unknown) {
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
      const economy = state.economy!;
      const blocker = unlockBlocker(payload.cityId, cities, economy.level, economy.balance);
      if (blocker) throw new CommandError(blocker);
      const terms = cityTerms(trRoadNetwork(), payload.cityId);
      if (terms.start || !cities) invalid();
      const source = `city_unlock_${payload.cityId}`;
      const [claim, ledger] = await tx.getAll(state.companyRef.collection("claims").doc(source),
        state.companyRef.collection("ledger").doc(operationId(state.companyId, source)));
      // A permanent source: the same city is never paid twice, even if the city state were rewritten.
      if (claim!.exists || ledger!.exists) invalid();
      const spending = planEconomyMutation(tx, state, economy.config, source, -terms.priceMinor, 0, CITY_UNLOCK_REASON);
      // Write phase: no further reads.
      const unlockedCityIds = [...cities.unlockedCityIds, payload.cityId];
      tx.update(cityStateRef(state), { unlockedCityIds, updatedAt: FieldValue.serverTimestamp() });
      const paid = spending.apply();
      return { cityId: payload.cityId, price: String(terms.priceMinor), balance: paid.balance, currency: paid.currency, scale: paid.scale,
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
 * then bought cities (unlock order) whose first-delivery bonus claim does not exist yet. */
export async function offerCityAccess(tx: Transaction, state: CompanyState, cities: CityState, epoch: number): Promise<CityAccess> {
  const candidates = [...cities.freeNeighbourCityIds, ...cities.unlockedCityIds];
  const claims = candidates.length ? await tx.getAll(...candidates.map(id => state.companyRef.collection("claims").doc(bonusSource(id)))) : [];
  const pending = candidates.filter((_, i) => !claims[i]!.exists);
  return { rulesVersion: CITY_ACCESS_RULES_V3, openCityIds: [...openCityIds(cities)].sort(), headquartersCityId: cities.headquartersCityId,
    bonusCityIds: bonusCityWindow(pending, epoch) };
}

/** §9 (Ş7) read phase of claimDeliveryReward: the first-delivery bonus due for this contract's destination city.
 * Only offers made under the new rules (pinned cityAccess; decision 4). A city qualifies when it is a free neighbour or a
 * bought city now and was open at offer time; never the HQ or a start city (decision 2). Each city is paid once. */
export async function prepareCityFirstDeliveryBonus(tx: Transaction, state: CompanyState,
  terms: { route: { originCityId: string; destinationCityId: string }; cityAccess?: CityAccess }) {
  const access = terms.cityAccess;
  if (!access || !state.economy) return null;
  const cities = await readCityState(tx, state);
  if (!cities) invalid();
  const network = trRoadNetwork();
  // Owner decision a (§9): only the destination earns the bonus; a newly opened origin does not.
  const candidates = [canonicalCityId(terms.route.destinationCityId)]
    .filter(id => access.openCityIds.includes(id) && (cities.freeNeighbourCityIds.includes(id) || cities.unlockedCityIds.includes(id)));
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
  /** Write phase, after the delivery payment: one separate ledger line per city, chained on the paid balance. */
  return { apply(paid: { balance: string; xp: number }) {
    let economy = { ...state.economy!, balance: Number(paid.balance), xp: paid.xp }, balance = paid.balance;
    const bonuses: { cityId: string; bonus: string; operationId: string }[] = [];
    for (const { cityId, amount } of due) {
      const done = planEconomyMutation(tx, { ...state, economy }, economy.config, bonusSource(cityId), amount, 0, CITY_BONUS_REASON).apply();
      economy = { ...economy, balance: Number(done.balance) }; balance = done.balance;
      bonuses.push({ cityId, bonus: String(amount), operationId: done.operationId });
    }
    return { bonuses, balance };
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
  assertLocalEnvironment(process.env, true);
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
      ring: t.start ? null : t.ring, price: t.start ? null : String(t.priceMinor), requiredLevel: t.start ? null : t.requiredLevel,
      firstDeliveryBonus: t.start ? null : String(t.firstDeliveryBonusMinor),
      firstDeliveryBonusPaid: t.start || t.cityId === cities?.headquartersCityId ? null : paid.has(t.cityId),
      typicalCargoIds: typicalCargoIds(t.cityId),
    }));
    return { protocolVersion: 1, serverTime, result: { hasCompany: true, economyReady: true, rulesVersion: CITY_UNLOCK_RULES_V1.version,
      headquartersCityId: cities?.headquartersCityId ?? null, currency: state.economy.config.currency, scale: state.economy.config.scale,
      openCityCount: open.size, cities: rows, ...(cities ? {} : { headquartersOptions: headquartersOptions(network) }) } };
  } catch (error) {
    if (error instanceof CommandError) throw error;
    throw unexpectedReadError(error, "getMyCityState");
  }
}
