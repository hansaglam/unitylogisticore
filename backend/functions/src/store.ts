// STORE_PURCHASE_CONTRACT §3 getMyStore, §4 claimStorePurchase and §7 refunds. The store is always asked outside a
// transaction; everything its answer leads to is written in one: the purchase record, the company's packs, LGC and Altın.
import { FieldPath, Firestore, Query, QuerySnapshot, Timestamp, Transaction } from "firebase-admin/firestore";
import * as logger from "firebase-functions/logger";
import { CityState, openCityIds, readCityState } from "./cities";
import { cityTermsTable } from "./cityUnlockModel";
import { CommandError, CommandErrorCode, executeCommand, parseCommandRequest, unexpectedReadError } from "./commands";
import { companyIdForUid, readFoundation } from "./company";
import { clockTime, ServerClock, serverClock } from "./contractModel";
import { planEconomyMutation } from "./economy";
import { invalid, safe } from "./economyModel";
import { planGoldMutation } from "./gold";
import { requireUid, validateIdentityRequest } from "./identity";
import { assertRuntimeEnvironment } from "./runtimeEnvironment";
import { CompanyState } from "./logisticsContext";
import { trRoadNetwork } from "./roadNetworkModel";
import { StoreGateway, storeGateway, StorePurchase, StoreStatus } from "./storeGateway";
import { accountTokenFor, cityCredit, CompanyPurchase, creditOf, dueOf, FULL_REFUND, owedOf, PackDef, PackPlan, PaidLess, planDeduction, planPack, Product, productById,
  purchaseKey, PurchaseRecord, refundedPart, RefundNotice, STORE_CATALOG_V1, STORE_NAMES, StoreAnswer, StoreDoc, StoreName, validateCompanyPurchase, validatePurchase,
  validateStore, withAnswer } from "./storeModel";
import { companyPurchaseRef, Holdings, purchaseRef, readHoldings, readPurchaseRecords, storeRef } from "./storeState";

const RULES = STORE_CATALOG_V1;
const EVIDENCE = /^[\x21-\x7e]{1,7000}$/;
const PAGE = 300, ASK_AT_ONCE = 10;
/** A store that did not answer about a purchase is asked again after this long, not on the very next call (§7). */
const ASK_AGAIN_MS = 60 * 60 * 1000;
type Auth = { uid: string } | undefined;

export function validateClaimPayload(payload: unknown): { store: StoreName; evidence: string } {
  if (typeof payload !== "object" || payload === null || Array.isArray(payload) || Object.keys(payload).sort().join(",") !== "evidence,store") {
    throw new CommandError("INVALID_ARGUMENT");
  }
  const { store, evidence } = payload as { store: unknown; evidence: unknown };
  if (!STORE_NAMES.includes(store as StoreName) || typeof evidence !== "string" || !EVIDENCE.test(evidence)) throw new CommandError("INVALID_ARGUMENT");
  return { store: store as StoreName, evidence };
}

/** Stored §5 documents, written whole every time so no field can be left behind. */
const storeDoc = (s: StoreDoc, now: number) => ({ schemaVersion: 1, rulesVersion: RULES.version, ...s, updatedAt: Timestamp.fromMillis(now) });
const recordDoc = (r: PurchaseRecord, now: number) => ({ schemaVersion: 1, rulesVersion: RULES.version, ...r, updatedAt: Timestamp.fromMillis(now) });
const companyPurchaseDoc = (p: CompanyPurchase) => ({ schemaVersion: 1, ...p });
const iso = (t: Timestamp) => t.toDate().toISOString();

/** The refunded part an answer names; null while the store has not decided about the payment. */
function refundOf(answer: StoreStatus): number | null {
  if (answer.state === "pending") return null;
  return answer.state === "refunded" ? FULL_REFUND : safe(answer.refundMilli, FULL_REFUND);
}

/** Write phase: the store's LGC rows on one running balance (§5c). The counter never repeats, so neither does a source. */
function lgcBook(tx: Transaction, state: CompanyState, before: { entries: number; purchasedMinor: number }) {
  let economy = state.economy!, { entries, purchasedMinor } = before;
  return {
    add(reason: "store_pack" | "store_pack_city" | "store_pack_deduction" | "store_pack_refund", delta: number) {
      if (delta === 0) return;
      const done = planEconomyMutation(tx, { ...state, economy }, economy.config, `store_${++entries}`, delta, 0, reason).apply();
      economy = { ...economy, balance: Number(done.balance) };
      purchasedMinor = safe(purchasedMinor + delta);
    },
    get balance() { return economy.balance; }, get entries() { return entries; }, get purchasedMinor() { return purchasedMinor; },
  };
}

type Mine = { key: string; mine: CompanyPurchase };
/** Every purchase of the company, oldest first. Read phase only. */
async function readCompanyPurchases(tx: Transaction, state: Pick<CompanyState, "companyRef">): Promise<Mine[]> {
  const all: Mine[] = [], ordered = state.companyRef.collection("storePurchases").orderBy(FieldPath.documentId());
  for (let query: Query | null = ordered.limit(PAGE); query;) {
    const page: QuerySnapshot = await tx.get(query);
    for (const doc of page.docs) all.push({ key: doc.id, mine: validateCompanyPurchase(doc.id, doc.data()) });
    query = page.size === PAGE ? ordered.startAfter(page.docs.at(-1)!.id).limit(PAGE) : null;
  }
  return all.sort((a, b) => a.mine.addedAt.toMillis() - b.mine.addedAt.toMillis() || (a.key < b.key ? -1 : 1));
}

/** Several reads that find the same refund due settle it at the same moment and only one can win a round; with the usual five
 * rounds the last of eight could run out and answer INTERNAL. Settling twice changes nothing, so it is safe to try more often. */
const SETTLE_ATTEMPTS = 8;

/** §7: brings the company in line with what the store said, in both directions, in one transaction. `checkedAt`: the next
 * question is due a day after this time; null leaves it as it was. */
async function settle(db: Firestore, uid: string, clock: ServerClock, answers: ReadonlyMap<string, StoreAnswer>, checkedAt: number | null): Promise<void> {
  await db.runTransaction(async tx => {
    const state = await readFoundation(tx, db, uid);
    if (!state.economy) return;
    const { store, gold } = await readHoldings(tx, state), cities = await readCityState(tx, state);
    if (!store) return;
    if (!cities) invalid();
    const purchases = await readCompanyPurchases(tx, state), records = await readPurchaseRecords(tx, db, purchases.map(p => p.key));
    // Write phase: no further reads.
    const now = clockTime(clock), at = Timestamp.fromMillis(now);
    const money = lgcBook(tx, state, store), wallet = planGoldMutation(tx, state, gold);
    const rows = purchases.map(({ key, mine }, i) => ({ key, mine, wasMine: mine, was: records[i]!, record: withAnswer(records[i]!, answers.get(key)) }));
    const packs = { ...store.packs }, touched = new Map<string, string[]>(), reopened = new Set<string>();
    const touch = (key: string, closed: readonly string[]) => touched.set(key, [...(touched.get(key) ?? []), ...closed]);

    // 1. Packs. Any purchase of the pack that was not refunded whole keeps it open; without one it closes.
    for (const def of RULES.packs) {
      const entry = packs[def.packId];
      if (!entry) continue;
      const valid = rows.filter(r => r.mine.productId === def.productId && r.record.refundMilli < FULL_REFUND);
      const holder = valid.find(r => r.key === entry.purchaseKey) ?? valid[0];
      if (entry.closedAt === null) {
        packs[def.packId] = holder ? { ...entry, purchaseKey: holder.key } : { ...entry, closedAt: at };
        if (!holder) touch(entry.purchaseKey, entry.openedCityIds.filter(id => !cities.unlockedCityIds.includes(id) && !wallet.has(id)));
      } else if (holder) {
        // The store took its refund back. A pack city opened meanwhile with LGC is paid like any open city; one opened with
        // Altın goes back into the pack and its Altın to the wallet (§5c).
        const bought = entry.openedCityIds.filter(id => cities.unlockedCityIds.includes(id)), withGold = entry.openedCityIds.filter(id => wallet.has(id));
        for (const id of withGold) wallet.returnCity(id);
        const credited = holder.mine.granted ? bought : [], extra = creditOf(credited, paidLess(cities));
        money.add("store_pack_city", extra);
        holder.record = { ...holder.record, lgcMinor: safe(holder.record.lgcMinor + extra) };
        holder.mine = { ...holder.mine, grantMinor: safe(holder.mine.grantMinor + extra), creditedCityIds: joined(def, holder.mine.creditedCityIds, credited),
          goldReturnedCityIds: joined(def, holder.mine.goldReturnedCityIds, withGold) };
        packs[def.packId] = { ...entry, purchaseKey: holder.key, openedCityIds: entry.openedCityIds.filter(id => !bought.includes(id)), closedAt: null };
        for (const id of entry.openedCityIds) reopened.add(id);
      }
    }
    // 2. LGC and Altın, only where they were given. First everything the store gave back, then everything it takes.
    const granted = rows.filter(r => r.mine.granted);
    for (const row of granted) {
      const due = dueOf(row.record), lgc = Math.max(0, row.record.lgcReturnedMinor - due.lgc), back = Math.max(0, row.record.goldReturned - due.gold);
      money.add("store_pack_refund", lgc); wallet.giveBack(back);
      if (lgc || back) row.record = { ...row.record, lgcReturnedMinor: row.record.lgcReturnedMinor - lgc, goldReturned: row.record.goldReturned - back };
    }
    for (const row of granted) {
      // What was already asked for and could not be paid is a debt: it waits for the next purchase and is never taken from
      // what the player earns later. Only the part this refund adds is taken now.
      const before = store.debtKeys.includes(row.key) ? dueOf(row.was) : { lgc: 0, gold: 0 }, due = dueOf(row.record);
      const lgc = Math.max(0, due.lgc - Math.max(before.lgc, row.record.lgcReturnedMinor)), part = Math.max(0, due.gold - Math.max(before.gold, row.record.goldReturned));
      if (lgc === 0 && part === 0) continue;
      const takenLgc = Math.min(money.balance, lgc), takenGold = wallet.refund(part);
      money.add("store_pack_refund", -takenLgc);
      touch(row.key, takenGold.closedCityIds);
      row.record = { ...row.record, lgcReturnedMinor: row.record.lgcReturnedMinor + takenLgc, goldReturned: row.record.goldReturned + takenGold.taken };
    }
    for (const row of rows) {
      if (row.record !== row.was) tx.set(purchaseRef(db, row.key), recordDoc(row.record, now));
      if (row.mine !== row.wasMine) tx.set(companyPurchaseRef(state.companyRef, row.key), companyPurchaseDoc(row.mine));
    }
    wallet.apply();
    const owing = granted.filter(r => { const owed = owedOf(r.record); return owed.lgc + owed.gold > 0; }).map(r => r.key);
    const clean = new Set(rows.filter(r => r.record.refundMilli === 0).map(r => r.key)), old = store.refunds.filter(n => !clean.has(n.purchaseKey));
    const refunds: RefundNotice[] = [...old.filter(n => !touched.has(n.purchaseKey)), ...rows.filter(r => touched.has(r.key)).map(r => ({ purchaseKey: r.key, at,
      closedCityIds: [...new Set([...(old.find(n => n.purchaseKey === r.key)?.closedCityIds ?? []), ...touched.get(r.key)!])] }))];
    tx.set(storeRef(state.companyRef), storeDoc({ packs, purchasedMinor: money.purchasedMinor, entries: money.entries,
      debtKeys: [...store.debtKeys.filter(key => owing.includes(key)), ...owing.filter(key => !store.debtKeys.includes(key))],
      refunds: refunds.map(n => ({ ...n, closedCityIds: n.closedCityIds.filter(id => !reopened.has(id)) })).slice(-RULES.maxNotices),
      refundCheckedAt: checkedAt === null ? store.refundCheckedAt : Timestamp.fromMillis(checkedAt) }, now));
  }, { maxAttempts: SETTLE_ATTEMPTS });
}
const joined = (def: PackDef, a: readonly string[], b: readonly string[]) => def.cityIds.filter(id => a.includes(id) || b.includes(id));

const companyOf = (db: Firestore, uid: string) => db.collection("v2Companies").doc(companyIdForUid(uid));
/** A pack whose own state and purchase disagree: another company it was restored to heard of the refund first. */
async function packsDisagree(tx: Transaction, db: Firestore, store: StoreDoc): Promise<boolean> {
  const entries = Object.values(store.packs), records = await readPurchaseRecords(tx, db, entries.map(e => e.purchaseKey));
  return entries.some((entry, i) => (entry.closedAt === null) !== (records[i]!.refundMilli < FULL_REFUND));
}

/** §7: asks the store about all of this company's purchases when a day has passed, and settles what it says. A store that
 * does not answer never stops the caller; it is asked again an hour later. A company that never bought anything costs one read. */
export async function syncStore(db: Firestore, auth: Auth, gateway: StoreGateway = storeGateway(db), clock: ServerClock = serverClock): Promise<void> {
  assertRuntimeEnvironment();
  const uid = requireUid(auth), companyRef = companyOf(db, uid), askedAt = clockTime(clock);
  const doc = await storeRef(companyRef).get();
  if (!doc.exists) return;
  const due = askedAt - validateStore(doc.data()).refundCheckedAt.toMillis() >= RULES.checkEveryMs;
  const { disagree, purchases, records } = await db.runTransaction(async tx => {
    const disagree = await packsDisagree(tx, db, validateStore((await tx.get(storeRef(companyRef))).data())), purchases = due ? await readCompanyPurchases(tx, { companyRef }) : [];
    return { disagree, purchases, records: await readPurchaseRecords(tx, db, purchases.map(p => p.key)) };
  }, { readOnly: true });
  const answers = new Map<string, StoreAnswer>();
  let silent = 0;
  for (let i = 0; i < purchases.length; i += ASK_AT_ONCE) {
    await Promise.all(purchases.slice(i, i + ASK_AT_ONCE).map(async ({ key, mine }, n) => {
      try {
        const refundMilli = refundOf(await gateway.state(mine.store, mine.storeRef, records[i + n]!.environment));
        if (refundMilli !== null) answers.set(key, { refundMilli, askedAt });
      } catch { silent++; }
    }));
  }
  if (silent) logger.warn("store_check_failed", { event: "store_check_failed", silent, asked: purchases.length });
  const checkedAt = !due ? null : silent === 0 ? askedAt : askedAt - RULES.checkEveryMs + ASK_AGAIN_MS;
  if (disagree || answers.size > 0 || silent > 0) await settle(db, uid, clock, answers, checkedAt);
}

/** The same check beside another command: it never stops that command, the next call tries again. */
export async function checkStore(db: Firestore, auth: Auth): Promise<void> {
  if (!auth) return;
  try { await syncStore(db, auth); }
  catch (error) { logger.warn("store_check_failed", { event: "store_check_failed", errorName: error instanceof Error ? error.name : typeof error }); }
}

type Verified = { key: string; product: Product; purchase: StorePurchase; refundMilli: number | null; askedAt: number };
type Verdict = Verified | { error: CommandErrorCode };
async function askStore(gateway: StoreGateway, store: StoreName, evidence: string, askedAt: number): Promise<Verdict> {
  let purchase: StorePurchase;
  try { purchase = await gateway.verify(store, evidence); }
  catch (error) {
    const code = error instanceof CommandError ? (error.details as { code: CommandErrorCode }).code : undefined;
    return { error: code === "STORE_EVIDENCE_INVALID" ? code : "STORE_UNAVAILABLE" };
  }
  const product = productById(purchase.productId), most = product?.pack ? 1 : RULES.maxQuantity;
  if (purchase.store !== store || !product || !Number.isInteger(purchase.quantity) || purchase.quantity < 1 || purchase.quantity > most) return { error: "STORE_EVIDENCE_INVALID" };
  return { key: purchaseKey(store, purchase.transactionId), product, purchase, refundMilli: refundOf(purchase), askedAt };
}

/** Before a claim: what the store just said about a purchase this company already has is settled; and if another purchase
 * holds the same pack open, that one may have been refunded today, so it is asked about now and not tomorrow (§7). */
async function settleBeforeClaim(db: Firestore, uid: string, gateway: StoreGateway, clock: ServerClock, verdict: Verified): Promise<void> {
  const companyRef = companyOf(db, uid);
  const look = await db.runTransaction(async tx => {
    const doc = await tx.get(storeRef(companyRef));
    if (!doc.exists) return null;
    const store = validateStore(doc.data()), disagree = await packsDisagree(tx, db, store), known = (await tx.get(companyPurchaseRef(companyRef, verdict.key))).exists;
    const entry = verdict.product.pack ? store.packs[verdict.product.pack.packId] : undefined;
    const rivalKey = !known && entry && entry.closedAt === null && entry.purchaseKey !== verdict.key ? entry.purchaseKey : null;
    return { disagree, known, rival: rivalKey && { key: rivalKey, mine: validateCompanyPurchase(rivalKey, (await tx.get(companyPurchaseRef(companyRef, rivalKey))).data()),
      environment: (await readPurchaseRecords(tx, db, [rivalKey]))[0]!.environment } };
  }, { readOnly: true });
  if (!look) return;
  const answers = new Map<string, StoreAnswer>();
  if (look.known && verdict.refundMilli !== null) answers.set(verdict.key, { refundMilli: verdict.refundMilli, askedAt: verdict.askedAt });
  if (look.rival) {
    let refundMilli: number | null;
    try { refundMilli = refundOf(await gateway.state(look.rival.mine.store, look.rival.mine.storeRef, look.rival.environment)); } catch { throw new CommandError("STORE_UNAVAILABLE"); }
    if (refundMilli !== null) answers.set(look.rival.key, { refundMilli, askedAt: verdict.askedAt });
  }
  if (look.disagree || answers.size > 0) await settle(db, uid, clock, answers, null);
}

const NO_CITIES: PackPlan = { opened: [], credited: [], goldReturned: [], creditMinor: 0 };
const goldCities = (cities: CityState) => new Set(cities.goldCityIds ?? []);
const paidLess = (cities: CityState): PaidLess => new Map((cities.adCities ?? []).map(c => [c.cityId, c.paidMinor]));

/** claimStorePurchase (§4). The client sends only the store's evidence. The same purchase is processed once whatever key,
 * device or company it comes from; it may be sent again after a break (COMMAND_CONTRACT "Mağaza satın alması istisnası"). */
export async function claimStorePurchaseCommand(db: Firestore, auth: Auth, data: unknown, gateway: StoreGateway = storeGateway(db), clock: ServerClock = serverClock) {
  assertRuntimeEnvironment();
  let uid: string;
  try { uid = requireUid(auth); } catch { throw new CommandError("UNAUTHENTICATED"); }
  const { store: storeName, evidence } = validateClaimPayload(parseCommandRequest(data).payload);
  const verdict = await askStore(gateway, storeName, evidence, clockTime(clock));
  if ("key" in verdict) await settleBeforeClaim(db, uid, gateway, clock, verdict);
  const attempts = new WeakMap<Transaction, { state: CompanyState; cities: CityState | null; holdings: Holdings }>();
  return executeCommand(db, auth, data, {
    name: "claimStorePurchase",
    validate: validateClaimPayload,
    async resolveCompany(tx) {
      const state = await readFoundation(tx, db, uid);
      if (!state.economy) invalid();
      attempts.set(tx, { state, cities: await readCityState(tx, state), holdings: await readHoldings(tx, state) });
      return state.companyId;
    },
    async apply(tx) {
      if ("error" in verdict) throw new CommandError(verdict.error);
      const { key, product, purchase, refundMilli, askedAt } = verdict, { pack } = product, { state, cities, holdings } = attempts.get(tx)!;
      if (refundMilli === null) throw new CommandError("STORE_PURCHASE_PENDING");
      const [mineDoc, storedDoc] = await tx.getAll(companyPurchaseRef(state.companyRef, key), purchaseRef(db, key));
      const known = storedDoc!.exists ? withAnswer(validatePurchase(storedDoc!.data()), { refundMilli, askedAt }) : null;
      if ((known?.refundMilli ?? refundMilli) === FULL_REFUND) throw new CommandError("STORE_PURCHASE_REFUNDED");
      if (!cities) throw new CommandError("HEADQUARTERS_REQUIRED");
      const entry = pack ? holdings.store?.packs[pack.packId] : undefined, active = holdings.packs.some(p => p.def === pack);
      if (mineDoc!.exists) {
        const mine = validateCompanyPurchase(key, mineDoc!.data());
        // The pack and its purchase disagree only while another request is settling them.
        if (!known || (pack && !active)) throw new CommandError("RETRY_LATER");
        return claimResult("already_applied", product, mine, active && entry!.purchaseKey === key ? entry!.openedCityIds : [], state.economy!, holdings.gold.balance, openCityIds(cities).size);
      }
      if (active) throw new CommandError("STORE_PACK_ALREADY_OWNED");
      if (entry && entry.closedAt === null) throw new CommandError("RETRY_LATER");
      if (known && known.productId !== product.productId) invalid();
      if (known && !pack) throw new CommandError("STORE_PURCHASE_USED");
      if (known && known.restoreCount >= RULES.maxRestores) throw new CommandError("STORE_RESTORE_LIMIT");
      const before: StoreDoc = holdings.store ?? { packs: {}, purchasedMinor: 0, debtKeys: [], refunds: [], entries: 0, refundCheckedAt: Timestamp.fromMillis(clockTime(clock)) };
      const keys = [...new Set([...before.debtKeys, ...before.refunds.map(n => n.purchaseKey)])];
      const old = new Map((await readPurchaseRecords(tx, db, keys)).map((record, i) => [keys[i]!, record]));

      // LGC and Altın once per purchase: a restored pack brings neither. A part refunded before we heard of the purchase is
      // taken at once, then the debts of earlier refunds, each from its own unit (§7).
      const plan = pack ? planPack(pack, openCityIds(cities), goldCities(cities), paidLess(cities)) : NO_CITIES;
      const gross = known ? { lgc: 0, gold: 0 } : { lgc: pack ? safe(pack.baseMinor + plan.creditMinor) : 0, gold: safe(product.gold * purchase.quantity) };
      const early = { lgc: refundedPart(gross.lgc, refundMilli), gold: refundedPart(gross.gold, refundMilli) };
      const debts = before.debtKeys.map(debt => ({ key: debt, owed: owedOf(old.get(debt)!) }));
      const lgcCut = planDeduction(gross.lgc - early.lgc, debts.map(d => ({ key: d.key, owed: d.owed.lgc })));
      const goldCut = planDeduction(gross.gold - early.gold, debts.map(d => ({ key: d.key, owed: d.owed.gold })));

      // Write phase: no further reads.
      const now = clockTime(clock), at = Timestamp.fromMillis(now), money = lgcBook(tx, state, before), wallet = planGoldMutation(tx, state, holdings.gold);
      for (const cityId of plan.goldReturned) wallet.returnCity(cityId);
      if (!known) {
        if (pack) { money.add("store_pack", pack.baseMinor); money.add("store_pack_city", plan.creditMinor); }
        money.add("store_pack_refund", -early.lgc); money.add("store_pack_deduction", -lgcCut.deduction);
        wallet.income(pack ? "gold_pack" : "gold_purchase", gross.gold);
        wallet.refund(early.gold); wallet.deduct(goldCut.deduction);
      }
      const owes = new Set<string>();
      for (const { key: debt } of debts) {
        const amount = (cut: typeof lgcCut) => cut.settled.find(s => s.key === debt)?.amount ?? 0, lgc = amount(lgcCut), gold = amount(goldCut), record = old.get(debt)!;
        const paid = { ...record, lgcReturnedMinor: record.lgcReturnedMinor + lgc, goldReturned: record.goldReturned + gold }, left = owedOf(paid);
        if (lgc || gold) tx.set(purchaseRef(db, debt), recordDoc(paid, now));
        if (left.lgc + left.gold > 0) owes.add(debt);
      }
      if (known) tx.set(purchaseRef(db, key), recordDoc({ ...known, restoreCount: known.restoreCount + 1 }, now));
      else tx.create(purchaseRef(db, key), recordDoc({ productId: product.productId, store: storeName, environment: purchase.environment, quantity: purchase.quantity, refundMilli,
        lgcMinor: gross.lgc, lgcReturnedMinor: early.lgc, goldAmount: gross.gold, goldReturned: early.gold, restoreCount: 0, createdAt: at, refundChangedAt: null }, now));
      const mine: CompanyPurchase = { productId: product.productId, store: storeName, storeRef: purchase.transactionId, granted: !known, creditedCityIds: known ? [] : plan.credited,
        goldReturnedCityIds: plan.goldReturned, grantMinor: lgcCut.net, deductionMinor: lgcCut.deduction, grantGold: goldCut.net, deductionGold: goldCut.deduction, addedAt: at };
      tx.create(companyPurchaseRef(state.companyRef, key), companyPurchaseDoc(mine));
      tx.set(storeRef(state.companyRef), storeDoc({ ...before, purchasedMinor: money.purchasedMinor, entries: money.entries, debtKeys: before.debtKeys.filter(debt => owes.has(debt)),
        packs: pack ? { ...before.packs, [pack.packId]: { purchaseKey: key, openedCityIds: plan.opened, grantedAt: at, closedAt: null } } : before.packs,
        // Bought again: the earlier refund of this pack is told no longer once nothing of it is owed.
        refunds: before.refunds.filter(n => !pack || owes.has(n.purchaseKey) || old.get(n.purchaseKey)!.productId !== product.productId) }, now));
      wallet.apply();
      const open = openCityIds({ ...cities, packCityIds: [...(cities.packCityIds ?? []), ...plan.opened] });
      return claimResult(known ? "restored" : "granted", product, mine, plan.opened, { ...state.economy!, balance: money.balance }, wallet.state.balance, open.size);
    },
  });
}

function claimResult(outcome: "granted" | "restored" | "already_applied", product: Product, mine: CompanyPurchase, openedCityIds: string[],
  economy: NonNullable<CompanyState["economy"]>, goldBalance: number, openCityCount: number) {
  const goldReturn = mine.goldReturnedCityIds.length * RULES.cityGoldPrice;
  return { outcome, productId: product.productId, packId: product.pack?.packId ?? null, badgeId: product.pack?.badgeId ?? null, grantedAt: iso(mine.addedAt), openedCityIds,
    creditedCityIds: mine.creditedCityIds, goldReturnedCityIds: mine.goldReturnedCityIds, lgc: String(mine.grantMinor), deductionLgc: String(mine.deductionMinor),
    balance: String(economy.balance), currency: economy.config.currency, scale: economy.config.scale, gold: mine.grantGold, deductionGold: mine.deductionGold,
    goldReturn, totalGold: mine.grantGold + goldReturn, goldBalance, openCityCount };
}

/** getMyStore (§3). Settles a due refund first, then reads. Every number the player sees before paying is made here. */
export async function readMyStore(db: Firestore, auth: Auth, data: unknown, gateway: StoreGateway = storeGateway(db), clock: ServerClock = serverClock) {
  assertRuntimeEnvironment();
  const uid = requireUid(auth); validateIdentityRequest(data);
  try {
    await syncStore(db, auth, gateway, clock);
    const result = await db.runTransaction(async tx => {
      const state = await readFoundation(tx, db, uid);
      if (!state.economy) return { hasCompany: !!state.companyData, economyReady: false };
      const cities = await readCityState(tx, state), { store, gold, packs } = await readHoldings(tx, state), { currency, scale } = state.economy.config;
      const debtKeys = store?.debtKeys ?? [], notices = store?.refunds ?? [];
      const keys = [...new Set([...debtKeys, ...notices.map(n => n.purchaseKey)])], records = new Map((await readPurchaseRecords(tx, db, keys)).map((r, i) => [keys[i]!, r]));
      const mineKeys = [...new Set([...notices.map(n => n.purchaseKey), ...packs.map(p => p.entry.purchaseKey)])];
      const mineDocs = mineKeys.length ? await tx.getAll(...mineKeys.map(key => companyPurchaseRef(state.companyRef, key))) : [];
      const mine = new Map(mineDocs.map((doc, i) => [mineKeys[i]!, validateCompanyPurchase(mineKeys[i]!, doc.data())]));

      const debts = debtKeys.map(key => ({ key, owed: owedOf(records.get(key)!) }));
      const cutLgc = (gross: number) => planDeduction(gross, debts.map(d => ({ key: d.key, owed: d.owed.lgc })));
      const cutGold = (gross: number) => planDeduction(gross, debts.map(d => ({ key: d.key, owed: d.owed.gold })));
      const open = openCityIds(cities), lockedCityCount = cityTermsTable(trRoadNetwork()).size - open.size;
      // §3: Altın that nothing is left to open with is not sold. This closes the button only, never a purchase already paid for.
      const goldStatus = lockedCityCount === 0 ? "nothing_to_open" : gold.balance >= lockedCityCount * RULES.cityGoldPrice ? "gold_covers_all" : "available";
      return { hasCompany: true, economyReady: true, rulesVersion: RULES.version, accountToken: accountTokenFor(state.companyId), headquartersRequired: !cities,
        currency, scale, goldBalance: gold.balance, cityGoldPrice: RULES.cityGoldPrice, lockedCityCount,
        packs: RULES.packs.map(def => {
          const card = { packId: def.packId, productId: def.productId, featured: def.featured, badgeId: def.badgeId, cityIds: [...def.cityIds] };
          const held = packs.find(p => p.def === def);
          if (held) {
            const { purchaseKey: key, grantedAt, openedCityIds } = held.entry, has = mine.get(key)!;
            if (has.productId !== def.productId) invalid();
            return { ...card, status: "owned", owned: { grantedAt: iso(grantedAt), restored: !has.granted, openedCityIds, creditedCityIds: has.creditedCityIds,
              lgc: String(has.grantMinor), gold: has.grantGold } };
          }
          const status = store?.packs[def.packId] ? "refunded" : "available";
          return cities ? { ...card, status, offer: packOffer(def, planPack(def, open, goldCities(cities), paidLess(cities)), paidLess(cities), cutLgc, cutGold) } : { ...card, status };
        }),
        goldProducts: RULES.goldProducts.map(({ productId, gold: amount }) => {
          const cut = cutGold(amount);
          return { productId, gold: amount, deductionGold: cut.deduction, totalGold: cut.net, status: goldStatus };
        }),
        refunds: notices.map(({ purchaseKey: key, closedCityIds, at }) => {
          const record = records.get(key)!, owed = owedOf(record), here = mine.get(key)!.granted;
          return { productId: record.productId, refundedAt: iso(at), full: record.refundMilli === FULL_REFUND, takenLgc: String(here ? record.lgcReturnedMinor : 0),
            owedLgc: String(here ? owed.lgc : 0), takenGold: here ? record.goldReturned : 0, owedGold: here ? owed.gold : 0, closedCityIds };
        }) };
    }, { readOnly: true });
    return { protocolVersion: 1, serverTime: new Date(clockTime(clock)).toISOString(), result };
  } catch (error) {
    if (error instanceof CommandError) throw error;
    throw unexpectedReadError(error, "getMyStore");
  }
}

type Cut = (gross: number) => ReturnType<typeof planDeduction>;
function packOffer(def: PackDef, plan: PackPlan, less: PaidLess, cutLgc: Cut, cutGold: Cut) {
  const lgc = cutLgc(safe(def.baseMinor + plan.creditMinor)), gold = cutGold(def.gold), goldReturn = plan.goldReturned.length * RULES.cityGoldPrice;
  return {
    cities: def.cityIds.map(cityId => plan.goldReturned.includes(cityId) ? { cityId, outcome: "gold_return", credit: null, goldReturn: RULES.cityGoldPrice }
      : plan.credited.includes(cityId) ? { cityId, outcome: "credit", credit: String(cityCredit(cityId, less)), goldReturn: null }
      : { cityId, outcome: "open", credit: null, goldReturn: null }),
    openCityCount: plan.opened.length - plan.goldReturned.length, baseLgc: String(def.baseMinor), cityCreditLgc: String(plan.creditMinor),
    deductionLgc: String(lgc.deduction), totalLgc: String(lgc.net), gold: def.gold, goldReturn, deductionGold: gold.deduction, totalGold: gold.net + goldReturn,
  };
}
