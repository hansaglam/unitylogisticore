import { DocumentData, Timestamp } from "firebase-admin/firestore";
import { CommandError } from "./commands";
import { ContractTerms, routeIdPayload } from "./contractModel";
import { REROUTE_ROUTE_ID } from "./routePlanModel";
import { exact, invalid, safe, versionId } from "./economyModel";
import { assignmentId, Selection, validateSelection } from "./fleet";
import { digest } from "./logisticsModel";
import { catalogApproval } from "./runtimeEnvironment";

export const MAX_TIMESTAMP = 253402300799999;
export function arrivalTime(start: number, duration: number) {
  safe(start, MAX_TIMESTAMP); if (safe(duration, 604800000) < 1 || duration > MAX_TIMESTAMP - start) invalid();
  return start + duration;
}
export const ROUTING_RULES_POLICY = "terms_routing_v1";
/** İ2 (DELIVERY_CONTRACT İ2 eki): schemaVersion 2 rules carry no rows; duration and XP are the pinned terms.routing values. */
export function validateRoutingDeliveryRules(raw: DocumentData | undefined, pins: { configVersion: string; configHash: string; logisticsHash: string; economyHash: string }) {
  exact(raw, "schemaVersion,version,approval,contractConfigHash,logisticsHash,economyHash,policy");
  if (raw.schemaVersion !== 2 || raw.version !== pins.configVersion || raw.approval !== catalogApproval() || raw.policy !== ROUTING_RULES_POLICY ||
      raw.contractConfigHash !== pins.configHash || raw.logisticsHash !== pins.logisticsHash || raw.economyHash !== pins.economyHash) invalid();
  return { schemaVersion: 2 as const, version: raw.version as string, approval: catalogApproval(), contractConfigHash: pins.configHash,
    logisticsHash: pins.logisticsHash, economyHash: pins.economyHash, policy: ROUTING_RULES_POLICY };
}
export function validateDeliveryRules(raw: DocumentData | undefined, terms: ContractTerms) {
  if (raw?.schemaVersion === 2) {
    if (!terms.routing) invalid();
    const rules = validateRoutingDeliveryRules(raw, terms);
    arrivalTime(0, terms.routing.durationMs); safe(terms.routing.xp);
    return { rules, rule: { routeId: terms.route.id, cargoId: terms.cargo.id, durationMs: terms.routing.durationMs, xp: terms.routing.xp } };
  }
  if (terms.routing) invalid();
  exact(raw, "schemaVersion,version,approval,contractConfigHash,logisticsHash,economyHash,routes");
  if (raw.schemaVersion !== 1 || raw.version !== terms.configVersion || raw.approval !== catalogApproval() ||
      raw.contractConfigHash !== terms.configHash || raw.logisticsHash !== terms.logisticsHash || raw.economyHash !== terms.economyHash ||
      !Array.isArray(raw.routes) || raw.routes.length < 1 || raw.routes.length > 5) invalid();
  const routes = (raw.routes as DocumentData[]).map(r => {
    exact(r, "routeId,cargoId,durationMs,xp"); arrivalTime(0,r.durationMs); safe(r.xp);
    return { routeId:versionId(r.routeId), cargoId:versionId(r.cargoId), durationMs:r.durationMs as number, xp:r.xp as number };
  });
  if (new Set(routes.map(r => `${r.routeId}:${r.cargoId}`)).size !== routes.length) invalid();
  const rule = routes.find(r => r.routeId === terms.route.id && r.cargoId === terms.cargo.id);if (!rule) invalid();
  return { rules: {schemaVersion:1,version:raw.version as string,approval:catalogApproval(),contractConfigHash:terms.configHash,
    logisticsHash:terms.logisticsHash,economyHash:terms.economyHash,routes}, rule };
}
export function deliveryIdFor(companyId:string, contractId:string) { return digest({companyId,contractId:versionId(contractId),domain:"delivery_v1"}); }
export function startPayload(value:unknown) {
  try {
    if (!value || typeof value !== "object" || Array.isArray(value)) invalid();
    const raw=value as DocumentData;
    exact(raw,"contractId,truckId,driverId"+(Object.hasOwn(raw,"trailerId")?",trailerId":"")+(Object.hasOwn(raw,"routeId")?",routeId":""));
    const result={contractId:versionId(raw.contractId),truckId:versionId(raw.truckId),driverId:versionId(raw.driverId)};
    // İ3: optional routeId (ROUTE_CHOICE_CONTRACT §5).
    const route=Object.hasOwn(raw,"routeId")?{routeId:routeIdPayload(raw.routeId)}:{};
    return Object.hasOwn(raw,"trailerId")?{...result,...route,trailerId:versionId(raw.trailerId)}:{...result,...route};
  } catch {throw new CommandError("INVALID_ARGUMENT");}
}
export function startSelection(payload:ReturnType<typeof startPayload>):Selection {
  return validateSelection([{assetId:payload.truckId,kind:"truck"},{assetId:payload.driverId,kind:"driver"},
    ...("trailerId" in payload ? [{assetId:payload.trailerId,kind:"trailer" as const}]:[])]);
}
/** İ3 rerouteDelivery payload: the delivery and a route id from the delivery's rerouteOptions. */
export function reroutePayload(value:unknown) {
  try {
    exact(value as DocumentData,"deliveryId,routeId");const raw=value as DocumentData;
    if(typeof raw.routeId!=="string"||!REROUTE_ROUTE_ID.test(raw.routeId))invalid();
    return {deliveryId:versionId(raw.deliveryId),routeId:raw.routeId as string};
  } catch {throw new CommandError("INVALID_ARGUMENT");}
}
export function claimPayload(value:unknown) {
  try {exact(value as DocumentData,"deliveryId");return {deliveryId:versionId((value as DocumentData).deliveryId)};}
  catch {throw new CommandError("INVALID_ARGUMENT");}
}
export function validateDelivery(raw:DocumentData|undefined,id:string,companyId:string,terms:ContractTerms) {
  if(!raw)invalid();
  exact(raw,"schemaVersion,deliveryId,companyId,contractId,status,assignmentId,assets,termsHash,routeId,cargoId,startedAt,expectedArrivalAt,deliveryRulesVersion,deliveryRulesHash,rewardState"+
    (raw.status==="completed"?",completedAt":"")+(terms.settlement?",settlement":"")+(terms.routeChoice?",plan":"")+(terms.routeChoice&&raw.roadMoment!==undefined?",roadMoment":""));
  if(raw.schemaVersion!==(terms.liveOps?5:terms.market?4:terms.bankPolicy?3:terms.settlement?2:1) || (terms.settlement && digest(raw.settlement)!==digest(terms.settlement)) || raw.companyId!==companyId || raw.deliveryId!==id || id!==deliveryIdFor(companyId,raw.contractId) ||
    raw.assignmentId!==assignmentId(companyId,id) || !["active","completed"].includes(raw.status) ||
    raw.termsHash!==digest(terms) || raw.routeId!==terms.route.id || raw.cargoId!==terms.cargo.id ||
    raw.deliveryRulesVersion!==terms.configVersion || typeof raw.deliveryRulesHash!=="string" || !/^[a-f0-9]{64}$/.test(raw.deliveryRulesHash) ||
    validateSelection(raw.assets).some(a=>a.kind==="trailer")!==(terms.requirements.trailer!==null) || !(raw.startedAt instanceof Timestamp) || !(raw.expectedArrivalAt instanceof Timestamp) ||
    raw.expectedArrivalAt.toMillis()<=raw.startedAt.toMillis() ||
    raw.rewardState!==(raw.status==="active"?"unclaimed":"claimed")) invalid();
  arrivalTime(raw.startedAt.toMillis(),raw.expectedArrivalAt.toMillis()-raw.startedAt.toMillis());
  if(raw.status==="completed" && (!(raw.completedAt instanceof Timestamp) || raw.completedAt.toMillis()<raw.expectedArrivalAt.toMillis()))invalid();
  return {deliveryId:id,contractId:raw.contractId as string,status:raw.status as "active"|"completed",assignmentId:raw.assignmentId as string,
    assets:raw.assets as Selection,startedAt:raw.startedAt as Timestamp,expectedArrivalAt:raw.expectedArrivalAt as Timestamp,
    deliveryRulesHash:raw.deliveryRulesHash as string,completedAt:raw.status==="completed"?raw.completedAt as Timestamp:null};
}
