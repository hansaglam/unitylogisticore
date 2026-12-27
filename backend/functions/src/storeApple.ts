// STORE_PURCHASE_CONTRACT §4, §6, §7 for the App Store. The evidence is StoreKit 2's signed transaction (JWS): it is proven
// here, without asking anyone, and says what was true when Apple signed it. What became of a purchase later (refunds) is
// asked at the App Store Server API.
// Sources: developer.apple.com/documentation/appstoreserverapi (JWSDecodedHeader, JWSTransactionDecodedPayload, Get
// Transaction Info, Generating JSON Web Tokens for API requests) and the checks of Apple's own library,
// github.com/apple/app-store-server-library-node (jws_verification.ts). That library can also ask whether a certificate was
// withdrawn (OCSP); this code does not.
import { createPrivateKey, KeyObject, sign, verify as verifySignature, X509Certificate } from "node:crypto";
import type { StorePurchase, StoreStatus } from "./storeGateway";
import { FULL_REFUND, StoreEnvironment } from "./storeModel";
import { askStoreFor, evidenceInvalid, Fields, fields, noAnswer, noAnswerFor, RealStore, StoreDeps } from "./storeReal";

/** The In-App Purchase key of App Store Connect: its number, its issuer and the text of its .p8 file. */
export type AppleConfig = { bundleId: string; issuerId: string; keyId: string; privateKey: string };
/** rootSha256 is for tests only, which cannot sign with Apple's key; everything else leaves it out. */
export type AppleDeps = StoreDeps & { rootSha256?: string };

/** Apple Root CA - G3, SHA-256, as Apple prints it: support.apple.com/en-us/126047. The certificate is on
 * apple.com/certificateauthority, which shows no fingerprint. */
export const APPLE_ROOT_SHA256 = "63:34:3A:BF:B8:9A:6A:03:EB:B5:7E:9B:3F:5F:A7:BE:7C:4F:5C:75:6F:30:17:B3:A8:C4:88:C3:65:3E:91:79";
/** Apple's marks inside the certificates. Apple signs certificates for every developer with the same root; only these two
 * marks say "signs App Store receipts" (1.2.840.113635.100.6.11.1) and "Worldwide Developer Relations" (….6.2.1). */
const LEAF_MARK = Buffer.from("2a864886f76364060b01", "hex"), INTERMEDIATE_MARK = Buffer.from("2a864886f76364060201", "hex");
/** Clocks may differ by this much, as in Apple's library. */
const SKEW_MS = 60_000;
/** Evidence older than this does not speak for today: whoever kept it from before a refund could send it again. */
const FRESH_MS = 5 * 60_000;
const BASE64 = /^[A-Za-z0-9+/]+={0,2}$/, BASE64URL = /^[A-Za-z0-9_-]+$/, NUMBER = /^\d{1,64}$/;

/** One DER element at `at`: its tag and where its content starts and ends. */
function element(der: Buffer, at: number): { tag: number; start: number; end: number } {
  const first = der.readUInt8(at + 1), longer = first < 0x80 ? 0 : first & 0x7f;
  const start = at + 2 + longer, end = start + (longer ? der.readUIntBE(at + 2, longer) : first);
  if (end > der.length) throw new RangeError();
  return { tag: der.readUInt8(at), start, end };
}
function* inside(der: Buffer, { start, end }: { start: number; end: number }) {
  for (let at = start; at < end;) { const next = element(der, at); yield next; at = next.end; }
}
/** node:crypto does not show a certificate's extensions, so they are read from its bytes: Certificate > tbsCertificate >
 * [3] > the list > each extension's identifier. A mark written anywhere else does not count. */
function hasMark(certificate: X509Certificate, mark: Buffer): boolean {
  const der = certificate.raw, [body] = inside(der, element(der, 0));
  for (const part of inside(der, body!)) {
    if (part.tag !== 0xa3) continue;
    for (const extension of inside(der, element(der, part.start))) {
      const [name] = inside(der, extension);
      if (name!.tag === 0x06 && der.subarray(name!.start, name!.end).equals(mark)) return true;
    }
  }
  return false;
}

/** The key that signed, if its certificate leads to Apple's root and all three were valid when it signed; otherwise null.
 * Throws on bytes that are no certificate. */
export function appleSigningKey(x5c: unknown, signedAt: number, rootSha256: string = APPLE_ROOT_SHA256): KeyObject | null {
  if (!Array.isArray(x5c) || x5c.length !== 3 || !x5c.every(c => typeof c === "string" && BASE64.test(c))) return null;
  const chain = x5c.map((c: string) => new X509Certificate(Buffer.from(c, "base64"))), [leaf, intermediate, root] = chain as [X509Certificate, X509Certificate, X509Certificate];
  if (root.fingerprint256 !== rootSha256) return null;
  if (!intermediate.checkIssued(root) || !intermediate.verify(root.publicKey) || !intermediate.ca) return null;
  if (!leaf.checkIssued(intermediate) || !leaf.verify(intermediate.publicKey)) return null;
  if (!hasMark(leaf, LEAF_MARK) || !hasMark(intermediate, INTERMEDIATE_MARK)) return null;
  // At the signing time and not now: a phone may bring a purchase long after the certificate that signed it ran out.
  if (!chain.every(c => c.validFromDate.getTime() <= signedAt + SKEW_MS && c.validToDate.getTime() >= signedAt - SKEW_MS)) return null;
  return isP256(leaf.publicKey) ? leaf.publicKey : null;
}
const isP256 = (key: KeyObject) => key.asymmetricKeyType === "ec" && key.asymmetricKeyDetails?.namedCurve === "prime256v1";

/** What Apple signed, or null when Apple did not. */
function signedByApple(jws: string, rootSha256?: string): Fields | null {
  try {
    const parts = jws.split(".");
    if (parts.length !== 3 || !parts.every(p => BASE64URL.test(p))) return null;
    const [header, body] = parts.slice(0, 2).map(p => fields(JSON.parse(Buffer.from(p, "base64url").toString("utf8")))), signature = Buffer.from(parts[2]!, "base64url");
    if (header?.alg !== "ES256" || !body || !Number.isSafeInteger(body.signedDate) || signature.length !== 64) return null;
    const key = appleSigningKey(header.x5c, body.signedDate as number, rootSha256);
    return key && verifySignature("sha256", Buffer.from(`${parts[0]}.${parts[1]}`), { key, dsaEncoding: "ieee-p1363" }, signature) ? body : null;
  } catch { return null; }
}

/** The refunded part (§7). A refund without a type and a percentage is a whole one: the fields came later than the date. A
 * part whose size Apple did not say is no answer; nothing is guessed. A refund taken back leaves none of the fields. */
function refundMilliOf(body: Fields): number {
  const { revocationDate: date, revocationType: type, revocationPercentage: part } = body;
  if (date == null && part == null) return 0;
  if (type === "REFUND_FULL" || type === "FAMILY_REVOKE" || type === "ASSIGNMENT_REVOKE" || (part == null && type !== "REFUND_PRORATED")) return FULL_REFUND;
  if (!Number.isInteger(part) || (part as number) < 0 || (part as number) > FULL_REFUND) throw noAnswer("apple", "unreadable");
  return part as number;
}

/** A signed transaction of this app, or null when it is none. Which number names the purchase: §5a. */
function purchaseOf(body: Fields, bundleId: string): StorePurchase | null {
  const { type, productId, quantity = 1, inAppOwnershipType: owner = "PURCHASED" } = body;
  const transactionId = type === "Consumable" ? body.transactionId : type === "Non-Consumable" ? body.originalTransactionId : null;
  const environment = body.environment === "Production" ? "production" : body.environment === "Sandbox" ? "sandbox" : null;
  // Family Sharing and group purchases stay off for our products; someone else's purchase must not pay LGC and Altın again.
  if (body.bundleId !== bundleId || !environment || owner !== "PURCHASED" || typeof transactionId !== "string" || !NUMBER.test(transactionId) ||
      typeof productId !== "string" || !productId || !Number.isSafeInteger(quantity) || (quantity as number) < 1) return null;
  const refundMilli = refundMilliOf(body);
  return { store: "apple", transactionId, productId, quantity: quantity as number, environment, state: refundMilli === FULL_REFUND ? "refunded" : "purchased", refundMilli };
}

/** A purchase is asked about where it was made; its record says where (§5a). Developers report that the production server
 * refuses an app that was never released, so a TestFlight purchase must not be asked about there first. */
const SERVERS = { production: "https://api.storekit.apple.com", sandbox: "https://api.storekit-sandbox.apple.com" } as const;
const TRANSACTION_NOT_FOUND = 4040010;
/** Apple allows an hour. A new one is made for every question, so minutes are enough. */
const TOKEN_SECONDS = 300;

function bearer(config: AppleConfig, key: KeyObject, now: number): string {
  const part = (value: object) => Buffer.from(JSON.stringify(value)).toString("base64url"), issuedAt = Math.floor(now / 1000);
  const text = `${part({ alg: "ES256", kid: config.keyId, typ: "JWT" })}.${part({ iss: config.issuerId, iat: issuedAt, exp: issuedAt + TOKEN_SECONDS, aud: "appstoreconnect-v1", bid: config.bundleId })}`;
  return `${text}.${sign("sha256", Buffer.from(text), { key, dsaEncoding: "ieee-p1363" }).toString("base64url")}`;
}

export function appleStore(config: AppleConfig, deps: AppleDeps): RealStore {
  let signingKey: KeyObject | null = null;
  /** Proving evidence needs no key, but a purchase whose refund could never be asked about is not accepted either. */
  const keyOf = (): KeyObject => {
    if (signingKey) return signingKey;
    let key: KeyObject | null = null;
    try { key = createPrivateKey(config.privateKey); } catch { /* the text of a key never reaches an error */ }
    if (!key || !isP256(key) || ![config.bundleId, config.issuerId, config.keyId].every(v => typeof v === "string" && v.trim())) throw noAnswer("apple", "not_configured");
    return signingKey = key;
  };
  const read = (jws: unknown): { purchase: StorePurchase; number: unknown; signedAt: number } | null => {
    const body = typeof jws === "string" ? signedByApple(jws, deps.rootSha256) : null, purchase = body && purchaseOf(body, config.bundleId);
    return purchase && { purchase, number: body!.transactionId, signedAt: body!.signedDate as number };
  };
  /** Asks about the payment `number`; the answer must be about the purchase named `transactionId` (§5a). */
  const ask = async (number: unknown, transactionId: string, environment: StoreEnvironment): Promise<StoreStatus> => {
    const key = keyOf();
    if (typeof number !== "string" || !NUMBER.test(number) || environment === "fake") throw noAnswer("apple", "unknown");
    const { status, body } = await askStoreFor("apple", deps, `${SERVERS[environment]}/inApps/v1/transactions/${number}`, { Authorization: `Bearer ${bearer(config, key, deps.now())}`, Accept: "application/json" });
    if (status === 404 && body?.errorCode === TRANSACTION_NOT_FOUND) throw noAnswer("apple", "unknown");
    if (status !== 200) throw noAnswerFor("apple", status);
    const purchase = read(body?.signedTransactionInfo)?.purchase;
    if (!purchase || purchase.environment !== environment || purchase.transactionId !== transactionId) throw noAnswer("apple", "unreadable");
    return { state: purchase.state, refundMilli: purchase.refundMilli };
  };
  return {
    async verify(evidence) {
      keyOf();
      const proven = read(evidence);
      if (!proven) throw evidenceInvalid();
      const { purchase, number, signedAt } = proven;
      // A purchase just made waits for nobody. An older proof (sent again after a break, or kept) is asked about: a refund
      // since then is not in it. Without an answer nothing is given; the phone sends it again.
      return deps.now() - signedAt <= FRESH_MS ? purchase : { ...purchase, ...await ask(number, purchase.transactionId, purchase.environment) };
    },
    async state(transactionId, environment) { return ask(transactionId, transactionId, environment); },
  };
}
