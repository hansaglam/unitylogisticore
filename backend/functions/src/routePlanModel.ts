import { DocumentData } from "firebase-admin/firestore";
import { CommandError } from "./commands";
import type { ContractTerms } from "./contractModel";
import { exact, invalid, safe, versionId } from "./economyModel";
import type { CostCatalog, CostQuote } from "./operatingCosts";
import { costTotal, makeCostQuote, rateCosts, routeProfitable, validateCostQuote } from "./operatingCosts";
import { activeEventAt, isWinter, RoadEvent, RoadEventPolicy, requireRoadEventPolicy, roadEventPolicyHash } from "./roadEventsModel";
import type { RoadHalt } from "./roadMomentsModel";
import { placeKeyForEdge } from "./roadPlaceNames";
import { meaningfulOption, premiumPolicy, ROUTE_CHOICE_POLICY_V2, ROUTE_CHOICE_POLICY_V3, withinDetourCap } from "./speedPremium";
import { edgeIndexOf, nodeKey, pathByKind, pathFacts, RoadNetwork, RoadPath, ROUTE_KINDS, RouteKind, TR_ROAD_NETWORK_VERSION, trRoadNetwork,
  trRoadNetworkDigest } from "./roadNetworkModel";
import { warehouseInputsOf, warehouseQuote } from "./warehouseBonus";

/**
 * İ3 route choice (ROUTE_CHOICE_CONTRACT §2, §3, §5). Pure: no Firestore access.
 * - Offers: 2–3 distinct options (shortest, fastest, nomotorway), each with its own costs, time and XP; the reward stays the job's.
 * - Deliveries: a plan of legs (the chosen option, then reroutes from the last passed node). The current route, its costs and its
 *   timing are re-derived from the contract terms, the legs and the network on every read and command.
 */
export const ROUTE_CHOICE_POLICY = "route_choice_v1";
export { ROUTE_CHOICE_POLICY_V2, ROUTE_CHOICE_POLICY_V3 };
export type RouteChoicePolicy = typeof ROUTE_CHOICE_POLICY | typeof ROUTE_CHOICE_POLICY_V2 | typeof ROUTE_CHOICE_POLICY_V3;
export const ROUTE_CHOICE_POLICIES: readonly string[] = [ROUTE_CHOICE_POLICY, ROUTE_CHOICE_POLICY_V2, ROUTE_CHOICE_POLICY_V3];
export const ROUTE_PLAN_POLICY = "route_plan_v1";
export const ROUTE_CHOICE_PICK_DOMAIN = "route_choice_pick_v1";
export const MAX_ROUTE_NODES = 128;
export const MAX_REROUTES_LIMIT = 5;
export const OPTION_ROUTE_ID = /^rt-([0-9]{2})-([0-9]{2})-(shortest|fastest|nomotorway)$/;
export const REROUTE_ROUTE_ID = /^rt-([0-9]{2}|[a-z]+)-([0-9]{2})-(shortest|fastest|nomotorway)$/;

type Path = RoadPath & { kind: RouteKind };
const distinctCache = new WeakMap<RoadNetwork, Map<string, Path[]>>();
/** Paths of every kind from a node to a node, duplicates (same edge sequence) dropped in kind order. */
export function distinctPaths(network: RoadNetwork, from: string, to: string): Path[] {
  let cache = distinctCache.get(network);
  if (!cache) { cache = new Map(); distinctCache.set(network, cache); }
  const key = `${from}|${to}`, cached = cache.get(key);
  if (cached) return cached;
  const out: Path[] = [];
  for (const kind of ROUTE_KINDS) {
    const path = pathByKind(network, from, to, kind);
    if (path && !out.some(p => p.edgeIds.join(",") === path.edgeIds.join(","))) out.push({ ...path, kind });
  }
  cache.set(key, out);
  return out;
}

/** routePolicy/eventPolicy come from the catalog (v3: route_choice_v1 + road_events_v1; v4: route_choice_v2 + road_events_v2).
 * minOptions: 2 everywhere except a route_choice_v2 template that allows a single route (İ6). */
export type ChoiceParams = { msPerDriveMinute: number; minDurationMs: number; maxDurationMs: number; maxReroutes: number;
  xpBase: number; xpPer100Km: number; maxXp: number; routePolicy: RouteChoicePolicy; eventPolicy: RoadEventPolicy; minOptions: number };
export function routeXp(p: { xpBase: number; xpPer100Km: number }, distanceKm: number, maxXp = Number.MAX_SAFE_INTEGER): number {
  return safe(p.xpBase + Math.floor(safe(distanceKm) * p.xpPer100Km / 100), maxXp);
}
function validPath(p: ChoiceParams, costs: CostCatalog, reward: number, path: RoadPath): boolean {
  const durationMs = path.driveMinutes * p.msPerDriveMinute;
  return durationMs >= p.minDurationMs && durationMs <= p.maxDurationMs && path.nodeIds.length <= MAX_ROUTE_NODES && routeProfitable(costs, reward, path);
}
/** Cost quote net of a path: the same rate costs as makeCostQuote (without hashing the catalog for every candidate path). */
function pathNet(costs: CostCatalog, reward: number, path: RoadPath): number {
  return safe(reward) - costTotal(rateCosts(costs, path), costs.maxCost);
}
/** Options a pair can offer: distinct paths that fit the duration window and earn more than they cost, shortest first.
 * route_choice_v2 and v3 also drop options longer than the detour cap; v3 also drops a fastest option less than 10 % faster
 * and a no-motorway option paying less than 3 % more (FB8). Fewer than p.minOptions: none. */
export function offerablePaths(network: RoadNetwork, originCityId: string, destinationCityId: string, p: ChoiceParams, costs: CostCatalog, reward: number): Path[] {
  let paths = distinctPaths(network, originCityId, destinationCityId).filter(path => validPath(p, costs, reward, path));
  if (!paths.length || paths[0]!.kind !== "shortest") return [];
  if (premiumPolicy(p.routePolicy)) { const km = paths[0]!.distanceKm; paths = paths.filter(path => withinDetourCap(km, path.distanceKm)); }
  if (p.routePolicy === ROUTE_CHOICE_POLICY_V3) {
    const s = paths[0]!, shortest = { driveMinutes: s.driveMinutes, net: pathNet(costs, reward, s) };
    paths = paths.filter(path => meaningfulOption(path.kind, reward, shortest, { driveMinutes: path.driveMinutes, net: pathNet(costs, reward, path) }));
  }
  return paths.length >= Math.max(1, p.minOptions) ? paths : [];
}

export type RouteOption = { routeId: string; kind: RouteKind; nodeIds: string[]; edgeIds: string[]; distanceKm: number; motorwayKm: number;
  mountainPass: boolean; driveMinutes: number; durationMs: number; xp: number; settlement: CostQuote };
export type RouteChoice = { policy: RouteChoicePolicy; eventPolicy: RoadEventPolicy; eventPolicyHash: string;
  msPerDriveMinute: number; maxReroutes: number; xpBase: number; xpPer100Km: number; minRouteOptions?: number; options: RouteOption[] };

export function makeRouteChoice(network: RoadNetwork, originCityId: string, destinationCityId: string, p: ChoiceParams, costs: CostCatalog,
  pins: { templateId: string; cargoId: string; reward: number }): RouteChoice {
  const paths = offerablePaths(network, originCityId, destinationCityId, p, costs, pins.reward);
  if (paths.length < Math.max(1, p.minOptions)) invalid();
  const origin = nodeKey(network, originCityId), destination = nodeKey(network, destinationCityId);
  const options = paths.map(path => {
    const routeId = `rt-${origin}-${destination}-${path.kind}`;
    return { routeId, kind: path.kind, nodeIds: path.nodeIds, edgeIds: path.edgeIds, distanceKm: path.distanceKm, motorwayKm: path.motorwayKm,
      mountainPass: path.mountainPass, driveMinutes: path.driveMinutes, durationMs: path.driveMinutes * p.msPerDriveMinute,
      xp: routeXp(p, path.distanceKm, p.maxXp), settlement: makeCostQuote(costs, pins.templateId, routeId, pins.cargoId, pins.reward, path) };
  });
  // İ6: route_choice_v2 (and v3) records the template's minimum option count (1 or 2) so a read can check it structurally.
  return { policy: p.routePolicy, eventPolicy: p.eventPolicy, eventPolicyHash: roadEventPolicyHash(p.eventPolicy), msPerDriveMinute: p.msPerDriveMinute,
    maxReroutes: p.maxReroutes, xpBase: p.xpBase, xpPer100Km: p.xpPer100Km,
    ...(premiumPolicy(p.routePolicy) ? { minRouteOptions: p.minOptions } : {}), options };
}

/** Structural check of a pinned routeChoice block; options[0] must equal the terms' top-level (shortest) route. Full re-derivation runs on accept. */
export function validateRouteChoice(value: DocumentData | undefined, terms: DocumentData): RouteChoice {
  const v2 = premiumPolicy(value?.policy), v3 = value?.policy === ROUTE_CHOICE_POLICY_V3;
  exact(value, "policy,eventPolicy,eventPolicyHash,msPerDriveMinute,maxReroutes,xpBase,xpPer100Km," + (v2 ? "minRouteOptions," : "") + "options");
  const minOptions = v2 ? safe(value.minRouteOptions, 2) : 2;
  if (!ROUTE_CHOICE_POLICIES.includes(value.policy) || minOptions < 1 || safe(value.msPerDriveMinute, 3600000) < 1 || safe(value.maxReroutes, MAX_REROUTES_LIMIT) < 0 ||
      !Array.isArray(value.options) || value.options.length < minOptions || value.options.length > ROUTE_KINDS.length) invalid();
  requireRoadEventPolicy(value.eventPolicy, value.eventPolicyHash);
  safe(value.xpBase); safe(value.xpPer100Km);
  const route = terms.route, routing = terms.routing;
  const kinds = new Set<string>();
  (value.options as DocumentData[]).forEach(o => {
    exact(o, "routeId,kind,nodeIds,edgeIds,distanceKm,motorwayKm,mountainPass,driveMinutes,durationMs,xp,settlement");
    const match = OPTION_ROUTE_ID.exec(typeof o.routeId === "string" ? o.routeId : "");
    if (!match || match[3] !== o.kind || kinds.has(o.kind) || `rt-${match[1]}-${match[2]}-shortest` !== route.id ||
        !Array.isArray(o.nodeIds) || o.nodeIds.length < 2 || o.nodeIds.length > MAX_ROUTE_NODES || !Array.isArray(o.edgeIds) ||
        o.edgeIds.length !== o.nodeIds.length - 1 || o.nodeIds[0] !== route.originCityId || o.nodeIds[o.nodeIds.length - 1] !== route.destinationCityId ||
        typeof o.mountainPass !== "boolean" || safe(o.motorwayKm) > safe(o.distanceKm) || safe(o.driveMinutes) < 1 ||
        o.durationMs !== o.driveMinutes * value.msPerDriveMinute || safe(o.xp) !== value.xpBase + Math.floor(o.distanceKm * value.xpPer100Km / 100) ||
        (v2 && !withinDetourCap(route.distance, o.distanceKm))) invalid();
    for (const id of [...o.nodeIds, ...o.edgeIds]) versionId(id);
    validateCostQuote(o.settlement, terms.reward);
    kinds.add(o.kind);
  });
  // Every option is a real path of its kind on the pinned network (the source copy; v3 terms pin its hash).
  if (!routing || routing.networkVersion !== TR_ROAD_NETWORK_VERSION || routing.networkHash !== trRoadNetworkDigest()) invalid();
  const network = trRoadNetwork(), paths = distinctPaths(network, route.originCityId, route.destinationCityId);
  for (const o of value.options as RouteOption[]) {
    const path = paths.find(p => p.kind === o.kind), facts = pathFacts(network, o.nodeIds, o.edgeIds);
    if (!path || path.edgeIds.join(",") !== o.edgeIds.join(",") || facts.distanceKm !== o.distanceKm || facts.motorwayKm !== o.motorwayKm ||
        facts.driveMinutes !== o.driveMinutes || facts.mountainPass !== o.mountainPass) invalid();
  }
  const order = (value.options as RouteOption[]).map(o => ROUTE_KINDS.indexOf(o.kind));
  if (order.some((k, i) => i > 0 && k <= order[i - 1]!)) invalid();
  const first = value.options[0] as DocumentData;
  // FB8: a route_choice_v3 offer only pins meaningful options (checked from the pinned facts and cost quotes).
  if (v3) for (const o of (value.options as RouteOption[]).slice(1)) {
    if (!meaningfulOption(o.kind, terms.reward, { driveMinutes: first.driveMinutes, net: first.settlement.netReward },
      { driveMinutes: o.driveMinutes, net: o.settlement.netReward })) invalid();
  }
  if (first.kind !== "shortest" || first.routeId !== route.id || first.distanceKm !== route.distance || !routing ||
      first.nodeIds.join(",") !== routing.nodeIds.join(",") || first.edgeIds.join(",") !== routing.edgeIds.join(",") ||
      first.motorwayKm !== routing.motorwayKm || first.driveMinutes !== routing.driveMinutes || first.durationMs !== routing.durationMs ||
      first.xp !== routing.xp || first.mountainPass !== routing.mountainPass) invalid();
  return value as RouteChoice;
}

// ---- Deliveries: plan legs, current route, schedule --------------------------------------------------------------------

export type PlanLeg = { routeId: string; fromNodeIndex: number; startedAtMs: number };
export type Plan = { policy: typeof ROUTE_PLAN_POLICY; legs: PlanLeg[] };
export function validatePlan(value: DocumentData | undefined, maxReroutes: number): Plan {
  exact(value, "policy,legs");
  if (value.policy !== ROUTE_PLAN_POLICY || !Array.isArray(value.legs) || value.legs.length < 1 || value.legs.length > maxReroutes + 1) invalid();
  const legs = (value.legs as DocumentData[]).map(l => {
    exact(l, "routeId,fromNodeIndex,startedAtMs");
    if (typeof l.routeId !== "string" || !REROUTE_ROUTE_ID.test(l.routeId)) invalid();
    return { routeId: l.routeId, fromNodeIndex: safe(l.fromNodeIndex, MAX_ROUTE_NODES), startedAtMs: safe(l.startedAtMs, 253402300799999) };
  });
  if (legs[0]!.fromNodeIndex !== 0) invalid();
  return { policy: ROUTE_PLAN_POLICY, legs };
}
export function firstLeg(routeId: string, startedAtMs: number): Plan {
  return { policy: ROUTE_PLAN_POLICY, legs: [{ routeId, fromNodeIndex: 0, startedAtMs }] };
}

export type Delay = { edgeIndex: number; event: RoadEvent; appliedAt: number; extraMs: number };
export type Schedule = { nodeTimes: number[]; delays: Delay[]; arrival: number };
/** Timing of a node sequence driven in legs. Each edge takes driveMinutes × msPerDriveMinute, plus the extra minutes of the event
 * active on it at the server time the vehicle enters it. Events on edges entered after `knownAt` are not applied (not known yet).
 * halt (ROAD_MOMENTS_CONTRACT): an answered moment's time goes on the first edge entered after the answer; time made up is taken from
 * the following edges, none of which then takes less than half its base drive. */
export function schedule(network: RoadNetwork, nodeIds: string[], edgeIds: string[], legs: PlanLeg[], msPerDriveMinute: number, knownAt: number,
  eventPolicy: RoadEventPolicy = "road_events_v1", halt: RoadHalt | null = null): Schedule {
  const byId = edgeIndexOf(network), nodeTimes = new Array<number>(nodeIds.length).fill(0), delays: Delay[] = [];
  let pending = halt?.extraMs ?? 0;
  legs.forEach((leg, k) => {
    const end = k + 1 < legs.length ? legs[k + 1]!.fromNodeIndex : nodeIds.length - 1;
    if (end < leg.fromNodeIndex || end > nodeIds.length - 1) invalid();
    let t = leg.startedAtMs; nodeTimes[leg.fromNodeIndex] = t;
    for (let i = leg.fromNodeIndex; i < end; i++) {
      const edge = byId.get(edgeIds[i]!);
      if (!edge) invalid();
      const event = t <= knownAt ? activeEventAt(network.version, edge, t, eventPolicy) : null;
      const extraMs = event ? event.extraMinutes * msPerDriveMinute : 0;
      if (event) delays.push({ edgeIndex: i, event, appliedAt: t, extraMs });
      const drive = edge.driveMinutes * msPerDriveMinute;
      let wait = 0;
      if (pending !== 0 && t > halt!.atMs) {
        wait = pending > 0 ? pending : 0 - Math.min(-pending, Math.max(0, drive + extraMs - Math.ceil(drive / 2)));
        pending -= wait;
      }
      t = safe(t + drive + extraMs + wait, 253402300799999);
      nodeTimes[i + 1] = t;
    }
  });
  return { nodeTimes, delays, arrival: nodeTimes[nodeIds.length - 1]! };
}
/**
 * İ10 upcomingEvent (ROUTE_CHOICE_CONTRACT "İ10 eki", getMyDeliveries): on the current route, the first edge the vehicle has not
 * entered yet (entry in the known schedule > now) whose event is active now and is not a clear road (a good surprise, not an event).
 * continueArrivalDeltaMs previews that event's extra time if the vehicle keeps its route (0 when it ends before the planned entry);
 * the real delay is still decided when the vehicle enters the edge. Null when there is no such event (the field is not written).
 */
export function upcomingEventDto(network: RoadNetwork, route: Pick<CurrentRoute, "edgeIds" | "legs" | "rerouteCount">, known: Schedule,
  now: number, msPerDriveMinute: number, maxReroutes: number, eventPolicy: RoadEventPolicy) {
  const byId = edgeIndexOf(network);
  for (let i = route.legs[route.legs.length - 1]!.fromNodeIndex; i < route.edgeIds.length; i++) {
    const enterAt = known.nodeTimes[i]!;
    if (enterAt <= now) continue;
    const edge = byId.get(route.edgeIds[i]!);
    if (!edge) invalid();
    const event = activeEventAt(network.version, edge, now, eventPolicy);
    if (!event || event.type === "clear_road") continue;
    const placeKey = placeKeyForEdge(edge.id);
    return { eventId: event.eventId, edgeId: edge.id, ...(placeKey ? { placeKey } : {}), enterInMs: enterAt - now,
      reroutesLeft: Math.max(0, maxReroutes - route.rerouteCount),
      continueArrivalDeltaMs: event.endsAt <= enterAt ? 0 : event.extraMinutes * msPerDriveMinute };
  }
  return null;
}
// ---- İ10 quest facts (DAILY_QUESTS_CONTRACT "İ10 eki"); "event" means every road event except clear_road ----------------

/** Edges among `edgeIds` with a road event active at `now` (clear roads are good surprises, not events). */
export function eventEdgesAt(network: RoadNetwork, edgeIds: readonly string[], now: number, eventPolicy: RoadEventPolicy): Set<string> {
  const byId = edgeIndexOf(network), out = new Set<string>();
  for (const id of edgeIds) {
    const edge = byId.get(id);
    if (!edge) invalid();
    const event = activeEventAt(network.version, edge, now, eventPolicy);
    if (event && event.type !== "clear_road") out.add(id);
  }
  return out;
}
/** avoid_event at startDelivery: the started route has no event now and at least one other option of the contract has one. */
export function startAvoidsEvent(network: RoadNetwork, options: readonly { routeId: string; edgeIds: readonly string[] }[], routeId: string,
  now: number, eventPolicy: RoadEventPolicy): boolean {
  const chosen = options.find(o => o.routeId === routeId);
  if (!chosen) invalid();
  if (eventEdgesAt(network, chosen.edgeIds, now, eventPolicy).size > 0) return false;
  return options.some(o => o.routeId !== routeId && eventEdgesAt(network, o.edgeIds, now, eventPolicy).size > 0);
}
/** Edges of the current route the vehicle has not entered at `now` (entry in the known schedule after now), from the current leg on. */
export function notEnteredEdges(route: Pick<CurrentRoute, "edgeIds" | "legs">, known: Schedule, now: number): string[] {
  const out: string[] = [];
  for (let i = route.legs[route.legs.length - 1]!.fromNodeIndex; i < route.edgeIds.length; i++) if (known.nodeTimes[i]! > now) out.push(route.edgeIds[i]!);
  return out;
}
/** reroute_event at rerouteDelivery: the old not-entered road has an event now and the new remaining road contains none of its edges. */
export function rerouteAvoidsEvent(network: RoadNetwork, aheadEdgeIds: readonly string[], newRemainingEdgeIds: readonly string[], now: number,
  eventPolicy: RoadEventPolicy): boolean {
  const evented = eventEdgesAt(network, aheadEdgeIds, now, eventPolicy);
  if (evented.size === 0) return false;
  return !newRemainingEdgeIds.some(id => evented.has(id));
}
/** winter_pass at claimDeliveryReward: the final (rerouted) route crosses a mountain pass and the delivery started in winter under its
 * own event policy (Turkish time, December–March). */
export function winterPassDelivery(route: { facts: Pick<RoadPath, "mountainPass">; legs: readonly PlanLeg[] }, eventPolicy: RoadEventPolicy): boolean {
  return route.facts.mountainPass && isWinter(route.legs[0]!.startedAtMs, eventPolicy);
}

/** ROAD_MOMENTS_CONTRACT: time a vehicle can still make up at `now`, half the base drive of every edge it has not entered. */
export function spareTime(network: RoadNetwork, route: Pick<CurrentRoute, "edgeIds" | "legs">, known: Schedule, now: number, msPerDriveMinute: number): number {
  const byId = edgeIndexOf(network);
  return notEnteredEdges(route, known, now).reduce((sum, id) => sum + Math.floor(byId.get(id)!.driveMinutes * msPerDriveMinute / 2), 0);
}
/** Last node reached at `time` (from the current leg's start node on). */
export function passedNodeIndex(s: Schedule, fromIndex: number, time: number): number {
  let index = fromIndex;
  for (let i = fromIndex + 1; i < s.nodeTimes.length && s.nodeTimes[i]! <= time; i++) index = i;
  return index;
}

export type CurrentRoute = { routeId: string; kind: RouteKind; nodeIds: string[]; edgeIds: string[]; facts: RoadPath; legs: PlanLeg[];
  rerouteCount: number; option: RouteOption };

export function parseRerouteId(routeId: string) {
  const match = REROUTE_ROUTE_ID.exec(routeId);
  return match ? { from: match[1]!, to: match[2]!, kind: match[3] as RouteKind } : null;
}

/** The remaining path a reroute leg asks for, or a ROUTE_NOT_AVAILABLE reason. */
export function reroutePath(network: RoadNetwork, current: { nodeIds: string[]; edgeIds: string[] }, passed: number, routeId: string) {
  const parsed = parseRerouteId(routeId);
  const destination = current.nodeIds[current.nodeIds.length - 1]!, from = current.nodeIds[passed]!;
  if (!parsed || passed >= current.nodeIds.length - 1 || parsed.from !== nodeKey(network, from) || parsed.to !== nodeKey(network, destination)) return null;
  const path = pathByKind(network, from, destination, parsed.kind);
  if (!path || path.edgeIds.join(",") === current.edgeIds.slice(passed).join(",") ||
      passed + path.nodeIds.length > MAX_ROUTE_NODES) return null;
  const nodeIds = [...current.nodeIds.slice(0, passed), ...path.nodeIds], edgeIds = [...current.edgeIds.slice(0, passed), ...path.edgeIds];
  return { kind: parsed.kind, nodeIds, edgeIds, facts: pathFacts(network, nodeIds, edgeIds) };
}

/** Re-derive the current route from the pinned options and the legs. Every reroute leg is re-validated against the schedule the
 * vehicle had at that leg's server time (last passed node, not yet arrived, a different path). Corrupt history fails closed. */
export function currentRoute(choice: RouteChoice, plan: Plan, network: RoadNetwork, halt: RoadHalt | null = null): CurrentRoute {
  const eventPolicy = requireRoadEventPolicy(choice.eventPolicy, choice.eventPolicyHash);
  if (plan.legs.length - 1 > choice.maxReroutes) invalid();
  const option = choice.options.find(o => o.routeId === plan.legs[0]!.routeId);
  if (!option) invalid();
  let nodeIds = option.nodeIds, edgeIds = option.edgeIds, kind: RouteKind = option.kind;
  pathFacts(network, nodeIds, edgeIds);
  for (let k = 1; k < plan.legs.length; k++) {
    const leg = plan.legs[k]!, previous = plan.legs.slice(0, k);
    if (leg.startedAtMs <= previous[k - 1]!.startedAtMs) invalid();
    const s = schedule(network, nodeIds, edgeIds, previous, choice.msPerDriveMinute, leg.startedAtMs, eventPolicy, halt);
    if (leg.startedAtMs >= s.arrival || passedNodeIndex(s, previous[k - 1]!.fromNodeIndex, leg.startedAtMs) !== leg.fromNodeIndex) invalid();
    const next = reroutePath(network, { nodeIds, edgeIds }, leg.fromNodeIndex, leg.routeId);
    if (!next) invalid();
    nodeIds = next.nodeIds; edgeIds = next.edgeIds; kind = next.kind;
  }
  return { routeId: plan.legs[plan.legs.length - 1]!.routeId, kind, nodeIds, edgeIds, facts: pathFacts(network, nodeIds, edgeIds),
    legs: plan.legs, rerouteCount: plan.legs.length - 1, option };
}

/** Terms as they apply to this route: the job's terms with the route's id, routing, cost quote and warehouse bonus. For the shortest
 * option without a reroute this equals the offer's terms exactly. Reward, cargo, cities and job distance never change. */
export function effectiveTerms(terms: ContractTerms, route: { routeId: string; kind: RouteKind; facts: RoadPath }, settlement: CostQuote): ContractTerms {
  const choice = terms.routeChoice, routing = terms.routing;
  if (!choice || !routing || !terms.warehouse || terms.coldChain === undefined) invalid();
  validateCostQuote(settlement, terms.reward);
  const f = route.facts;
  return { ...terms, route: { ...terms.route, id: route.routeId },
    routing: { networkVersion: routing.networkVersion, networkHash: routing.networkHash, kind: route.kind, nodeIds: [...f.nodeIds], edgeIds: [...f.edgeIds],
      motorwayKm: f.motorwayKm, mountainPass: f.mountainPass, driveMinutes: f.driveMinutes, durationMs: f.driveMinutes * choice.msPerDriveMinute,
      xp: routeXp(choice, f.distanceKm), distanceKm: f.distanceKm },
    settlement, warehouse: warehouseQuote(warehouseInputsOf(terms.warehouse), terms.route.originCityId, terms.coldChain, settlement.netReward) } as ContractTerms;
}
/** Effective terms of one offered option (accept DTO, contract read): no network needed. */
export function optionTerms(terms: ContractTerms, option: RouteOption): ContractTerms {
  return effectiveTerms(terms, { routeId: option.routeId, kind: option.kind, facts: option }, option.settlement);
}
export function optionFor(terms: ContractTerms, routeId: string): RouteOption {
  const option = terms.routeChoice?.options.find(o => o.routeId === routeId);
  if (!option) throw new CommandError("ROUTE_NOT_AVAILABLE");
  return option;
}
/** Cost quote of a reroute's whole (composite) route; null when it would no longer earn more than it costs. */
export function rerouteQuote(costs: CostCatalog, terms: ContractTerms, routeId: string, facts: RoadPath): CostQuote | null {
  if (!routeProfitable(costs, terms.reward, facts)) return null;
  return makeCostQuote(costs, terms.templateId, routeId, terms.cargo.id, terms.reward, facts);
}

/** İ3: ids of the road events active now on a route's edges (the source network; a route-choice contract pins its hash). */
export function eventIdsOnRoute(terms: ContractTerms, now: number): ((edgeIds: string[]) => string[]) | undefined {
  const on = eventsOnRoute(terms, now);
  return on ? edgeIds => on(edgeIds).map(e => e.eventId) : undefined;
}

/** Görev 8: the road events active now on a route's edges, in edge order, with their (clamped) extraMinutes. */
export function eventsOnRoute(terms: ContractTerms, now: number): ((edgeIds: string[]) => RoadEvent[]) | undefined {
  if (!terms.routeChoice) return undefined;
  if (terms.routing?.networkVersion !== TR_ROAD_NETWORK_VERSION || terms.routing.networkHash !== trRoadNetworkDigest()) invalid();
  const network = trRoadNetwork(), edges = new Map(network.edges.map(e => [e.id, e])), policy = terms.routeChoice.eventPolicy;
  return edgeIds => edgeIds.flatMap(id => { const edge = edges.get(id); if (!edge) invalid(); const e = activeEventAt(network.version, edge, now, policy); return e ? [e] : []; });
}

