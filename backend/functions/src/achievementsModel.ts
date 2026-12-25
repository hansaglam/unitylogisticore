import { invalid, safe } from "./economyModel";
import { TR_CITY_ROWS } from "./trGeoData";

/** ACHIEVEMENT_CONTRACT §2. Badges only: no money, XP, Altın or Company Score. Easy to hard, the order on the screen. */
export const ACHIEVEMENT_POLICY = "achievements_v1";
export type AchievementMeasure = "deliveries" | "trucks" | "openedCities" | "coldRoom" | "ramps" | "loginDays" | "openCities";
export type RegionProgress = { region: string; open: number; cities: number };
export type AchievementFacts = Record<AchievementMeasure, number> & { region: RegionProgress };
type Counted = { id: string; measure: AchievementMeasure; target: number };
export const REGION_ACHIEVEMENT = "region_full";
export const ACHIEVEMENTS: readonly (Counted | { id: typeof REGION_ACHIEVEMENT })[] = Object.freeze([
  { id: "first_delivery", measure: "deliveries", target: 1 },
  { id: "trucks_2", measure: "trucks", target: 2 },
  { id: "first_city", measure: "openedCities", target: 1 },
  { id: "cold_room", measure: "coldRoom", target: 1 },
  { id: "deliveries_25", measure: "deliveries", target: 25 },
  { id: "trucks_4", measure: "trucks", target: 4 },
  { id: "ramps_5", measure: "ramps", target: 5 },
  { id: "deliveries_100", measure: "deliveries", target: 100 },
  { id: REGION_ACHIEVEMENT },
  { id: "days_30", measure: "loginDays", target: 30 },
  { id: "deliveries_500", measure: "deliveries", target: 500 },
  { id: "cities_all", measure: "openCities", target: TR_CITY_ROWS.length },
] as const);

const REGION = new Map<string, string>(TR_CITY_ROWS.map(row => [row[0], row[2]] as const));
/** §2a: the region with the fewest cities left to open. A city outside the catalogue is a broken state. Pure. */
export function nearestRegion(openCityIds: ReadonlySet<string>): RegionProgress {
  for (const id of openCityIds) if (!REGION.has(id)) invalid();
  const regions = new Map<string, RegionProgress>();
  for (const [id, region] of REGION) {
    const row = regions.get(region) ?? { region, open: 0, cities: 0 };
    row.cities++; if (openCityIds.has(id)) row.open++;
    regions.set(region, row);
  }
  // A strict comparison keeps the catalogue's order on a full tie.
  return [...regions.values()].reduce((best, r) => {
    const left = r.cities - r.open, bestLeft = best.cities - best.open;
    return left < bestLeft || (left === bestLeft && r.open > best.open) ? r : best;
  });
}

/** §3 rows: progress never passes the target, and earned is exactly "the target is reached". Pure. */
export function achievementRows(facts: AchievementFacts) {
  return ACHIEVEMENTS.map(a => {
    const region = "measure" in a ? null : facts.region;
    const target = "measure" in a ? a.target : safe(facts.region.cities);
    const progress = Math.min(target, safe("measure" in a ? facts[a.measure] : facts.region.open));
    return { achievementId: a.id, progress, target, earned: progress === target, ...(region ? { region: region.region } : {}) };
  });
}
