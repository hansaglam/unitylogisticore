// STORE_PURCHASE_CONTRACT §6: the one door to a store. Today only the local emulator has something behind it (the pretend
// store); everywhere else the door is closed. The real Apple and Google checks are step 6 of the plan.
import { Firestore } from "firebase-admin/firestore";
import { CommandError } from "./commands";
import { assertLocalEnvironment } from "./localEnvironment";
import { fakeStore } from "./storeFake";
import { StoreEnvironment, StoreName } from "./storeModel";

export type StorePurchaseState = "purchased" | "pending" | "refunded";
/** refundMilli: the refunded part in thousandths of a percent; a purchase refunded whole is `refunded`. */
export type StoreStatus = { state: StorePurchaseState; refundMilli: number };
export type StorePurchase = StoreStatus & { store: StoreName; transactionId: string; productId: string; quantity: number; environment: StoreEnvironment };

export interface StoreGateway {
  /** Proves the evidence with the store. STORE_EVIDENCE_INVALID for a forged one or one of another app; STORE_UNAVAILABLE when the store does not answer. */
  verify(store: StoreName, evidence: string): Promise<StorePurchase>;
  /** What the store says about a purchase now (refund checks). */
  state(store: StoreName, transactionId: string): Promise<StoreStatus>;
}

const unavailable = async (): Promise<never> => { throw new CommandError("STORE_UNAVAILABLE"); };
export const closedStore: StoreGateway = Object.freeze({ verify: unavailable, state: unavailable });

/** No setting opens the pretend store: only the complete local emulator environment does. */
export function storeGateway(db: Firestore, env: Readonly<Record<string, string | undefined>> = process.env): StoreGateway {
  try { assertLocalEnvironment(env, true); } catch { return closedStore; }
  return fakeStore(db);
}
