import { safe } from "./economyModel";

/**
 * İ6 route choice v2 (ROUTE_CHOICE_CONTRACT "İ6 eki"). Pure, integer-only. No Firestore access, no imports of the
 * cost or route modules (both use it). The rules are code constants under the policy id: a change needs a new id.
 *
 * - Speed premium ("hız primi"): the customer pays a share of the gross reward when the planned drive time of the
 *   delivered route is below the job's standard time (the shortest route's drive minutes). Planned minutes only:
 *   road event delays never change it, so the amount is known (and pinned) when the player picks the route.
 * - Detour cap: an option longer than maxDetourPct of the shortest route is not offered (it is no real choice).
 * - minRouteOptions per template (1 or 2): a slot may offer a pair with a single route (owner decision pending).
 */
export const ROUTE_CHOICE_POLICY_V2 = "route_choice_v2";
export const ROUTE_CHOICE_V2_RULES = {
  policy: ROUTE_CHOICE_POLICY_V2, premiumPerSavedPct: 300, maxPremiumBps: 1500, maxDetourPct: 150,
} as const;

/** Premium bps for a route of `routeMinutes` against the standard `standardMinutes`: 3 × the saved share, at most 15 %. */
export function speedPremiumBps(standardMinutes: number, routeMinutes: number): number {
  const standard = safe(standardMinutes), route = safe(routeMinutes);
  if (standard < 1 || route >= standard) return 0;
  const savedBps = Math.floor((standard - route) * 10000 / standard);
  return Math.min(ROUTE_CHOICE_V2_RULES.maxPremiumBps, Math.floor(savedBps * ROUTE_CHOICE_V2_RULES.premiumPerSavedPct / 100));
}
/** floor(reward × bps / 10000), exact in BigInt. */
export function speedPremiumAmount(reward: number, bps: number): number {
  return Number(BigInt(safe(reward)) * BigInt(safe(bps, 10000)) / 10000n);
}
/** True when an option of `km` is within the detour cap of the shortest route's `shortestKm`. */
export function withinDetourCap(shortestKm: number, km: number): boolean {
  return safe(km) * 100 <= safe(shortestKm) * ROUTE_CHOICE_V2_RULES.maxDetourPct;
}

type PremiumTerms = { reward: number; routing?: { driveMinutes: number }; routeChoice?: { policy: string; options: { driveMinutes: number }[] } };
/** The speed premium the terms pay: only route_choice_v2 terms, from the current route's planned minutes. */
export function speedPremiumOf(terms: PremiumTerms): { bps: number; amount: number } | null {
  const choice = terms.routeChoice;
  if (!choice || choice.policy !== ROUTE_CHOICE_POLICY_V2 || !terms.routing) return null;
  const bps = speedPremiumBps(choice.options[0]!.driveMinutes, terms.routing.driveMinutes);
  return { bps, amount: speedPremiumAmount(terms.reward, bps) };
}
