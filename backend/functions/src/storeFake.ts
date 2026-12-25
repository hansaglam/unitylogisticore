// STORE_PURCHASE_CONTRACT §6: a pretend store for the LOCAL EMULATOR only. It is the store's own book (v2FakeStore), written
// by tests and scripts through the Admin SDK; players cannot write it (Rules deny everything). Every function here refuses
// to run outside the emulator by itself, whoever calls it.
import { randomBytes, randomInt } from "node:crypto";
import { Firestore } from "firebase-admin/firestore";
import { CommandError } from "./commands";
import { assertLocalEnvironment } from "./localEnvironment";
import type { StoreGateway, StorePurchaseState } from "./storeGateway";
import { FULL_REFUND, StoreName } from "./storeModel";

export const FAKE_STORE_APP_ID = "com.ethemsincar.logisticore";
const EVIDENCE = /^fake\.(apple|google)\.(\d{12})\.[a-f0-9]{32}$/;
const refOf = (db: Firestore, store: StoreName, transactionId: string) => db.collection("v2FakeStore").doc(`${store}_${transactionId}`);
const refundOf = (state: StorePurchaseState, refundMilli = 0) => state === "refunded" ? FULL_REFUND : refundMilli;

/** A player pays in the pretend store. Returns the evidence a phone would send and the store's transaction number. */
export async function fakeStoreBuy(db: Firestore, options: { productId: string; store?: StoreName; quantity?: number; appId?: string; state?: StorePurchaseState; refundMilli?: number }) {
  assertLocalEnvironment(process.env, true);
  const store = options.store ?? "apple", state = options.state ?? "purchased", transactionId = String(randomInt(1e11, 9e11));
  const evidence = `fake.${store}.${transactionId}.${randomBytes(16).toString("hex")}`;
  await refOf(db, store, transactionId).create({ schemaVersion: 1, store, transactionId, evidence, appId: options.appId ?? FAKE_STORE_APP_ID,
    productId: options.productId, quantity: options.quantity ?? 1, state, refundMilli: refundOf(state, options.refundMilli) });
  return { store, transactionId, evidence };
}

/** The pretend store approves, refunds (whole, or a part with "purchased" and refundMilli) or takes a refund back. */
export async function fakeStoreSet(db: Firestore, store: StoreName, transactionId: string, state: StorePurchaseState, refundMilli = 0): Promise<void> {
  assertLocalEnvironment(process.env, true);
  await refOf(db, store, transactionId).update({ state, refundMilli: refundOf(state, refundMilli) });
}

export function fakeStore(db: Firestore): StoreGateway {
  assertLocalEnvironment(process.env, true);
  const read = async (store: StoreName, transactionId: string) => {
    assertLocalEnvironment(process.env, true);
    return (await refOf(db, store, transactionId).get()).data();
  };
  return {
    async verify(store, evidence) {
      const match = EVIDENCE.exec(evidence), row = match && match[1] === store ? await read(store, match[2]!) : undefined;
      if (!row || row.evidence !== evidence || row.appId !== FAKE_STORE_APP_ID) throw new CommandError("STORE_EVIDENCE_INVALID");
      return { store, transactionId: row.transactionId, productId: row.productId, quantity: row.quantity, environment: "fake", state: row.state, refundMilli: row.refundMilli };
    },
    async state(store, transactionId) {
      const row = await read(store, transactionId);
      if (!row) throw new CommandError("STORE_UNAVAILABLE");
      return { state: row.state, refundMilli: row.refundMilli };
    },
  };
}
