// STORE_PURCHASE_CONTRACT §1, §5 and §7: the one versioned catalogue, the stored records and the store's pure arithmetic.
// No Firestore, no clock, no store. The real-money price is not here and nowhere in the backend: the client shows the text
// the store gives it.
import { createHash } from "node:crypto";
import { DocumentData, Timestamp } from "firebase-admin/firestore";
import { cityTerms } from "./cityUnlockModel";
import { exact, invalid, safe } from "./economyModel";
import { assertLocalEnvironment } from "./localEnvironment";
import { RoadNetwork, trRoadNetwork } from "./roadNetworkModel";

export type PackDef = Readonly<{ packId: string; productId: string; cityIds: readonly string[]; baseMinor: number; gold: number; badgeId: string | null; featured: boolean }>;
export type GoldProductDef = Readonly<{ productId: string; gold: number }>;
const pack = (def: PackDef): PackDef => Object.freeze({ ...def, cityIds: Object.freeze([...def.cityIds]) });

/** Versioned: another city, amount or limit is a new version (contract §1). LGC in minor units (scale 2), Altın whole.
 * Pack and product ids can never change once the product exists in the stores. */
export const STORE_CATALOG_V1 = Object.freeze({
  version: "store_catalog_v1",
  /** Every locked city costs this much Altın, whatever its LGC price. */
  cityGoldPrice: 10,
  packs: Object.freeze([
    pack({ packId: "ege_hatti_v1", productId: "ege_hatti_pack", baseMinor: 2000000, gold: 0, badgeId: null, featured: false,
      cityIds: ["tr-45-manisa", "tr-09-aydin", "tr-48-mugla", "tr-10-balikesir", "tr-43-kutahya"] }),
    pack({ packId: "karadeniz_hatti_v1", productId: "karadeniz_hatti_pack", baseMinor: 2500000, gold: 20, badgeId: null, featured: true,
      cityIds: ["tr-28-giresun", "tr-53-rize", "tr-52-ordu", "tr-08-artvin", "tr-57-sinop", "tr-67-zonguldak"] }),
    pack({ packId: "anadolu_hatti_v1", productId: "anadolu_hatti_pack", baseMinor: 3000000, gold: 0, badgeId: "anatolian_line", featured: false,
      cityIds: ["tr-41-kocaeli", "tr-26-eskisehir", "tr-33-mersin", "tr-42-konya", "tr-27-gaziantep", "tr-20-denizli",
        "tr-25-erzurum", "tr-38-kayseri", "tr-55-samsun", "tr-65-van"] }),
  ]),
  goldProducts: Object.freeze([
    Object.freeze({ productId: "altin_kucuk", gold: 20 }), Object.freeze({ productId: "altin_orta", gold: 50 }), Object.freeze({ productId: "altin_buyuk", gold: 130 }),
  ]) as readonly GoldProductDef[],
  /** Companies one pack purchase may be restored to after the first one. */
  maxRestores: 3,
  /** Pieces of an Altın product in one store transaction. */
  maxQuantity: 10,
  /** Refunds shown to the player; older ones drop out. */
  maxNotices: 5,
  /** A company's purchases are asked about at the store at most once in this time. */
  checkEveryMs: 24 * 60 * 60 * 1000,
});
const RULES = STORE_CATALOG_V1;

export type Product = { productId: string; gold: number; pack: PackDef | null };
export function productById(productId: unknown): Product | null {
  const found = RULES.packs.find(p => p.productId === productId);
  if (found) return { productId: found.productId, gold: found.gold, pack: found };
  const gold = RULES.goldProducts.find(p => p.productId === productId);
  return gold ? { ...gold, pack: null } : null;
}

export const STORE_NAMES = ["apple", "google"] as const;
export type StoreName = typeof STORE_NAMES[number];
export const STORE_ENVIRONMENTS = ["production", "sandbox", "fake"] as const;
export type StoreEnvironment = typeof STORE_ENVIRONMENTS[number];
/** refundMilli of a purchase that was refunded whole (thousandths of a percent, the unit Apple reports). */
export const FULL_REFUND = 100000;

const KEY = /^[a-f0-9]{64}$/;
/** Store transaction numbers (Apple digits, Google purchase tokens); kept only in the company's own document. Google calls
 * its token a string and names no greatest length, so only what could not be one is refused. */
export const STORE_REF = /^[\x21-\x7e]{1,2000}$/;

/** Contract §5a: the record's document id. The number itself is never stored outside the company. */
export function purchaseKey(store: StoreName, transactionId: string): string {
  if (!STORE_NAMES.includes(store) || !STORE_REF.test(transactionId)) invalid();
  return createHash("sha256").update(`${store}:${transactionId}`, "utf8").digest("hex");
}

/** Contract §3 accountToken: a stable UUID per company, derived one way; it holds no e-mail and no UID. */
export function accountTokenFor(companyId: string): string {
  const bytes = createHash("sha256").update(`store_account:${companyId}`, "utf8").digest().subarray(0, 16);
  bytes[6] = (bytes[6]! & 0x0f) | 0x50; bytes[8] = (bytes[8]! & 0x3f) | 0x80;
  const hex = bytes.toString("hex");
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`;
}

/** What was paid for a city opened for less than its price (AD_REWARD_CONTRACT §6). */
export type PaidLess = ReadonlyMap<string, number>;
const FULL_PRICE: PaidLess = new Map();
/** What an open pack city is worth: its fixed LGC unlock price, or what was really paid when that was less. */
export function cityCredit(cityId: string, paidLess: PaidLess = FULL_PRICE, network: RoadNetwork = trRoadNetwork()): number {
  const terms = cityTerms(network, cityId);
  if (terms.start) invalid();
  return paidLess.get(cityId) ?? terms.priceMinor;
}
export const creditOf = (cityIds: readonly string[], paidLess?: PaidLess, network?: RoadNetwork) => cityIds.reduce((sum, id) => safe(sum + cityCredit(id, paidLess, network)), 0);

export type PackPlan = { opened: string[]; credited: string[]; goldReturned: string[]; creditMinor: number };
/** A pack for a company with these open cities (§5c): a closed city opens, an open one is paid in LGC. One opened with Altın
 * moves to the pack and gives its Altın back, never LGC. `open` holds every open city, `gold` those opened with Altın. */
export function planPack(def: PackDef, open: ReadonlySet<string>, gold: ReadonlySet<string>, paidLess?: PaidLess, network?: RoadNetwork): PackPlan {
  const goldReturned = def.cityIds.filter(id => gold.has(id)), credited = def.cityIds.filter(id => open.has(id) && !gold.has(id));
  return { opened: def.cityIds.filter(id => !credited.includes(id)), credited, goldReturned, creditMinor: creditOf(credited, paidLess, network) };
}

/** §7: takes `gross` of new LGC (or Altın) to settle old debts in the same unit, oldest first. */
export function planDeduction(gross: number, debts: readonly { key: string; owed: number }[]) {
  let net = safe(gross);
  const settled: { key: string; amount: number }[] = [];
  for (const { key, owed } of debts) {
    const amount = Math.min(net, safe(owed));
    if (amount > 0) settled.push({ key, amount });
    net -= amount;
  }
  return { settled, deduction: gross - net, net };
}

/** §7 "Kısmi iade": the refunded part of an amount, rounded for the player. */
export function refundedPart(amount: number, refundMilli: number): number {
  return Number(BigInt(safe(amount)) * BigInt(safe(refundMilli, FULL_REFUND)) / BigInt(FULL_REFUND));
}

export type PurchaseRecord = { productId: string; store: StoreName; environment: StoreEnvironment; quantity: number; refundMilli: number;
  lgcMinor: number; lgcReturnedMinor: number; goldAmount: number; goldReturned: number; restoreCount: number; createdAt: Timestamp; refundChangedAt: Timestamp | null };
export type Amounts = { lgc: number; gold: number };
/** What the refund asks back in all. */
export function dueOf(record: PurchaseRecord): Amounts {
  return { lgc: refundedPart(record.lgcMinor, record.refundMilli), gold: refundedPart(record.goldAmount, record.refundMilli) };
}
/** What of it has not come back yet (contract §5a: a debt is never stored by itself). */
export function owedOf(record: PurchaseRecord): Amounts {
  const due = dueOf(record);
  return { lgc: Math.max(0, due.lgc - record.lgcReturnedMinor), gold: Math.max(0, due.gold - record.goldReturned) };
}

/** What the store said about a purchase and when it was asked. */
export type StoreAnswer = { refundMilli: number; askedAt: number };
/** The record after an answer; an answer older than the record's last change does not count. */
export function withAnswer(record: PurchaseRecord, answer: StoreAnswer | undefined): PurchaseRecord {
  if (!answer || answer.refundMilli === record.refundMilli || answer.askedAt < (record.refundChangedAt ?? record.createdAt).toMillis()) return record;
  return { ...record, refundMilli: answer.refundMilli, refundChangedAt: Timestamp.fromMillis(answer.askedAt) };
}

const time = (value: unknown): value is Timestamp => value instanceof Timestamp;
const isKey = (value: unknown): value is string => typeof value === "string" && KEY.test(value);
/** A list of this pack's cities, in pack order, none twice. */
const packCities = (value: unknown, def: PackDef | null): value is string[] =>
  Array.isArray(value) && (def?.cityIds ?? []).filter(id => value.includes(id)).join() === value.join();

/** Strict §5a record. One made by the pretend store is refused outside the local emulator, whatever wrote it (§6). */
export function validatePurchase(data: DocumentData | undefined, env: Readonly<Record<string, string | undefined>> = process.env): PurchaseRecord {
  exact(data, "schemaVersion,rulesVersion,productId,store,environment,quantity,refundMilli,lgcMinor,lgcReturnedMinor,goldAmount,goldReturned,restoreCount,createdAt,refundChangedAt,updatedAt");
  const product = productById(data.productId);
  if (data.schemaVersion !== 1 || data.rulesVersion !== RULES.version || !product || !STORE_NAMES.includes(data.store) || !STORE_ENVIRONMENTS.includes(data.environment) ||
      !time(data.createdAt) || !time(data.updatedAt) || (data.refundChangedAt !== null && !time(data.refundChangedAt))) invalid();
  if (data.environment === "fake") try { assertLocalEnvironment(env, true); } catch { invalid(); }
  if (safe(data.quantity, product.pack ? 1 : RULES.maxQuantity) < 1) invalid();
  safe(data.refundMilli, FULL_REFUND); safe(data.lgcMinor, product.pack ? undefined : 0); safe(data.lgcReturnedMinor, data.lgcMinor);
  safe(data.goldAmount); safe(data.goldReturned, data.goldAmount); safe(data.restoreCount, product.pack ? RULES.maxRestores : 0);
  return { productId: data.productId, store: data.store, environment: data.environment, quantity: data.quantity, refundMilli: data.refundMilli,
    lgcMinor: data.lgcMinor, lgcReturnedMinor: data.lgcReturnedMinor, goldAmount: data.goldAmount, goldReturned: data.goldReturned,
    restoreCount: data.restoreCount, createdAt: data.createdAt, refundChangedAt: data.refundChangedAt };
}

/** One purchase as this company holds it. `granted`: its LGC and Altın came here; false for a restored pack. */
export type CompanyPurchase = { productId: string; store: StoreName; storeRef: string; granted: boolean; creditedCityIds: string[]; goldReturnedCityIds: string[];
  grantMinor: number; deductionMinor: number; grantGold: number; deductionGold: number; addedAt: Timestamp };
/** Strict §5b document; its id must be the one its store number leads to. */
export function validateCompanyPurchase(key: string, data: DocumentData | undefined): CompanyPurchase {
  exact(data, "schemaVersion,productId,store,storeRef,granted,creditedCityIds,goldReturnedCityIds,grantMinor,deductionMinor,grantGold,deductionGold,addedAt");
  const product = productById(data.productId);
  if (data.schemaVersion !== 1 || !product || !STORE_NAMES.includes(data.store) || typeof data.storeRef !== "string" || purchaseKey(data.store, data.storeRef) !== key ||
      typeof data.granted !== "boolean" || (!data.granted && !product.pack) || !packCities(data.creditedCityIds, product.pack) ||
      !packCities(data.goldReturnedCityIds, product.pack) || !time(data.addedAt)) invalid();
  safe(data.grantMinor); safe(data.deductionMinor); safe(data.grantGold); safe(data.deductionGold);
  return { productId: data.productId, store: data.store, storeRef: data.storeRef, granted: data.granted, creditedCityIds: data.creditedCityIds,
    goldReturnedCityIds: data.goldReturnedCityIds, grantMinor: data.grantMinor, deductionMinor: data.deductionMinor, grantGold: data.grantGold,
    deductionGold: data.deductionGold, addedAt: data.addedAt };
}

export type PackEntry = { purchaseKey: string; openedCityIds: string[]; grantedAt: Timestamp; closedAt: Timestamp | null };
export type RefundNotice = { purchaseKey: string; closedCityIds: string[]; at: Timestamp };
export type StoreDoc = { packs: Record<string, PackEntry>; purchasedMinor: number; debtKeys: string[]; refunds: RefundNotice[]; entries: number; refundCheckedAt: Timestamp };

/** Strict §5b state/store. */
export function validateStore(data: DocumentData | undefined): StoreDoc {
  exact(data, "schemaVersion,rulesVersion,packs,purchasedMinor,debtKeys,refunds,entries,refundCheckedAt,updatedAt");
  if (data.schemaVersion !== 1 || data.rulesVersion !== RULES.version || typeof data.packs !== "object" || data.packs === null || !time(data.refundCheckedAt) || !time(data.updatedAt) ||
      !Array.isArray(data.debtKeys) || !data.debtKeys.every(isKey) || new Set(data.debtKeys).size !== data.debtKeys.length ||
      !Array.isArray(data.refunds) || data.refunds.length > RULES.maxNotices) invalid();
  const packs: Record<string, PackEntry> = {};
  for (const [packId, entry] of Object.entries(data.packs as Record<string, DocumentData>)) {
    const def = RULES.packs.find(p => p.packId === packId) ?? invalid();
    exact(entry, "purchaseKey,openedCityIds,grantedAt,closedAt");
    if (!isKey(entry.purchaseKey) || !packCities(entry.openedCityIds, def) || !time(entry.grantedAt) || (entry.closedAt !== null && !time(entry.closedAt))) invalid();
    packs[packId] = { purchaseKey: entry.purchaseKey, openedCityIds: entry.openedCityIds, grantedAt: entry.grantedAt, closedAt: entry.closedAt };
  }
  const refunds = data.refunds.map((row: DocumentData) => {
    exact(row, "purchaseKey,closedCityIds,at");
    if (!isKey(row.purchaseKey) || !Array.isArray(row.closedCityIds) || new Set(row.closedCityIds).size !== row.closedCityIds.length || !time(row.at)) invalid();
    for (const id of row.closedCityIds) cityCredit(id);
    return { purchaseKey: row.purchaseKey, closedCityIds: row.closedCityIds as string[], at: row.at };
  });
  return { packs, purchasedMinor: safe(data.purchasedMinor), debtKeys: data.debtKeys, refunds, entries: safe(data.entries), refundCheckedAt: data.refundCheckedAt };
}
