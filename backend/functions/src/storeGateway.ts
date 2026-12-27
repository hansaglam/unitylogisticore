// STORE_PURCHASE_CONTRACT §6: the one door to a store. On the local emulator the pretend store is behind it; in the live
// project the stores the live entry point opened (storeReal.ts). Everywhere else, and until then, the door is closed.
import { Firestore } from "firebase-admin/firestore";
import { CommandError } from "./commands";
import { assertLocalEnvironment } from "./localEnvironment";
import { isLive } from "./runtimeEnvironment";
import { fakeStore } from "./storeFake";
import { StoreEnvironment, StoreName } from "./storeModel";

export type StorePurchaseState = "purchased" | "pending" | "refunded";
/** refundMilli: the refunded part in thousandths of a percent; a purchase refunded whole is `refunded`. */
export type StoreStatus = { state: StorePurchaseState; refundMilli: number };
export type StorePurchase = StoreStatus & { store: StoreName; transactionId: string; productId: string; quantity: number; environment: StoreEnvironment };

export interface StoreGateway {
  /** Proves the evidence with the store. STORE_EVIDENCE_INVALID for a forged one or one of another app; STORE_UNAVAILABLE when the store does not answer. */
  verify(store: StoreName, evidence: string): Promise<StorePurchase>;
  /** What the store says about a purchase now (refund checks). `environment`: where the purchase was made (its record's). */
  state(store: StoreName, transactionId: string, environment: StoreEnvironment): Promise<StoreStatus>;
}

const unavailable = async (): Promise<never> => { throw new CommandError("STORE_UNAVAILABLE"); };
export const closedStore: StoreGateway = Object.freeze({ verify: unavailable, state: unavailable });

let live: StoreGateway = closedStore;
/** Called once by the live entry point. Without the call, a live server answers STORE_UNAVAILABLE and gives nothing. */
export function openLiveStores(stores: StoreGateway): void {
  if (!isLive()) throw new Error("Live isolation: real stores belong to the live project.");
  live = stores;
}

/** No setting opens the pretend store: only the complete local emulator environment does. */
export function storeGateway(db: Firestore, env: Readonly<Record<string, string | undefined>> = process.env): StoreGateway {
  if (isLive()) return live;
  try { assertLocalEnvironment(env, true); } catch { return closedStore; }
  return fakeStore(db);
}
