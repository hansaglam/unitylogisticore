import { eventStatus } from "./liveOpsModel";
import { marketEpoch } from "./marketModel";
import { DocumentData, DocumentSnapshot, FieldPath, FieldValue, Firestore, Timestamp, Transaction } from "firebase-admin/firestore";
import { CommandError, executeCommand, parseCommandRequest, unexpectedReadError } from "./commands";
import { readFoundation } from "./company";
import { exact, invalid, safe, versionId } from "./economyModel";
import { companyAssets, companyTrucks, Selection, validateSelection } from "./fleet";
import { requireUid } from "./identity";
import { CompanyState } from "./logisticsContext";
import { digest, pageRequest } from "./logisticsModel";
import { assertLocalEnvironment } from "./localEnvironment";
import { acceptPayload, clockTime, contractDto, contractIdFor, epochFor, expired, makeTerms, ServerClock, serverClock, validateContract } from "./contractModel";
import { eligibleAssetsDto, readContractConfig, requireAcceptable, requireOfferable } from "./contractEligibility";
import { DEV_CONTRACT_V4_POOL, DEV_FIRST_CONTRACT_CANDIDATES, LOCAL_DEV_CONTRACT_V2, LOCAL_DEV_CONTRACT_V3, LOCAL_DEV_CONTRACT_V4, LOCAL_DEV_CONTRACT_V5, LOCAL_DEV_CONTRACT_V6, LOCAL_DEV_CONTRACT_V7, LOCAL_DEV_CONTRACT_V8, LOCAL_DEV_CONTRACT_V9, LOCAL_DEV_CONTRACT_V10, LOCAL_DEV_CONTRACT_V11, LOCAL_DEV_CONTRACT_V12, LOCAL_DEV_CONTRACT_VERSION } from "./devContractIds";
import { LOCAL_DEV_FLEET_V2, validateDevFleetV2 } from "./devFleetCatalog";
import { LOCAL_DEV_ROUTE_NETWORK_V2, devRouteNetworkV2Digest } from "./devRouteNetworkV2";
import { readPinnedCosts, settlementDto } from "./operatingCosts";
import { assertLogisticsRepinComplete } from "./repinCatalog";
import { readFacility, warehouseInputs } from "./facility";
import { warehouseInputsOf } from "./warehouseBonus";
import { offerCityAccess, readCityState } from "./cities";
import { ROUTE_NETWORK_COLLECTION, assertContractRoutesOnNetwork, requireRouteNetwork } from "./routeNetworkModel";
import { ROAD_NETWORK_COLLECTION, requireRoadNetwork } from "./roadNetworkModel";
import { MAX_POOL_SLOTS, offerCount, OfferHistory, recentRoutes, validateOfferHistory, withPool } from "./offerPoolModel";
import { assertRoadConfigOnNetwork, makeRoadPool, RoadContext, RoadContractConfig } from "./roadContractModel";
import type { CostCatalog } from "./operatingCosts";
import { eventsOnRoute, optionFor, optionTerms } from "./routePlanModel";
import { ensureContractOffers } from "./offerRefresh";
import { isGamePage, openFirstPage } from "./openFirstPage";

/** İ2: the pinned road network the catalog names, checked against the source copy (reads only). */
async function roadContext(tx: Transaction, db: Firestore, config: RoadContractConfig, companyId: string, epoch: number,
  costs: CostCatalog | undefined, maxXp: number): Promise<RoadContext> {
  const network = requireRoadNetwork((await tx.get(db.collection(ROAD_NETWORK_COLLECTION).doc(config.roadNetwork.version))).data(),
    config.roadNetwork.version, config.roadNetwork.hash);
  assertRoadConfigOnNetwork(config, network, costs, maxXp);
  return { companyId, epoch, network, networkHash: config.roadNetwork.hash };
}
const poolRef = (state: CompanyState, epoch: number) => state.companyRef.collection("contractPools").doc(`epoch_${safe(epoch)}`);
/** Validate the entire bounded pool, including aggregate quota, without repricing snapshots. */
export async function readPool(tx: Transaction, state: CompanyState, epoch: number) {
  const ref = poolRef(state,epoch); const snapshot = await tx.get(ref);
  if (!snapshot.exists) return null;
  const marker = snapshot.data();
  exact(marker,"schemaVersion,companyId,epoch,epochDurationMs,offerTtlMs,configVersion,configHash,termsHashes,acceptedCount,maxAcceptedPerEpoch,createdAt");
  versionId(marker.configVersion);
  if (![1,2,3,4,5].includes(marker.schemaVersion) || marker.companyId !== state.companyId || marker.epoch !== epoch ||
      safe(marker.epochDurationMs,604800000)<1 || safe(marker.offerTtlMs,2*marker.epochDurationMs)<1 ||
      !Array.isArray(marker.termsHashes) || marker.termsHashes.length<1 || marker.termsHashes.length>MAX_POOL_SLOTS ||
      safe(marker.maxAcceptedPerEpoch,marker.termsHashes.length)<1 || !(marker.createdAt instanceof Timestamp) ||
      epochFor(marker.createdAt.toMillis(),marker.epochDurationMs)!==epoch) invalid();
  safe(marker.acceptedCount,marker.maxAcceptedPerEpoch);
  const refs=marker.termsHashes.map((_:unknown,i:number)=>state.companyRef.collection("contracts").doc(contractIdFor(state.companyId,epoch,i)));
  const docs=await tx.getAll(...refs);
  const contracts=docs.map((doc,i)=>{
    const value=validateContract(doc.data(),doc.id,state.companyId);
    if(value.schemaVersion!==marker.schemaVersion || value.epoch!==epoch || value.slot!==i || value.terms.configVersion!==marker.configVersion || value.terms.configHash!==marker.configHash ||
      digest(value.terms)!==marker.termsHashes[i] || !value.createdAt.isEqual(marker.createdAt) ||
      value.expiresAt.toMillis()!==epoch*marker.epochDurationMs+marker.offerTtlMs) invalid();
    return value;
  });
  if(contracts.filter(c=>c.status!=="offered").length!==marker.acceptedCount) invalid();
  return {ref,marker,contracts,refs};
}
/** CONTRACT_CONTRACT "Geç kurulan havuz uzar": a pool the server's own generation builds with less than this left in its
 * epoch lasts until the end of the next epoch (offerTtlMs = 2 × epochDurationMs). */
export const LATE_POOL_WINDOW_MS = 300000;
/** True when a pool's offers outlive its own epoch (a late pool): the next epoch builds none. */
export const poolExtended = (marker: DocumentData | undefined) =>
  !!marker && typeof marker.offerTtlMs === "number" && typeof marker.epochDurationMs === "number" && marker.offerTtlMs > marker.epochDurationMs;
async function readOfferHistory(tx:Transaction,state:CompanyState) {
  const ref=state.companyRef.collection("state").doc("offerHistory");
  return {ref,pools:validateOfferHistory((await tx.get(ref)).data(),state.companyId)};
}
function writeOfferHistory(tx:Transaction,state:CompanyState,history:Awaited<ReturnType<typeof readOfferHistory>>,pools:OfferHistory) {
  tx.set(history.ref,{schemaVersion:1,companyId:state.companyId,pools,updatedAt:FieldValue.serverTimestamp()});
}
/** "Tır sayısıyla büyüyen havuz eki": after a truck purchase the pool that is open now gets the new truck's offers at once, with
 * the pool's own creation and end time. Adds nothing when the pool already has them or comes from an older catalog. */
export function extendContractOffersCommand(db:Firestore,auth:{uid:string}|undefined,data:unknown,plan:{epoch:number},clock:ServerClock=serverClock) {
  const states=new WeakMap<Transaction,CompanyState>(),epoch=safe(plan.epoch);
  return executeCommand(db,auth,data,{
    name:"extendContractOffers",
    validate(payload){exact(payload as DocumentData,"");return {epoch};},
    async resolveCompany(tx,uid){const state=await readFoundation(tx,db,uid);if(!state.economy) invalid();states.set(tx,state);return state.companyId;},
    async apply(tx){
      const state=states.get(tx)!,pool=await readPool(tx,state,epoch);if(!pool) invalid();
      const {config,costs}=await readContractConfig(tx,db,state,pool.marker.configVersion);
      const have=pool.contracts.length;
      if(!("roadNetwork" in config)||!config.offerPool) return {epoch,contractIds:[]};
      const count=offerCount(config,(await companyTrucks(tx,state)).size);
      if(count<=have) return {epoch,contractIds:[]};
      const road=await roadContext(tx,db,config,state.companyId,epoch,costs,state.economy!.config.maxXp);
      const facility=await readFacility(tx,db,state),cities=await readCityState(tx,state),history=await readOfferHistory(tx,state);
      const access=cities?await offerCityAccess(tx,state,cities,epoch):undefined,now=clockTime(clock);
      const expiresAt=pool.contracts[0]!.expiresAt,createdAt=pool.marker.createdAt as Timestamp;
      if(now<createdAt.toMillis()||now>=expiresAt.toMillis()) throw new CommandError("OFFER_EXPIRED");
      const listed=pool.contracts.map(c=>c.terms.route.id);
      const terms=makeRoadPool(config,have,count,listed,recentRoutes(history.pools,epoch,config.offerPool.recentPools),pool.contracts[0]!.terms.candidateAssets,
        state.economy!.config,costs,warehouseInputs(facility,cities?.headquartersCityId??null),road,access);
      const refs=terms.map((_,i)=>state.companyRef.collection("contracts").doc(contractIdFor(state.companyId,epoch,have+i)));
      if((await tx.getAll(...refs)).some(doc=>doc.exists)) invalid();
      for(const term of terms) await requireOfferable(tx,db,state,term);
      terms.forEach((term,i)=>tx.create(refs[i]!,{schemaVersion:config.schemaVersion,companyId:state.companyId,contractId:refs[i]!.id,
        status:"offered",epoch,slot:have+i,terms:term,termsHash:digest(term),createdAt,expiresAt}));
      tx.update(pool.ref,{termsHashes:[...pool.marker.termsHashes,...terms.map(digest)],maxAcceptedPerEpoch:count});
      writeOfferHistory(tx,state,history,withPool(history.pools,epoch,[...listed,...terms.map(t=>t.route.id)],config.offerPool.recentPools));
      return {epoch,contractIds:refs.map(ref=>ref.id)};
    }
  });
}
/** Trusted backend plan only: epoch and candidate assets are never public request fields. `extendLate` is the server's
 * own generation (offerRefresh.ts) only. */
export function generateContractOffers(db: Firestore, auth: {uid:string}|undefined, data:unknown,
  plan:{configVersion:string;epoch:number;assets:Selection;extendLate?:boolean}, clock:ServerClock=serverClock) {
  const version=versionId(plan.configVersion);const epoch=safe(plan.epoch);const assets=validateSelection(plan.assets);
  const states=new WeakMap<Transaction,CompanyState>();
  let pinnedMarketEpoch:number|undefined;
  let pinnedEventState:string|undefined,pinnedEventTime:number|undefined;
  const key=parseCommandRequest(data).idempotencyKey;
  return executeCommand(db,auth,data,{
    name:"generateContractOffers",
    validate(payload){exact(payload as DocumentData,"");return {configVersion:version,epoch,assets};},
    async resolveCompany(tx,uid){
      const state=await readFoundation(tx,db,uid);if(!state.economy) invalid();
      if(version===LOCAL_DEV_CONTRACT_VERSION||version===LOCAL_DEV_CONTRACT_V2||version===LOCAL_DEV_CONTRACT_V3||version===LOCAL_DEV_CONTRACT_V4||version===LOCAL_DEV_CONTRACT_V5||version===LOCAL_DEV_CONTRACT_V6||version===LOCAL_DEV_CONTRACT_V7||version===LOCAL_DEV_CONTRACT_V8||version===LOCAL_DEV_CONTRACT_V9||version===LOCAL_DEV_CONTRACT_V10||version===LOCAL_DEV_CONTRACT_V11||version===LOCAL_DEV_CONTRACT_V12) await assertLogisticsRepinComplete(tx,db,state);
      // No pool while the previous epoch's late pool is still open (any path, the developer command included).
      if(epoch>0&&poolExtended((await tx.get(poolRef(state,epoch-1))).data())) invalid();
      if(!await readPool(tx,state,epoch)) {
        const remnants=await tx.getAll(state.playerRef.collection("commands").doc(key),
          ...Array.from({length:MAX_POOL_SLOTS},(_,slot)=>state.companyRef.collection("contracts").doc(contractIdFor(state.companyId,epoch,slot))));
        if(remnants.some(doc=>doc.exists)) invalid();
      }
      states.set(tx,state);return state.companyId;
    },
    async apply(tx){
      const state=states.get(tx)!;
      const {config,costs,market,liveOps}=await readContractConfig(tx,db,state,version);
      let road:RoadContext|undefined;
      if("roadNetwork" in config){
        road=await roadContext(tx,db,config,state.companyId,epoch,costs,state.economy!.config.maxXp);
        if((version===LOCAL_DEV_CONTRACT_V2||version===LOCAL_DEV_CONTRACT_V3) && (config.logisticsVersion!==LOCAL_DEV_FLEET_V2 || config.logisticsHash!==digest(validateDevFleetV2()) ||
           config.epochDurationMs!==DEV_FIRST_CONTRACT_CANDIDATES.epochDurationMs || config.offerTtlMs!==DEV_FIRST_CONTRACT_CANDIDATES.offerTtlMs)) invalid();
        // İ6/İ6b/FB8/FB11/FB12/İ10/city character: lc_dev_contract_v4, v5, v6, v7, v8, v9, v10, v11 and v12 use 20-minute pools (DEV_CONTRACT_V4_POOL), the generator computes its epoch with the same value.
        if((version===LOCAL_DEV_CONTRACT_V4||version===LOCAL_DEV_CONTRACT_V5||version===LOCAL_DEV_CONTRACT_V6||version===LOCAL_DEV_CONTRACT_V7||version===LOCAL_DEV_CONTRACT_V8||version===LOCAL_DEV_CONTRACT_V9||version===LOCAL_DEV_CONTRACT_V10||version===LOCAL_DEV_CONTRACT_V11||version===LOCAL_DEV_CONTRACT_V12) && (config.logisticsVersion!==LOCAL_DEV_FLEET_V2 || config.logisticsHash!==digest(validateDevFleetV2()) ||
           config.epochDurationMs!==DEV_CONTRACT_V4_POOL.epochDurationMs || config.offerTtlMs!==DEV_CONTRACT_V4_POOL.offerTtlMs)) invalid();
      }else if(version===LOCAL_DEV_CONTRACT_VERSION){
        const network=requireRouteNetwork(
          (await tx.get(db.collection(ROUTE_NETWORK_COLLECTION).doc(LOCAL_DEV_ROUTE_NETWORK_V2))).data(),
          LOCAL_DEV_ROUTE_NETWORK_V2, devRouteNetworkV2Digest());
        assertContractRoutesOnNetwork(config, network);
        if(config.logisticsVersion!==LOCAL_DEV_FLEET_V2 || config.logisticsHash!==digest(validateDevFleetV2()) ||
           config.epochDurationMs!==DEV_FIRST_CONTRACT_CANDIDATES.epochDurationMs ||
           config.offerTtlMs!==DEV_FIRST_CONTRACT_CANDIDATES.offerTtlMs) invalid();
      }
      if((await tx.get(poolRef(state,epoch))).exists) invalid();
      // Warehouse bonus facts are read before the trusted clock; a corrupt facility rejects the whole pool.
      const facility=config.warehouseBonusPolicy?await readFacility(tx,db,state):undefined;
      // Ş5 (CITY_UNLOCK_CONTRACT §10a): the bonus city is the HQ when one was selected; a corrupt city state rejects the pool.
      const cities=facility||road?await readCityState(tx,state):null;
      const now=clockTime(clock);
      const warehouse=facility?warehouseInputs(facility,cities?.headquartersCityId??null):undefined;
      if(epochFor(now,config.epochDurationMs)!==epoch || now>=epoch*config.epochDurationMs+config.offerTtlMs) throw new CommandError("OFFER_EXPIRED");
      const late=plan.extendLate===true&&(epoch+1)*config.epochDurationMs-now<LATE_POOL_WINDOW_MS;
      // A late pool reads the next epoch's marker too: with the previous-epoch read above, the two cannot both commit.
      if(late&&(await tx.get(poolRef(state,epoch+1))).exists) invalid();
      const offerTtlMs=late?2*config.epochDurationMs:config.offerTtlMs, expiry=epoch*config.epochDurationMs+offerTtlMs;
      const currentMarketEpoch=market?marketEpoch(now,market.periodMs):undefined;
      if(currentMarketEpoch!==undefined){
        if(pinnedMarketEpoch!==undefined&&pinnedMarketEpoch!==currentMarketEpoch)invalid();
        pinnedMarketEpoch=currentMarketEpoch;
      }
      if(pinnedEventState!==undefined&&!liveOps)invalid();
      if(liveOps){
        const eventState=digest({configHash:digest(config),catalogHash:digest(liveOps),states:liveOps.events.filter(e=>e.enabled).map(e=>({id:e.eventId,status:eventStatus(e,now)}))});
        if(pinnedEventState!==undefined&&(pinnedEventState!==eventState||now<pinnedEventTime!))invalid();
        pinnedEventState=eventState;pinnedEventTime??=now;
      }
      // Ş6/§8a: with an HQ, road offers run between open cities only, fixed-origin slots leave from the HQ and pending new
      // cities get a job; the set is pinned in terms (cityAccess v2).
      const access=road&&cities?await offerCityAccess(tx,state,cities,epoch):undefined;
      // "Tır sayısıyla büyüyen havuz eki": the pool size follows the company's trucks, its routes avoid the last lists.
      const growing="roadNetwork" in config&&config.offerPool?config:undefined;
      const count=offerCount(growing??config,growing?(await companyTrucks(tx,state)).size:1);
      const history=growing?await readOfferHistory(tx,state):null;
      const terms=growing?makeRoadPool(growing,0,count,[],recentRoutes(history!.pools,epoch,growing.offerPool!.recentPools),assets,state.economy!.config,costs,warehouse,road,access):
        config.templates.map((_,slot)=>makeTerms(config,slot,assets,state.economy!.config,costs,market,currentMarketEpoch,liveOps,pinnedEventTime,warehouse,road,access));
      const refs=terms.map((_,slot)=>state.companyRef.collection("contracts").doc(contractIdFor(state.companyId,epoch,slot)));
      if((await tx.getAll(...refs)).some(doc=>doc.exists)) invalid();
      for(const term of terms) await requireOfferable(tx,db,state,term);
      const createdAt=Timestamp.fromMillis(pinnedEventTime??now),expiresAt=Timestamp.fromMillis(expiry);
      for(let slot=0;slot<terms.length;slot++) tx.create(refs[slot]!,{schemaVersion:config.schemaVersion,companyId:state.companyId,contractId:refs[slot]!.id,
        status:"offered",epoch,slot,terms:terms[slot],termsHash:digest(terms[slot]),createdAt,expiresAt});
      tx.create(poolRef(state,epoch),{schemaVersion:config.schemaVersion,companyId:state.companyId,epoch,epochDurationMs:config.epochDurationMs,offerTtlMs,
        configVersion:version,configHash:digest(config),termsHashes:terms.map(digest),acceptedCount:0,maxAcceptedPerEpoch:growing?count:config.maxAcceptedPerEpoch,createdAt});
      if(growing) writeOfferHistory(tx,state,history!,withPool(history!.pools,epoch,terms.map(t=>t.route.id),growing.offerPool!.recentPools));
      return {epoch,contractIds:refs.map(ref=>ref.id)};
    }
  });
}
export function acceptContractCommand(db:Firestore,auth:{uid:string}|undefined,data:unknown,clock:ServerClock=serverClock) {
  const states=new WeakMap<Transaction,CompanyState>();
  return executeCommand(db,auth,data,{
    name:"acceptContract",validate:acceptPayload,
    // Only current authorization/consistency here. Historical replay bypasses current offer/availability predicates.
    async resolveCompany(tx,uid){const state=await readFoundation(tx,db,uid);if(!state.economy) invalid();states.set(tx,state);return state.companyId;},
    async apply(tx,_uid,payload){
      const state=states.get(tx)!;const ref=state.companyRef.collection("contracts").doc(payload.contractId);
      const contract=validateContract((await tx.get(ref)).data(),payload.contractId,state.companyId);
      const pool=await readPool(tx,state,contract.epoch);if(!pool) invalid();
      if(contract.status!=="offered") throw new CommandError("CONTRACT_NOT_OFFERED");
      const {config,costs,market,liveOps}=await readContractConfig(tx,db,state,contract.terms.configVersion);
      const road="roadNetwork" in config?await roadContext(tx,db,config,state.companyId,contract.epoch,costs,state.economy!.config.maxXp):undefined;
      if(digest(makeTerms(config,contract.slot,contract.terms.candidateAssets,state.economy!.config,costs,market,contract.terms.market?.snapshot.epoch,liveOps,contract.terms.liveOps?.selectedAt,
        contract.terms.warehouse?warehouseInputsOf(contract.terms.warehouse):undefined,road,
        contract.terms.cityAccess,contract.terms.routeVariety))!==digest(contract.terms)) invalid();
      await requireAcceptable(tx,db,state,contract.terms);
      const now=clockTime(clock);
      if(now<contract.createdAt.toMillis() || expired(contract.status,contract.expiresAt.toMillis(),now)) throw new CommandError("OFFER_EXPIRED");
      if(pool.marker.acceptedCount>=pool.marker.maxAcceptedPerEpoch) throw new CommandError("CONTRACT_QUOTA_REACHED");
      // İ3 (ROUTE_CHOICE_CONTRACT §5): default shortest; a route of another contract or a dropped kind is ROUTE_NOT_AVAILABLE.
      const routeId=payload.routeId??contract.terms.route.id;
      const option=contract.terms.routeChoice?optionFor(contract.terms,routeId):undefined;
      if(!option&&routeId!==contract.terms.route.id) throw new CommandError("ROUTE_NOT_AVAILABLE");
      const chosen=option?optionTerms(contract.terms,option):contract.terms;
      tx.update(ref,{status:"accepted",acceptedAt:Timestamp.fromMillis(now),...(option?{selectedRouteId:option.routeId}:{})});
      tx.update(pool.ref,{acceptedCount:pool.marker.acceptedCount+1});
      return {...settlementDto(chosen),contractId:payload.contractId,routeId,coldChain:contract.terms.coldChain??false,status:"accepted",acceptedAt:new Date(now).toISOString(),reward:String(contract.terms.reward),currency:contract.terms.currency,
        scale:contract.terms.scale,equipmentReserved:false};
    }
  });
}
/** The jobs the player can act on now: accepted and running ones, then the offers of the pool that is open now (a late
 * pool of the previous epoch included), and when that pool ends. */
async function openContracts(tx:Transaction,state:CompanyState,limit:number,now:number) {
  const all=state.companyRef.collection("contracts"),docs:DocumentSnapshot[]=[];
  for(const status of ["in_progress","accepted"]) docs.push(...(await tx.get(all.where("status","==",status).limit(limit))).docs);
  const epoch=epochFor(now,DEV_CONTRACT_V4_POOL.epochDurationMs);
  let nextOffersAt:string|null=null;
  for(const e of epoch>0?[epoch,epoch-1]:[epoch]) {
    const pool=await readPool(tx,state,e);
    if(!pool||(e!==epoch&&!poolExtended(pool.marker))) continue;
    docs.push(...(await tx.getAll(...pool.refs)).filter(d=>d.data()?.status==="offered"));
    nextOffersAt??=pool.contracts[0]!.expiresAt.toDate().toISOString();
  }
  return {docs,nextOffersAt};
}
export async function readMyContracts(db:Firestore,auth:{uid:string}|undefined,data:unknown,clock:ServerClock=serverClock) {
  assertLocalEnvironment(process.env,true);const uid=requireUid(auth);const page=pageRequest(data);const gamePage=isGamePage(data);
  // CONTRACT_CONTRACT "Sunucunun kendi teklif üretimi": the first page lets the server build this epoch's pool first
  // (its own write transactions; never fails the read). The read below stays a read-only transaction.
  if(page.after===null) await ensureContractOffers(db,uid,clock);
  try {
    const result=await db.runTransaction(async tx=>{
      const state=await readFoundation(tx,db,uid);if(!state.companyData) invalid();
      let query=state.companyRef.collection("contracts").orderBy(FieldPath.documentId()).limit(page.limit+1);
      if(page.after!==null) query=query.startAfter(page.after);
      const records=await tx.get(query);if(!state.economy && !records.empty) invalid();
      const open=gamePage?await openContracts(tx,state,page.limit,clockTime(clock)):null;
      const shown=open?openFirstPage<DocumentSnapshot>(open.docs,records,page.limit):
        {docs:records.docs.slice(0,page.limit),nextCursor:records.size>page.limit?records.docs[page.limit-1]!.id:null};
      const pools=new Map<number,Awaited<ReturnType<typeof readPool>>>();const contracts:ReturnType<typeof validateContract>[]=[];
      for(const doc of shown.docs){
        const contract=validateContract(doc.data(),doc.id,state.companyId);
        if(!pools.has(contract.epoch)) pools.set(contract.epoch,await readPool(tx,state,contract.epoch));
        if(!pools.get(contract.epoch)?.contracts.some(c=>c.contractId===doc.id)) invalid();contracts.push(contract);
        await readPinnedCosts(tx,db,state,contract.terms);
      }
      // The server says which assets can do a job; an open job needs the list, a running or finished one does not.
      const usable=(c:{status:string})=>c.status==="offered"||c.status==="accepted";
      const assets=contracts.some(usable)?await companyAssets(tx,db,state):[];
      const now=clockTime(clock);
      return {items:contracts.map(c=>({...contractDto(c,now,undefined,eventsOnRoute(c.terms,now)),eligibleAssets:usable(c)?eligibleAssetsDto(assets,c.terms):[]})),nextCursor:shown.nextCursor,...(open?{nextOffersAt:open.nextOffersAt}:{}),serverTime:new Date(now).toISOString()};
    },{readOnly:true});
    return {protocolVersion:1,serverTime:result.serverTime,result:{items:result.items,nextCursor:result.nextCursor,...("nextOffersAt" in result?{nextOffersAt:result.nextOffersAt}:{})}};
  }catch(error){if(error instanceof CommandError)throw error;throw unexpectedReadError(error, "getMyContracts");}
}
