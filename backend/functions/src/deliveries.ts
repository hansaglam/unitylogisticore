import { FieldPath, Firestore, Timestamp, Transaction } from "firebase-admin/firestore";
import { prepareCityFirstDeliveryBonus } from "./cities";
import { CommandError, executeCommand, Json, unexpectedReadError } from "./commands";
import { readFoundation } from "./company";
import { clockTime, ServerClock, serverClock, validateContract } from "./contractModel";
import { requireStartable } from "./contractEligibility";
import { readPool } from "./contracts";
import { prepareDeliverySettlement, validateSettlementJournal } from "./settlement";
import { readPinnedCosts, settlementDto } from "./operatingCosts";
import { configHash, invalid, safe, versionId } from "./economyModel";
import { prepareAssignment, readStarter, requireAssignmentRecord } from "./fleet";
import { requireUid } from "./identity";
import { CompanyState } from "./logisticsContext";
import { digest, pageRequest } from "./logisticsModel";
import { assertRuntimeEnvironment } from "./runtimeEnvironment";
import { deliveryScoreDelta, outstandingDebt, prepareCompanyScore } from "./companyScore";
import { readFounder } from "./founder";
import { purchasedLgcMinor } from "./storeState";
import { adLgcMinor } from "./adRewardsState";
import { deliveryPoints } from "./companyScoreModel";
import { isGamePage, openFirstPage } from "./openFirstPage";
import { prepareDailyQuestProgress } from "./dailyQuests";
import { routeDto } from "./roadContractModel";
import { arrivalTime, claimPayload, deliveryIdFor, MAX_TIMESTAMP, reroutePayload, startPayload, startSelection, validateDelivery, validateDeliveryRules } from "./deliveryModel";
import { ContractTerms } from "./contractModel";
import { CostCatalog } from "./operatingCosts";
import { nodeKey, ROAD_NETWORK_COLLECTION, RoadNetwork, requireRoadNetwork, ROUTE_KINDS, trRoadNetwork } from "./roadNetworkModel";
import { NEW_OFFER_MS_PER_DRIVE_MINUTE } from "./devContractIds";
import { activeEventAt, activeEvents, isWinter, ROAD_EVENT_POLICY, RoadEventPolicy, roadDelayDto, roadEventDto } from "./roadEventsModel";
import { CurrentRoute, currentRoute, effectiveTerms, firstLeg, notEnteredEdges, optionFor, optionTerms, passedNodeIndex, Plan, ROUTE_PLAN_POLICY,
  reroutePath, rerouteAvoidsEvent, rerouteQuote, schedule, Schedule, startAvoidsEvent, upcomingEventDto, validatePlan, winterPassDelivery, spareTime } from "./routePlanModel";
import { validateIdentityRequest } from "./identity";
import { planEconomyMutation } from "./economy";
import { countAnswer, crowdAfter, CrowdShare } from "./roadMomentCrowd";
import { answerDto, answerRoadMoment, choiceOf, closesAtMs, haltOf, momentDocument, paceDocument, planRoadMoment, ROAD_MOMENT_RULES, RoadHalt, RoadMoment, roadMomentDto,
  roadMomentPayload, roadMomentSource, validatePace, validateRoadMoment, worstPay } from "./roadMomentsModel";

/** İ3: the road network a route-choice contract pins, read once per transaction and checked against the source copy. */
const networks = new WeakMap<Transaction, Map<string, RoadNetwork>>();
async function pinnedNetwork(tx:Transaction,db:Firestore,terms:ContractTerms):Promise<RoadNetwork> {
  const r=terms.routing;if(!r)invalid();
  let cache=networks.get(tx);if(!cache){cache=new Map();networks.set(tx,cache);}
  const key=`${r.networkVersion}|${r.networkHash}`,cached=cache.get(key);if(cached)return cached;
  const network=requireRoadNetwork((await tx.get(db.collection(ROAD_NETWORK_COLLECTION).doc(versionId(r.networkVersion)))).data(),r.networkVersion,r.networkHash);
  cache.set(key,network);return network;
}
type Road = { network: RoadNetwork; route: CurrentRoute; ms: number; maxReroutes: number; eventPolicy: RoadEventPolicy; moment: RoadMoment | null; halt: RoadHalt | null };
/** Timing of the current route with the events known at `knownAt` (MAX_TIMESTAMP: every event, the true arrival). */
function timing(road:Road,knownAt:number):Schedule { return schedule(road.network,road.route.nodeIds,road.route.edgeIds,road.route.legs,road.ms,knownAt,road.eventPolicy,road.halt); }
/** Server time of the last write that moved the arrival: the current leg's start or the answered moment (ROAD_MOMENTS_CONTRACT). */
function lastWrite(road:Road):number { const legs=road.route.legs;return Math.max(legs[legs.length-1]!.startedAtMs,road.moment?.answer?.answeredAtMs??0); }
/** The one document that paces road moments per company. */
function paceRef(state:CompanyState){return state.companyRef.collection("roadMoments").doc("pace");}

async function contractState(tx:Transaction,state:CompanyState,id:string) {
  const ref=state.companyRef.collection("contracts").doc(versionId(id));
  const contract=validateContract((await tx.get(ref)).data(),id,state.companyId);
  const pool=await readPool(tx,state,contract.epoch);
  if(!pool?.contracts.some(c=>c.contractId===id))invalid();
  return {ref,contract};
}
async function deliveryState(tx:Transaction,db:Firestore,state:CompanyState,id:string) {
  const ref=state.companyRef.collection("deliveries").doc(versionId(id));const raw=(await tx.get(ref)).data();
  const {ref:contractRef,contract}=await contractState(tx,state,versionId(raw?.contractId));
  // İ3: a route-choice delivery's current route, costs and timing are re-derived from the terms, its plan legs and the network.
  let terms=contract.terms,road:Road|undefined;
  const choice=contract.terms.routeChoice;
  if(choice){
    const network=await pinnedNetwork(tx,db,contract.terms);
    if(!(raw?.startedAt instanceof Timestamp))invalid();
    const moment=validateRoadMoment(raw.roadMoment,{companyId:state.companyId,deliveryId:id,startedAtMs:raw.startedAt.toMillis(),jobPayMinor:contract.terms.reward}),halt=haltOf(moment);
    const route=currentRoute(choice,validatePlan(raw?.plan,choice.maxReroutes),network,halt);
    terms=effectiveTerms(contract.terms,route,route.rerouteCount===0?route.option.settlement:raw?.settlement);
    road={network,route,ms:choice.msPerDriveMinute,maxReroutes:choice.maxReroutes,eventPolicy:choice.eventPolicy,moment,halt};
  }
  const delivery=validateDelivery(raw,id,state.companyId,terms);
  await requireAssignmentRecord(tx,state,id,delivery.assets,delivery.status==="active"?"active":"released");
  const costs=await readPinnedCosts(tx,db,state,terms);
  if(contract.status!==(delivery.status==="active"?"in_progress":"completed") || !contract.acceptedAt || delivery.startedAt.toMillis()<contract.acceptedAt.toMillis())invalid();
  const rules=validateDeliveryRules((await tx.get(db.collection("v2DeliveryRules").doc(contract.terms.configVersion))).data(),terms);
  if(digest(rules.rules)!==delivery.deliveryRulesHash)invalid();
  if(road){
    const legs=road.route.legs;
    if(legs[0]!.startedAtMs!==delivery.startedAt.toMillis() || timing(road,lastWrite(road)).arrival!==delivery.expectedArrivalAt.toMillis() ||
      (delivery.completedAt && delivery.completedAt.toMillis()<timing(road,MAX_TIMESTAMP).arrival))invalid();
  }else if(arrivalTime(delivery.startedAt.toMillis(),rules.rule.durationMs)!==delivery.expectedArrivalAt.toMillis())invalid();
  if(delivery.status==="completed")await validateSettlementJournal(tx,state,id,terms,rules.rule.xp);
  return {ref,contractRef,contract,delivery,rules,terms,road,costs};
}
export function startDeliveryCommand(db:Firestore,auth:{uid:string}|undefined,data:unknown,clock:ServerClock=serverClock) {
  const states=new WeakMap<Transaction,CompanyState>();
  return executeCommand(db,auth,data,{
    name:"startDelivery",validate:startPayload,
    async resolveCompany(tx,uid){const state=await readFoundation(tx,db,uid);if(!state.economy)invalid();states.set(tx,state);return state.companyId;},
    async apply(tx,_uid,payload){
      const state=states.get(tx)!;const {ref:contractRef,contract}=await contractState(tx,state,payload.contractId);
      if(contract.status!=="accepted")throw new CommandError("DELIVERY_STATE_INVALID");
      const assets=startSelection(payload);
      // İ3 (ROUTE_CHOICE_CONTRACT §5): the start pins the route (payload routeId, else the one chosen on accept).
      const choice=contract.terms.routeChoice;
      const routeId="routeId" in payload&&payload.routeId!==undefined?payload.routeId:choice?contract.selectedRouteId:contract.terms.route.id;
      if(routeId===null)invalid();
      const option=choice?optionFor(contract.terms,routeId):undefined;
      if(!option&&routeId!==contract.terms.route.id)throw new CommandError("ROUTE_NOT_AVAILABLE");
      const terms=option?optionTerms(contract.terms,option):contract.terms;
      const network=choice?await pinnedNetwork(tx,db,contract.terms):undefined;
      const id=deliveryIdFor(state.companyId,payload.contractId),ref=state.companyRef.collection("deliveries").doc(id);
      if((await tx.get(ref)).exists)invalid();
      await requireStartable(tx,db,state,contract.terms,assets);
      await readPinnedCosts(tx,db,state,terms);
      const rules=validateDeliveryRules((await tx.get(db.collection("v2DeliveryRules").doc(contract.terms.configVersion))).data(),terms);
      if(configHash(state.economy!.config)!==contract.terms.economyHash)invalid();
      safe(rules.rule.xp,state.economy!.config.maxXp);
      const assignment=await prepareAssignment(tx,db,state,assets,id,"reserve");
      const now=clockTime(clock);if(!contract.acceptedAt || now<contract.acceptedAt.toMillis())invalid();
      let plan:Plan|undefined,arrival:number,quests:Awaited<ReturnType<typeof prepareDailyQuestProgress>>|undefined,avoided=false,planned:ReturnType<typeof planRoadMoment>|undefined;
      if(option&&network&&choice){
        plan=firstLeg(option.routeId,now);
        const route=currentRoute(choice,plan,network);
        arrival=arrivalTime(now,schedule(network,route.nodeIds,route.edgeIds,plan.legs,choice.msPerDriveMinute,now,choice.eventPolicy).arrival-now);
        // DAILY_QUESTS_CONTRACT "İ10 eki": avoid_event. Read before any write.
        avoided=startAvoidsEvent(network,choice.options,option.routeId,now,choice.eventPolicy);
        quests=await prepareDailyQuestProgress(tx,db,state,now);
        // ROAD_MOMENTS_CONTRACT §2: whether something happens to this truck is decided here, once.
        planned=planRoadMoment({companyId:state.companyId,deliveryId:id,startedAtMs:now,network,route,msPerDriveMinute:choice.msPerDriveMinute,pace:validatePace((await tx.get(paceRef(state))).data())});
      }else arrival=arrivalTime(now,rules.rule.durationMs);
      assignment.apply();
      if(avoided)quests!.apply({kind:"road",roadKind:"avoid_event"});
      if(planned)tx.set(paceRef(state),paceDocument(planned.pace));
      tx.create(ref,{schemaVersion:contract.schemaVersion,...(terms.settlement?{settlement:terms.settlement}:{}),deliveryId:id,companyId:state.companyId,contractId:payload.contractId,status:"active",assignmentId:assignment.assignmentId,
        assets,termsHash:digest(terms),routeId:terms.route.id,cargoId:terms.cargo.id,startedAt:Timestamp.fromMillis(now),expectedArrivalAt:Timestamp.fromMillis(arrival),
        deliveryRulesVersion:rules.rules.version,deliveryRulesHash:digest(rules.rules),rewardState:"unclaimed",...(plan?{plan}:{}),...(planned?.moment?{roadMoment:momentDocument(planned.moment)}:{})});
      tx.update(contractRef,{status:"in_progress"});
      return {deliveryId:id,contractId:payload.contractId,status:"active",routeId:terms.route.id,startedAt:new Date(now).toISOString(),expectedArrivalAt:new Date(arrival).toISOString()};
    }
  });
}
export function claimDeliveryRewardCommand(db:Firestore,auth:{uid:string}|undefined,data:unknown,clock:ServerClock=serverClock) {
  const states=new WeakMap<Transaction,CompanyState>();
  return executeCommand(db,auth,data,{
    name:"claimDeliveryReward",validate:claimPayload,
    async resolveCompany(tx,uid){const state=await readFoundation(tx,db,uid);if(!state.economy)invalid();states.set(tx,state);return state.companyId;},
    async apply(tx,_uid,payload){
      const state=states.get(tx)!;const loaded=await deliveryState(tx,db,state,payload.deliveryId);const {delivery,contract,rules,terms}=loaded;
      if(delivery.status!=="active")throw new CommandError("DELIVERY_STATE_INVALID");
      if(!(await readStarter(tx,db,state)).ready)invalid();
      const release=await prepareAssignment(tx,db,state,delivery.assets,delivery.deliveryId,"release");
      const reward=await prepareDeliverySettlement(tx,state,delivery.deliveryId,terms,rules.rule.xp);
      // COMPANY_SCORE_CONTRACT §4: score reads (and the open loan when the settlement does not repay one) before any write.
      const score=await prepareCompanyScore(tx,state,`delivery_${delivery.deliveryId}`);
      const debtBefore=reward.bankRepayment?null:await outstandingDebt(tx,db,state);
      // COMPANY_SCORE_CONTRACT §1.4: the founder reward, LGC bought in the store and LGC from ads are money, never points.
      const giftedAmount=((await readFounder(tx,state))?.amount??0)+await purchasedLgcMinor(tx,state)+await adLgcMinor(tx,state);
      const now=clockTime(clock);if(now<delivery.expectedArrivalAt.toMillis())throw new CommandError("DELIVERY_NOT_ARRIVED");
      // İ3: road events on edges entered after the last write still delay the arrival.
      if(loaded.road&&now<timing(loaded.road,MAX_TIMESTAMP).arrival)throw new CommandError("DELIVERY_NOT_ARRIVED");
      // DAILY_QUESTS_CONTRACT §4: today's quest progress, read before any write.
      const quests=await prepareDailyQuestProgress(tx,db,state,now);
      // CITY_UNLOCK_CONTRACT §9 (Ş7) and §9a: the city's first-delivery bonus and first visit, read before any write.
      const cityBonus=await prepareCityFirstDeliveryBonus(tx,state,contract.terms as Parameters<typeof prepareCityFirstDeliveryBonus>[2]);
      release.apply();const paid=reward.apply();
      const bonus=cityBonus?.apply(paid),balance=bonus?.balance??paid.balance,level=bonus?.level??paid.level;
      const debt=reward.bankRepayment?Number(reward.bankRepayment.debtAfter):debtBefore!;
      const companyScore=score.apply({reason:"delivery",nowMs:now,level,netWorth:Number(balance)-debt-giftedAmount,
        deliveryPoints:deliveryPoints(contract.terms.route.distance,contract.terms.coldChain??false,contract.terms.cargo.capability)});
      // "İ10 eki": winter_pass on the final (rerouted) route of a delivery started in winter.
      const winter=loaded.road&&winterPassDelivery(loaded.road.route,loaded.road.eventPolicy)?[{kind:"road" as const,roadKind:"winter_pass" as const}]:[];
      quests.apply({kind:"delivery",distanceKm:contract.terms.route.distance,originCityId:contract.terms.route.originCityId,destinationCityId:contract.terms.route.destinationCityId},...winter);
      tx.update(loaded.ref,{status:"completed",rewardState:"claimed",completedAt:Timestamp.fromMillis(now)});
      tx.update(loaded.contractRef,{status:"completed"});
      return {...settlementDto(terms),...(reward.bankRepayment?{bankRepayment:reward.bankRepayment}:{}),deliveryId:delivery.deliveryId,coldChain:contract.terms.coldChain??false,status:"completed",completedAt:new Date(now).toISOString(),reward:String(contract.terms.reward),currency:contract.terms.currency,
        scale:contract.terms.scale,operationId:paid.operationId,balance,xp:bonus?.xp??paid.xp,level,xpGained:rules.rule.xp,companyScore,
        ...(bonus&&bonus.bonuses.length?{cityBonuses:bonus.bonuses}:{}),...(bonus?.visit?{cityVisit:bonus.visit}:{})};
    }
  });
}
export async function readMyDeliveries(db:Firestore,auth:{uid:string}|undefined,data:unknown,clock:ServerClock=serverClock) {
  assertRuntimeEnvironment();const uid=requireUid(auth),page=pageRequest(data),gamePage=isGamePage(data);
  try{
    const result=await db.runTransaction(async tx=>{
      const state=await readFoundation(tx,db,uid);if(!state.companyData)invalid();
      let query=state.companyRef.collection("deliveries").orderBy(FieldPath.documentId()).limit(page.limit+1);if(page.after)query=query.startAfter(page.after);
      const docs=await tx.get(query);if(!state.economy && !docs.empty)invalid();
      // CONTRACT_CONTRACT "Açık kayıtlar ilk sayfada": every truck on the road is on the page the game reads.
      const shown=gamePage?openFirstPage((await tx.get(state.companyRef.collection("deliveries").where("status","==","active").limit(page.limit))).docs,docs,page.limit):
        {docs:docs.docs.slice(0,page.limit),nextCursor:docs.size>page.limit?docs.docs[page.limit-1]!.id:null};
      const rows=[];
      for(const doc of shown.docs){
        const loaded=await deliveryState(tx,db,state,doc.id);const {delivery,contract}=loaded;
        // Read-only preparation verifies active reservations but never applies release.
        if(delivery.status==="active")await prepareAssignment(tx,db,state,delivery.assets,delivery.deliveryId,"release");
        const scoreDelta=delivery.status==="completed"?await deliveryScoreDelta(tx,state,delivery.deliveryId):null;
        rows.push({delivery,contract,scoreDelta,terms:loaded.terms,road:loaded.road,costs:loaded.costs});
      }
      const now=clockTime(clock);
      return {serverTime:new Date(now).toISOString(),items:rows.map(({delivery:d,contract:c,scoreDelta,terms:t,road,costs})=>{
        const full=road?timing(road,MAX_TIMESTAMP).arrival:d.expectedArrivalAt.toMillis();
        const shown=road&&d.status==="active"?timing(road,now).arrival:road?full:d.expectedArrivalAt.toMillis();
        return {...settlementDto(t),deliveryId:d.deliveryId,contractId:d.contractId,status:d.status,
        originCityId:t.route.originCityId,destinationCityId:t.route.destinationCityId,routeId:t.route.id,...routeDto(t),cargoId:t.cargo.id,coldChain:t.coldChain??false,
        quantity:String(t.quantity),unit:t.cargo.unit,assets:d.assets,startedAt:d.startedAt.toDate().toISOString(),expectedArrivalAt:new Date(shown).toISOString(),
        arrivalReady:d.status==="active"&&now>=full,completedAt:d.completedAt?.toDate().toISOString()??null,
        reward:String(t.reward),currency:t.currency,scale:t.scale,companyScoreDelta:scoreDelta,
        ...(road?{plan:planDto(road,c.terms,costs,d.status==="active",now)}:{}),...(road&&d.status==="active"?upcomingField(road,now):{}),...(road?momentField(road,t.reward,d.status==="active",now):{})};}),nextCursor:shown.nextCursor};
    },{readOnly:true});
    return {protocolVersion:1,serverTime:result.serverTime,result:{items:result.items,nextCursor:result.nextCursor}};
  }catch(error){if(error instanceof CommandError)throw error;throw unexpectedReadError(error, "getMyDeliveries");}
}

/** İ10: the optional upcomingEvent item field, beside plan (absent when no event lies ahead). */
function upcomingField(road:Road,now:number):{upcomingEvent?:NonNullable<ReturnType<typeof upcomingEventDto>>} {
  const upcoming=upcomingEventDto(road.network,road.route,timing(road,now),now,road.ms,road.maxReroutes,road.eventPolicy);
  return upcoming?{upcomingEvent:upcoming}:{};
}
/** ROAD_MOMENTS_CONTRACT §3: the optional roadMoment item field. */
function momentField(road:Road,jobPayMinor:number,active:boolean,now:number):{roadMoment?:NonNullable<ReturnType<typeof roadMomentDto>>} {
  if(!road.moment)return {};
  const known=timing(road,active?now:MAX_TIMESTAMP);
  const dto=roadMomentDto(road.moment,{active,nowMs:now,route:road.route,nodeTimes:known.nodeTimes,jobPayMinor,spareMs:active?spareTime(road.network,road.route,known,now,road.ms):0});
  return dto?{roadMoment:dto}:{};
}
/** Remaining reroute choices from the vehicle's last passed node (ROUTE_CHOICE_CONTRACT §5); none once the limit is used. */
function rerouteChoices(road:Road,terms:ContractTerms,costs:CostCatalog|undefined,now:number) {
  const known=timing(road,now),legs=road.route.legs;
  if(!costs||now>=known.arrival||road.route.rerouteCount>=road.maxReroutes||now<=lastWrite(road))return [];
  const passed=passedNodeIndex(known,legs[legs.length-1]!.fromNodeIndex,now),from=road.route.nodeIds[passed]!;
  const destination=road.route.nodeIds[road.route.nodeIds.length-1]!;
  return ROUTE_KINDS.flatMap(kind=>{
    const routeId=`rt-${nodeKey(road.network,from)}-${nodeKey(road.network,destination)}-${kind}`;
    const next=reroutePath(road.network,road.route,passed,routeId);if(!next)return [];
    const quote=rerouteQuote(costs,terms,routeId,next.facts);if(!quote)return [];
    const newLegs=[...legs,{routeId,fromNodeIndex:passed,startedAtMs:now}];
    const arrival=schedule(road.network,next.nodeIds,next.edgeIds,newLegs,road.ms,now,road.eventPolicy,road.halt).arrival;
    const effective=effectiveTerms(terms,{routeId,kind,facts:next.facts},quote);
    return [{routeId,kind,fromNodeId:from,nodeIds:next.nodeIds.slice(passed),edgeIds:next.edgeIds.slice(passed),distanceKm:next.facts.distanceKm,
      motorwayKm:next.facts.motorwayKm,driveMinutes:next.facts.driveMinutes,xp:effective.routing!.xp,expectedArrivalAt:new Date(arrival).toISOString(),
      settlement:(settlementDto(effective) as {settlement?:unknown}).settlement}];
  });
}
function planDto(road:Road,terms:ContractTerms,costs:CostCatalog|undefined,active:boolean,now:number) {
  const known=timing(road,active?now:MAX_TIMESTAMP),legs=road.route.legs;
  const passed=active?passedNodeIndex(known,legs[legs.length-1]!.fromNodeIndex,now):road.route.nodeIds.length-1;
  const ahead=active?road.route.edgeIds.slice(passed).flatMap(id=>{const edge=road.network.edges.find(e=>e.id===id)!;
    const e=activeEventAt(road.network.version,edge,now,road.eventPolicy);return e?[e.eventId]:[];}):[];
  return {policy:ROUTE_PLAN_POLICY,rerouteCount:road.route.rerouteCount,maxReroutes:road.maxReroutes,passedNodeIndex:passed,
    nodeTimes:known.nodeTimes.map(t=>new Date(t).toISOString()),
    delays:known.delays.filter(d=>d.appliedAt<=now).map(roadDelayDto),
    eventsAhead:ahead,rerouteOptions:active?rerouteChoices(road,terms,costs,now):[]};
}

/** İ3 rerouteDelivery (ROUTE_CHOICE_CONTRACT §5): switch the rest of an active delivery to another route from the last passed node.
 * Costs, XP and the arrival are re-derived; money moves only at settlement. Never retried automatically by the client. */
export function rerouteDeliveryCommand(db:Firestore,auth:{uid:string}|undefined,data:unknown,clock:ServerClock=serverClock) {
  const states=new WeakMap<Transaction,CompanyState>();
  return executeCommand(db,auth,data,{
    name:"rerouteDelivery",validate:reroutePayload,
    async resolveCompany(tx,uid){const state=await readFoundation(tx,db,uid);if(!state.economy)invalid();states.set(tx,state);return state.companyId;},
    async apply(tx,_uid,payload){
      const state=states.get(tx)!;const loaded=await deliveryState(tx,db,state,payload.deliveryId);const {delivery,contract,road,costs}=loaded;
      if(delivery.status!=="active"||!road||!costs)throw new CommandError("DELIVERY_STATE_INVALID");
      const now=clockTime(clock),legs=road.route.legs,last=legs[legs.length-1]!;
      if(now<lastWrite(road))invalid();
      const known=timing(road,now);
      if(now>=known.arrival)throw new CommandError("DELIVERY_STATE_INVALID");
      if(road.route.rerouteCount>=road.maxReroutes)throw new CommandError("REROUTE_LIMIT_REACHED");
      if(now===lastWrite(road))throw new CommandError("ROUTE_NOT_AVAILABLE");
      const passed=passedNodeIndex(known,last.fromNodeIndex,now);
      const next=reroutePath(road.network,road.route,passed,payload.routeId);if(!next)throw new CommandError("ROUTE_NOT_AVAILABLE");
      const quote=rerouteQuote(costs,contract.terms,payload.routeId,next.facts);if(!quote)throw new CommandError("ROUTE_NOT_AVAILABLE");
      const plan:Plan={policy:ROUTE_PLAN_POLICY,legs:[...legs,{routeId:payload.routeId,fromNodeIndex:passed,startedAtMs:now}]};
      const route=currentRoute(contract.terms.routeChoice!,plan,road.network,road.halt);
      const terms=effectiveTerms(contract.terms,route,quote);
      validateDeliveryRules((await tx.get(db.collection("v2DeliveryRules").doc(contract.terms.configVersion))).data(),terms);
      safe(terms.routing!.xp,state.economy!.config.maxXp);
      const arrival=arrivalTime(delivery.startedAt.toMillis(),schedule(road.network,route.nodeIds,route.edgeIds,plan.legs,road.ms,now,road.eventPolicy,road.halt).arrival-delivery.startedAt.toMillis());
      // "İ10 eki": reroute_event when the road it leaves has an event ahead that the new road avoids. Read before any write.
      const avoided=rerouteAvoidsEvent(road.network,notEnteredEdges(road.route,known,now),next.edgeIds.slice(passed),now,road.eventPolicy);
      const quests=await prepareDailyQuestProgress(tx,db,state,now);
      tx.update(loaded.ref,{plan,routeId:terms.route.id,settlement:quote,termsHash:digest(terms),expectedArrivalAt:Timestamp.fromMillis(arrival)});
      if(avoided)quests.apply({kind:"road",roadKind:"reroute_event"});
      return {...settlementDto(terms),deliveryId:delivery.deliveryId,routeId:terms.route.id,kind:route.kind,rerouteCount:route.rerouteCount,
        maxReroutes:road.maxReroutes,expectedArrivalAt:new Date(arrival).toISOString()};
    }
  });
}

/** ROAD_MOMENTS_CONTRACT §4 resolveRoadMoment: the player's one answer to what happened to a truck. A financial command: one idempotency
 * key, never retried automatically by the client. The answer, its time and its money are written in this transaction or not at all.
 * What the other drivers chose (§5a) is added to the reply, not to the receipt. */
export async function resolveRoadMomentCommand(db:Firestore,auth:{uid:string}|undefined,data:unknown,clock:ServerClock=serverClock) {
  const states=new WeakMap<Transaction,CompanyState>();
  const reply=await executeCommand(db,auth,data,{
    name:"resolveRoadMoment",validate:roadMomentPayload,
    async resolveCompany(tx,uid){const state=await readFoundation(tx,db,uid);if(!state.economy)invalid();states.set(tx,state);return state.companyId;},
    async apply(tx,_uid,payload){
      const state=states.get(tx)!,economy=state.economy!;
      if(economy.config.currency!==ROAD_MOMENT_RULES.currency||economy.config.scale!==ROAD_MOMENT_RULES.scale)invalid();
      const loaded=await deliveryState(tx,db,state,payload.deliveryId);const {delivery,contract,road}=loaded;
      if(!road?.moment)throw new CommandError("MOMENT_NOT_ACTIVE");
      if(road.moment.answer)throw new CommandError("MOMENT_ALREADY_RESOLVED");
      if(delivery.status!=="active")throw new CommandError("MOMENT_NOT_ACTIVE");
      const choice=choiceOf(road.moment.type,payload.choiceId);if(!choice)throw new CommandError("INVALID_ARGUMENT");
      const now=clockTime(clock),known=timing(road,now);
      // Also not before the last reroute, whose arrival this answer would move.
      if(now<road.moment.opensAtMs||now>=closesAtMs(known.nodeTimes)||now<lastWrite(road))throw new CommandError("MOMENT_NOT_ACTIVE");
      const answer=answerRoadMoment(road.moment,choice,{companyId:state.companyId,deliveryId:delivery.deliveryId,nowMs:now,jobPayMinor:contract.terms.reward,
        spareMs:spareTime(road.network,road.route,known,now,road.ms)});
      // Whatever its luck would be: a refusal must not tell how it goes.
      if(economy.balance+worstPay(contract.terms.reward,choice)<0)throw new CommandError("INSUFFICIENT_FUNDS");
      const answered:RoadMoment={...road.moment,answer},halted:Road={...road,moment:answered,halt:haltOf(answered)};
      const arrival=arrivalTime(delivery.startedAt.toMillis(),timing(halted,now).arrival-delivery.startedAt.toMillis());
      // Money and XP only for an answer that has some; its source is single-use for ever.
      const source=roadMomentSource(delivery.deliveryId);
      const plan=answer.rewardMinor!==0||answer.rewardXp!==0?planEconomyMutation(tx,state,economy.config,source,answer.rewardMinor,answer.rewardXp,"road_moment"):null;
      if(plan&&(await tx.get(state.companyRef.collection("claims").doc(source))).exists)invalid();
      tx.update(loaded.ref,{roadMoment:momentDocument(answered),expectedArrivalAt:Timestamp.fromMillis(arrival)});
      countAnswer(tx,db,answered.type,delivery.deliveryId,choice.choiceId);
      const paid=plan?.apply()??{balance:String(economy.balance),xp:economy.xp,level:economy.level};
      return {deliveryId:delivery.deliveryId,type:answered.type,...answerDto(answered),currency:economy.config.currency,scale:economy.config.scale,
        balance:paid.balance,xp:paid.xp,level:paid.level,expectedArrivalAt:new Date(arrival).toISOString()};
    }
  });
  const result=reply.result as {type:RoadMoment["type"];choiceId:string;answeredAt:string}&Record<string,Json>,crowd=await crowdAfter(db,result,clock);
  return {...reply,result:{...result,...(crowd?{crowd}:{})} as typeof result&{crowd?:CrowdShare[]}};
}

const MAX_EVENT_DELIVERIES = 20;
/** İ3 getMyRoadEvents (ROUTE_CHOICE_CONTRACT §4): the world's active road events, and those on the edges the player's active
 * deliveries have not entered yet. Computed from server time; nothing is stored. */
export async function readMyRoadEvents(db:Firestore,auth:{uid:string}|undefined,data:unknown,clock:ServerClock=serverClock) {
  assertRuntimeEnvironment();const uid=requireUid(auth);validateIdentityRequest(data);
  try{
    const result=await db.runTransaction(async tx=>{
      const state=await readFoundation(tx,db,uid);if(!state.companyData)invalid();
      const docs=await tx.get(state.companyRef.collection("deliveries").where("status","==","active").limit(MAX_EVENT_DELIVERIES));
      if(!state.economy&&!docs.empty)invalid();
      const loaded=[];for(const doc of docs.docs)loaded.push(await deliveryState(tx,db,state,doc.id));
      const now=clockTime(clock),network=trRoadNetwork(),events=activeEvents(network,now,ROAD_EVENT_POLICY);
      const onMyRoutes=new Map<string,string[]>();
      for(const {delivery,road} of loaded){
        if(!road||delivery.status!=="active")continue;
        const known=timing(road,now),legs=road.route.legs;
        if(now>=known.arrival)continue;
        const ahead=new Set(road.route.edgeIds.slice(passedNodeIndex(known,legs[legs.length-1]!.fromNodeIndex,now)));
        // İ6: each delivery sees the events of the policy its contract pinned (a v3 delivery keeps road_events_v1).
        const own=road.eventPolicy===ROAD_EVENT_POLICY?events:activeEvents(network,now,road.eventPolicy);
        for(const e of own)if(ahead.has(e.edgeId))onMyRoutes.set(e.eventId,[...(onMyRoutes.get(e.eventId)??[]),delivery.deliveryId]);
      }
      return {serverTime:new Date(now).toISOString(),result:{networkVersion:network.version,eventPolicy:ROAD_EVENT_POLICY,winter:isWinter(now,ROAD_EVENT_POLICY),
        events:events.map(e=>roadEventDto(e,NEW_OFFER_MS_PER_DRIVE_MINUTE)),onMyRoutes:[...onMyRoutes].sort(([a],[b])=>a<b?-1:a>b?1:0).map(([eventId,deliveryIds])=>({eventId,deliveryIds:deliveryIds.sort()}))}};
    },{readOnly:true});
    return {protocolVersion:1,serverTime:result.serverTime,result:result.result};
  }catch(error){if(error instanceof CommandError)throw error;throw unexpectedReadError(error,"getMyRoadEvents");}
}
