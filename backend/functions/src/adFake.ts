// AD_REWARD_CONTRACT §9: a pretend ad network for the LOCAL EMULATOR only. It signs messages as Google does, with a key made on the
// spot: only the public half is written (v2FakeAds/keys), where the pretend gateway finds it. Every function refuses to run outside
// the emulator by itself.
import { generateKeyPairSync, KeyObject, randomBytes, randomInt, sign } from "node:crypto";
import { Firestore } from "firebase-admin/firestore";
import type { AdGateway } from "./adGateway";
import { assertLocalEnvironment } from "./localEnvironment";

export const FAKE_AD_UNIT = "1000000001";
const keysRef = (db: Firestore) => db.collection("v2FakeAds").doc("keys");

export function fakeAds(db: Firestore): AdGateway {
  assertLocalEnvironment(process.env, true);
  return { units: [FAKE_AD_UNIT], async key(keyId) {
    assertLocalEnvironment(process.env, true);
    const pem = (await keysRef(db).get()).data()?.[`k${keyId}`];
    return typeof pem === "string" ? pem : null;
  } };
}

export type FakeAdOptions = { adUnit?: string; extra?: string; decoded?: boolean };
/** A pretend ad network with its own key. `watched`: the query Google would call our address with after an ad was watched to its end. */
export async function fakeAdNetwork(db: Firestore) {
  assertLocalEnvironment(process.env, true);
  const { privateKey, publicKey } = generateKeyPairSync("ec", { namedCurve: "prime256v1" }), keyId = String(randomInt(1e9, 4e9));
  await keysRef(db).set({ [`k${keyId}`]: publicKey.export({ type: "spki", format: "pem" }).toString() }, { merge: true });
  return { keyId, watched: (adRewardId: string, options: FakeAdOptions = {}) => fakeAdMessage(privateKey, keyId, adRewardId, options) };
}
export function fakeAdMessage(privateKey: KeyObject, keyId: string, adRewardId: string, { adUnit = FAKE_AD_UNIT, extra = "", decoded = false }: FakeAdOptions = {}): string {
  const text = `ad_network=5450213213286189855&ad_unit=${adUnit}&custom_data=${adRewardId}${extra}&reward_amount=1&reward_item=reward&timestamp=${Date.now()}` +
    `&transaction_id=${randomBytes(16).toString("hex")}`;
  return `${text}&signature=${sign("sha256", Buffer.from(decoded ? decodeURIComponent(text) : text, "utf8"), { key: privateKey, dsaEncoding: "der" }).toString("base64url")}&key_id=${keyId}`;
}
