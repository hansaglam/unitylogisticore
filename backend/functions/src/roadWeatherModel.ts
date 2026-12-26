import { createHash } from "node:crypto";
import { invalid, safe } from "./economyModel";
import { TR_CITY_ROWS, TR_JUNCTION_ROWS, TR_ROAD_NETWORK_VERSION, TR_ROAD_ROWS } from "./trGeoData";

/**
 * 26 Dec weather fronts of road_events_v5 (ROUTE_CHOICE_CONTRACT "Mantıklı dünya eki"). Weather covers an area, not one road: a front is
 * rolled per province centre and server-time hour, and the roads around that centre share its start and end. Pure, nothing stored.
 */
export type WeatherRow = { type: "snow" | "fog" | "storm"; winterOnly: boolean; chanceBps: number; hoursPct: readonly number[];
  regionPct: Readonly<Record<string, number>> | null; radiusKm: number; joinPct: number; durationMinutes: readonly [number, number];
  extraMinutes: readonly [number, number]; passExtraMinutes: readonly [number, number] };
export type WeatherFront = { row: WeatherRow; cityId: string; startsAt: number; endsAt: number; strength: number };

const CENTRES = TR_CITY_ROWS.map(([id, , region, , lat, lon]) => ({ id, region, lat, lon }));
/** Metres on a flat map around 39° N, integers only, so every machine gets the same areas. 1e-5 degree ≈ 1.112 m; cos 39° ≈ 0.777. */
function km2(lat1: number, lon1: number, lat2: number, lon2: number): number {
  const dy = Math.floor((lat1 - lat2) * 1112 / 1000), dx = Math.floor((lon1 - lon2) * 864 / 1000);
  return Math.floor((dx * dx + dy * dy) / 1000000);
}
let near: Map<string, { centre: number; km2: number }[]> | null = null;
/** Centres of every road, nearest first; distance is measured to the middle of the road. */
function centresOf(edgeId: string) {
  if (!near) {
    const at = new Map<string, readonly [number, number]>([...CENTRES.map(c => [c.id, [c.lat, c.lon]] as const),
      ...TR_JUNCTION_ROWS.map(([id, lat, lon]) => [id, [lat, lon]] as const)]);
    near = new Map(TR_ROAD_ROWS.map(([id, a, b]) => {
      const p = at.get(a)!, q = at.get(b)!, lat = Math.floor((p[0] + q[0]) / 2), lon = Math.floor((p[1] + q[1]) / 2);
      return [id, CENTRES.map((c, centre) => ({ centre, km2: km2(c.lat, c.lon, lat, lon) })).filter(c => c.km2 <= 250 * 250)
        .sort((x, y) => x.km2 - y.km2 || x.centre - y.centre)];
    }));
  }
  const list = near.get(edgeId);
  if (!list) invalid();
  return list;
}
function between(range: readonly [number, number], value: number): number { return range[0] + value % (range[1] - range[0] + 1); }

/** Pure results kept for speed only; dropped all at once when the table is full. */
const fronts = new Map<string, WeatherFront | null>();
function rawFront(policy: string, rows: readonly WeatherRow[], bucketMs: number, rollScale: number, centre: number, bucket: number, winter: boolean, hour: number) {
  const key = `${policy}|${centre}|${bucket}`, cached = fronts.get(key);
  if (cached !== undefined) return cached;
  const c = CENTRES[centre]!, h = createHash("sha256").update(`${policy}|front|${c.id}|${bucket}`).digest();
  const roll = h.readUInt32BE(0) % rollScale;
  let threshold = 0, front: WeatherFront | null = null;
  for (const row of rows) {
    if (row.winterOnly && !winter) continue;
    threshold += Math.floor(row.chanceBps * row.hoursPct[hour]! * (row.regionPct ? row.regionPct[c.region] ?? 0 : 100) / 10000);
    if (roll >= threshold) continue;
    const startsAt = bucket * bucketMs + (h.readUInt32BE(4) % 60) * 60000;
    front = { row, cityId: c.id, startsAt, endsAt: startsAt + between(row.durationMinutes, h.readUInt32BE(8)) * 60000, strength: h.readUInt32BE(12) };
    break;
  }
  if (fronts.size > 50000) fronts.clear();
  fronts.set(key, front);
  return front;
}

/** The front that starts in this hour and covers the road, if any: the nearest centre's wins. A road at the area's edge may stay out. */
export function frontOver(rules: { policy: string; bucketMs: number; rollScale: number; weather: readonly WeatherRow[] }, networkVersion: string,
  edge: { id: string; mountainPass: boolean }, bucket: number, winter: boolean, hour: number) {
  if (networkVersion !== TR_ROAD_NETWORK_VERSION) invalid();
  safe(bucket);
  for (const { centre, km2: far } of centresOf(edge.id)) {
    const front = rawFront(rules.policy, rules.weather, rules.bucketMs, rules.rollScale, centre, bucket, winter, hour);
    if (!front || far > front.row.radiusKm * front.row.radiusKm) continue;
    const h = createHash("sha256").update(`${rules.policy}|join|${front.cityId}|${bucket}|${edge.id}`).digest();
    if (h.readUInt32BE(0) % 100 >= front.row.joinPct) continue;
    return { type: front.row.type, startsAt: front.startsAt, endsAt: front.endsAt, areaCityId: front.cityId,
      extraMinutes: between(edge.mountainPass ? front.row.passExtraMinutes : front.row.extraMinutes, front.strength) };
  }
  return null;
}
