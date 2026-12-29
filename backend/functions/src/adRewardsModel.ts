// AD_REWARD_CONTRACT §1, §6–§8: the rules, the stored records and the check of Google's signed message. Pure: no Firestore, no
// clock, no network.
import { createPublicKey, randomBytes, verify } from "node:crypto";
import { DocumentData, Timestamp } from "firebase-admin/firestore";
import { CommandError } from "./commands";
import { DAY_MS, isDayKey } from "./dailyQuestsModel";
import { exact, invalid, safe } from "./economyModel";

/** Versioned: another number is a new version. LGC in minor units (scale 2). */
export const AD_REWARD_RULES_V1 = Object.freeze({
  version: "ad_rewards_v1",
  /** One locked city a day opens for this part of its LGC price. */
  cityPriceBps: 5000,
  /** The most one doubled "while you were away" amount brings (10,000 LGC); the numbers behind it are in the contract. */
  offlineMaxMinor: 1000000,
  /** How long after it was collected that amount can still be doubled. */
  offlineWindowMs: 60 * 60 * 1000,
  /** A number waits this long to be watched, and a watched one this long to be used. */
  keepMs: 7 * DAY_MS,
});
const RULES = AD_REWARD_RULES_V1;

export const AD_PLACEMENTS = ["city_half_price", "login_double", "offline_double"] as const;
export type AdPlacement = typeof AD_PLACEMENTS[number];
const AD_ID = /^[a-f0-9]{32}$/;
/** Random only: nothing about the player is in it, because the ad network sees it. */
export const newAdRewardId = (): string => randomBytes(16).toString("hex");
export const isAdRewardId = (value: unknown): value is string => typeof value === "string" && AD_ID.test(value);

export const cityAdPrice = (priceMinor: number): number => Math.floor(safe(priceMinor) * RULES.cityPriceBps / 10000);

/** What a doubled reward brings: `subject` names the reward it doubles, so that one is never doubled twice. */
export type AdOffer = { subject: string; amountMinor: number };
export type AdSession = { placement: AdPlacement; dayKey: string; subject: string | null; amountMinor: number | null; status: "open" | "watched";
  createdAt: Timestamp; watchedAt: Timestamp | null; expiresAt: Timestamp };
export type AdPlace = { adRewardId: string | null; lastDayKey: string | null };
export type AdState = { earnedMinor: number; places: Record<AdPlacement, AdPlace> };

export const NO_ADS: AdState = Object.freeze({ earnedMinor: 0,
  places: Object.freeze(Object.fromEntries(AD_PLACEMENTS.map(p => [p, Object.freeze({ adRewardId: null, lastDayKey: null })])) as Record<AdPlacement, AdPlace>) });

const time = (value: unknown): value is Timestamp => value instanceof Timestamp;

/** Strict §8 number. */
export function validateAdSession(data: DocumentData | undefined): AdSession & { companyId: string } {
  exact(data, "schemaVersion,rulesVersion,companyId,placement,dayKey,subject,amountMinor,status,createdAt,watchedAt,expiresAt");
  const watched = data.status === "watched", city = data.placement === "city_half_price";
  if (data.schemaVersion !== 1 || data.rulesVersion !== RULES.version || typeof data.companyId !== "string" || !AD_PLACEMENTS.includes(data.placement) || !isDayKey(data.dayKey) ||
      (data.status !== "open" && !watched) || !time(data.createdAt) || !time(data.expiresAt) || (watched ? !time(data.watchedAt) : data.watchedAt !== null) ||
      (city ? data.subject !== null || data.amountMinor !== null : typeof data.subject !== "string" || safe(data.amountMinor) < 1)) invalid();
  return { companyId: data.companyId, placement: data.placement, dayKey: data.dayKey, subject: data.subject, amountMinor: data.amountMinor, status: data.status,
    createdAt: data.createdAt, watchedAt: data.watchedAt, expiresAt: data.expiresAt };
}

/** Strict §8 state/adRewards; a company that never started an ad has none. */
export function validateAdState(data: DocumentData | undefined, companyId: string): AdState {
  if (data === undefined) return NO_ADS;
  exact(data, "schemaVersion,companyId,rulesVersion,earnedMinor,places,updatedAt");
  exact(data.places, AD_PLACEMENTS.join());
  if (data.schemaVersion !== 1 || data.companyId !== companyId || data.rulesVersion !== RULES.version || !time(data.updatedAt)) invalid();
  const places = {} as Record<AdPlacement, AdPlace>;
  for (const placement of AD_PLACEMENTS) {
    const place = data.places[placement] as DocumentData;
    exact(place, "adRewardId,lastDayKey");
    if ((place.adRewardId !== null && !isAdRewardId(place.adRewardId)) || (place.lastDayKey !== null && !isDayKey(place.lastDayKey))) invalid();
    places[placement] = { adRewardId: place.adRewardId, lastDayKey: place.lastDayKey };
  }
  return { earnedMinor: safe(data.earnedMinor), places };
}

const keysOf = (payload: unknown): string => typeof payload === "object" && payload !== null && !Array.isArray(payload) ? Object.keys(payload).sort().join(",") : "";
function badArgument(): never { throw new CommandError("INVALID_ARGUMENT"); }
const CITY_ID = /^tr-\d{2}-[a-z]{2,32}$/;
/** §4: the city is named only so that nobody watches an ad for a city they cannot open. */
export function beginAdPayload(payload: unknown): { placement: AdPlacement; cityId?: string } {
  const keys = keysOf(payload), { placement, cityId } = (payload ?? {}) as { placement?: unknown; cityId?: unknown };
  if (placement === "city_half_price") {
    if (keys !== "cityId,placement" || typeof cityId !== "string" || !CITY_ID.test(cityId)) badArgument();
    return { placement, cityId };
  }
  if (keys !== "placement" || (placement !== "login_double" && placement !== "offline_double")) badArgument();
  return { placement };
}
export function claimAdPayload(payload: unknown): { adRewardId: string } {
  const id = (payload as { adRewardId?: unknown } | null)?.adRewardId;
  if (keysOf(payload) !== "adRewardId" || !isAdRewardId(id)) badArgument();
  return { adRewardId: id };
}

export const MAX_CALLBACK_QUERY = 4096;
const TAIL = /^&signature=([A-Za-z0-9_-]{16,512}={0,2})&key_id=(\d{1,20})$/;
export type SignedAdMessage = { texts: string[]; signature: Buffer; keyId: string };
/** §7: the parts of Google's message, or null when it is not one. `texts`: the signed text as it was sent and, when that differs,
 * without its percent signs, because Google's own sample checks the second and its guide describes the first. */
export function parseAdMessage(query: string): SignedAdMessage | null {
  const at = query.length <= MAX_CALLBACK_QUERY && /^[\x21-\x7e]+$/.test(query) ? query.indexOf("&signature=") : -1, tail = at > 0 ? TAIL.exec(query.slice(at)) : null;
  if (!tail) return null;
  const sent = query.slice(0, at), texts = [sent];
  if (sent.includes("%")) { try { texts.push(decodeURIComponent(sent)); } catch { return null; } }
  return { texts, signature: Buffer.from(tail[1]!, "base64url"), keyId: tail[2]! };
}

/** Each name once. A name that comes twice could show the check one value and the reward another. */
function valuesOf(text: string): ReadonlyMap<string, string> | null {
  const values = new Map<string, string>();
  for (const part of text.split("&")) {
    const at = part.indexOf("="), name = part.slice(0, at);
    if (at < 1 || !/^[a-z_]{1,40}$/.test(name) || values.has(name) || name === "signature" || name === "key_id") return null;
    values.set(name, part.slice(at + 1));
  }
  return values;
}

/** The values of a message this key signed, or null. They are read from the very text the signature holds for. */
export function verifiedAdValues(message: SignedAdMessage, publicKeyPem: string): ReadonlyMap<string, string> | null {
  try {
    const key = createPublicKey(publicKeyPem);
    if (key.asymmetricKeyType !== "ec" || key.asymmetricKeyDetails?.namedCurve !== "prime256v1") return null;
    for (const text of message.texts) {
      if (verify("sha256", Buffer.from(text, "utf8"), { key, dsaEncoding: "der" }, message.signature)) return valuesOf(text);
    }
  } catch { /* a broken key or signature proves nothing */ }
  return null;
}
