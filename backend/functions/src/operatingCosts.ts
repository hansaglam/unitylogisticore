import { liveOpsDto } from "./liveOpsModel";
import { marketDto } from "./marketModel";
import { readPinnedMarket } from "./market";
import { DocumentData, Firestore, Transaction } from "firebase-admin/firestore";
import { configHash, EconomyConfig, exact, invalid, safe, versionId } from "./economyModel";
import { digest, LogisticsCatalog } from "./logisticsModel";
import { catalogReader, CompanyState } from "./logisticsContext";
import type { ContractTerms } from "./contractModel";
import { assertLocalEnvironment } from "./localEnvironment";
import { speedPremiumOf } from "./speedPremium";

export const NET_POLICY = "synthetic_net_claim_v1";
export function costTotal(costs: {fuelCost:number;driverCost:number;maintenanceCost:number;tollCost:number}, maximum=Number.MAX_SAFE_INTEGER) {
  exact(costs,"fuelCost,driverCost,maintenanceCost,tollCost");safe(maximum);
  const total=Object.values(costs).reduce((sum,n)=>sum+BigInt(safe(n,maximum)),0n);
  if(total>BigInt(maximum))invalid();return Number(total);
}
/** İ2: schemaVersion 2 carries per-km/per-hour rates instead of per-template entries (OPERATING_COST_CONTRACT İ2 eki). */
function validateRateCostCatalog(raw:DocumentData,version:string,logistics:LogisticsCatalog,economy:EconomyConfig) {
  exact(raw,"schemaVersion,version,approval,economyVersion,economyHash,logisticsVersion,logisticsHash,policy,currency,scale,maxCost,rates");
  if(raw.version!==versionId(version) || raw.approval!=="synthetic_emulator_only" ||
    raw.economyVersion!==economy.version || raw.economyHash!==configHash(economy) ||
    raw.logisticsVersion!==logistics.version || raw.logisticsHash!==digest(logistics) || logistics.schemaVersion!==2 ||
    raw.policy!==NET_POLICY || raw.currency!==economy.currency || raw.scale!==economy.scale)invalid();
  const maxCost=safe(raw.maxCost,economy.maxBalance);
  exact(raw.rates,"fuelPerKm,maintenancePerKm,tollPerMotorwayKm,driverPerDriveHour");
  const rates={fuelPerKm:safe(raw.rates.fuelPerKm,maxCost),maintenancePerKm:safe(raw.rates.maintenancePerKm,maxCost),
    tollPerMotorwayKm:safe(raw.rates.tollPerMotorwayKm,maxCost),driverPerDriveHour:safe(raw.rates.driverPerDriveHour,maxCost)};
  return {schemaVersion:2 as const,version,approval:"synthetic_emulator_only",economyVersion:economy.version,economyHash:configHash(economy),
    logisticsVersion:logistics.version,logisticsHash:digest(logistics),policy:NET_POLICY,currency:economy.currency,scale:economy.scale,maxCost,rates};
}
export function validateCostCatalog(raw:DocumentData|undefined,version:string,logistics:LogisticsCatalog,economy:EconomyConfig) {
  if(raw?.schemaVersion===2)return validateRateCostCatalog(raw,version,logistics,economy);
  exact(raw,"schemaVersion,version,approval,economyVersion,economyHash,logisticsVersion,logisticsHash,policy,currency,scale,maxCost,entries");
  if(raw.schemaVersion!==1 || raw.version!==versionId(version) || raw.approval!=="synthetic_emulator_only" ||
    raw.economyVersion!==economy.version || raw.economyHash!==configHash(economy) ||
    raw.logisticsVersion!==logistics.version || raw.logisticsHash!==digest(logistics) || logistics.schemaVersion!==2 ||
    raw.policy!==NET_POLICY || raw.currency!==economy.currency || raw.scale!==economy.scale ||
    !Array.isArray(raw.entries) || raw.entries.length<1 || raw.entries.length>5)invalid();
  const maxCost=safe(raw.maxCost,economy.maxBalance);
  const entries=(raw.entries as DocumentData[]).map(e=>{
    exact(e,"templateId,routeId,cargoId,costs");costTotal(e.costs,maxCost);
    return {templateId:versionId(e.templateId),routeId:versionId(e.routeId),cargoId:versionId(e.cargoId),
      costs:{fuelCost:e.costs.fuelCost as number,driverCost:e.costs.driverCost as number,maintenanceCost:e.costs.maintenanceCost as number,tollCost:e.costs.tollCost as number}};
  });
  if(new Set(entries.map(e=>e.templateId)).size!==entries.length)invalid();
  return {schemaVersion:1 as const,version,approval:"synthetic_emulator_only",economyVersion:economy.version,economyHash:configHash(economy),
    logisticsVersion:logistics.version,logisticsHash:digest(logistics),policy:NET_POLICY,currency:economy.currency,scale:economy.scale,maxCost,entries};
}
export type CostCatalog=ReturnType<typeof validateCostCatalog>;
/** İ2 rate formula (OPERATING_COST_CONTRACT İ2 eki): the four costs of one road route. */
export function rateCosts(c:CostCatalog,route:{distanceKm:number;motorwayKm:number;driveMinutes:number}) {
  if(c.schemaVersion!==2)invalid();
  const r=c.rates,km=safe(route.distanceKm),motorwayKm=safe(route.motorwayKm,km),minutes=safe(route.driveMinutes);
  return {fuelCost:safe(r.fuelPerKm*km,c.maxCost),driverCost:safe(Math.floor(r.driverPerDriveHour*minutes/60),c.maxCost),
    maintenanceCost:safe(r.maintenancePerKm*km,c.maxCost),tollCost:safe(r.tollPerMotorwayKm*motorwayKm,c.maxCost)};
}
/** İ3: true when a road route still earns more than it costs (a route option or a reroute is offered only then). */
export function routeProfitable(c:CostCatalog,grossReward:number,route:{distanceKm:number;motorwayKm:number;driveMinutes:number}):boolean {
  return safe(grossReward)>costTotal(rateCosts(c,route),c.maxCost);
}
/** route: network facts (İ2) — required by a rate catalog, refused by an entry catalog. */
export function makeCostQuote(c:CostCatalog,templateId:string,routeId:string,cargoId:string,grossReward:number,
  route?:{distanceKm:number;motorwayKm:number;driveMinutes:number}) {
  let costs:{fuelCost:number;driverCost:number;maintenanceCost:number;tollCost:number};
  if(c.schemaVersion===2){
    if(!route)invalid();costs=rateCosts(c,route);
  }else{
    if(route)invalid();
    const entry=c.entries.find(e=>e.templateId===templateId&&e.routeId===routeId&&e.cargoId===cargoId);if(!entry)invalid();
    costs=entry.costs;
  }
  const totalOperatingCosts=costTotal(costs,c.maxCost);safe(grossReward);
  if(grossReward<=totalOperatingCosts)invalid();
  return {settlementVersion:2,costCatalogVersion:c.version,costCatalogHash:digest(c),policy:c.policy,
    grossReward,...costs,totalOperatingCosts,netReward:grossReward-totalOperatingCosts};
}
export type CostQuote=ReturnType<typeof makeCostQuote>;
export function validateCostQuote(q:DocumentData|undefined,gross:number):asserts q is CostQuote {
  exact(q,"settlementVersion,costCatalogVersion,costCatalogHash,policy,grossReward,fuelCost,driverCost,maintenanceCost,tollCost,totalOperatingCosts,netReward");
  versionId(q.costCatalogVersion);
  if(q.settlementVersion!==2 || q.policy!==NET_POLICY || typeof q.costCatalogHash!=="string" || !/^[a-f0-9]{64}$/.test(q.costCatalogHash) || q.grossReward!==gross)invalid();
  const total=costTotal({fuelCost:q.fuelCost,driverCost:q.driverCost,maintenanceCost:q.maintenanceCost,tollCost:q.tollCost});
  if(safe(gross)<=total || q.totalOperatingCosts!==total || q.netReward!==gross-total)invalid();
}
/** Network facts a rate catalog prices (İ2); undefined for route-table contracts. */
export function routeCostInputs(terms:{route:{distance:number};routing?:{motorwayKm:number;driveMinutes:number;distanceKm?:number}}) {
  // İ3: the chosen (or rerouted) route's km when the routing block carries it; İ2 routing uses the job distance.
  return terms.routing?{distanceKm:terms.routing.distanceKm??terms.route.distance,motorwayKm:terms.routing.motorwayKm,driveMinutes:terms.routing.driveMinutes}:undefined;
}
/** Re-read the pinned immutable version, never a latest catalog pointer. Drift rejects; it never reprices. */
export async function readPinnedCosts(tx:Transaction,db:Firestore,state:CompanyState,terms:ContractTerms):Promise<CostCatalog|undefined> {
  assertLocalEnvironment(process.env,true);
  if(!terms.settlement)return undefined;
  await readPinnedMarket(tx,db,state,terms);
  if(!state.economy)invalid();
  const q=terms.settlement, logistics=await catalogReader(tx,db)(terms.logisticsVersion);
  const catalog=validateCostCatalog((await tx.get(db.collection("v2OperatingCostCatalog").doc(q.costCatalogVersion))).data(),q.costCatalogVersion,logistics,state.economy.config);
  if(terms.economyHash!==catalog.economyHash || terms.logisticsHash!==catalog.logisticsHash || terms.currency!==catalog.currency || terms.scale!==catalog.scale ||
    digest(makeCostQuote(catalog,terms.templateId,terms.route.id,terms.cargo.id,terms.reward,routeCostInputs(terms)))!==digest(q))invalid();
  return catalog;
}
/** Paid net: pinned cost quote net plus the pinned warehouse bonus (SETTLEMENT_CONTRACT Gün 5), plus the İ6 speed premium of a
 * route_choice_v2/v3 route (derived from the pinned options and the current route; ROUTE_CHOICE_CONTRACT "İ6 eki"). */
export function paidNetReward(terms:Pick<ContractTerms,"settlement"|"warehouse"|"reward"|"routing"|"routeChoice">):number {
  if(!terms.settlement)invalid();
  return safe(terms.settlement.netReward+(terms.warehouse?.bonus??0)+(speedPremiumOf(terms)?.amount??0));
}
export function settlementDto(terms:ContractTerms) {
  const q=terms.settlement;
  return q?{...(terms.liveOps?{liveOps:liveOpsDto(terms.liveOps)}:{}),...(terms.market?{market:marketDto(terms.market)}:{}),settlement:{settlementVersion:terms.bankPolicy?3:2,policy:terms.bankPolicy?.policy??q.policy,grossReward:String(q.grossReward),fuelCost:String(q.fuelCost),driverCost:String(q.driverCost),
    maintenanceCost:String(q.maintenanceCost),tollCost:String(q.tollCost),totalOperatingCosts:String(q.totalOperatingCosts),
    warehouseBonusBps:terms.warehouse?.bonusBps??0,warehouseBonus:String(terms.warehouse?.bonus??0),...speedPremiumDto(terms),netReward:String(paidNetReward(terms)),currency:terms.currency,scale:terms.scale}}:{};
}
/** İ6: only route_choice_v2 and v3 terms carry the two premium fields (older DTOs stay byte-identical). */
function speedPremiumDto(terms:ContractTerms) {
  const p=speedPremiumOf(terms);
  return p?{speedPremiumBps:p.bps,speedPremium:String(p.amount)}:{};
}
