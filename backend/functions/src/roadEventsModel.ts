import { createHash } from "node:crypto";
import { invalid, safe } from "./economyModel";
import { digest } from "./logisticsModel";
import type { RoadEdge, RoadNetwork } from "./roadNetworkModel";
import { placeKeyForEdge } from "./roadPlaceNames";
import { frontOver } from "./roadWeatherModel";

/**
 * İ3 road events (ROUTE_CHOICE_CONTRACT §4). Nothing is stored: an event is a pure function of the network version, the edge
 * and the server-time hour bucket, so every read and command sees the same events. Client time is never an input.
 * The rules are pinned by id + sha256 in the route-choice catalog and in every offer; a rule change needs a new policy id.
 */
export const ROAD_EVENT_POLICY_V1 = "road_events_v1";
/** İ6: milder winter (snow, pass closures) and fewer road works; new route-choice catalogs (lc_dev_contract_v4) pin it. */
export const ROAD_EVENT_POLICY_V2 = "road_events_v2";
/** İ10: road_events_v2 plus clear_road, a good surprise on motorway edges (ROUTE_CHOICE_CONTRACT "İ10 eki"); lc_dev_contract_v9 pins it. */
export const ROAD_EVENT_POLICY_V3 = "road_events_v3";
/** 25 Dec: ten kinds of events (ROUTE_CHOICE_CONTRACT "Olay çeşitleri eki"): fog, storm, flock, traffic and wedding_convoy beside v3's; road
 * works and accidents rarer, so roads are not slower than under v3. lc_dev_contract_v11 pins it. */
export const ROAD_EVENT_POLICY_V4 = "road_events_v4";
/** 26 Dec: v4's ten kinds in a world that makes sense (ROUTE_CHOICE_CONTRACT "Mantıklı dünya eki"): chances follow the Turkish hour and
 * day, snow, fog and storm cover an area, a road does not get the same kind again within noRepeatBuckets. lc_dev_contract_v12 pins it. */
export const ROAD_EVENT_POLICY_V5 = "road_events_v5";
/** The policy of new world summaries (getMyRoadEvents). Contracts and deliveries always use the policy they pinned. */
export const ROAD_EVENT_POLICY = ROAD_EVENT_POLICY_V5;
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
/** İ10: v2's rows (with an explicit motorwayOnly), then clear_road: negative extra minutes, clamped per edge so an edge never takes
 * less than minEdgeDurationPct of its base drive. The clamp is part of the rules (and of the hash); events need roadClass and driveMinutes. */
export const ROAD_EVENT_RULES_V3 = {
  policy: ROAD_EVENT_POLICY_V3, bucketMs: 3600000, rollScale: 10000, utcOffsetMinutes: 180, winterMonths: [12, 1, 2, 3], minEdgeDurationPct: 50,
  types: [
    { type: "pass_closure", mountainPassOnly: true, motorwayOnly: false, winterOnly: true, chanceBps: 200, durationMinutes: [60, 150], extraMinutes: [120, 180] },
    { type: "snow", mountainPassOnly: true, motorwayOnly: false, winterOnly: true, chanceBps: 800, durationMinutes: [120, 240], extraMinutes: [45, 90] },
    { type: "accident", mountainPassOnly: false, motorwayOnly: false, winterOnly: false, chanceBps: 40, durationMinutes: [20, 45], extraMinutes: [20, 45] },
    { type: "road_works", mountainPassOnly: false, motorwayOnly: false, winterOnly: false, chanceBps: 120, durationMinutes: [90, 180], extraMinutes: [30, 60] },
    { type: "clear_road", mountainPassOnly: false, motorwayOnly: true, winterOnly: false, chanceBps: 270, durationMinutes: [60, 120], extraMinutes: [-25, -10] },
  ],
} as const;
/** v3's rows with rarer accidents and road works, then five smaller events; stateRoadOnly: not on motorways (a flock, a wedding convoy). */
export const ROAD_EVENT_RULES_V4 = {
  policy: ROAD_EVENT_POLICY_V4, bucketMs: 3600000, rollScale: 10000, utcOffsetMinutes: 180, winterMonths: [12, 1, 2, 3], minEdgeDurationPct: 50,
  types: [
    { type: "pass_closure", mountainPassOnly: true, motorwayOnly: false, stateRoadOnly: false, winterOnly: true, chanceBps: 200, durationMinutes: [60, 150], extraMinutes: [120, 180] },
    { type: "snow", mountainPassOnly: true, motorwayOnly: false, stateRoadOnly: false, winterOnly: true, chanceBps: 800, durationMinutes: [120, 240], extraMinutes: [45, 90] },
    { type: "accident", mountainPassOnly: false, motorwayOnly: false, stateRoadOnly: false, winterOnly: false, chanceBps: 30, durationMinutes: [20, 45], extraMinutes: [20, 45] },
    { type: "road_works", mountainPassOnly: false, motorwayOnly: false, stateRoadOnly: false, winterOnly: false, chanceBps: 50, durationMinutes: [90, 180], extraMinutes: [30, 60] },
    { type: "fog", mountainPassOnly: false, motorwayOnly: false, stateRoadOnly: false, winterOnly: false, chanceBps: 40, durationMinutes: [60, 150], extraMinutes: [15, 30] },
    { type: "storm", mountainPassOnly: false, motorwayOnly: false, stateRoadOnly: false, winterOnly: false, chanceBps: 35, durationMinutes: [45, 120], extraMinutes: [20, 40] },
    { type: "flock", mountainPassOnly: false, motorwayOnly: false, stateRoadOnly: true, winterOnly: false, chanceBps: 40, durationMinutes: [30, 60], extraMinutes: [10, 20] },
    { type: "wedding_convoy", mountainPassOnly: false, motorwayOnly: false, stateRoadOnly: true, winterOnly: false, chanceBps: 30, durationMinutes: [30, 60], extraMinutes: [10, 20] },
    { type: "traffic", mountainPassOnly: false, motorwayOnly: true, stateRoadOnly: false, winterOnly: false, chanceBps: 80, durationMinutes: [45, 90], extraMinutes: [15, 35] },
    { type: "clear_road", mountainPassOnly: false, motorwayOnly: true, stateRoadOnly: false, winterOnly: false, chanceBps: 270, durationMinutes: [60, 120], extraMinutes: [-25, -10] },
  ],
} as const;
/** v5: hoursPct weighs chanceBps per Turkish hour (0–23) on weekdays, on Friday (when given) and at the weekend; weather rows are fronts. */
const EVERY_HOUR = [100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100] as const;
export const ROAD_EVENT_RULES_V5 = {
  policy: ROAD_EVENT_POLICY_V5, bucketMs: 3600000, rollScale: 10000, utcOffsetMinutes: 180, winterMonths: [12, 1, 2, 3], minEdgeDurationPct: 50, noRepeatBuckets: 6,
  weather: [
    { type: "snow", winterOnly: true, chanceBps: 50, hoursPct: EVERY_HOUR,
      regionPct: { dogu_anadolu: 300, ic_anadolu: 130, karadeniz: 110, marmara: 40, guneydogu_anadolu: 40, ege: 20, akdeniz: 10 },
      radiusKm: 120, joinPct: 85, durationMinutes: [120, 240], extraMinutes: [10, 25], passExtraMinutes: [40, 75] },
    { type: "fog", winterOnly: false, chanceBps: 35, hoursPct: [180, 200, 220, 260, 300, 320, 320, 280, 200, 100, 40, 10, 0, 0, 0, 10, 30, 60, 100, 130, 150, 160, 170, 180],
      regionPct: null, radiusKm: 90, joinPct: 85, durationMinutes: [60, 180], extraMinutes: [8, 15], passExtraMinutes: [15, 25] },
    { type: "storm", winterOnly: false, chanceBps: 35, hoursPct: [60, 50, 50, 50, 50, 50, 50, 60, 60, 70, 80, 100, 130, 160, 180, 190, 190, 180, 160, 140, 120, 100, 80, 70],
      regionPct: null, radiusKm: 110, joinPct: 85, durationMinutes: [45, 120], extraMinutes: [10, 20], passExtraMinutes: [15, 30] },
  ],
  types: [
    { type: "pass_closure", mountainPassOnly: true, motorwayOnly: false, stateRoadOnly: false, winterOnly: true, chanceBps: 150, durationMinutes: [60, 150], extraMinutes: [120, 180],
      hoursPct: { weekday: EVERY_HOUR, friday: EVERY_HOUR, weekend: EVERY_HOUR } },
    { type: "accident", mountainPassOnly: false, motorwayOnly: false, stateRoadOnly: false, winterOnly: false, chanceBps: 45, durationMinutes: [20, 45], extraMinutes: [20, 45],
      hoursPct: { weekday: [130, 130, 130, 120, 100, 80, 80, 130, 150, 110, 80, 80, 80, 80, 80, 90, 110, 150, 160, 140, 120, 120, 130, 130],
        friday: [130, 130, 130, 120, 100, 80, 80, 130, 150, 110, 80, 80, 80, 80, 80, 90, 120, 170, 180, 160, 140, 130, 130, 130],
        weekend: [150, 150, 140, 130, 110, 90, 70, 60, 60, 70, 80, 90, 100, 100, 110, 120, 130, 140, 150, 150, 140, 140, 150, 150] } },
    { type: "road_works", mountainPassOnly: false, motorwayOnly: false, stateRoadOnly: false, winterOnly: false, chanceBps: 45, durationMinutes: [90, 180], extraMinutes: [20, 45],
      hoursPct: { weekday: [40, 40, 40, 30, 20, 20, 60, 120, 190, 200, 200, 190, 140, 180, 200, 190, 150, 80, 40, 40, 60, 70, 60, 50],
        friday: [40, 40, 40, 30, 20, 20, 60, 120, 190, 200, 200, 190, 140, 180, 180, 150, 90, 40, 20, 20, 20, 20, 20, 20],
        weekend: [10, 10, 10, 10, 10, 10, 20, 40, 60, 70, 70, 70, 60, 70, 70, 60, 40, 20, 10, 10, 10, 10, 10, 10] } },
    { type: "flock", mountainPassOnly: false, motorwayOnly: false, stateRoadOnly: true, winterOnly: false, chanceBps: 45, durationMinutes: [30, 60], extraMinutes: [10, 20],
      hoursPct: { weekday: [0, 0, 0, 0, 0, 60, 200, 260, 240, 160, 90, 60, 50, 50, 60, 90, 170, 250, 280, 200, 60, 0, 0, 0],
        friday: [0, 0, 0, 0, 0, 60, 200, 260, 240, 160, 90, 60, 50, 50, 60, 90, 170, 250, 280, 200, 60, 0, 0, 0],
        weekend: [0, 0, 0, 0, 0, 60, 200, 260, 240, 160, 90, 60, 50, 50, 60, 90, 170, 250, 280, 200, 60, 0, 0, 0] } },
    { type: "wedding_convoy", mountainPassOnly: false, motorwayOnly: false, stateRoadOnly: true, winterOnly: false, chanceBps: 70, durationMinutes: [30, 60], extraMinutes: [10, 20],
      hoursPct: { weekday: [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
        friday: [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 80, 180, 260, 300, 300, 260, 200, 120, 40],
        weekend: [0, 0, 0, 0, 0, 0, 0, 0, 20, 80, 160, 240, 300, 320, 320, 320, 320, 320, 320, 300, 260, 200, 120, 40] } },
    { type: "traffic", mountainPassOnly: false, motorwayOnly: true, stateRoadOnly: false, winterOnly: false, chanceBps: 150, durationMinutes: [45, 90], extraMinutes: [15, 35],
      hoursPct: { weekday: [10, 0, 0, 0, 0, 20, 120, 320, 360, 220, 110, 90, 100, 100, 100, 130, 220, 360, 400, 300, 160, 90, 50, 20],
        friday: [10, 0, 0, 0, 0, 20, 120, 320, 360, 220, 120, 110, 120, 140, 180, 240, 320, 420, 450, 380, 260, 160, 90, 40],
        weekend: [40, 20, 0, 0, 0, 0, 10, 30, 60, 110, 160, 180, 180, 170, 170, 180, 210, 240, 260, 240, 180, 110, 70, 50] } },
    { type: "clear_road", mountainPassOnly: false, motorwayOnly: true, stateRoadOnly: false, winterOnly: false, chanceBps: 450, durationMinutes: [60, 120], extraMinutes: [-25, -10],
      hoursPct: { weekday: [170, 170, 170, 170, 170, 150, 80, 30, 30, 60, 110, 120, 110, 110, 110, 90, 50, 30, 30, 60, 120, 160, 170, 170],
        friday: [170, 170, 170, 170, 170, 150, 80, 30, 30, 60, 100, 110, 100, 90, 70, 50, 30, 20, 20, 30, 70, 120, 150, 160],
        weekend: [150, 160, 170, 170, 170, 170, 170, 150, 120, 100, 80, 80, 80, 80, 80, 80, 70, 60, 60, 70, 100, 130, 150, 150] } },
  ],
} as const;
/** Kept for callers of İ3: the v1 rule set. */
export const ROAD_EVENT_RULES = ROAD_EVENT_RULES_V1;
type Rules = typeof ROAD_EVENT_RULES_V1 | typeof ROAD_EVENT_RULES_V2 | typeof ROAD_EVENT_RULES_V3 | typeof ROAD_EVENT_RULES_V4 | typeof ROAD_EVENT_RULES_V5;
export type RoadEventPolicy = Rules["policy"];
const RULES: Record<string, Rules> = { [ROAD_EVENT_POLICY_V1]: ROAD_EVENT_RULES_V1, [ROAD_EVENT_POLICY_V2]: ROAD_EVENT_RULES_V2,
  [ROAD_EVENT_POLICY_V3]: ROAD_EVENT_RULES_V3, [ROAD_EVENT_POLICY_V4]: ROAD_EVENT_RULES_V4, [ROAD_EVENT_POLICY_V5]: ROAD_EVENT_RULES_V5 };
/** v1/v2 read only the id and the pass flag; v3 and later also need the road class (clear_road) and the base drive (its clamp). */
export type EventEdge = Pick<RoadEdge, "id" | "mountainPass"> & Partial<Pick<RoadEdge, "roadClass" | "driveMinutes">>;
export type RoadEventType = Rules["types"][number]["type"];
/** areaCityId: the province a v5 weather event lies around (snow, fog, storm); absent on every other event. */
export type RoadEvent = { eventId: string; edgeId: string; type: RoadEventType; extraMinutes: number; startsAt: number; endsAt: number; areaCityId?: string };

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
  const longest = [...R.types, ...("weather" in R ? R.weather : [])].map(t => t.durationMinutes[1]);
  return Math.floor((59 + Math.max(...longest)) * 60000 / R.bucketMs);
}

/** Türkiye time (UTC+3, no DST since 2016) month of the bucket start. */
export function isWinter(timeMs: number, policy: string = ROAD_EVENT_POLICY_V1): boolean {
  const R = rulesOf(policy);
  const month = new Date(safe(timeMs) + R.utcOffsetMinutes * 60000).getUTCMonth() + 1;
  return (R.winterMonths as readonly number[]).includes(month);
}
function word(h: Buffer, i: number): number { return h.readUInt32BE(i * 4); }
function between(range: readonly [number, number], value: number): number { return range[0] + value % (range[1] - range[0] + 1); }

/** The (at most one) event an edge rolls in one hour bucket. v5: none when one of the noRepeatBuckets hours before rolled the same kind. */
export function eventInBucket(networkVersion: string, edge: EventEdge, bucket: number,
  policy: string = ROAD_EVENT_POLICY_V1): RoadEvent | null {
  const R = rulesOf(policy), event = rolledEvent(networkVersion, edge, bucket, policy);
  if (!event || !("noRepeatBuckets" in R)) return event;
  for (let b = Math.max(0, bucket - R.noRepeatBuckets); b < bucket; b++) if (rolledEvent(networkVersion, edge, b, policy)?.type === event.type) return null;
  return event;
}
/** Pure results kept for speed only (v5 looks back over several hours); dropped all at once when the table is full. */
const rolled = new Map<string, RoadEvent | null>();
function rolledEvent(networkVersion: string, edge: EventEdge, bucket: number, policy: string): RoadEvent | null {
  if (policy !== ROAD_EVENT_POLICY_V5) return rollEvent(networkVersion, edge, bucket, policy);
  const key = `${networkVersion}|${edge.id}|${edge.mountainPass}|${edge.roadClass}|${edge.driveMinutes}|${bucket}`, cached = rolled.get(key);
  if (cached !== undefined) return cached;
  const event = rollEvent(networkVersion, edge, bucket, policy);
  if (rolled.size > 50000) rolled.clear();
  rolled.set(key, event);
  return event;
}
/** Türkiye time of a bucket: the hour and which of the three day tables applies. */
function localHour(R: Rules, bucket: number) {
  const at = new Date(bucket * R.bucketMs + R.utcOffsetMinutes * 60000), day = at.getUTCDay();
  return { hour: at.getUTCHours(), day: day === 0 || day === 6 ? "weekend" as const : day === 5 ? "friday" as const : "weekday" as const };
}
function rollEvent(networkVersion: string, edge: EventEdge, bucket: number, policy: string): RoadEvent | null {
  safe(bucket);
  const R = rulesOf(policy);
  const floorPct = "minEdgeDurationPct" in R ? R.minEdgeDurationPct : null;
  if (floorPct !== null && (edge.roadClass === undefined || edge.driveMinutes === undefined)) invalid();
  const winter = isWinter(bucket * R.bucketMs, policy), local = localHour(R, bucket);
  if ("weather" in R) {
    const front = frontOver(R, networkVersion, edge, bucket, winter, local.hour);
    if (front) return { eventId: `ev-${bucket}-${edge.id}`, edgeId: edge.id, type: front.type, extraMinutes: front.extraMinutes, startsAt: front.startsAt, endsAt: front.endsAt,
      areaCityId: front.areaCityId };
  }
  const h = createHash("sha256").update(`${R.policy}|${networkVersion}|${edge.id}|${bucket}`).digest();
  const roll = word(h, 0) % R.rollScale;
  let threshold = 0;
  for (const t of R.types) {
    if ((t.mountainPassOnly && !edge.mountainPass) || ("motorwayOnly" in t && t.motorwayOnly && edge.roadClass !== "motorway") ||
      ("stateRoadOnly" in t && t.stateRoadOnly && edge.roadClass === "motorway") || (t.winterOnly && !winter)) continue;
    threshold += "hoursPct" in t ? Math.floor(t.chanceBps * t.hoursPct[local.day][local.hour]! / 100) : t.chanceBps;
    if (roll >= threshold) continue;
    const startsAt = bucket * R.bucketMs + (word(h, 1) % 60) * 60000;
    let extraMinutes = between(t.extraMinutes, word(h, 3));
    // v3: a shortening never takes the edge below floorPct of its base drive (0 - … keeps a +0, never −0).
    if (floorPct !== null && extraMinutes < 0) extraMinutes = 0 - Math.min(-extraMinutes, Math.floor(edge.driveMinutes! * (100 - floorPct) / 100));
    return { eventId: `ev-${bucket}-${edge.id}`, edgeId: edge.id, type: t.type, extraMinutes,
      startsAt, endsAt: startsAt + between(t.durationMinutes, word(h, 2)) * 60000 };
  }
  return null;
}

/** The event that counts on an edge at a time: largest extra minutes, then the earlier start, then the id. */
export function activeEventAt(networkVersion: string, edge: EventEdge, timeMs: number,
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

/** getMyRoadEvents events[] item. Görev 8: with msPerDriveMinute (the new offers' timing) also extraMs ("Görev 8 eki"). */
export function roadEventDto(e: RoadEvent, msPerDriveMinute?: number) {
  return { eventId: e.eventId, edgeId: e.edgeId, type: e.type, extraMinutes: e.extraMinutes,
    ...(msPerDriveMinute === undefined ? {} : { extraMs: e.extraMinutes * msPerDriveMinute }),
    startsAt: new Date(e.startsAt).toISOString(), endsAt: new Date(e.endsAt).toISOString(), ...placeKeyField(e.edgeId),
    ...(e.areaCityId === undefined ? {} : { areaCityId: e.areaCityId }) };
}

/** getMyDeliveries plan.delays[] item (ROUTE_CHOICE_CONTRACT §5; İ10 adds the optional placeKey). */
export function roadDelayDto(d: { event: RoadEvent; appliedAt: number; extraMs: number }) {
  return { eventId: d.event.eventId, edgeId: d.event.edgeId, type: d.event.type, extraMinutes: d.event.extraMinutes,
    extraMs: d.extraMs, appliedAt: new Date(d.appliedAt).toISOString(), ...placeKeyField(d.event.edgeId) };
}
