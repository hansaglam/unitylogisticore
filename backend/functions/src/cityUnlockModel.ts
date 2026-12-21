// CITY_UNLOCK_CONTRACT §2–§5 (Ş2): pure pricing, rings, level gates and free neighbours from the road network
// (data/geo -> trGeoData -> roadNetworkModel). No Firestore, no clock, no client input beyond a city id.
import { invalid } from "./economyModel";
import { pathByKind, RoadNetwork } from "./roadNetworkModel";

/** Versioned rules: any change of a number here is a new version (contract §1). Money in minor units (LGC scale 2). */
export const CITY_UNLOCK_RULES_V1 = Object.freeze({
  version: "city_unlock_v1",
  /** Upper km bound of rings 1..3 (inclusive); ring 4 is everything above the last bound. */
  ringMaxKm: Object.freeze([150, 300, 450]),
  ringUnits: Object.freeze([2, 4, 6, 8]),
  ringRequiredLevel: Object.freeze([2, 4, 6, 8]),
  /** Population tiers that add one unit. */
  bonusUnitTiers: Object.freeze([1, 2]),
  /** 3,100.00 LGC. */
  unitMinor: 310000,
  freeNeighbourCount: 2,
  /** First-delivery bonus: 25 % of the price, rounded to 50.00 LGC, half up (contract §9). */
  firstDeliveryBonusBps: 2500,
  bonusRoundMinor: 5000,
});
export type CityUnlockRules = typeof CITY_UNLOCK_RULES_V1;

export type StartCityTerms = { cityId: string; start: true };
export type LockedCityTerms = {
  cityId: string; start: false; ring: 1 | 2 | 3 | 4; nearestStartCityId: string; distanceKm: number;
  units: number; priceMinor: number; requiredLevel: number; firstDeliveryBonusMinor: number;
};
export type CityTerms = StartCityTerms | LockedCityTerms;

const byId = (a: string, b: string) => a < b ? -1 : a > b ? 1 : 0;

/** The cities open to everyone from the start: the catalog rows with a legacyId (contract §2), in id order. */
export function startCityIds(network: RoadNetwork): string[] {
  return network.cities.filter(c => c.legacyId !== null).map(c => c.id).sort(byId);
}

/** Shortest road km between two province centres; same-city is 0. */
export function roadKm(network: RoadNetwork, from: string, to: string): number {
  if (from === to) { cityOf(network, from); return 0; }
  const path = pathByKind(network, from, to, "shortest");
  if (!path) invalid();
  return path.distanceKm;
}

function cityOf(network: RoadNetwork, cityId: string) {
  const city = network.cities.find(c => c.id === cityId);
  if (!city) invalid();
  return city;
}

/** Ring 1..4 for a km distance (bounds inclusive: 150 is ring 1, 151 ring 2). */
export function ringForKm(km: number, rules: CityUnlockRules = CITY_UNLOCK_RULES_V1): 1 | 2 | 3 | 4 {
  if (!Number.isSafeInteger(km) || km < 0) invalid();
  const index = rules.ringMaxKm.findIndex(max => km <= max);
  return (index === -1 ? rules.ringMaxKm.length + 1 : index + 1) as 1 | 2 | 3 | 4;
}

/** 25 % of the price rounded to the nearest 50.00 LGC, half up. */
export function firstDeliveryBonusMinor(priceMinor: number, rules: CityUnlockRules = CITY_UNLOCK_RULES_V1): number {
  if (!Number.isSafeInteger(priceMinor) || priceMinor < 0) invalid();
  const raw = priceMinor * rules.firstDeliveryBonusBps; // ×10000
  const step = rules.bonusRoundMinor * 10000;
  return Math.floor((raw + step / 2) / step) * rules.bonusRoundMinor;
}

const termsCache = new WeakMap<RoadNetwork, Map<string, CityTerms>>();
/** Terms of every city, keyed by id (cached per network; rules v1 only). */
export function cityTermsTable(network: RoadNetwork): ReadonlyMap<string, CityTerms> {
  const cached = termsCache.get(network);
  if (cached) return cached;
  const rules = CITY_UNLOCK_RULES_V1;
  const starts = startCityIds(network);
  if (starts.length < 1) invalid();
  const table = new Map<string, CityTerms>();
  for (const city of [...network.cities].sort((a, b) => byId(a.id, b.id))) {
    if (city.legacyId !== null) { table.set(city.id, { cityId: city.id, start: true }); continue; }
    let nearest = starts[0]!, distanceKm = roadKm(network, nearest, city.id);
    for (const start of starts.slice(1)) {
      const km = roadKm(network, start, city.id);
      if (km < distanceKm) { nearest = start; distanceKm = km; } // starts are in id order: ties keep the smaller id
    }
    const ring = ringForKm(distanceKm, rules);
    const units = rules.ringUnits[ring - 1]! + (rules.bonusUnitTiers.includes(city.tier) ? 1 : 0);
    const priceMinor = units * rules.unitMinor;
    table.set(city.id, { cityId: city.id, start: false, ring, nearestStartCityId: nearest, distanceKm, units, priceMinor,
      requiredLevel: rules.ringRequiredLevel[ring - 1]!, firstDeliveryBonusMinor: firstDeliveryBonusMinor(priceMinor, rules) });
  }
  termsCache.set(network, table);
  return table;
}

/** One city's terms; an unknown id is FAILED_PRECONDITION. */
export function cityTerms(network: RoadNetwork, cityId: string): CityTerms {
  const terms = cityTermsTable(network).get(cityId);
  if (!terms) invalid();
  return terms;
}

/** Level gate (contract §3): start cities need no level; a locked city needs its ring's level. Free neighbours skip this. */
export function levelAllowsUnlock(level: number, terms: CityTerms): boolean {
  if (!Number.isSafeInteger(level) || level < 1) invalid();
  return terms.start || level >= terms.requiredLevel;
}

/**
 * The free neighbours of a headquarters (contract §5): the nearest closed cities by shortest road, closed meaning
 * neither a start city nor the headquarters itself; equal km goes to the smaller city id.
 */
export function freeNeighbourCityIds(network: RoadNetwork, headquartersCityId: string, rules: CityUnlockRules = CITY_UNLOCK_RULES_V1): string[] {
  cityOf(network, headquartersCityId);
  const table = cityTermsTable(network);
  return network.cities
    .filter(c => c.id !== headquartersCityId && !table.get(c.id)!.start)
    .map(c => ({ id: c.id, km: roadKm(network, headquartersCityId, c.id) }))
    .sort((a, b) => a.km - b.km || byId(a.id, b.id))
    .slice(0, rules.freeNeighbourCount)
    .map(c => c.id);
}
