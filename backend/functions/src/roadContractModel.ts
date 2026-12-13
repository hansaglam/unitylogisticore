import { DocumentData } from "firebase-admin/firestore";
import { configHash, EconomyConfig, exact, invalid, safe, versionId } from "./economyModel";
import { Selection, validateSelection } from "./fleet";
import { digest, LogisticsCatalog } from "./logisticsModel";
import type { CostCatalog } from "./operatingCosts";
import { makeCostQuote } from "./operatingCosts";
import { canonicalCityId, pathByKind, pickRoute, ROAD_ROUTE_KIND, ROAD_ROUTE_VERIFICATION, RoadNetwork, routeCandidates } from "./roadNetworkModel";
import { RoadEventPolicy, requireRoadEventPolicy } from "./roadEventsModel";
import { ChoiceParams, makeRouteChoice, MAX_REROUTES_LIMIT, MAX_ROUTE_NODES, offerablePaths, ROUTE_CHOICE_PICK_DOMAIN, ROUTE_CHOICE_POLICIES,
  RouteChoice, RouteChoicePolicy } from "./routePlanModel";
import { premiumPolicy } from "./speedPremium";
import { WAREHOUSE_BONUS_POLICY, WarehouseInputs, warehouseQuote } from "./warehouseBonus";

/**
 * İ2 network-driven contract catalog (CONTRACT_CONTRACT "İ2 eki"). schemaVersion 2 with `roadNetwork` instead of `routes`:
 * every slot's route is picked on the road network, and reward, costs, drive time and XP are computed from it.
 * Formula shape unchanged: reward = quantity × rewardPerUnit (rewardPerUnit now comes from the route length).
 */
export { MAX_ROUTE_NODES };

function rewardFor(quantity: number, perUnitPerKmMilli: number, km: number, maximum: number): number {
  const perUnit = Math.floor(safe(perUnitPerKmMilli) * safe(km) / 1000);
  safe(perUnit);
  return safe(quantity * perUnit, maximum);
}

export function validateRoadContractConfig(data: DocumentData | undefined, version: string, logistics: LogisticsCatalog, economy: EconomyConfig) {
  exact(data, "schemaVersion,version,approval,logisticsVersion,logisticsHash,economyVersion,economyHash,epochDurationMs,offerTtlMs,maxOffers,maxAcceptedPerEpoch,roadNetwork,cargo,templates,costCatalogVersion,costCatalogHash,warehouseBonusPolicy");
  if (data.schemaVersion !== 2 || data.version !== versionId(version) || data.approval !== "synthetic_emulator_only" ||
      logistics.schemaVersion !== 2 || data.logisticsVersion !== logistics.version || data.logisticsHash !== digest(logistics) ||
      data.economyVersion !== economy.version || data.economyHash !== configHash(economy) || data.warehouseBonusPolicy !== WAREHOUSE_BONUS_POLICY) invalid();
  if (safe(data.epochDurationMs, 604800000) < 1 || safe(data.offerTtlMs, data.epochDurationMs) < 1 ||
      safe(data.maxOffers, 5) < 1 || safe(data.maxAcceptedPerEpoch, data.maxOffers) < 1) invalid();
  const r = data.roadNetwork;
  // İ3 (ROUTE_CHOICE_CONTRACT §1): a route-choice catalog adds routePolicy, eventPolicy, eventPolicyHash and maxReroutes.
  const choice = r && Object.hasOwn(r, "routePolicy");
  exact(r, "version,hash,routeKind,msPerDriveMinute,minDurationMs,maxDurationMs" + (choice ? ",routePolicy,eventPolicy,eventPolicyHash,maxReroutes" : ""));
  if (typeof r.hash !== "string" || !/^[a-f0-9]{64}$/.test(r.hash) || r.routeKind !== ROAD_ROUTE_KIND ||
      safe(r.msPerDriveMinute, 3600000) < 1 || safe(r.minDurationMs, 604800000) < 1 || safe(r.maxDurationMs, 604800000) < r.minDurationMs) invalid();
  if (choice) {
    if (!ROUTE_CHOICE_POLICIES.includes(r.routePolicy)) invalid();
    requireRoadEventPolicy(r.eventPolicy, r.eventPolicyHash); safe(r.maxReroutes, MAX_REROUTES_LIMIT);
  }
  // İ6 (ROUTE_CHOICE_CONTRACT "İ6 eki"): a route_choice_v2 (FB8: or v3) catalog's templates carry minRouteOptions (1 or 2).
  const v2 = choice && premiumPolicy(r.routePolicy);
  const roadNetwork = { version: versionId(r.version), hash: r.hash as string, routeKind: ROAD_ROUTE_KIND,
    msPerDriveMinute: r.msPerDriveMinute as number, minDurationMs: r.minDurationMs as number, maxDurationMs: r.maxDurationMs as number,
    ...(choice ? { routePolicy: r.routePolicy as RouteChoicePolicy, eventPolicy: r.eventPolicy as RoadEventPolicy, eventPolicyHash: r.eventPolicyHash as string,
      maxReroutes: r.maxReroutes as number } : {}) } as { version: string; hash: string; routeKind: typeof ROAD_ROUTE_KIND; msPerDriveMinute: number;
      minDurationMs: number; maxDurationMs: number; routePolicy?: RouteChoicePolicy; eventPolicy?: RoadEventPolicy; eventPolicyHash?: string; maxReroutes?: number };
  for (const list of [data.cargo, data.templates]) if (!Array.isArray(list) || list.length < 1 || list.length > 5) invalid();
  const cargo = (data.cargo as DocumentData[]).map(c => {
    exact(c, "id,unit,capability"); return { id: versionId(c.id), unit: versionId(c.unit), capability: versionId(c.capability) };
  });
  const templates = (data.templates as DocumentData[]).map(t => {
    exact(t, "id,originCityId,minKm,maxKm,cargoId,quantity,rewardPerUnitPerKmMilli,xpBase,xpPer100Km,minLevel,truckCapability,driverCapability,trailerCapability,coldChain" +
      (v2 ? ",minRouteOptions" : ""));
    if (v2 && t.minRouteOptions !== 1 && t.minRouteOptions !== 2) invalid();
    if (!cargo.some(c => c.id === t.cargoId) || safe(t.quantity) < 1 || safe(t.minLevel, economy.thresholds.length) < 1 ||
        safe(t.minKm, 5000) < 1 || safe(t.maxKm, 5000) < t.minKm || safe(t.rewardPerUnitPerKmMilli, 1000000) < 1 ||
        typeof t.coldChain !== "boolean") invalid();
    safe(t.xpBase, economy.maxXp); safe(t.xpPer100Km, economy.maxXp);
    rewardFor(t.quantity, t.rewardPerUnitPerKmMilli, t.maxKm, economy.maxBalance);
    return { id: versionId(t.id), originCityId: versionId(t.originCityId), minKm: t.minKm as number, maxKm: t.maxKm as number,
      cargoId: t.cargoId as string, quantity: t.quantity as number, rewardPerUnitPerKmMilli: t.rewardPerUnitPerKmMilli as number,
      xpBase: t.xpBase as number, xpPer100Km: t.xpPer100Km as number, minLevel: t.minLevel as number,
      truckCapability: versionId(t.truckCapability), driverCapability: versionId(t.driverCapability),
      trailerCapability: t.trailerCapability === null ? null : versionId(t.trailerCapability), coldChain: t.coldChain as boolean,
      ...(v2 ? { minRouteOptions: t.minRouteOptions as number } : {}) } as { id: string; originCityId: string; minKm: number; maxKm: number;
      cargoId: string; quantity: number; rewardPerUnitPerKmMilli: number; xpBase: number; xpPer100Km: number; minLevel: number;
      truckCapability: string; driverCapability: string; trailerCapability: string | null; coldChain: boolean; minRouteOptions?: number };
  });
  if (templates.length > data.maxOffers) invalid();
  for (const list of [cargo, templates]) if (new Set(list.map(e => e.id)).size !== list.length) invalid();
  const costCatalogVersion = versionId(data.costCatalogVersion);
  if (typeof data.costCatalogHash !== "string" || !/^[a-f0-9]{64}$/.test(data.costCatalogHash)) invalid();
  return { schemaVersion: 2 as const, costCatalogVersion, costCatalogHash: data.costCatalogHash as string, warehouseBonusPolicy: WAREHOUSE_BONUS_POLICY,
    version, approval: "synthetic_emulator_only" as const, logisticsVersion: logistics.version, logisticsHash: digest(logistics),
    economyVersion: economy.version, economyHash: configHash(economy), epochDurationMs: data.epochDurationMs as number,
    offerTtlMs: data.offerTtlMs as number, maxOffers: data.maxOffers as number, maxAcceptedPerEpoch: data.maxAcceptedPerEpoch as number,
    roadNetwork, cargo, templates };
}
export type RoadContractConfig = ReturnType<typeof validateRoadContractConfig>;

/** The pinned network must be the one the config names, and every template must have at least one candidate pair
 * (İ3: one with at least two route options, which needs the cost catalog). */
export function assertRoadConfigOnNetwork(config: RoadContractConfig, network: RoadNetwork, costs?: CostCatalog, maxXp = Number.MAX_SAFE_INTEGER) {
  if (network.version !== config.roadNetwork.version) invalid();
  for (let slot = 0; slot < config.templates.length; slot++) {
    const t = config.templates[slot]!;
    if (t.originCityId !== "any" && !network.cities.some(c => c.id === t.originCityId)) invalid();
    const filter = choiceFilter(config, slot, network, costs, maxXp);
    if (routeCandidates(network, t.originCityId, t.minKm, t.maxKm).filter(c => !filter || filter.accept(c.originCityId, c.destinationCityId)).length < 1) invalid();
  }
}
function choiceParams(config: RoadContractConfig, slot: number, maxXp: number): ChoiceParams | undefined {
  const n = config.roadNetwork, t = config.templates[slot]!;
  return n.routePolicy ? { msPerDriveMinute: n.msPerDriveMinute, minDurationMs: n.minDurationMs, maxDurationMs: n.maxDurationMs,
    maxReroutes: n.maxReroutes!, xpBase: t.xpBase, xpPer100Km: t.xpPer100Km, maxXp, routePolicy: n.routePolicy, eventPolicy: n.eventPolicy!,
    minOptions: t.minRouteOptions ?? 2 } : undefined;
}
/** İ3 candidate rule: a pair is offered only when it has at least two valid route options for this template's reward
 * (İ6: at least the template's minRouteOptions). */
function choiceFilter(config: RoadContractConfig, slot: number, network: RoadNetwork, costs: CostCatalog | undefined, maxXp: number) {
  const params = choiceParams(config, slot, maxXp), t = config.templates[slot]!;
  if (!params) return undefined;
  if (!costs) invalid();
  return { domain: ROUTE_CHOICE_PICK_DOMAIN, accept: (o: string, d: string) => {
    const reward = rewardFor(t.quantity, t.rewardPerUnitPerKmMilli, shortestKm(network, o, d), Number.MAX_SAFE_INTEGER);
    return offerablePaths(network, o, d, params, costs, reward).length > 0;
  } };
}

function shortestKm(network: RoadNetwork, o: string, d: string): number {
  const path = pathByKind(network, o, d, "shortest");
  if (!path) invalid();
  return path.distanceKm;
}

export type RoadContext = { companyId: string; epoch: number; network: RoadNetwork; networkHash: string };

export function makeRoadTerms(config: RoadContractConfig, slot: number, assets: Selection, economy: EconomyConfig,
  costs: CostCatalog | undefined, warehouse: WarehouseInputs | undefined, road: RoadContext | undefined) {
  const template = config.templates[slot];
  if (!template || !road || !costs || !warehouse || road.networkHash !== config.roadNetwork.hash ||
      costs.version !== config.costCatalogVersion || digest(costs) !== config.costCatalogHash) invalid();
  const route = pickRoute(road.network, template.originCityId, template.minKm, template.maxKm, road.companyId, road.epoch, slot,
    choiceFilter(config, slot, road.network, costs, economy.maxXp));
  const reward = rewardFor(template.quantity, template.rewardPerUnitPerKmMilli, route.distanceKm, economy.maxBalance);
  if (reward < 1) invalid();
  const n = config.roadNetwork;
  const durationMs = Math.min(n.maxDurationMs, Math.max(n.minDurationMs, safe(route.driveMinutes * n.msPerDriveMinute)));
  const xp = safe(template.xpBase + Math.floor(route.distanceKm * template.xpPer100Km / 100), economy.maxXp);
  const params = choiceParams(config, slot, economy.maxXp);
  // İ3: 2–3 route options; the top-level route stays the shortest one (the default when no routeId is sent).
  const routeChoice: RouteChoice | undefined = params ? makeRouteChoice(road.network, route.originCityId, route.destinationCityId, params, costs,
    { templateId: template.id, cargoId: template.cargoId, reward }) : undefined;
  const routing = { networkVersion: n.version, networkHash: n.hash, kind: ROAD_ROUTE_KIND, nodeIds: route.nodeIds, edgeIds: route.edgeIds,
    motorwayKm: route.motorwayKm, mountainPass: route.mountainPass, driveMinutes: route.driveMinutes, durationMs, xp,
    ...(routeChoice ? { distanceKm: route.distanceKm } : {}) } as { networkVersion: string; networkHash: string; kind: string; nodeIds: string[];
      edgeIds: string[]; motorwayKm: number; mountainPass: boolean; driveMinutes: number; durationMs: number; xp: number; distanceKm?: number };
  const settlement = makeCostQuote(costs, template.id, route.routeId, template.cargoId, reward,
    { distanceKm: route.distanceKm, motorwayKm: route.motorwayKm, driveMinutes: route.driveMinutes });
  if (routeChoice && digest(routeChoice.options[0]!.settlement) !== digest(settlement)) invalid();
  const inputs: WarehouseInputs = { ...warehouse, facilityCityId: warehouse.facilityCityId === null ? null : canonicalCityId(warehouse.facilityCityId) };
  return {
    settlement, coldChain: template.coldChain, warehouse: warehouseQuote(inputs, route.originCityId, template.coldChain, settlement.netReward),
    templateId: template.id,
    route: { id: route.routeId, originCityId: route.originCityId, destinationCityId: route.destinationCityId, distance: route.distanceKm,
      unit: "km", verification: ROAD_ROUTE_VERIFICATION as typeof ROAD_ROUTE_VERIFICATION },
    routing, cargo: config.cargo.find(c => c.id === template.cargoId)!, quantity: template.quantity, reward,
    currency: economy.currency, scale: economy.scale, minLevel: template.minLevel,
    requirements: { truck: template.truckCapability, driver: template.driverCapability, trailer: template.trailerCapability },
    candidateAssets: validateSelection(assets), configVersion: config.version, configHash: digest(config),
    logisticsVersion: config.logisticsVersion, logisticsHash: config.logisticsHash, economyVersion: config.economyVersion, economyHash: config.economyHash,
    ...(routeChoice ? { routeChoice } : {}),
  };
}
export type RoadTerms = ReturnType<typeof makeRoadTerms>;
export type Routing = RoadTerms["routing"];

/** Structural check of a pinned routing block (the full re-derivation runs on accept). */
export function validateRouting(value: DocumentData | undefined, route: DocumentData, choice = false): Routing {
  exact(value, "networkVersion,networkHash,kind,nodeIds,edgeIds,motorwayKm,mountainPass,driveMinutes,durationMs,xp" + (choice ? ",distanceKm" : ""));
  if (choice && value.distanceKm !== route.distance) invalid();
  versionId(value.networkVersion);
  if (typeof value.networkHash !== "string" || !/^[a-f0-9]{64}$/.test(value.networkHash) || value.kind !== ROAD_ROUTE_KIND ||
      !Array.isArray(value.nodeIds) || value.nodeIds.length < 2 || value.nodeIds.length > MAX_ROUTE_NODES ||
      !Array.isArray(value.edgeIds) || value.edgeIds.length !== value.nodeIds.length - 1 || typeof value.mountainPass !== "boolean" ||
      route.verification !== ROAD_ROUTE_VERIFICATION || route.unit !== "km" || !/^rt-\d{2}-\d{2}-shortest$/.test(route.id) ||
      value.nodeIds[0] !== route.originCityId || value.nodeIds[value.nodeIds.length - 1] !== route.destinationCityId ||
      safe(value.motorwayKm) > safe(route.distance) || safe(value.driveMinutes) < 1 || safe(value.durationMs, 604800000) < 1) invalid();
  for (const id of [...value.nodeIds, ...value.edgeIds]) versionId(id);
  safe(value.xp);
  return value as Routing;
}

/** Public read fields (CONTRACT_CONTRACT İ2 eki): distanceKm always, routing only for network-built contracts. */
export function routeDto(terms: { route: { id: string; distance: number }; routing?: Routing }) {
  const r = terms.routing;
  return { distanceKm: terms.route.distance, ...(r ? { routing: { routeId: terms.route.id, kind: r.kind, networkVersion: r.networkVersion,
    nodeIds: [...r.nodeIds], edgeIds: [...r.edgeIds], distanceKm: terms.route.distance, motorwayKm: r.motorwayKm, mountainPass: r.mountainPass,
    driveMinutes: r.driveMinutes, durationMs: r.durationMs } } : {}) };
}
