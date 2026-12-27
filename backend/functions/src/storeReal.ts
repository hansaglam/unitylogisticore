// STORE_PURCHASE_CONTRACT §6: the two real stores behind the one gateway, and what their checks share. Nothing here reads
// a setting: whoever opens the live store hands the configured stores over. Until then nobody calls this.
import * as logger from "firebase-functions/logger";
import { CommandError } from "./commands";
import type { StoreGateway, StorePurchase, StoreStatus } from "./storeGateway";
import type { StoreEnvironment, StoreName } from "./storeModel";

/** One store: the gateway's two questions without the store's name. */
export type RealStore = { verify(evidence: string): Promise<StorePurchase>; state(transactionId: string, environment: StoreEnvironment): Promise<StoreStatus> };
export type StoreDeps = { fetch: typeof fetch; now: () => number; timeoutMs?: number };

/** A player waits behind every question, also when collecting a delivery (§7), so a silent store is given up on early. */
export const STORE_TIMEOUT_MS = 5000;

export const evidenceInvalid = () => new CommandError("STORE_EVIDENCE_INVALID");

/** refused: key or permission. busy: the store's own trouble or its limit. unknown: it does not know the purchase.
 * unreadable: an answer that is not the one it documents. */
export type NoAnswer = "not_configured" | "silent" | "refused" | "busy" | "unknown" | "unreadable";
/** The log says which kind of trouble it was in these words only: never evidence, a number, a key or the store's text. */
export function noAnswer(store: StoreName, reason: NoAnswer): CommandError {
  logger.warn("store_no_answer", { event: "store_no_answer", store, reason });
  return new CommandError("STORE_UNAVAILABLE");
}
/** For every status that says nothing about the purchase itself. */
export const noAnswerFor = (store: StoreName, status: number) =>
  noAnswer(store, status === 401 || status === 403 ? "refused" : status === 429 || status >= 500 ? "busy" : "unreadable");

export type Fields = Record<string, unknown>;
export const fields = (value: unknown): Fields | null => typeof value === "object" && value !== null && !Array.isArray(value) ? value as Fields : null;

/** One GET. The time limit covers the body too. A redirect is refused: it would carry the key to another address. */
export async function askStoreFor(store: StoreName, deps: StoreDeps, url: string, headers: Record<string, string>): Promise<{ status: number; body: Fields | null }> {
  let status: number, text: string;
  try {
    const response = await deps.fetch(url, { headers, redirect: "error", signal: AbortSignal.timeout(deps.timeoutMs ?? STORE_TIMEOUT_MS) });
    status = response.status; text = await response.text();
  } catch { throw noAnswer(store, "silent"); }
  try { return { status, body: fields(JSON.parse(text)) }; } catch { return { status, body: null }; }
}

/** A store that is missing or not fully configured is closed; the other one still works. */
export function realStores(stores: { apple?: RealStore | null; google?: RealStore | null }): StoreGateway {
  const storeOf = (store: StoreName): RealStore => {
    const found = store === "apple" ? stores.apple : stores.google;
    if (!found) throw noAnswer(store, "not_configured");
    return found;
  };
  return {
    async verify(store, evidence) { return storeOf(store).verify(evidence); },
    async state(store, transactionId, environment) { return storeOf(store).state(transactionId, environment); },
  };
}
