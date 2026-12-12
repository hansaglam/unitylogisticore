import { createHash } from "node:crypto";
import { invalid, safe } from "./economyModel";
import { digest } from "./logisticsModel";
import type { RoadEdge, RoadNetwork } from "./roadNetworkModel";

/**
 * İ3 road events (ROUTE_CHOICE_CONTRACT §4). Nothing is stored: an event is a pure function of the network version, the edge
 * and the server-time hour bucket, so every read and command sees the same events. Client time is never an input.
 * The rules are pinned by id + sha256 in the route-choice catalog and in every offer; a rule change needs a new policy id.
 */
export const ROAD_EVENT_POLICY = "road_events_v1";
export const ROAD_EVENT_RULES = {
  policy: ROAD_EVENT_POLICY, bucketMs: 3600000, rollScale: 10000, utcOffsetMinutes: 180, winterMonths: [12, 1, 2, 3],
  types: [
    { type: "pass_closure", mountainPassOnly: true, winterOnly: true, chanceBps: 300, durationMinutes: [60, 150], extraMinutes: [180, 240] },
    { type: "snow", mountainPassOnly: true, winterOnly: true, chanceBps: 1200, durationMinutes: [120, 240], extraMinutes: [60, 120] },
    { type: "accident", mountainPassOnly: false, winterOnly: false, chanceBps: 40, durationMinutes: [20, 45], extraMinutes: [20, 45] },
    { type: "road_works", mountainPassOnly: false, winterOnly: false, chanceBps: 150, durationMinutes: [90, 180], extraMinutes: [30, 60] },
  ],
} as const;
export type RoadEventType = typeof ROAD_EVENT_RULES.types[number]["type"];
export type RoadEvent = { eventId: string; edgeId: string; type: RoadEventType; extraMinutes: number; startsAt: number; endsAt: number };

let policyHash: string | undefined;
export function roadEventPolicyHash(): string {
  policyHash ??= digest(ROAD_EVENT_RULES);
  return policyHash;
}
/** Pinned policy (id + hash) must be the code's: drift fails closed, it never recomputes silently. */
export function requireRoadEventPolicy(policy: unknown, hash: unknown) {
  if (policy !== ROAD_EVENT_POLICY || hash !== roadEventPolicyHash()) invalid();
}

const R = ROAD_EVENT_RULES;
const MAX_DURATION_MINUTES = Math.max(...R.types.map(t => t.durationMinutes[1]));
/** Buckets before the current one whose events can still be running: start ≤ bucket + 59 min, end ≤ start + max duration. */
const LOOKBACK_BUCKETS = Math.floor((59 + MAX_DURATION_MINUTES) * 60000 / R.bucketMs);

/** Türkiye time (UTC+3, no DST since 2016) month of the bucket start. */
export function isWinter(timeMs: number): boolean {
  const month = new Date(safe(timeMs) + R.utcOffsetMinutes * 60000).getUTCMonth() + 1;
  return (R.winterMonths as readonly number[]).includes(month);
}
function word(h: Buffer, i: number): number { return h.readUInt32BE(i * 4); }
function between(range: readonly [number, number], value: number): number { return range[0] + value % (range[1] - range[0] + 1); }

/** The (at most one) event an edge rolls in one hour bucket. */
export function eventInBucket(networkVersion: string, edge: Pick<RoadEdge, "id" | "mountainPass">, bucket: number): RoadEvent | null {
  safe(bucket);
  const winter = isWinter(bucket * R.bucketMs);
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
export function activeEventAt(networkVersion: string, edge: Pick<RoadEdge, "id" | "mountainPass">, timeMs: number): RoadEvent | null {
  const bucket = Math.floor(safe(timeMs) / R.bucketMs);
  let best: RoadEvent | null = null;
  for (let b = Math.max(0, bucket - LOOKBACK_BUCKETS); b <= bucket; b++) {
    const event = eventInBucket(networkVersion, edge, b);
    if (!event || event.startsAt > timeMs || timeMs >= event.endsAt) continue;
    if (!best || event.extraMinutes > best.extraMinutes || (event.extraMinutes === best.extraMinutes &&
        (event.startsAt < best.startsAt || (event.startsAt === best.startsAt && event.eventId < best.eventId)))) best = event;
  }
  return best;
}

/** World summary: one active event per edge, in edge id order. */
export function activeEvents(network: RoadNetwork, timeMs: number): RoadEvent[] {
  return [...network.edges].sort((a, b) => a.id < b.id ? -1 : a.id > b.id ? 1 : 0)
    .flatMap(edge => { const e = activeEventAt(network.version, edge, timeMs); return e ? [e] : []; });
}

export function roadEventDto(e: RoadEvent) {
  return { eventId: e.eventId, edgeId: e.edgeId, type: e.type, extraMinutes: e.extraMinutes,
    startsAt: new Date(e.startsAt).toISOString(), endsAt: new Date(e.endsAt).toISOString() };
}
