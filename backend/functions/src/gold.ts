// STORE_PURCHASE_CONTRACT §2: where Altın lives and its one writer. planEconomyMutation never touches it and this never
// touches LGC.
import { FieldValue, Transaction } from "firebase-admin/firestore";
import { operationId } from "./economy";
import { invalid } from "./economyModel";
import { GoldState, NO_GOLD, openGoldBook, validateGold } from "./goldModel";
import { CompanyState } from "./logisticsContext";
import { STORE_CATALOG_V1 } from "./storeModel";

export function goldRef(state: CompanyState) {
  return state.companyRef.collection("state").doc("gold");
}
const rowRefs = (state: CompanyState, source: string) => {
  const id = operationId(state.companyId, `gold:${source}`);
  return { id, claim: state.companyRef.collection("goldClaims").doc(source), ledger: state.companyRef.collection("goldLedger").doc(id) };
};

/** Read phase only. */
export async function readGold(tx: Transaction, state: CompanyState): Promise<GoldState> {
  const doc = await tx.get(goldRef(state));
  return doc.exists ? validateGold(doc.data()) : NO_GOLD;
}

/** Read phase: a permanent source (founder, login day) must not have been paid before. */
export async function assertGoldSourceUnused(tx: Transaction, state: CompanyState, source: string): Promise<void> {
  const { claim, ledger } = rowRefs(state, source);
  if ((await tx.getAll(claim, ledger)).some(doc => doc.exists)) invalid();
}

/** What a permanent source paid; null when it never did. Read phase only. */
export async function readGoldSource(tx: Transaction, state: CompanyState, source: string): Promise<number | null> {
  const row = (await tx.get(rowRefs(state, source).ledger)).data();
  if (row === undefined) return null;
  if (row.source !== source || !Number.isSafeInteger(row.delta) || row.delta < 1) invalid();
  return row.delta as number;
}

/** The only writer of Altın. The caller fills the book in its plan; apply() is write-only: the wallet, and for every row a
 * ledger document and its single-use claim, or nothing. */
export function planGoldMutation(tx: Transaction, state: CompanyState, before: GoldState) {
  const book = openGoldBook(before);
  return Object.assign(book, { apply(): { operationId: string } | null {
    if (book.rows.length === 0) return null;
    const committedAt = FieldValue.serverTimestamp(), { version } = STORE_CATALOG_V1;
    tx.set(goldRef(state), { schemaVersion: 1, rulesVersion: version, ...book.state, openedCities: book.state.openedCities.map(c => ({ ...c })), updatedAt: committedAt });
    let last = "";
    for (const row of book.rows) {
      const { id, claim, ledger } = rowRefs(state, row.source);
      tx.create(claim, { schemaVersion: 1, source: row.source, operationId: id, committedAt });
      tx.create(ledger, { schemaVersion: 1, operationId: id, ...row, rulesVersion: version, committedAt });
      last = id;
    }
    return { operationId: last };
  } });
}
export type GoldPlan = ReturnType<typeof planGoldMutation>;
