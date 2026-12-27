import { LiveOpsCatalog, LiveOpsQuote, liveOpsQuote, validateLiveOpsQuote } from "./liveOpsModel";
import { MarketCatalog, MarketQuote, marketQuote, validateMarketQuote, marketDto } from "./marketModel";
import { bankPolicy, validateBankPolicy } from "./bankModel";
import { DocumentData, Timestamp } from "firebase-admin/firestore";
import { CommandError } from "./commands";
import { EconomyConfig, configHash, exact, invalid, safe, versionId } from "./economyModel";
import { Selection, validateSelection } from "./fleet";
import { digest, LogisticsCatalog } from "./logisticsModel";
import { CostCatalog, CostQuote, makeCostQuote, settlementDto, validateCostQuote } from "./operatingCosts";
import { validateWarehouseQuote, WAREHOUSE_BONUS_POLICY, WarehouseInputs, WarehouseQuote, warehouseQuote } from "./warehouseBonus";
import { CityAccess, makeRoadTerms, RoadContext, RoadContractConfig, routeDto, Routing, validateCityAccess, validateRoadContractConfig, validateRouting } from "./roadContractModel";
import { MAX_POOL_SLOTS, RouteVariety, validateRouteVariety } from "./offerPoolModel";
import { OPTION_ROUTE_ID, optionTerms, RouteChoice, validateRouteChoice } from "./routePlanModel";
import { catalogApproval } from "./runtimeEnvironment";

export const CONTRACT_STATUSES = ["offered", "accepted", "in_progress", "completed", "failed"] as const;
export type ContractStatus = typeof CONTRACT_STATUSES[number];
export type ServerClock = () => number;
export const serverClock: ServerClock = () => Date.now();
export function clockTime(clock: ServerClock): number { return safe(clock(), 253402300799999); }
export function rewardAmount(quantity: number, perUnit: number, maximum: number): number {
  safe(quantity); safe(perUnit); return safe(quantity * perUnit, maximum);
}
export function validateContractConfig(data: DocumentData | undefined, version: string, logistics: LogisticsCatalog, economy: EconomyConfig) {
  exact(data, "schemaVersion,version,approval,logisticsVersion,logisticsHash,economyVersion,economyHash,epochDurationMs,offerTtlMs,maxOffers,maxAcceptedPerEpoch,routes,cargo,templates"+(data?.schemaVersion>=2?",costCatalogVersion,costCatalogHash":"")+(data?.schemaVersion>=3?",bankPolicy":"")+(data?.schemaVersion>=4?",marketVersion,marketHash":"")+(data?.schemaVersion===5?",liveOpsVersion,liveOpsHash":"")+(data&&Object.hasOwn(data,"warehouseBonusPolicy")?",warehouseBonusPolicy":""));
  const warehousePolicy=data.warehouseBonusPolicy===undefined?undefined:data.warehouseBonusPolicy;
  if(warehousePolicy!==undefined&&(warehousePolicy!==WAREHOUSE_BONUS_POLICY||data.schemaVersion<2))invalid();
  if (![1,2,3,4,5].includes(data.schemaVersion) || data.version !== versionId(version) || data.approval !== catalogApproval() ||
      logistics.schemaVersion !== 2 || data.logisticsVersion !== logistics.version || data.logisticsHash !== digest(logistics) ||
      data.economyVersion !== economy.version || data.economyHash !== configHash(economy)) invalid();
  if (safe(data.epochDurationMs, 604800000) < 1 || safe(data.offerTtlMs, data.epochDurationMs) < 1 ||
      safe(data.maxOffers, 5) < 1 || safe(data.maxAcceptedPerEpoch, data.maxOffers) < 1) invalid();
  for (const list of [data.routes, data.cargo, data.templates]) if (!Array.isArray(list) || list.length < 1 || list.length > 5) invalid();
  const routes = (data.routes as DocumentData[]).map(r => {
    exact(r, "id,originCityId,destinationCityId,distance,unit,verification");
    if (!logistics.cities.includes(r.originCityId) || !logistics.cities.includes(r.destinationCityId) || r.originCityId === r.destinationCityId ||
        (r.verification !== "synthetic_fixture" && r.verification !== "kgm_ilmesafe") || safe(r.distance) < 1) invalid();
    return { id: versionId(r.id), originCityId: versionId(r.originCityId), destinationCityId: versionId(r.destinationCityId),
      distance: r.distance as number, unit: versionId(r.unit),
      verification: r.verification as "synthetic_fixture" | "kgm_ilmesafe" | "tr_road_network" };
  });
  const cargo = (data.cargo as DocumentData[]).map(c => {
    exact(c, "id,unit,capability");return { id: versionId(c.id), unit: versionId(c.unit), capability: versionId(c.capability) };
  });
  const templates = (data.templates as DocumentData[]).map(t => {
    exact(t, "id,routeId,cargoId,quantity,rewardPerUnit,minLevel,truckCapability,driverCapability,trailerCapability"+(warehousePolicy?",coldChain":""));
    if (warehousePolicy && typeof t.coldChain !== "boolean") invalid();
    if (!routes.some(r => r.id === t.routeId) || !cargo.some(c => c.id === t.cargoId) || safe(t.quantity) < 1 ||
        safe(t.minLevel, economy.thresholds.length) < 1) invalid();
    rewardAmount(t.quantity, t.rewardPerUnit, economy.maxBalance);
    return { id: versionId(t.id), routeId: t.routeId as string, cargoId: t.cargoId as string,
      quantity: t.quantity as number, rewardPerUnit: t.rewardPerUnit as number, minLevel: t.minLevel as number,
      truckCapability: versionId(t.truckCapability), driverCapability: versionId(t.driverCapability),
      trailerCapability: t.trailerCapability === null ? null : versionId(t.trailerCapability),
      ...(warehousePolicy ? { coldChain: t.coldChain as boolean } : {}) };
  });
  if (templates.length > data.maxOffers) invalid();
  for (const list of [routes, cargo, templates]) if (new Set(list.map(e => e.id)).size !== list.length) invalid();
  const costPin: {costCatalogVersion?:string;costCatalogHash?:string;marketVersion?:string;marketHash?:string;liveOpsVersion?:string;liveOpsHash?:string}={};
  if(data.schemaVersion===5){costPin.liveOpsVersion=versionId(data.liveOpsVersion);if(typeof data.liveOpsHash!=="string"||!/^[a-f0-9]{64}$/.test(data.liveOpsHash))invalid();costPin.liveOpsHash=data.liveOpsHash;}
  if(data.schemaVersion>=4){costPin.marketVersion=versionId(data.marketVersion);if(typeof data.marketHash!=="string"||!/^[a-f0-9]{64}$/.test(data.marketHash))invalid();costPin.marketHash=data.marketHash;}
  if(data.schemaVersion>=2){costPin.costCatalogVersion=versionId(data.costCatalogVersion);
    if(typeof data.costCatalogHash!=="string"||!/^[a-f0-9]{64}$/.test(data.costCatalogHash))invalid();costPin.costCatalogHash=data.costCatalogHash;}
  return { schemaVersion: data.schemaVersion as 1|2|3|4|5, ...costPin, ...(warehousePolicy?{warehouseBonusPolicy:WAREHOUSE_BONUS_POLICY}:{}), ...(data.schemaVersion>=3?{bankPolicy:validateBankPolicy(data.bankPolicy)}:{}), version, approval: catalogApproval(), logisticsVersion: logistics.version, logisticsHash: digest(logistics),
    economyVersion: economy.version, economyHash: configHash(economy), epochDurationMs: data.epochDurationMs as number,
    offerTtlMs: data.offerTtlMs as number, maxOffers: data.maxOffers as number, maxAcceptedPerEpoch: data.maxAcceptedPerEpoch as number,
    routes, cargo, templates };
}
export type ContractConfig = ReturnType<typeof validateContractConfig>;
export type AnyContractConfig = ContractConfig | RoadContractConfig;
/** Route-table catalogs (v1) or İ2 network catalogs (`roadNetwork` present). */
export function validateAnyContractConfig(data: DocumentData | undefined, version: string, logistics: LogisticsCatalog, economy: EconomyConfig): AnyContractConfig {
  return data && Object.hasOwn(data, "roadNetwork") ? validateRoadContractConfig(data, version, logistics, economy)
    : validateContractConfig(data, version, logistics, economy);
}
export function epochFor(now: number, duration: number) { safe(now); if (safe(duration,604800000) < 1) invalid();return Math.floor(now / duration); }
export function contractIdFor(companyId: string, epoch: number, slot: number) { safe(epoch);safe(slot,MAX_POOL_SLOTS-1);return digest({companyId,epoch,slot}); }
/** warehouse: facility facts read at offer time (or the pinned ones on accept); required iff the catalog has a warehouse bonus policy. */
export function makeTerms(config: AnyContractConfig, slot: number, assets: Selection, economy: EconomyConfig, costs?:CostCatalog, market?:MarketCatalog, marketEpoch?:number, liveOps?:LiveOpsCatalog, selectedAt?:number, warehouse?:WarehouseInputs, road?:RoadContext, access?:CityAccess, variety?:RouteVariety): ContractTerms {
  if ("roadNetwork" in config) return makeRoadTerms(config, slot, assets, economy, costs, warehouse, road, access, variety);
  if (road||variety) invalid();
  return makeTableTerms(config, slot, assets, economy, costs, market, marketEpoch, liveOps, selectedAt, warehouse);
}
function makeTableTerms(config: ContractConfig, slot: number, assets: Selection, economy: EconomyConfig, costs?:CostCatalog, market?:MarketCatalog, marketEpoch?:number, liveOps?:LiveOpsCatalog, selectedAt?:number, warehouse?:WarehouseInputs) {
  const template = config.templates[slot];if (!template) invalid();
  const extension:{settlement?:CostQuote;bankPolicy?:ReturnType<typeof bankPolicy>;market?:MarketQuote;liveOps?:LiveOpsQuote}={};
  let reward=rewardAmount(template.quantity,template.rewardPerUnit,economy.maxBalance);
  if(config.schemaVersion>=4){
    if(!market||marketEpoch===undefined||market.version!==config.marketVersion||digest(market)!==config.marketHash)invalid();
    extension.market=marketQuote(market,marketEpoch,config.routes.find(r=>r.id===template.routeId)!.destinationCityId,template.cargoId,reward);reward=extension.market.adjustedGrossReward;
  }
  if(config.schemaVersion===5){
    if(!liveOps||selectedAt===undefined||!extension.market||!market||liveOps.version!==config.liveOpsVersion||digest(liveOps)!==config.liveOpsHash)invalid();
    extension.liveOps=liveOpsQuote(liveOps,extension.market,selectedAt,market.maxGrossReward);reward=extension.liveOps.finalGrossReward;
  }
  if(config.schemaVersion>=3)extension.bankPolicy=bankPolicy();
  if(config.schemaVersion>=2){
    if(!costs || costs.version!==config.costCatalogVersion || digest(costs)!==config.costCatalogHash)invalid();
    extension.settlement=makeCostQuote(costs,template.id,template.routeId,template.cargoId,reward);
  }
  const cold:{coldChain?:boolean;warehouse?:WarehouseQuote}={};
  if(config.warehouseBonusPolicy){
    if(!warehouse||!extension.settlement||template.coldChain===undefined)invalid();
    cold.coldChain=template.coldChain;
    cold.warehouse=warehouseQuote(warehouse,config.routes.find(r=>r.id===template.routeId)!.originCityId,template.coldChain,extension.settlement.netReward);
  }
  return { ...extension, ...cold, templateId: template.id, route: config.routes.find(r => r.id === template.routeId)!, cargo: config.cargo.find(c => c.id === template.cargoId)!,
    quantity: template.quantity, reward,
    currency: economy.currency, scale: economy.scale, minLevel: template.minLevel,
    requirements: { truck: template.truckCapability, driver: template.driverCapability, trailer: template.trailerCapability },
    candidateAssets: validateSelection(assets), configVersion: config.version, configHash: digest(config),
    logisticsVersion: config.logisticsVersion, logisticsHash: config.logisticsHash, economyVersion: config.economyVersion, economyHash: config.economyHash };
}
/** Table terms, plus the İ2 network block on network-built contracts. */
export type ContractTerms = ReturnType<typeof makeTableTerms> & { routing?: Routing; routeChoice?: RouteChoice; cityAccess?: CityAccess; routeVariety?: RouteVariety };
/** Snapshot validation does not consult mutable current config: accepted terms never reprice. */
export function validateContract(data: DocumentData | undefined, id: string, companyId: string) {
  if (!data) invalid();
  const accepted = data.status !== "offered", choice = !!data.terms && Object.hasOwn(data.terms, "routeChoice");
  // İ3: an accepted route-choice contract records the chosen option (ROUTE_CHOICE_CONTRACT §5).
  exact(data, "schemaVersion,companyId,contractId,status,epoch,slot,terms,termsHash,createdAt,expiresAt" + (accepted ? ",acceptedAt" : "") + (accepted && choice ? ",selectedRouteId" : ""));
  if (![1,2,3,4,5].includes(data.schemaVersion) || data.companyId !== companyId || data.contractId !== id ||
      !CONTRACT_STATUSES.includes(data.status) || id !== contractIdFor(companyId, data.epoch, data.slot) ||
      !(data.createdAt instanceof Timestamp) || !(data.expiresAt instanceof Timestamp) || data.createdAt.toMillis() >= data.expiresAt.toMillis() ||
      (accepted && (!(data.acceptedAt instanceof Timestamp) || data.acceptedAt.toMillis() < data.createdAt.toMillis() || data.acceptedAt.toMillis() >= data.expiresAt.toMillis()))) invalid();
  const t = data.terms;
  exact(t, "templateId,route,cargo,quantity,reward,currency,scale,minLevel,requirements,candidateAssets,configVersion,configHash,logisticsVersion,logisticsHash,economyVersion,economyHash"+(data.schemaVersion>=2?",settlement":"")+(data.schemaVersion>=3?",bankPolicy":"")+(data.schemaVersion>=4?",market":"")+(data.schemaVersion===5?",liveOps":"")+(t&&Object.hasOwn(t,"warehouse")?",coldChain,warehouse":"")+(t&&Object.hasOwn(t,"routing")?",routing":"")+(choice?",routeChoice":"")+(t&&Object.hasOwn(t,"cityAccess")?",cityAccess":"")+(t&&Object.hasOwn(t,"routeVariety")?",routeVariety":""));
  if(data.schemaVersion>=3)validateBankPolicy(t.bankPolicy);
  if(data.schemaVersion>=4){validateMarketQuote(t.market,data.schemaVersion===5?t.market?.adjustedGrossReward:t.reward,t.route?.destinationCityId,t.cargo?.id);
    if(data.createdAt.toMillis()<t.market.snapshot.startsAt||data.createdAt.toMillis()>=t.market.snapshot.endsAt)invalid();}
  if(data.schemaVersion===5)validateLiveOpsQuote(t.liveOps,t.market,t.reward,data.createdAt.toMillis());
  if(data.schemaVersion>=2)validateCostQuote(t.settlement,t.reward);
  if(Object.hasOwn(t,"warehouse")){if(data.schemaVersion<2)invalid();validateWarehouseQuote(t.warehouse,versionId(t.route?.originCityId),t.coldChain,t.settlement.netReward);}
  exact(t.route,"id,originCityId,destinationCityId,distance,unit,verification");exact(t.cargo,"id,unit,capability");exact(t.requirements,"truck,driver,trailer");
  for (const value of [t.templateId,t.route.id,t.route.originCityId,t.route.destinationCityId,t.route.unit,t.cargo.id,t.cargo.unit,t.cargo.capability,
    t.requirements.truck,t.requirements.driver,t.configVersion,t.logisticsVersion,t.economyVersion]) versionId(value);
  if (t.requirements.trailer !== null) versionId(t.requirements.trailer);
  if (Object.hasOwn(t,"routing")) { if (data.schemaVersion !== 2 || !Object.hasOwn(t,"warehouse")) invalid(); validateRouting(t.routing, t.route, choice); }
  // Ş6 (CITY_UNLOCK_CONTRACT §8): only road terms carry the open cities pinned at offer time.
  if (Object.hasOwn(t,"cityAccess")) { if (!Object.hasOwn(t,"routing")) invalid(); validateCityAccess(t.cityAccess, t.route); }
  if (Object.hasOwn(t,"routeVariety")) { if (!Object.hasOwn(t,"cityAccess")) invalid(); validateRouteVariety(t.routeVariety); }
  if (choice) {
    if (!Object.hasOwn(t,"routing")) invalid();
    const options = validateRouteChoice(t.routeChoice, t).options;
    if (accepted && !options.some(o => o.routeId === data.selectedRouteId)) invalid();
  }
  if (t.route.originCityId === t.route.destinationCityId ||
      (!Object.hasOwn(t,"routing") && t.route.verification !== "synthetic_fixture" && t.route.verification !== "kgm_ilmesafe") || safe(t.route.distance) < 1 ||
      safe(t.quantity) < 1 || safe(t.minLevel,1000) < 1 || !/^[A-Z]{3}$/.test(t.currency)) invalid();
  safe(t.reward);safe(t.scale,6);validateSelection(t.candidateAssets);
  for (const hash of [t.configHash,t.logisticsHash,t.economyHash,data.termsHash]) if (typeof hash !== "string" || !/^[a-f0-9]{64}$/.test(hash)) invalid();
  if (data.termsHash !== digest(t)) invalid();
  return { schemaVersion:data.schemaVersion as 1|2|3|4|5, contractId: id, terms: t as ContractTerms, status: data.status as ContractStatus,
    epoch: data.epoch as number, slot: data.slot as number, createdAt: data.createdAt as Timestamp,
    expiresAt: data.expiresAt as Timestamp, acceptedAt: accepted ? data.acceptedAt as Timestamp : null,
    selectedRouteId: accepted && choice ? data.selectedRouteId as string : null };
}
export function expired(status: ContractStatus, expiresAt: number, now: number): boolean { return status === "offered" && now >= expiresAt; }
/** Public DTO: company-owned candidate document IDs only. Hashes, GPS, catalog, assignment stay internal. */
export function candidateAssetsDto(assets: unknown): Selection {
  return validateSelection(assets as Selection).map(entry => ({ assetId: entry.assetId, kind: entry.kind }));
}
/** İ3: optional routeId (ROUTE_CHOICE_CONTRACT §5); a malformed one is INVALID_ARGUMENT. */
export function routeIdPayload(value: unknown): string {
  if (typeof value !== "string" || !OPTION_ROUTE_ID.test(value)) throw new CommandError("INVALID_ARGUMENT");
  return value;
}
export function acceptPayload(data: unknown): { contractId: string; routeId?: string } {
  if (!data || typeof data !== "object" || Array.isArray(data)) throw new CommandError("INVALID_ARGUMENT");
  const keys = Object.keys(data).sort().join(",");
  if (keys !== "contractId" && keys !== "contractId,routeId") throw new CommandError("INVALID_ARGUMENT");
  let contractId: string;
  try { contractId = versionId((data as DocumentData).contractId); }
  catch { throw new CommandError("INVALID_ARGUMENT"); }
  return Object.hasOwn(data, "routeId") ? { contractId, routeId: routeIdPayload((data as DocumentData).routeId) } : { contractId };
}
/** Görev 8: a route option's active events in real time: extraMinutes × the contract's own msPerDriveMinute (negative for a clear road). */
export type EventsOn = (edgeIds: string[]) => { eventId: string; extraMinutes: number }[];
/** İ3 route options for the read DTO: each with its own costs (string amounts, warehouse bonus included) and active event ids.
 * Görev 8: with eventsOn, also activeEvents [{eventId, extraMs}] (ROUTE_CHOICE_CONTRACT "Görev 8 eki"); the ids come from the same events. */
export function routeOptionsDto(t: ContractTerms, eventIdsOn?: (edgeIds: string[]) => string[], eventsOn?: EventsOn) {
  const choice = t.routeChoice;
  return choice ? { routeOptions: choice.options.map(o => {
    const events = eventsOn ? eventsOn(o.edgeIds) : undefined;
    return { routeId: o.routeId, kind: o.kind, nodeIds: [...o.nodeIds], edgeIds: [...o.edgeIds],
      distanceKm: o.distanceKm, motorwayKm: o.motorwayKm, mountainPass: o.mountainPass, driveMinutes: o.driveMinutes, durationMs: o.durationMs, xp: o.xp,
      settlement: (settlementDto(optionTerms(t, o)) as { settlement?: unknown }).settlement,
      activeEventIds: events ? events.map(e => e.eventId) : eventIdsOn ? eventIdsOn(o.edgeIds) : [],
      activeEvents: (events ?? []).map(e => ({ eventId: e.eventId, extraMs: e.extraMinutes * choice.msPerDriveMinute })) };
  }) } : {};
}
export function contractDto(data: ReturnType<typeof validateContract>, now: number, eventIdsOn?: (edgeIds: string[]) => string[], eventsOn?: EventsOn) {
  const t = data.terms;
  return { ...settlementDto(t), ...(t.market?{market:marketDto(t.market)}:{}), contractId: data.contractId as string, status: data.status, expired: expired(data.status,data.expiresAt.toMillis(),now),
    originCityId:t.route.originCityId,destinationCityId:t.route.destinationCityId,routeId:t.route.id,...routeDto(t),cargoId:t.cargo.id,coldChain:t.coldChain??false,
    quantity:String(t.quantity),unit:t.cargo.unit,reward:String(t.reward),currency:t.currency,scale:t.scale,requirements:t.requirements,
    candidateAssets:candidateAssetsDto(t.candidateAssets),
    minLevel:t.minLevel,configVersion:t.configVersion,logisticsVersion:t.logisticsVersion,economyVersion:t.economyVersion,
    expiresAt:data.expiresAt.toDate().toISOString(),acceptedAt:data.acceptedAt?.toDate().toISOString() ?? null,
    ...routeOptionsDto(t,eventIdsOn,eventsOn),...(t.routeChoice?{selectedRouteId:data.selectedRouteId}:{}) };
}
