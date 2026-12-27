// STORE_PURCHASE_CONTRACT §4, §6, §7 for Google Play. The evidence is the purchase token alone; Google says everything else.
// Asked with purchases.productsv2.getproductpurchasev2, because it needs no product name (purchases.products.get does) and
// Google's one-time purchase guide names it for this. Sources: developers.google.com/android-publisher/api-ref/rest/v3/
// purchases.productsv2, developer.android.com/google/play/billing/lifecycle/one-time.
// This server never tells Google "delivered": the phone's store library does, after our answer. If it never does, Google
// gives the money back after three days, the purchase becomes CANCELLED and the daily question (§7) takes back what it gave.
import { CommandError } from "./commands";
import type { StorePurchase, StorePurchaseState } from "./storeGateway";
import { FULL_REFUND, STORE_REF } from "./storeModel";
import { askStoreFor, evidenceInvalid, Fields, fields, noAnswer, noAnswerFor, RealStore, StoreDeps } from "./storeReal";

export type GoogleConfig = { packageName: string };
export type GoogleDeps = StoreDeps & { accessToken: () => Promise<string> };

const API = "https://androidpublisher.googleapis.com/androidpublisher/v3/applications";
const PACKAGE = /^[A-Za-z][A-Za-z0-9_]*(\.[A-Za-z][A-Za-z0-9_]*)+$/;
/** The token becomes a part of the address and later the purchase's number, so it must be one we can store; dots alone
 * would name another address. */
const isToken = (token: string) => STORE_REF.test(token) && /[A-Za-z0-9]/.test(token);
const STATES: ReadonlyMap<unknown, StorePurchaseState> = new Map([["PURCHASED", "purchased"], ["PENDING", "pending"], ["CANCELLED", "refunded"]]);

/** Google's answer as a purchase; null for several products in one payment, which nothing this game sells looks like.
 * `refundableQuantity` counts the pieces not refunded yet; when it is missing, nothing is known to be refunded. */
function purchaseOf(body: Fields | null, token: string): StorePurchase | null {
  const lines = body?.productLineItem, state = STATES.get(fields(body?.purchaseStateContext)?.purchaseState);
  if (!state || !Array.isArray(lines) || lines.length === 0) throw noAnswer("google", "unreadable");
  if (lines.length > 1) return null;
  const line = fields(lines[0]), details = fields(line?.productOfferDetails), productId = line?.productId, quantity = details?.quantity ?? 1, left = details?.refundableQuantity ?? quantity;
  if (typeof productId !== "string" || !productId || !isCount(quantity) || quantity < 1 || !isCount(left) || left > quantity) throw noAnswer("google", "unreadable");
  const refundMilli = state === "refunded" ? FULL_REFUND : state === "pending" ? 0 : Math.floor((quantity - left) * FULL_REFUND / quantity);
  return { store: "google", transactionId: token, productId, quantity, environment: fields(body!.testPurchaseContext) ? "sandbox" : "production",
    state: refundMilli === FULL_REFUND ? "refunded" : state, refundMilli };
}
const isCount = (value: unknown): value is number => Number.isSafeInteger(value) && (value as number) >= 0;

export function googleStore(config: GoogleConfig, deps: GoogleDeps): RealStore {
  /** null: not a purchase of ours. Google does not know the token, or not for this app (400 invalidValue or
   * purchaseTokenMismatch, 404 notFound, 410 purchaseTokenNoLongerValid). */
  const ask = async (token: string): Promise<StorePurchase | null> => {
    if (typeof config.packageName !== "string" || !PACKAGE.test(config.packageName)) throw noAnswer("google", "not_configured");
    if (!isToken(token)) return null;
    let access: string;
    try { access = await deps.accessToken(); } catch (error) { throw error instanceof CommandError ? error : noAnswer("google", "refused"); }
    const { status, body } = await askStoreFor("google", deps, `${API}/${config.packageName}/purchases/productsv2/tokens/${encodeURIComponent(token)}`,
      { Authorization: `Bearer ${access}`, Accept: "application/json" });
    if (status === 200) return purchaseOf(body, token);
    // Only with Google's own error text: a bare 404 may come from anything on the way.
    if ((status === 400 || status === 404 || status === 410) && fields(body?.error)) return null;
    throw noAnswerFor("google", status);
  };
  return {
    async verify(evidence) {
      const purchase = await ask(evidence);
      if (!purchase) throw evidenceInvalid();
      return purchase;
    },
    async state(transactionId) {
      const purchase = await ask(transactionId);
      if (!purchase) throw noAnswer("google", "unknown");
      return { state: purchase.state, refundMilli: purchase.refundMilli };
    },
  };
}

const METADATA = "http://metadata.google.internal/computeMetadata/v1/instance/service-accounts/default/token";
export const PUBLISHER_SCOPE = "https://www.googleapis.com/auth/androidpublisher";
/** The metadata server hands out the same token until five minutes are left; asked later than that, it gives a new one. */
const RENEW_BEFORE_MS = 4 * 60_000;

/** The access token of the account this server runs as: no key file exists that could leak. Asked at the Cloud Run metadata
 * server and kept until shortly before it runs out; questions at the same moment share one. */
export function metadataAccessToken(deps: StoreDeps): () => Promise<string> {
  let kept: { token: string; until: number } | null = null, asking: Promise<string> | null = null;
  const ask = async () => {
    const askedAt = deps.now(), { status, body } = await askStoreFor("google", deps, `${METADATA}?scopes=${encodeURIComponent(PUBLISHER_SCOPE)}`, { "Metadata-Flavor": "Google" });
    if (status !== 200) throw noAnswerFor("google", status);
    const token = body?.access_token, seconds = body?.expires_in;
    if (typeof token !== "string" || !/^[\x21-\x7e]+$/.test(token) || !isCount(seconds)) throw noAnswer("google", "unreadable");
    kept = { token, until: askedAt + seconds * 1000 - RENEW_BEFORE_MS };
    return token;
  };
  return async () => {
    if (kept && deps.now() < kept.until) return kept.token;
    return asking ??= ask().finally(() => { asking = null; });
  };
}
