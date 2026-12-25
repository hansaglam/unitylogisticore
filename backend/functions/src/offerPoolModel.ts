import { DocumentData, Timestamp } from "firebase-admin/firestore";
import { exact, invalid, safe } from "./economyModel";

/** CONTRACT_CONTRACT "Tır sayısıyla büyüyen havuz eki": how many offers a pool holds and how its routes stay varied. */
export const OFFER_POOL_POLICY = "offer_pool_v1";
export const ROUTE_VARIETY_POLICY = "route_variety_v1";
/** Upper bound of slots in any pool; the table catalogs and the road catalogs before v11 stay at 5. */
export const MAX_POOL_SLOTS = 12;
const MAX_RECENT_POOLS = 5;
export type OfferPool = { policy: typeof OFFER_POOL_POLICY; baseOffers: number; offersPerExtraTruck: number; recentPools: number; freshWeight: number };
/** What a slot's pick avoided, pinned in terms so that accept recomputes the same route: `listed` never repeats while another
 * route is left; `recent` holds the last lists, newest first: each step back in time makes a route freshWeight times likelier,
 * a route in none of them one step more. Every list is sorted, without repeats. A list is an object, not a bare array:
 * Firestore refuses an array inside an array. */
export type RecentList = { routeIds: string[] };
export type RouteVariety = { policy: typeof ROUTE_VARIETY_POLICY; listed: string[]; recent: RecentList[] };

export function validateOfferPool(value: DocumentData | undefined, maxOffers: number): OfferPool {
  exact(value, "policy,baseOffers,offersPerExtraTruck,recentPools,freshWeight");
  if (value.policy !== OFFER_POOL_POLICY || safe(value.baseOffers, maxOffers) < 1 || safe(value.offersPerExtraTruck, MAX_POOL_SLOTS) < 1 ||
      safe(value.recentPools, MAX_RECENT_POOLS) < 1 || safe(value.freshWeight, 10) < 1) invalid();
  return { policy: OFFER_POOL_POLICY, baseOffers: value.baseOffers, offersPerExtraTruck: value.offersPerExtraTruck,
    recentPools: value.recentPools, freshWeight: value.freshWeight };
}
/** Offers (and accepts) of a pool for a company with this many trucks; a catalog without offerPool always fills every template. */
export function offerCount(config: { templates: readonly unknown[]; offerPool?: OfferPool }, trucks: number): number {
  const p = config.offerPool;
  return p ? Math.min(config.templates.length, p.baseOffers + p.offersPerExtraTruck * Math.max(0, safe(trucks) - 1)) : config.templates.length;
}

const ROUTE_ID = /^rt-\d{2}-\d{2}-shortest$/;
function routeIds(value: unknown, max: number): string[] {
  if (!Array.isArray(value) || value.length > max || value.some((id, i) => typeof id !== "string" || !ROUTE_ID.test(id) || (i > 0 && value[i - 1] >= id))) invalid();
  return [...value as string[]];
}
export function validateRouteVariety(value: DocumentData | undefined): RouteVariety {
  exact(value, "policy,listed,recent");
  if (value.policy !== ROUTE_VARIETY_POLICY) invalid();
  if (!Array.isArray(value.recent) || value.recent.length > MAX_RECENT_POOLS) invalid();
  return { policy: ROUTE_VARIETY_POLICY, listed: routeIds(value.listed, MAX_POOL_SLOTS), 
    recent: (value.recent as DocumentData[]).map(list => { exact(list, "routeIds"); return { routeIds: routeIds(list.routeIds, MAX_POOL_SLOTS) }; }) };
}
export const sortedIds = (ids: Iterable<string>) => [...new Set(ids)].sort();

/** `state/offerHistory`: the routes of the company's last pools, oldest first (server only). */
export type OfferHistory = { epoch: number; routeIds: string[] }[];
export function validateOfferHistory(data: DocumentData | undefined, companyId: string): OfferHistory {
  if (!data) return [];
  exact(data, "schemaVersion,companyId,pools,updatedAt");
  if (data.schemaVersion !== 1 || data.companyId !== companyId || !Array.isArray(data.pools) || data.pools.length > MAX_RECENT_POOLS ||
      !(data.updatedAt instanceof Timestamp)) invalid();
  return (data.pools as DocumentData[]).map((p, i) => {
    exact(p, "epoch,routeIds");
    if (i > 0 && data.pools[i - 1].epoch >= safe(p.epoch)) invalid();
    return { epoch: p.epoch, routeIds: routeIds(p.routeIds, MAX_POOL_SLOTS) };
  });
}
/** The last `keep` lists before this epoch, newest first. */
export const recentRoutes = (history: OfferHistory, epoch: number, keep: number): RecentList[] =>
  history.filter(p => p.epoch < epoch).slice(-keep).reverse().map(p => ({ routeIds: p.routeIds }));
/** The history after this epoch's pool holds exactly `routes`. */
export function withPool(history: OfferHistory, epoch: number, routes: string[], keep: number): OfferHistory {
  return [...history.filter(p => p.epoch !== epoch), { epoch, routeIds: sortedIds(routes) }].sort((a, b) => a.epoch - b.epoch).slice(-keep);
}
