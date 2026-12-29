// AD_REWARD_CONTRACT: getMyAdRewards, beginAdReward, claimAdReward and the address the ad network calls. The phone saying "I watched
// it" is worth nothing: only the network's signed message turns a number into a reward.
import { Firestore, Timestamp, Transaction } from "firebase-admin/firestore";
import * as logger from "firebase-functions/logger";
import { AdGateway, adGateway } from "./adGateway";
import { AD_PLACEMENTS, AD_REWARD_RULES_V1, AdOffer, AdPlacement, AdSession, beginAdPayload, cityAdPrice, claimAdPayload, isAdRewardId, newAdRewardId,
  parseAdMessage, validateAdSession, verifiedAdValues } from "./adRewardsModel";
import { adRewardRef, readAdSession, readAdState, readWatchedAd, writeAdSession, writeAdState } from "./adRewardsState";
import { readCityState, unlockBlocker } from "./cities";
import { cityTermsTable } from "./cityUnlockModel";
import { CommandError, executeCommand, unexpectedReadError } from "./commands";
import { readFoundation } from "./company";
import { clockTime, ServerClock, serverClock } from "./contractModel";
import { dayWindow } from "./dailyQuestsModel";
import { operationId, planEconomyMutation } from "./economy";
import { invalid, safe } from "./economyModel";
import { assertSourceUnused } from "./facility";
import { requireUid, validateIdentityRequest } from "./identity";
import { CompanyState } from "./logisticsContext";
import { offlineSourceId } from "./offlineEarnings";
import { trRoadNetwork } from "./roadNetworkModel";
import { assertRuntimeEnvironment } from "./runtimeEnvironment";

const RULES = AD_REWARD_RULES_V1;
type Auth = { uid: string } | undefined;
type Doubled = Exclude<AdPlacement, "city_half_price">;
const DOUBLED: readonly Doubled[] = ["login_double", "offline_double"];
/** The ad's share of a reward: its own ledger row beside the reward's, once for ever. */
const SHARE: Readonly<Record<Doubled, { source: (subject: string) => string; reason: string }>> = {
  login_double: { source: dayKey => `ad_login_${dayKey}`, reason: "login_reward_ad" },
  offline_double: { source: seq => `ad_offline_${seq}`, reason: "offline_earnings_ad" },
};

/** The ledger row of a reward the player collected, or null. What is doubled is what was really paid. */
async function paidRow(tx: Transaction, state: CompanyState, source: string): Promise<{ delta: number; atMs: number } | null> {
  const row = (await tx.get(state.companyRef.collection("ledger").doc(operationId(state.companyId, source)))).data();
  if (!row) return null;
  if (row.source !== source || !(row.committedAt instanceof Timestamp)) invalid();
  return { delta: safe(row.delta), atMs: row.committedAt.toMillis() };
}

/** §4.4: what an ad would double right now, or null. Read phase only. */
async function offerOf(tx: Transaction, state: CompanyState, placement: Doubled, nowMs: number): Promise<AdOffer | null> {
  let subject: string, source: string;
  if (placement === "login_double") { subject = dayWindow(nowMs).dayKey; source = `login_reward_${subject}`; }
  else {
    const offline = (await tx.get(state.companyRef.collection("state").doc("offlineEarnings"))).data(), next = offline ? safe(offline.claimSeq) : 0;
    if (next === 0) return null;
    subject = String(next - 1); source = offlineSourceId(state.companyId, next - 1);
  }
  const paid = await paidRow(tx, state, source);
  if (!paid || paid.delta < 1 || (placement === "offline_double" && nowMs - paid.atMs >= RULES.offlineWindowMs)) return null;
  if (await paidRow(tx, state, SHARE[placement].source(subject))) return null;
  return { subject, amountMinor: placement === "offline_double" ? Math.min(paid.delta, RULES.offlineMaxMinor) : paid.delta };
}

/** getMyAdRewards (§3). */
export async function readMyAdRewards(db: Firestore, auth: Auth, data: unknown, clock: ServerClock = serverClock) {
  assertRuntimeEnvironment();
  const uid = requireUid(auth); validateIdentityRequest(data);
  try {
    const now = clockTime(clock), day = dayWindow(now);
    const result = await db.runTransaction(async tx => {
      const state = await readFoundation(tx, db, uid);
      if (!state.economy) return { hasCompany: !!state.companyData, economyReady: false };
      const ads = await readAdState(tx, state), { currency, scale } = state.economy.config, places = [];
      for (const placement of AD_PLACEMENTS) {
        const { adRewardId, lastDayKey } = ads.places[placement], session = await readAdSession(tx, state, adRewardId, now);
        const offer = placement === "city_half_price" ? null : await offerOf(tx, state, placement, now);
        places.push({ placement, remainingToday: lastDayKey === day.dayKey ? 0 : 1, priceBps: placement === "city_half_price" ? RULES.cityPriceBps : null,
          offer: offer && { amount: String(offer.amountMinor) },
          session: session && { adRewardId, status: session.status, amount: session.amountMinor === null ? null : String(session.amountMinor) } });
      }
      return { hasCompany: true, economyReady: true, rulesVersion: RULES.version, dayKey: day.dayKey, nextResetAt: new Date(day.endsAt).toISOString(), currency, scale, places };
    }, { readOnly: true });
    return { protocolVersion: 1, serverTime: new Date(now).toISOString(), result };
  } catch (error) {
    if (error instanceof CommandError) throw error;
    throw unexpectedReadError(error, "getMyAdRewards");
  }
}

/** beginAdReward (§4). Gives nothing: it only names what the ad will be worth, and refuses when it would be worth nothing. */
export function beginAdRewardCommand(db: Firestore, auth: Auth, data: unknown, clock: ServerClock = serverClock) {
  const states = new WeakMap<Transaction, CompanyState>();
  return executeCommand(db, auth, data, {
    name: "beginAdReward",
    validate: beginAdPayload,
    async resolveCompany(tx, uid) {
      const state = await readFoundation(tx, db, uid);
      if (!state.economy) invalid();
      states.set(tx, state);
      return state.companyId;
    },
    async apply(tx, _uid, { placement, cityId }) {
      const state = states.get(tx)!, now = clockTime(clock), { dayKey } = dayWindow(now), ads = await readAdState(tx, state);
      const { currency, scale } = state.economy!.config, place = ads.places[placement], waiting = await readAdSession(tx, state, place.adRewardId, now);
      const answer = (adRewardId: string, { status, amountMinor }: AdSession) =>
        ({ placement, adRewardId, status, amount: amountMinor === null ? null : String(amountMinor), currency, scale });
      if (waiting?.status === "watched") return answer(place.adRewardId!, waiting);
      if (place.lastDayKey === dayKey) throw new CommandError("AD_REWARD_LIMIT_REACHED");
      let offer: AdOffer | null = null;
      if (placement === "city_half_price") {
        const terms = cityTermsTable(trRoadNetwork()).get(cityId!);
        const blocker = unlockBlocker(cityId!, await readCityState(tx, state), state.economy!.level, state.economy!.balance, undefined, terms && !terms.start ? cityAdPrice(terms.priceMinor) : undefined);
        if (blocker) throw new CommandError(blocker);
      } else {
        offer = await offerOf(tx, state, placement, now);
        if (!offer) throw new CommandError("AD_REWARD_NOT_AVAILABLE");
      }
      // Write phase. A number still waiting for its ad is used again, so a message on its way is never lost.
      const adRewardId = waiting ? place.adRewardId! : newAdRewardId();
      const session: AdSession = { placement, dayKey, subject: offer?.subject ?? null, amountMinor: offer?.amountMinor ?? null, status: "open",
        createdAt: waiting?.createdAt ?? Timestamp.fromMillis(now), watchedAt: null, expiresAt: Timestamp.fromMillis(now + RULES.keepMs) };
      writeAdSession(tx, state, adRewardId, session);
      if (!waiting) writeAdState(tx, state, { ...ads, places: { ...ads.places, [placement]: { ...place, adRewardId } } }, now);
      return answer(adRewardId, session);
    },
  });
}

/** claimAdReward (§5): the ad's share of a reward that was already collected. Financial: never retried by the client. */
export function claimAdRewardCommand(db: Firestore, auth: Auth, data: unknown, clock: ServerClock = serverClock) {
  const states = new WeakMap<Transaction, CompanyState>();
  return executeCommand(db, auth, data, {
    name: "claimAdReward",
    validate: claimAdPayload,
    async resolveCompany(tx, uid) {
      const state = await readFoundation(tx, db, uid);
      if (!state.economy) invalid();
      states.set(tx, state);
      return state.companyId;
    },
    async apply(tx, _uid, { adRewardId }) {
      const state = states.get(tx)!, { session, spend } = await readWatchedAd(tx, state, adRewardId, DOUBLED, clockTime(clock));
      const { source, reason } = SHARE[session.placement as Doubled], amount = session.amountMinor!, from = source(session.subject!);
      await assertSourceUnused(tx, state, from);
      const plan = planEconomyMutation(tx, state, state.economy!.config, from, amount, 0, reason);
      // Write phase.
      spend(amount);
      const paid = plan.apply();
      return { placement: session.placement, amount: String(amount), balance: paid.balance, currency: paid.currency, scale: paid.scale, operationId: paid.operationId };
    },
  });
}

/** Fixed words only: never the query, a number, a unit or a signature. */
function ignored(reason: "foreign_unit" | "not_our_number" | "not_waiting"): 200 {
  logger.info("ad_message_ignored", { event: "ad_message_ignored", reason });
  return 200;
}
function refused(reason: "form" | "signature" | "keys" | "database", status: 400 | 403 | 503): number {
  logger.warn("ad_message_refused", { event: "ad_message_refused", reason });
  return status;
}

/** §7: the ad network's message. Returns the HTTP status and nothing else; the signature is proven before the database is touched. */
export async function receiveAdMessage(db: Firestore, method: string, query: string, gateway: AdGateway = adGateway(db), clock: ServerClock = serverClock): Promise<number> {
  assertRuntimeEnvironment();
  if (method !== "GET") return 405;
  const message = parseAdMessage(query);
  if (!message) return refused("form", 400);
  let key: string | null;
  try { key = await gateway.key(message.keyId); } catch { return refused("keys", 503); }
  const values = key === null ? null : verifiedAdValues(message, key);
  if (!values) return refused("signature", 403);
  // Every developer's ads carry Google's signature; only our own units may reward our players.
  if (!gateway.units.includes(values.get("ad_unit") ?? "")) return ignored("foreign_unit");
  const adRewardId = values.get("custom_data");
  if (!isAdRewardId(adRewardId)) return ignored("not_our_number");
  try {
    return await db.runTransaction(async tx => {
      const ref = adRewardRef(db, adRewardId), doc = await tx.get(ref), now = clockTime(clock);
      const session = doc.exists ? validateAdSession(doc.data()) : null;
      if (session?.status !== "open" || session.expiresAt.toMillis() <= now) return ignored("not_waiting");
      tx.update(ref, { status: "watched", watchedAt: Timestamp.fromMillis(now), expiresAt: Timestamp.fromMillis(now + RULES.keepMs) });
      return 200;
    });
  } catch { return refused("database", 503); }
}
