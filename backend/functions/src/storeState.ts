// STORE_PURCHASE_CONTRACT §2 and §5: what a company holds from the store and in Altın, and how it is read. Used by the city
// state, the company read and the score, so it depends on none of them.
import { DocumentReference, Firestore, Transaction } from "firebase-admin/firestore";
import { invalid } from "./economyModel";
import { goldRef } from "./gold";
import { GoldState, NO_GOLD, validateGold } from "./goldModel";
import { CompanyState } from "./logisticsContext";
import { FULL_REFUND, PackDef, PackEntry, PurchaseRecord, STORE_CATALOG_V1, StoreDoc, validatePurchase, validateStore } from "./storeModel";

export function storeRef(company: DocumentReference) {
  return company.collection("state").doc("store");
}
export function companyPurchaseRef(company: DocumentReference, key: string) {
  return company.collection("storePurchases").doc(key);
}
export function purchaseRef(db: Firestore, key: string) {
  return db.collection("v2StorePurchases").doc(key);
}

/** The global records behind these purchases, in the same order. Read phase only. */
export async function readPurchaseRecords(tx: Transaction, db: Firestore, keys: readonly string[]): Promise<PurchaseRecord[]> {
  const docs = keys.length ? await tx.getAll(...keys.map(key => purchaseRef(db, key))) : [];
  return docs.map(doc => validatePurchase(doc.data()));
}

export type ActivePack = { def: PackDef; entry: PackEntry };
/** `packs` is §5b: the company's pack is open and its purchase not refunded whole, so one refund closes it everywhere. */
export type Holdings = { store: StoreDoc | null; gold: GoldState; packs: ActivePack[] };

/** Read phase only; the same for a company that never bought anything. */
export async function readHoldings(tx: Transaction, state: CompanyState): Promise<Holdings> {
  const [storeDoc, goldDoc] = await tx.getAll(storeRef(state.companyRef), goldRef(state));
  const store = storeDoc!.exists ? validateStore(storeDoc!.data()) : null, gold = goldDoc!.exists ? validateGold(goldDoc!.data()) : NO_GOLD;
  const open = STORE_CATALOG_V1.packs.flatMap(def => { const entry = store?.packs[def.packId]; return entry && entry.closedAt === null ? [{ def, entry }] : []; });
  const records = await readPurchaseRecords(tx, state.companyRef.firestore, open.map(p => p.entry.purchaseKey));
  if (open.some((p, i) => records[i]!.productId !== p.def.productId)) invalid();
  return { store, gold, packs: open.filter((_, i) => records[i]!.refundMilli < FULL_REFUND) };
}

/** COMPANY_SCORE_CONTRACT §1.4: LGC that came from the store and was not taken back; 0 for everyone else. */
export async function purchasedLgcMinor(tx: Transaction, state: CompanyState): Promise<number> {
  const doc = await tx.get(storeRef(state.companyRef));
  return doc.exists ? validateStore(doc.data()).purchasedMinor : 0;
}
