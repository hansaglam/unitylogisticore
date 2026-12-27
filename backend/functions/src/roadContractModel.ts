import { DocumentData } from "firebase-admin/firestore";
import { configHash, EconomyConfig, exact, invalid, safe, versionId } from "./economyModel";
import { Selection, validateSelection } from "./fleet";
import { digest, LogisticsCatalog } from "./logisticsModel";
import type { CityCargo } from "./cityCargo";
import type { CostCatalog } from "./operatingCosts";
import { makeCostQuote } from "./operatingCosts";
import { canonicalCityId, legacyCityId, pathByKind, pickForcedRoute, pickFreshRoute, pickRoute, ROAD_ROUTE_KIND, ROAD_ROUTE_VERIFICATION, RoadNetwork, routeCandidates } from "./roadNetworkModel";
import { RoadEventPolicy, requireRoadEventPolicy } from "./roadEventsModel";
import { ChoiceParams, makeRouteChoice, MAX_REROUTES_LIMIT, MAX_ROUTE_NODES, offerablePaths, ROUTE_CHOICE_PICK_DOMAIN, ROUTE_CHOICE_POLICIES,
  RouteChoice, RouteChoicePolicy } from "./routePlanModel";
import { premiumPolicy } from "./speedPremium";
import { MAX_POOL_SLOTS, OfferPool, RecentList, RouteVariety, ROUTE_VARIETY_POLICY, sortedIds, validateOfferPool } from "./offerPoolModel";
import { WAREHOUSE_BONUS_POLICY, WarehouseInputs, warehouseQuote } from "./warehouseBonus";
import { catalogApproval, CatalogApproval } from "./runtimeEnvironment";

/**
 * İ2 network-driven contract catalog (CONTRACT_CONTRACT "İ2 eki"). schemaVersion 2 with `roadNetwork` instead of `routes`:
 * every slot's route is picked on the road network, and reward, costs, drive time and XP are computed from it.
 * Formula shape unchanged: reward = quantity × rewardPerUnit (rewardPerUnit now comes from the route length).
 */
export { MAX_ROUTE_NODES };

/** FB12 (CONTRACT_CONTRACT "FB12 eki"): a catalog with `cargoDraw` draws each offer's cargo and quantity from its template's
 * `cargoOptions`. The template's own cargoId and quantity stay the pay basis (reward = quantity × perUnit), so pay is unchanged. */
export const CARGO_DRAW_POLICY = "cargo_draw_v1";
export const CARGO_DRAW_DOMAIN = "cargo_draw_v1";
/** City character (CONTRACT_CONTRACT "Şehir karakteri eki"): cargo_draw_v1 plus `cityCargo`; the typical cargo of the city the job
 * leaves is drawn with `typicalShareBps`, the slot's other options share the rest equally. */
export const CARGO_DRAW_POLICY_V2 = "cargo_draw_v2";
export const CARGO_DRAW_DOMAIN_V2 = "cargo_draw_v2";
const MAX_CARGO_CITIES = 100;
const MAX_DRAW_CARGO = 16, MAX_CARGO_OPTIONS = 8;
type CargoOption = { cargoId: string; minQuantity: number; maxQuantity: number };

function rewardFor(quantity: number, perUnitPerKmMilli: number, km: number, maximum: number): number {
  const perUnit = Math.floor(safe(perUnitPerKmMilli) * safe(km) / 1000);
  safe(perUnit);
  return safe(quantity * perUnit, maximum);
}

export function validateRoadContractConfig(data: DocumentData | undefined, version: string, logistics: LogisticsCatalog, economy: EconomyConfig) {
  exact(data, "schemaVersion,version,approval,logisticsVersion,logisticsHash,economyVersion,economyHash,epochDurationMs,offerTtlMs,maxOffers,maxAcceptedPerEpoch,roadNetwork,cargo,templates,costCatalogVersion,costCatalogHash,warehouseBonusPolicy" +
    (data && Object.hasOwn(data, "cargoDraw") ? ",cargoDraw" : "") + (data && Object.hasOwn(data, "offerPool") ? ",offerPool" : ""));
  // "Tır sayısıyla büyüyen havuz eki": a catalog with offerPool holds one template per slot of its largest pool.
  const grows = Object.hasOwn(data, "offerPool"), maxTemplates = grows ? MAX_POOL_SLOTS : 5;
  const draw = Object.hasOwn(data, "cargoDraw");
  if (data.schemaVersion !== 2 || data.version !== versionId(version) || data.approval !== catalogApproval() ||
      logistics.schemaVersion !== 2 || data.logisticsVersion !== logistics.version || data.logisticsHash !== digest(logistics) ||
      data.economyVersion !== economy.version || data.economyHash !== configHash(economy) || data.warehouseBonusPolicy !== WAREHOUSE_BONUS_POLICY) invalid();
  if (safe(data.epochDurationMs, 604800000) < 1 || safe(data.offerTtlMs, data.epochDurationMs) < 1 ||
      safe(data.maxOffers, maxTemplates) < 1 || safe(data.maxAcceptedPerEpoch, data.maxOffers) < 1) invalid();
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
  // FB12: a cargo-draw catalog lists up to 16 cargo types (templates stay 1..5).
  if (!Array.isArray(data.cargo) || data.cargo.length < 1 || data.cargo.length > (draw ? MAX_DRAW_CARGO : 5) ||
      !Array.isArray(data.templates) || data.templates.length < 1 || data.templates.length > maxTemplates) invalid();
  const offerPool = grows ? validateOfferPool(data.offerPool, data.maxOffers) : undefined;
  if (offerPool && (data.templates.length !== data.maxOffers || data.maxAcceptedPerEpoch !== data.maxOffers)) invalid();
  const cargo = (data.cargo as DocumentData[]).map(c => {
    exact(c, "id,unit,capability"); return { id: versionId(c.id), unit: versionId(c.unit), capability: versionId(c.capability) };
  });
  const cargoDraw = draw ? validateCargoDraw(data.cargoDraw, cargo.map(c => c.id)) : undefined;
  const templates = (data.templates as DocumentData[]).map(t => {
    exact(t, "id,originCityId,minKm,maxKm,cargoId,quantity,rewardPerUnitPerKmMilli,xpBase,xpPer100Km,minLevel,truckCapability,driverCapability,trailerCapability,coldChain" +
      (v2 ? ",minRouteOptions" : "") + (draw ? ",cargoOptions" : ""));
    if (v2 && t.minRouteOptions !== 1 && t.minRouteOptions !== 2) invalid();
    if (!cargo.some(c => c.id === t.cargoId) || safe(t.quantity) < 1 || safe(t.minLevel, economy.thresholds.length) < 1 ||
        safe(t.minKm, 5000) < 1 || safe(t.maxKm, 5000) < t.minKm || safe(t.rewardPerUnitPerKmMilli, 1000000) < 1 ||
        typeof t.coldChain !== "boolean") invalid();
    safe(t.xpBase, economy.maxXp); safe(t.xpPer100Km, economy.maxXp);
    rewardFor(t.quantity, t.rewardPerUnitPerKmMilli, t.maxKm, economy.maxBalance);
    const cargoOptions = cargoDraw ? validateCargoOptions(t, cargoDraw, cargo, logistics) : undefined;
    if (cargoDraw?.policy === CARGO_DRAW_POLICY_V2 && (cargoOptions!.length < 2 ||
        cargoDraw.cityCargo.some(c => !cargoOptions!.some(o => o.cargoId === typicalFor(c, t.coldChain))))) invalid();
    return { id: versionId(t.id), originCityId: versionId(t.originCityId), minKm: t.minKm as number, maxKm: t.maxKm as number,
      cargoId: t.cargoId as string, quantity: t.quantity as number, rewardPerUnitPerKmMilli: t.rewardPerUnitPerKmMilli as number,
      xpBase: t.xpBase as number, xpPer100Km: t.xpPer100Km as number, minLevel: t.minLevel as number,
      truckCapability: versionId(t.truckCapability), driverCapability: versionId(t.driverCapability),
      trailerCapability: t.trailerCapability === null ? null : versionId(t.trailerCapability), coldChain: t.coldChain as boolean,
      ...(v2 ? { minRouteOptions: t.minRouteOptions as number } : {}), ...(cargoOptions ? { cargoOptions } : {}) } as { id: string; originCityId: string;
      minKm: number; maxKm: number; cargoId: string; quantity: number; rewardPerUnitPerKmMilli: number; xpBase: number; xpPer100Km: number; minLevel: number;
      truckCapability: string; driverCapability: string; trailerCapability: string | null; coldChain: boolean; minRouteOptions?: number;
      cargoOptions?: CargoOption[] };
  });
  if (templates.length > data.maxOffers) invalid();
  for (const list of [cargo, templates]) if (new Set(list.map(e => e.id)).size !== list.length) invalid();
  const costCatalogVersion = versionId(data.costCatalogVersion);
  if (typeof data.costCatalogHash !== "string" || !/^[a-f0-9]{64}$/.test(data.costCatalogHash)) invalid();
  return { schemaVersion: 2 as const, costCatalogVersion, costCatalogHash: data.costCatalogHash as string, warehouseBonusPolicy: WAREHOUSE_BONUS_POLICY,
    version, approval: catalogApproval(), logisticsVersion: logistics.version, logisticsHash: digest(logistics),
    economyVersion: economy.version, economyHash: configHash(economy), epochDurationMs: data.epochDurationMs as number,
    offerTtlMs: data.offerTtlMs as number, maxOffers: data.maxOffers as number, maxAcceptedPerEpoch: data.maxAcceptedPerEpoch as number,
    roadNetwork, cargo, templates, ...(cargoDraw ? { cargoDraw } : {}), ...(offerPool ? { offerPool } : {}) } as {
      schemaVersion: 2; costCatalogVersion: string; costCatalogHash: string; warehouseBonusPolicy: typeof WAREHOUSE_BONUS_POLICY; version: string;
      approval: CatalogApproval; logisticsVersion: string; logisticsHash: string; economyVersion: string; economyHash: string;
      epochDurationMs: number; offerTtlMs: number; maxOffers: number; maxAcceptedPerEpoch: number; roadNetwork: typeof roadNetwork;
      cargo: typeof cargo; templates: typeof templates; cargoDraw?: CargoDraw; offerPool?: OfferPool };
}
type CargoDraw = { policy: typeof CARGO_DRAW_POLICY; stepQuantity: number; coldCargoIds: string[] } |
  { policy: typeof CARGO_DRAW_POLICY_V2; stepQuantity: number; coldCargoIds: string[]; typicalShareBps: number; cityCargo: CityCargo[] };
const typicalFor = (c: CityCargo, coldChain: boolean) => coldChain ? c.coldCargoId : c.dryCargoId;
function validateCargoDraw(value: DocumentData | undefined, cargoIds: string[]): CargoDraw {
  const v2 = value?.policy === CARGO_DRAW_POLICY_V2;
  exact(value, "policy,stepQuantity,coldCargoIds" + (v2 ? ",typicalShareBps,cityCargo" : ""));
  if ((!v2 && value.policy !== CARGO_DRAW_POLICY) || safe(value.stepQuantity, 1000000) < 1 || !Array.isArray(value.coldCargoIds) ||
      value.coldCargoIds.length > MAX_DRAW_CARGO) invalid();
  const cold = (value.coldCargoIds as unknown[]).map(versionId);
  if (new Set(cold).size !== cold.length || cold.some(id => !cargoIds.includes(id))) invalid();
  if (!v2) return { policy: CARGO_DRAW_POLICY, stepQuantity: value.stepQuantity as number, coldCargoIds: cold };
  if (safe(value.typicalShareBps, 10000) < 1 || !Array.isArray(value.cityCargo) || value.cityCargo.length < 1 ||
      value.cityCargo.length > MAX_CARGO_CITIES) invalid();
  // Every city once, in id order; that they are the network's cities is checked with the network (assertRoadConfigOnNetwork).
  const cityCargo = (value.cityCargo as DocumentData[]).map(c => {
    exact(c, "cityId,dryCargoId,coldCargoId");
    if (!cargoIds.includes(c.dryCargoId) || cold.includes(c.dryCargoId) || !cold.includes(c.coldCargoId)) invalid();
    return { cityId: versionId(c.cityId), dryCargoId: c.dryCargoId as string, coldCargoId: c.coldCargoId as string };
  });
  if (cityCargo.some((c, i) => i > 0 && cityCargo[i - 1]!.cityId >= c.cityId)) invalid();
  return { policy: CARGO_DRAW_POLICY_V2, stepQuantity: value.stepQuantity as number, coldCargoIds: cold,
    typicalShareBps: value.typicalShareBps as number, cityCargo };
}
/** FB12: 1..8 options; quantities are whole steps; a cold template draws only cold cargo and any other template none of it;
 * every truck (or trailer) of the logistics catalog that could carry the job carries the heaviest option. The template's own
 * cargoId is its first option. */
function validateCargoOptions(t: DocumentData, d: CargoDraw, cargo: { id: string; unit: string; capability: string }[],
  logistics: LogisticsCatalog): CargoOption[] {
  const raw = t.cargoOptions;
  if (!Array.isArray(raw) || raw.length < 1 || raw.length > MAX_CARGO_OPTIONS) invalid();
  const options = (raw as DocumentData[]).map(o => {
    exact(o, "cargoId,minQuantity,maxQuantity");
    const c = cargo.find(x => x.id === o.cargoId);
    if (!c || safe(o.minQuantity) < 1 || safe(o.maxQuantity) < o.minQuantity || o.minQuantity % d.stepQuantity !== 0 ||
        o.maxQuantity % d.stepQuantity !== 0 || d.coldCargoIds.includes(c.id) !== t.coldChain) invalid();
    const carrier = t.trailerCapability === null ? "truck" : "trailer";
    const carriers = logistics.assets.filter(a => a.kind === carrier && a.capabilities?.includes(c.capability) &&
      a.capabilities.includes(carrier === "truck" ? t.truckCapability : t.trailerCapability));
    if (carriers.length < 1 || carriers.some(a => !a.capacity || a.capacity.unit !== c.unit || a.capacity.amount < o.maxQuantity)) invalid();
    return { cargoId: c.id, minQuantity: o.minQuantity as number, maxQuantity: o.maxQuantity as number };
  });
  if (new Set(options.map(o => o.cargoId)).size !== options.length || options[0]!.cargoId !== t.cargoId) invalid();
  return options;
}
/** FB12: the offered cargo and quantity of a slot, deterministic like the route pick (CONTRACT_CONTRACT "FB12 eki"). Without
 * cargoDraw: the template's cargo and quantity, as before. cargo_draw_v2 ("Şehir karakteri eki") also needs the city the job
 * leaves: its typical cargo takes typicalShareBps of the draw. */
export function drawCargo(config: RoadContractConfig, slot: number, companyId: string, epoch: number, originCityId?: string): { cargoId: string; quantity: number } {
  const t = config.templates[slot]!, d = config.cargoDraw;
  if (!d) return { cargoId: t.cargoId, quantity: t.quantity };
  if (!t.cargoOptions) invalid();
  const v2 = d.policy === CARGO_DRAW_POLICY_V2;
  const h = digest({ domain: v2 ? CARGO_DRAW_DOMAIN_V2 : CARGO_DRAW_DOMAIN, companyId, epoch: safe(epoch), slot: safe(slot, MAX_POOL_SLOTS - 1) });
  const pick = (from: number, n: number) => Number(BigInt(`0x${h.slice(from, from + 13)}`) % BigInt(n));
  let options = t.cargoOptions, index = 0;
  if (v2) {
    const city = d.cityCargo.find(c => c.cityId === originCityId);
    if (!city) invalid();
    const typical = typicalFor(city, t.coldChain), isTypical = pick(0, 10000) < d.typicalShareBps;
    options = options.filter(o => (o.cargoId === typical) === isTypical);
    index = isTypical ? 0 : pick(26, options.length);
  } else index = pick(0, options.length);
  const o = options[index];
  if (!o) invalid();
  return { cargoId: o.cargoId, quantity: o.minQuantity + d.stepQuantity * pick(13, (o.maxQuantity - o.minQuantity) / d.stepQuantity + 1) };
}
export type RoadContractConfig = ReturnType<typeof validateRoadContractConfig>;

/** The pinned network must be the one the config names, and every template must have at least one candidate pair
 * (İ3: one with at least two route options, which needs the cost catalog). */
export function assertRoadConfigOnNetwork(config: RoadContractConfig, network: RoadNetwork, costs?: CostCatalog, maxXp = Number.MAX_SAFE_INTEGER) {
  if (network.version !== config.roadNetwork.version) invalid();
  // cargo_draw_v2: a job can leave any city of the network, so the cargo table has exactly those cities.
  if (config.cargoDraw?.policy === CARGO_DRAW_POLICY_V2) {
    const listed = new Set(config.cargoDraw.cityCargo.map(c => c.cityId));
    if (listed.size !== network.cities.length || network.cities.some(c => !listed.has(c.id))) invalid();
  }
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

/** Ş6 (CITY_UNLOCK_CONTRACT §8): the player's open cities at offer time, pinned in terms; absent without an HQ. */
/** §8a (owner option B, 22 Dec): version 2 also pins the HQ (origin of the catalog's fixed-origin slots) and the new
 * cities this pool guarantees a job into, in HQ-slot order. Version 1 offers keep the catalog origin (decision 4). */
export type CityAccess = { rulesVersion: string; openCityIds: string[]; headquartersCityId?: string; bonusCityIds?: string[] };
export const CITY_ACCESS_RULES = "city_unlock_v1";
export const CITY_ACCESS_RULES_V2 = "city_unlock_v2";
/** §8a v3 (22 Dec): same shape as v2; a pending city the HQ cannot reach moves to the next variety slot. */
export const CITY_ACCESS_RULES_V3 = "city_unlock_v3";
const hqRules = (rulesVersion: string | undefined) => rulesVersion === CITY_ACCESS_RULES_V2 || rulesVersion === CITY_ACCESS_RULES_V3;
export function validateCityAccess(value: DocumentData | undefined, route: DocumentData): CityAccess {
  const v2 = hqRules(value?.rulesVersion);
  exact(value, v2 ? "rulesVersion,openCityIds,headquartersCityId,bonusCityIds" : "rulesVersion,openCityIds");
  const ids = value.openCityIds as unknown;
  if (![CITY_ACCESS_RULES, CITY_ACCESS_RULES_V2, CITY_ACCESS_RULES_V3].includes(value.rulesVersion) || !Array.isArray(ids) || ids.length < 2 || ids.length > 81 ||
      ids.some((id, i) => typeof id !== "string" || !/^tr-\d{2}-[a-z]{2,32}$/.test(id) || (i > 0 && ids[i - 1] >= id)) ||
      !ids.includes(route.originCityId) || !ids.includes(route.destinationCityId)) invalid();
  if (!v2) return { rulesVersion: CITY_ACCESS_RULES, openCityIds: ids as string[] };
  const hq = value.headquartersCityId as unknown, bonus = value.bonusCityIds as unknown;
  // A start city is the one whose legacy id differs (legacyCityId); bonus cities are free neighbours or bought cities.
  if (typeof hq !== "string" || !ids.includes(hq) || !Array.isArray(bonus) || bonus.length > 2 || new Set(bonus).size !== bonus.length ||
      bonus.some(id => typeof id !== "string" || !ids.includes(id) || id === hq || legacyCityId(id) !== id)) invalid();
  return { rulesVersion: value.rulesVersion as string, openCityIds: ids as string[], headquartersCityId: hq, bonusCityIds: bonus as string[] };
}

/** §8a: the slots that leave from the HQ (catalog origin is a fixed city). */
export function headquartersSlot(config: Pick<RoadContractConfig, "templates">, slot: number, access: CityAccess | undefined) {
  const template = config.templates[slot]!;
  if (!hqRules(access?.rulesVersion) || template.originCityId === "any") return undefined;
  return { origin: access!.headquartersCityId! };
}

/**
 * §8a new-city guarantee: slot -> pending city. v2: the pending cities take the HQ slots in order. v3: a city the HQ can
 * reach on its HQ slot (`reach(slot, city)`, the slot's route filter) keeps it; the others take the variety ("any") slots
 * in order, and their HQ slot stays a regular HQ job.
 */
export function guaranteeAssignment(config: Pick<RoadContractConfig, "templates">, access: CityAccess | undefined,
  reach: (slot: number, cityId: string) => boolean): Map<number, string> {
  const out = new Map<number, string>();
  if (!access || !hqRules(access.rulesVersion)) return out;
  const slots = config.templates.map((t, slot) => ({ slot, fixed: t.originCityId !== "any" }));
  const hq = slots.filter(s => s.fixed).map(s => s.slot), variety = slots.filter(s => !s.fixed).map(s => s.slot);
  const moved: string[] = [];
  access.bonusCityIds!.forEach((city, i) => {
    const slot = hq[i];
    if (slot === undefined) return;
    if (access.rulesVersion === CITY_ACCESS_RULES_V2 || reach(slot, city)) out.set(slot, city); else moved.push(city);
  });
  moved.forEach((city, i) => { if (variety[i] !== undefined) out.set(variety[i]!, city); });
  return new Map([...out].sort((a, b) => a[0] - b[0]));
}

/** §8a: the new-city guarantee's route in this slot, if the slot carries one. */
function forcedRoute(config: RoadContractConfig, slot: number, economy: EconomyConfig, costs: CostCatalog, road: RoadContext, access?: CityAccess) {
  const filterOf = (s: number) => choiceFilter(config, s, road.network, costs, economy.maxXp);
  const city = guaranteeAssignment(config, access, (s, id) => { const f = filterOf(s); return !f || f.accept(access!.headquartersCityId!, id); }).get(slot);
  return city ? pickForcedRoute(road.network, access!.headquartersCityId!, city, new Set(access!.openCityIds), filterOf(slot)) : undefined;
}
/** Slots `from`..`to - 1` of a growing pool in order: no route twice in the list (`listed` = the slots already published), the
 * guaranteed new-city routes reserved first, the routes of the last lists less often. */
export function makeRoadPool(config: RoadContractConfig, from: number, to: number, listed: string[], recent: RecentList[], assets: Selection,
  economy: EconomyConfig, costs: CostCatalog | undefined, warehouse: WarehouseInputs | undefined, road: RoadContext | undefined, access?: CityAccess) {
  if (!config.offerPool || !road || !costs || to > config.templates.length) invalid();
  const used = new Set(listed), out = [];
  for (let slot = from; slot < to; slot++) { const f = forcedRoute(config, slot, economy, costs, road, access); if (f) used.add(f.routeId); }
  for (let slot = from; slot < to; slot++) {
    const terms = makeRoadTerms(config, slot, assets, economy, costs, warehouse, road, access,
      access ? { policy: ROUTE_VARIETY_POLICY, listed: sortedIds(used), recent } : undefined);
    used.add(terms.route.id); out.push(terms);
  }
  return out;
}

export function makeRoadTerms(config: RoadContractConfig, slot: number, assets: Selection, economy: EconomyConfig,
  costs: CostCatalog | undefined, warehouse: WarehouseInputs | undefined, road: RoadContext | undefined, access?: CityAccess,
  variety?: RouteVariety) {
  const template = config.templates[slot];
  if (!template || !road || !costs || !warehouse || road.networkHash !== config.roadNetwork.hash ||
      costs.version !== config.costCatalogVersion || digest(costs) !== config.costCatalogHash) invalid();
  const filter = choiceFilter(config, slot, road.network, costs, economy.maxXp), open = access ? new Set(access.openCityIds) : undefined;
  const hq = headquartersSlot(config, slot, access);
  // Variety needs the open cities, so a pool made without an HQ (developer command only) keeps the plain pick.
  if (!variety !== !(config.offerPool && access)) invalid();
  const forced = forcedRoute(config, slot, economy, costs, road, access);
  const route = forced ?? (variety ? pickFreshRoute(road.network, hq?.origin ?? template.originCityId, template.minKm, template.maxKm, road.companyId,
    road.epoch, slot, filter, open!, variety, config.offerPool!.freshWeight) : undefined) ?? pickRoute(road.network, hq?.origin ?? template.originCityId, template.minKm, template.maxKm, road.companyId, road.epoch, slot,
    filter, open);
  const reward = rewardFor(template.quantity, template.rewardPerUnitPerKmMilli, route.distanceKm, economy.maxBalance);
  if (reward < 1) invalid();
  const n = config.roadNetwork;
  const durationMs = Math.min(n.maxDurationMs, Math.max(n.minDurationMs, safe(route.driveMinutes * n.msPerDriveMinute)));
  const xp = safe(template.xpBase + Math.floor(route.distanceKm * template.xpPer100Km / 100), economy.maxXp);
  const params = choiceParams(config, slot, economy.maxXp);
  // FB12: the shown cargo and quantity (weight); pay above stays on the template's pay basis.
  const drawn = drawCargo(config, slot, road.companyId, road.epoch, route.originCityId);
  // İ3: 2–3 route options; the top-level route stays the shortest one (the default when no routeId is sent).
  const routeChoice: RouteChoice | undefined = params ? makeRouteChoice(road.network, route.originCityId, route.destinationCityId, params, costs,
    { templateId: template.id, cargoId: drawn.cargoId, reward }) : undefined;
  const routing = { networkVersion: n.version, networkHash: n.hash, kind: ROAD_ROUTE_KIND, nodeIds: route.nodeIds, edgeIds: route.edgeIds,
    motorwayKm: route.motorwayKm, mountainPass: route.mountainPass, driveMinutes: route.driveMinutes, durationMs, xp,
    ...(routeChoice ? { distanceKm: route.distanceKm } : {}) } as { networkVersion: string; networkHash: string; kind: string; nodeIds: string[];
      edgeIds: string[]; motorwayKm: number; mountainPass: boolean; driveMinutes: number; durationMs: number; xp: number; distanceKm?: number };
  const settlement = makeCostQuote(costs, template.id, route.routeId, drawn.cargoId, reward,
    { distanceKm: route.distanceKm, motorwayKm: route.motorwayKm, driveMinutes: route.driveMinutes });
  if (routeChoice && digest(routeChoice.options[0]!.settlement) !== digest(settlement)) invalid();
  const inputs: WarehouseInputs = { ...warehouse, facilityCityId: warehouse.facilityCityId === null ? null : canonicalCityId(warehouse.facilityCityId) };
  return {
    settlement, coldChain: template.coldChain, warehouse: warehouseQuote(inputs, route.originCityId, template.coldChain, settlement.netReward),
    templateId: template.id,
    route: { id: route.routeId, originCityId: route.originCityId, destinationCityId: route.destinationCityId, distance: route.distanceKm,
      unit: "km", verification: ROAD_ROUTE_VERIFICATION as typeof ROAD_ROUTE_VERIFICATION },
    routing, cargo: config.cargo.find(c => c.id === drawn.cargoId)!, quantity: drawn.quantity, reward,
    currency: economy.currency, scale: economy.scale, minLevel: template.minLevel,
    requirements: { truck: template.truckCapability, driver: template.driverCapability, trailer: template.trailerCapability },
    candidateAssets: validateSelection(assets), configVersion: config.version, configHash: digest(config),
    logisticsVersion: config.logisticsVersion, logisticsHash: config.logisticsHash, economyVersion: config.economyVersion, economyHash: config.economyHash,
    ...(routeChoice ? { routeChoice } : {}),
    ...(access ? { cityAccess: hqRules(access.rulesVersion)
      ? { rulesVersion: access.rulesVersion, openCityIds: [...access.openCityIds], headquartersCityId: access.headquartersCityId!, bonusCityIds: [...access.bonusCityIds!] }
      : { rulesVersion: CITY_ACCESS_RULES, openCityIds: [...access.openCityIds] } } : {}),
    ...(variety ? { routeVariety: { policy: variety.policy, listed: [...variety.listed], recent: variety.recent.map(list => ({ routeIds: [...list.routeIds] })) } } : {}),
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
