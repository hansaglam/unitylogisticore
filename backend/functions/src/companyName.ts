import { Firestore, FieldValue, Timestamp, Transaction } from "firebase-admin/firestore";
import { CommandError, executeCommand } from "./commands";
import { readFoundation, validateCompanyPayload } from "./company";
import { operationId, planEconomyMutation } from "./economy";
import { exact, invalid, safe } from "./economyModel";
import { CompanyState } from "./logisticsContext";

/** COMPANY_CONTRACT "renameCompany" (2 Jan 2027, owner): the first change is free for every company, each later one has this price. */
export const COMPANY_RENAME_V1 = Object.freeze({ freeChanges: 1, priceMinor: 1_000_000 });
export const COMPANY_RENAME_REASON = "company_rename";

const nameRef = (state: CompanyState) => state.companyRef.collection("state").doc("name");

/** How often the name was changed; the company document keeps its strict shape, so the count has its own document. */
async function readChanges(tx: Transaction, state: CompanyState): Promise<number> {
  const data = (await tx.get(nameRef(state))).data();
  if (data === undefined) return 0;
  exact(data, "schemaVersion,changes,updatedAt");
  if (data.schemaVersion !== 1 || safe(data.changes) < 1 || !(data.updatedAt instanceof Timestamp)) invalid();
  return data.changes as number;
}
const priceAfter = (changes: number) => changes < COMPANY_RENAME_V1.freeChanges ? 0 : COMPANY_RENAME_V1.priceMinor;

/** getMyCompanyState `nameChange`: what the next change costs. Read-only. */
export async function readNameChange(tx: Transaction, state: CompanyState) {
  if (!state.economy) return null;
  const { currency, scale } = state.economy.config;
  return { price: String(priceAfter(await readChanges(tx, state))), laterPrice: String(COMPANY_RENAME_V1.priceMinor), currency, scale };
}

/** renameCompany: financial once the free change is used (BACKEND-03 receipt, never retried by the client). */
export function renameCompanyCommand(db: Firestore, auth: { uid: string } | undefined, data: unknown) {
  const attempts = new WeakMap<Transaction, { state: CompanyState; changes: number }>();
  return executeCommand(db, auth, data, {
    name: "renameCompany", validate: validateCompanyPayload,
    async resolveCompany(tx, uid) {
      const state = await readFoundation(tx, db, uid);
      if (!state.companyData || !state.economy) invalid();
      attempts.set(tx, { state, changes: await readChanges(tx, state) });
      return state.companyId;
    },
    async apply(tx, _uid, payload) {
      const { state, changes } = attempts.get(tx)!, economy = state.economy!, { currency, scale } = economy.config;
      // Nobody pays for nothing: the same name is refused before the money is looked at.
      if (state.companyData!.name === payload.name) throw new CommandError("COMPANY_NAME_UNCHANGED");
      const price = priceAfter(changes), source = `company_rename_${changes + 1}`;
      if (economy.balance < price) throw new CommandError("INSUFFICIENT_FUNDS");
      let paid: ReturnType<ReturnType<typeof planEconomyMutation>["apply"]> | null = null;
      if (price > 0) {
        const [claim, ledger] = await tx.getAll(state.companyRef.collection("claims").doc(source),
          state.companyRef.collection("ledger").doc(operationId(state.companyId, source)));
        if (claim!.exists || ledger!.exists) invalid();
        // Write phase: no further reads.
        paid = planEconomyMutation(tx, state, economy.config, source, -price, 0, COMPANY_RENAME_REASON).apply();
      }
      tx.update(state.companyRef, { name: payload.name });
      tx.set(nameRef(state), { schemaVersion: 1, changes: changes + 1, updatedAt: FieldValue.serverTimestamp() });
      return { companyId: state.companyId, name: payload.name, price: String(price), balance: paid?.balance ?? String(economy.balance), currency, scale,
        ...(paid ? { operationId: paid.operationId } : {}), nextPrice: String(priceAfter(changes + 1)) };
    },
  });
}
