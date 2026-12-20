import { createHash } from "node:crypto";
import { invalid, safe } from "./economyModel";
import { digest } from "./logisticsModel";
import type { RoadEdge, RoadNetwork } from "./roadNetworkModel";
import { placeKeyForEdge } from "./roadPlaceNames";

/**
 * İ3 road events (ROUTE_CHOICE_CONTRACT §4). Nothing is stored: an event is a pure function of the network version, the edge
 * and the server-time hour bucket, so every read and command sees the same events. Client time is never an input.
 * The rules are pinned by id + sha256 in the route-choice catalog and in every offer; a rule change needs a new policy id.
 */
export const ROAD_EVENT_POLICY_V1 = "road_events_v1";
/** İ6: milder winter (snow, pass closures) and fewer road works; new route-choice catalogs (lc_dev_contract_v4) pin it. */
export const ROAD_EVENT_POLICY_V2 = "road_events_v2";
/** The policy of new world summaries (getMyRoadEvents). Contracts and deliveries always use the policy they pinned. */
export const ROAD_EVENT_POLICY = ROAD_EVENT_POLICY_V2;
export const ROAD_EVENT_RULES_V1 = {
  policy: ROAD_EVENT_POLICY_V1, bucketMs: 3600000, rollScale: 10000, utcOffsetMinutes: 180, winterMonths: [12, 1, 2, 3],
  types: [
    { type: "pass_closure", mountainPassOnly: true, winterOnly: true, chanceBps: 300, durationMinutes: [60, 150], extraMinutes: [180, 240] },
    { type: "snow", mountainPassOnly: true, winterOnly: true, chanceBps: 1200, durationMinutes: [120, 240], extraMinutes: [60, 120] },
    { type: "accident", mountainPassOnly: false, winterOnly: false, chanceBps: 40, durationMinutes: [20, 45], extraMinutes: [20, 45] },
    { type: "road_works", mountainPassOnly: false, winterOnly: false, chanceBps: 150, durationMinutes: [90, 180], extraMinutes: [30, 60] },
  ],
} as const;
export const ROAD_EVENT_RULES_V2 = {
  policy: ROAD_EVENT_POLICY_V2, bucketMs: 3600000, rollScale: 10000, utcOffsetMinutes: 180, winterMonths: [12, 1, 2, 3],
  types: [
    { type: "pass_closure", mountainPassOnly: true, winterOnly: true, chanceBps: 200, durationMinutes: [60, 150], extraMinutes: [120, 180] },
    { type: "snow", mountainPassOnly: true, winterOnly: true, chanceBps: 800, durationMinutes: [120, 240], extraMinutes: [45, 90] },
    { type: "accident", mountainPassOnly: false, winterOnly: false, chanceBps: 40, durationMinutes: [20, 45], extraMinutes: [20, 45] },
    { type: "road_works", mountainPassOnly: false, winterOnly: false, chanceBps: 120, durationMinutes: [90, 180], extraMinutes: [30, 60] },
  ],
} as const;
/** Kept for callers of İ3: the v1 rule set. */
export const ROAD_EVENT_RULES = ROAD_EVENT_RULES_V1;
type Rules = typeof ROAD_EVENT_RULES_V1 | typeof ROAD_EVENT_RULES_V2;
export type RoadEventPolicy = Rules["policy"];
const RULES: Record<string, Rules> = { [ROAD_EVENT_POLICY_V1]: ROAD_EVENT_RULES_V1, [ROAD_EVENT_POLICY_V2]: ROAD_EVENT_RULES_V2 };
export type RoadEventType = Rules["types"][number]["type"];
export type RoadEvent = { eventId: string; edgeId: string; type: RoadEventType; extraMinutes: number; startsAt: number; endsAt: number };

const hashes = new Map<string, string>();
function rulesOf(policy: string): Rules {
  const rules = RULES[policy];
  if (!rules) invalid();
  return rules;
}
export function roadEventPolicyHash(policy: string = ROAD_EVENT_POLICY_V1): string {
  let hash = hashes.get(policy);
  if (!hash) { hash = digest(rulesOf(policy)); hashes.set(policy, hash); }
  return hash;
}
/** Pinned policy (id + hash) must be one of the code's: drift fails closed, it never recomputes silently. */
export function requireRoadEventPolicy(policy: unknown, hash: unknown): RoadEventPolicy {
  if (typeof policy !== "string" || !Object.hasOwn(RULES, policy) || hash !== roadEventPolicyHash(policy)) invalid();
  return policy as RoadEventPolicy;
}

/** Buckets before the current one whose events can still be running: start ≤ bucket + 59 min, end ≤ start + max duration. */
function lookbackBuckets(R: Rules): number {
  return Math.floor((59 + Math.max(...R.types.map(t => t.durationMinutes[1]))) * 60000 / R.bucketMs);
}

/** Türkiye time (UTC+3, no DST since 2016) month of the bucket start. */
export function isWinter(timeMs: number, policy: string = ROAD_EVENT_POLICY_V1): boolean {
  const R = rulesOf(policy);
  const month = new Date(safe(timeMs) + R.utcOffsetMinutes * 60000).getUTCMonth() + 1;
  return (R.winterMonths as readonly number[]).includes(month);
}
function word(h: Buffer, i: number): number { return h.readUInt32BE(i * 4); }
function between(range: readonly [number, number], value: number): number { return range[0] + value % (range[1] - range[0] + 1); }

/** The (at most one) event an edge rolls in one hour bucket. */
export function eventInBucket(networkVersion: string, edge: Pick<RoadEdge, "id" | "mountainPass">, bucket: number,
  policy: string = ROAD_EVENT_POLICY_V1): RoadEvent | null {
  safe(bucket);
  const R = rulesOf(policy);
  const winter = isWinter(bucket * R.bucketMs, policy);
  const h = createHash("sha256").update(`${R.policy}|${networkVersion}|${edge.id}|${bucket}`).digest();
  const roll = word(h, 0) % R.rollScale;
  let threshold = 0;
  for (const t of R.types) {
    if ((t.mountainPassOnly && !edge.mountainPass) || (t.winterOnly && !winter)) continue;
    threshold += t.chanceBps;
    if (roll >= threshold) continue;
    const startsAt = bucket * R.bucketMs + (word(h, 1) % 60) * 60000;
    return { eventId: `ev-${bucket}-${edge.id}`, edgeId: edge.id, type: t.type, extraMinutes: between(t.extraMinutes, word(h, 3)),
      startsAt, endsAt: startsAt + between(t.durationMinutes, word(h, 2)) * 60000 };
  }
  return null;
}

/** The event that counts on an edge at a time: largest extra minutes, then the earlier start, then the id. */
export function activeEventAt(networkVersion: string, edge: Pick<RoadEdge, "id" | "mountainPass">, timeMs: number,
  policy: string = ROAD_EVENT_POLICY_V1): RoadEvent | null {
  const R = rulesOf(policy);
  const bucket = Math.floor(safe(timeMs) / R.bucketMs);
  let best: RoadEvent | null = null;
  for (let b = Math.max(0, bucket - lookbackBuckets(R)); b <= bucket; b++) {
    const event = eventInBucket(networkVersion, edge, b, policy);
    if (!event || event.startsAt > timeMs || timeMs >= event.endsAt) continue;
    if (!best || event.extraMinutes > best.extraMinutes || (event.extraMinutes === best.extraMinutes &&
        (event.startsAt < best.startsAt || (event.startsAt === best.startsAt && event.eventId < best.eventId)))) best = event;
  }
  return best;
}

/** World summary: one active event per edge, in edge id order. */
export function activeEvents(network: RoadNetwork, timeMs: number, policy: string = ROAD_EVENT_POLICY_V1): RoadEvent[] {
  return [...network.edges].sort((a, b) => a.id < b.id ? -1 : a.id > b.id ? 1 : 0)
    .flatMap(edge => { const e = activeEventAt(network.version, edge, timeMs, policy); return e ? [e] : []; });
}

/** İ10: the optional place key (ROUTE_CHOICE_CONTRACT "İ10 eki") is written only for a named edge; never null. */
function placeKeyField(edgeId: string): { placeKey?: string } {
  const placeKey = placeKeyForEdge(edgeId);
  return placeKey ? { placeKey } : {};
}

export function roadEventDto(e: RoadEvent) {
  return { eventId: e.eventId, edgeId: e.edgeId, type: e.type, extraMinutes: e.extraMinutes,
    startsAt: new Date(e.startsAt).toISOString(), endsAt: new Date(e.endsAt).toISOString(), ...placeKeyField(e.edgeId) };
}

/** getMyDeliveries plan.delays[] item (ROUTE_CHOICE_CONTRACT §5; İ10 adds the optional placeKey). */
export function roadDelayDto(d: { event: RoadEvent; appliedAt: number; extraMs: number }) {
  return { eventId: d.event.eventId, edgeId: d.event.edgeId, type: d.event.type, extraMinutes: d.event.extraMinutes,
    extraMs: d.extraMs, appliedAt: new Date(d.appliedAt).toISOString(), ...placeKeyField(d.event.edgeId) };
}
