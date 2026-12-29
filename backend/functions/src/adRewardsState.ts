// AD_REWARD_CONTRACT §8: the numbers and what a company holds of them, and how they are read and spent. Used by the city state, the
// score and the account's deletion, so it depends on none of them.
import { DocumentReference, Firestore, Timestamp, Transaction } from "firebase-admin/firestore";
import { CommandError } from "./commands";
import { CompanyState } from "./logisticsContext";
import { AD_PLACEMENTS, AD_REWARD_RULES_V1, AdPlacement, AdSession, AdState, validateAdSession, validateAdState } from "./adRewardsModel";

const RULES = AD_REWARD_RULES_V1;
export function adStateRef(company: DocumentReference) {
  return company.collection("state").doc("adRewards");
}
export function adRewardRef(db: Firestore, adRewardId: string) {
  return db.collection("v2AdRewards").doc(adRewardId);
}

export async function readAdState(tx: Transaction, state: Pick<CompanyState, "companyRef" | "companyId">): Promise<AdState> {
  const doc = await tx.get(adStateRef(state.companyRef));
  return validateAdState(doc.exists ? doc.data() : undefined, state.companyId);
}

/** The company's waiting number, or null when it is unknown, another company's or past its time. */
export async function readAdSession(tx: Transaction, state: CompanyState, adRewardId: string | null, nowMs: number): Promise<AdSession | null> {
  if (adRewardId === null) return null;
  const doc = await tx.get(adRewardRef(state.companyRef.firestore, adRewardId));
  if (!doc.exists) return null;
  const { companyId, ...session } = validateAdSession(doc.data());
  return companyId === state.companyId && session.expiresAt.toMillis() > nowMs ? session : null;
}

export function writeAdSession(tx: Transaction, state: CompanyState, adRewardId: string, session: AdSession): void {
  tx.set(adRewardRef(state.companyRef.firestore, adRewardId), { schemaVersion: 1, rulesVersion: RULES.version, companyId: state.companyId, ...session });
}
export function writeAdState(tx: Transaction, state: CompanyState, ads: AdState, nowMs: number): void {
  tx.set(adStateRef(state.companyRef), { schemaVersion: 1, companyId: state.companyId, rulesVersion: RULES.version, ...ads, updatedAt: Timestamp.fromMillis(nowMs) });
}

/** A watched number for one of these places, ready to be spent. `spend` is write phase only: the day's right goes, the number with it. */
export async function readWatchedAd(tx: Transaction, state: CompanyState, adRewardId: string, places: readonly AdPlacement[], nowMs: number) {
  const ads = await readAdState(tx, state), session = await readAdSession(tx, state, adRewardId, nowMs);
  if (!session || ads.places[session.placement].adRewardId !== adRewardId) throw new CommandError("AD_REWARD_NOT_FOUND");
  if (!places.includes(session.placement)) throw new CommandError(places.includes("city_half_price") ? "AD_REWARD_NOT_FOUND" : "AD_REWARD_NOT_AVAILABLE");
  if (session.status !== "watched") throw new CommandError("AD_REWARD_PENDING");
  return { session, spend(earnedMinor: number) {
    tx.delete(adRewardRef(state.companyRef.firestore, adRewardId));
    writeAdState(tx, state, { earnedMinor: ads.earnedMinor + earnedMinor,
      places: { ...ads.places, [session.placement]: { adRewardId: null, lastDayKey: session.dayKey } } }, nowMs);
  } };
}

/** COMPANY_SCORE_CONTRACT §1.4: LGC that came from ads; money, never points. */
export async function adLgcMinor(tx: Transaction, state: CompanyState): Promise<number> {
  return (await readAdState(tx, state)).earnedMinor;
}

/** ACCOUNT_CONTRACT: the numbers a company still holds, for its deletion. Never throws on a broken document. */
export function adRewardIdsOf(data: unknown): string[] {
  const places = (data as { places?: Record<string, { adRewardId?: unknown }> } | undefined)?.places;
  return AD_PLACEMENTS.map(p => places?.[p]?.adRewardId).filter((id): id is string => typeof id === "string" && /^[a-f0-9]{32}$/.test(id));
}
