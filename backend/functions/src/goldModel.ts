// STORE_PURCHASE_CONTRACT §2: the Altın book, pure. Every change is one ledger row, and after each one the owner's rule is
// proven again: balance + Altın spent on open cities = Altın that came in - Altın a refund took back.
import { DocumentData, Timestamp } from "firebase-admin/firestore";
import { cityTerms } from "./cityUnlockModel";
import { exact, invalid, safe } from "./economyModel";
import { trRoadNetwork } from "./roadNetworkModel";
import { STORE_CATALOG_V1 } from "./storeModel";

export type GoldIncome = "gold_purchase" | "gold_pack" | "gold_founder" | "gold_login";
export type GoldReason = GoldIncome | "gold_city_unlock" | "gold_city_return" | "gold_deduction" | "gold_refund";
export type GoldState = { balance: number; received: number; takenBack: number; openedCities: readonly { cityId: string; paidGold: number }[]; entries: number };
export type GoldRow = { reason: GoldReason; delta: number; balanceAfter: number; source: string };
/** A company that never had Altın has no document. */
export const NO_GOLD: GoldState = Object.freeze({ balance: 0, received: 0, takenBack: 0, openedCities: Object.freeze([]), entries: 0 });

function proven(state: GoldState): GoldState {
  safe(state.balance); safe(state.received); safe(state.takenBack); safe(state.entries);
  if (new Set(state.openedCities.map(c => c.cityId)).size !== state.openedCities.length) invalid();
  const spent = state.openedCities.reduce((sum, c) => safe(sum + safe(c.paidGold)), 0);
  if (state.balance + spent !== state.received - state.takenBack) invalid();
  return state;
}

/** Strict §2 document. A city with a start-city or unknown id, or one opened for nothing, is a broken book. */
export function validateGold(data: DocumentData | undefined): GoldState {
  exact(data, "schemaVersion,rulesVersion,balance,received,takenBack,openedCities,entries,updatedAt");
  if (data.schemaVersion !== 1 || data.rulesVersion !== STORE_CATALOG_V1.version || !Array.isArray(data.openedCities) || !(data.updatedAt instanceof Timestamp)) invalid();
  const openedCities = data.openedCities.map((row: DocumentData) => {
    exact(row, "cityId,paidGold");
    if (typeof row.cityId !== "string" || cityTerms(trRoadNetwork(), row.cityId).start || safe(row.paidGold) < 1) invalid();
    return { cityId: row.cityId, paidGold: row.paidGold as number };
  });
  return proven({ balance: data.balance, received: data.received, takenBack: data.takenBack, openedCities, entries: data.entries });
}

/** The changes of one command, in order. Nothing is written here; gold.ts writes `state` and `rows` together. */
export function openGoldBook(before: GoldState) {
  let state = proven(before);
  const rows: GoldRow[] = [];
  /** source: a permanent one for rewards that may come once; otherwise the counter's next, which never repeats. */
  const add = (reason: GoldReason, delta: number, change: Partial<GoldState>, source?: string) => {
    if (delta === 0) return;
    const entries = state.entries + (source === undefined ? 1 : 0);
    state = proven({ ...state, ...change, balance: safe(state.balance + delta), entries });
    rows.push({ reason, delta, balanceAfter: state.balance, source: source ?? `gold_${entries}` });
  };
  const close = (cityId: string) => {
    const city = state.openedCities.find(c => c.cityId === cityId) ?? invalid();
    add("gold_city_return", city.paidGold, { openedCities: state.openedCities.filter(c => c !== city) });
    return city.paidGold;
  };
  return {
    rows,
    get state() { return state; },
    has: (cityId: string) => state.openedCities.some(c => c.cityId === cityId),
    income(reason: GoldIncome, amount: number, source?: string) { add(reason, safe(amount), { received: state.received + amount }, source); },
    openCity(cityId: string, price: number) {
      if (safe(price) < 1) invalid();
      add("gold_city_unlock", -price, { openedCities: [...state.openedCities, { cityId, paidGold: price }] });
    },
    /** The city leaves the Altın book (a pack took it over); what was paid for it comes back. */
    returnCity: close,
    /** An old debt settled from new Altın (§7). */
    deduct(amount: number) { add("gold_deduction", -safe(amount), { takenBack: state.takenBack + amount }); },
    /** §7 steps 3-5: the wallet first, then the cities opened last, one by one; what is left of the last one stays. */
    refund(amount: number): { taken: number; closedCityIds: string[] } {
      safe(amount);
      const closedCityIds: string[] = [];
      while (state.balance < amount && state.openedCities.length > 0) {
        const { cityId } = state.openedCities.at(-1)!;
        close(cityId); closedCityIds.push(cityId);
      }
      const taken = Math.min(state.balance, amount);
      add("gold_refund", -taken, { takenBack: state.takenBack + taken });
      return { taken, closedCityIds };
    },
    /** The store took its refund back: that much returns. */
    giveBack(amount: number) { add("gold_refund", safe(amount), { takenBack: state.takenBack - amount }); },
  };
}
