import { createHash } from "node:crypto";
import { DocumentReference, FieldValue, Firestore, Transaction } from "firebase-admin/firestore";
import { unexpectedReadError } from "./commands";
import { clockTime, ServerClock, serverClock } from "./contractModel";
import { exact, invalid, safe } from "./economyModel";
import { ROAD_MOMENT_POLICY, ROAD_MOMENT_RULES, RoadMomentType } from "./roadMomentsModel";

/** ROAD_MOMENTS_CONTRACT §5a: how many answers of each kind all players gave, and their shares once there are enough.
 * Only counts are kept: no player, company or delivery. */
export const CROWD_RULES = Object.freeze({ shards: 5, minAnswers: 50, cacheMs: 600000 });
export type CrowdShare = { choiceId: string; pct: number };
type Counts = Readonly<Record<string, number>>;

const choiceIds = (type: RoadMomentType): string[] => ROAD_MOMENT_RULES.types.find(t => t.type === type)!.choices.map(c => c.choiceId);
function shardRef(db: Firestore, type: RoadMomentType, shard: number): DocumentReference {
  return db.collection("v2RoadMomentCrowd").doc(`${ROAD_MOMENT_POLICY}_${type}_${shard}`);
}

/** In the answer's own transaction, so an answer counts once or not at all. An increment without a read: answers of different
 * players wait for each other only at the commit, and seldom, as the delivery picks one of a few documents. */
export function countAnswer(tx: Transaction, db: Firestore, type: RoadMomentType, deliveryId: string, choiceId: string): void {
  const shard = createHash("sha256").update(`crowd|${deliveryId}`).digest()[0]! % CROWD_RULES.shards;
  tx.set(shardRef(db, type, shard), { schemaVersion: 1, policy: ROAD_MOMENT_POLICY, type, counts: { [choiceId]: FieldValue.increment(1) } }, { merge: true });
}

/** Whole percents that add up to 100, in the rules' order; null below minAnswers. An answer somebody gave never reads 0. */
export function crowdShares(type: RoadMomentType, counts: Counts): CrowdShare[] | null {
  const ids = choiceIds(type), total = ids.reduce((sum, id) => sum + (counts[id] ?? 0), 0);
  if (ids.length !== 2 || total < CROWD_RULES.minAnswers) return null;
  const first = counts[ids[0]!] ?? 0, exactPct = Math.round(first * 100 / total);
  const pct = first === 0 ? 0 : first === total ? 100 : Math.min(99, Math.max(1, exactPct));
  return [{ choiceId: ids[0]!, pct }, { choiceId: ids[1]!, pct: 100 - pct }];
}

/** Per database (tests use several) and kind; an instance reads the few documents of a kind once in cacheMs. */
const known = new WeakMap<Firestore, Map<RoadMomentType, { atMs: number; counts: Counts }>>();
async function countsOf(db: Firestore, type: RoadMomentType, now: number): Promise<{ atMs: number; counts: Counts }> {
  let kinds = known.get(db); if (!kinds) { kinds = new Map(); known.set(db, kinds); }
  const cached = kinds.get(type);
  if (cached && now >= cached.atMs && now - cached.atMs < CROWD_RULES.cacheMs) return cached;
  const docs = await Promise.all(Array.from({ length: CROWD_RULES.shards }, (_, i) => shardRef(db, type, i).get()));
  const ids = choiceIds(type), counts: Record<string, number> = Object.fromEntries(ids.map(id => [id, 0]));
  for (const doc of docs) {
    const raw = doc.data(); if (raw === undefined) continue;
    exact(raw, "schemaVersion,policy,type,counts");
    if (raw.schemaVersion !== 1 || raw.policy !== ROAD_MOMENT_POLICY || raw.type !== type || typeof raw.counts !== "object" || raw.counts === null) invalid();
    for (const [id, n] of Object.entries(raw.counts)) { if (!ids.includes(id)) invalid(); counts[id] = safe(counts[id]! + safe(n)); }
  }
  const fresh = { atMs: now, counts }; kinds.set(type, fresh); return fresh;
}

/** What the player sees after an answer. The answer stands already, so nothing here may fail it: no shares then. */
export async function crowdAfter(db: Firestore, answered: { type: RoadMomentType; choiceId: string; answeredAt: string }, clock: ServerClock = serverClock): Promise<CrowdShare[] | null> {
  try {
    const { atMs, counts } = await countsOf(db, answered.type, clockTime(clock));
    // Counts read before this answer do not have it yet.
    const mine = Date.parse(answered.answeredAt) > atMs || !counts[answered.choiceId] ? { ...counts, [answered.choiceId]: (counts[answered.choiceId] ?? 0) + 1 } : counts;
    return crowdShares(answered.type, mine);
  } catch (error) { unexpectedReadError(error, "roadMomentCrowd"); return null; }
}
