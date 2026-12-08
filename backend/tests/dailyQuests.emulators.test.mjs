// DAILY_QUESTS_CONTRACT v1 against the real Firestore + Functions emulators: the delivery claim moves today's quests in its
// own transaction (a rolled-back claim moves nothing), login and quest rewards pay once under concurrency and replay,
// stale days are refused, and the callables serve only the trusted owner.
import test from 'node:test';
import assert from 'node:assert/strict';
import {randomUUID} from 'node:crypto';
import {assertLocalEnvironment,LOCAL_PROJECT} from '../functions/lib/localEnvironment.js';
assertLocalEnvironment(process.env);
const {createLocalFirestore,initializeIdentity}=await import('../functions/lib/identity.js');
const {companyIdForUid,createCompanyCommand}=await import('../functions/lib/company.js');
const {runEconomyCommand,operationId}=await import('../functions/lib/economy.js');
const {configHash,validateConfig}=await import('../functions/lib/economyModel.js');
const {provisionStarterFleet}=await import('../functions/lib/fleet.js');
const {generateContractOffers,acceptContractCommand}=await import('../functions/lib/contracts.js');
const {startDeliveryCommand,claimDeliveryRewardCommand}=await import('../functions/lib/deliveries.js');
const D=await import('../functions/lib/dailyQuests.js');
const M=await import('../functions/lib/dailyQuestsModel.js');
const {settlementFixtures}=await import('./settlement.fixtures.mjs');
const {candidates}=await import('./contracts.fixtures.mjs');
const req=(key,payload={})=>({protocolVersion:1,idempotencyKey:key,payload});
async function post(url,data,token){const r=await fetch(url,{method:'POST',redirect:'error',headers:{'Content-Type':'application/json',...(token?{Authorization:`Bearer ${token}`}:{})},body:JSON.stringify(data),signal:AbortSignal.timeout(60000)});return {status:r.status,body:await r.json()};}
const endpoint=name=>`http://127.0.0.1:5001/${LOCAL_PROJECT}/us-central1/${name}`;
const code=c=>e=>e.details?.code===c;

/** Synthetic rules for the fixture economy (max balance 100.00 TST): one quest per slot, so the selection is fixed. */
function syntheticRules(economy){
 const quest=(questId,difficulty,type,target,rewardMinor,params={})=>({questId,type,difficulty,requiredLevel:1,target,rewardMinor,rewardXp:0,params});
 return {schemaVersion:1,version:D.LOCAL_DEV_DAILY_QUEST_RULES_VERSION,approval:'synthetic_emulator_only',economyVersion:economy.version,economyHash:configHash(economy),
  dayOffsetMs:M.DAY_OFFSET_MS,streakGraceDays:0,slots:['easy','medium','hard'],
  quests:[quest('dq_syn_easy','easy','delivery',2,5,{minDistanceKm:0}),quest('dq_syn_medium','medium','city',1,15,{cityId:'synthetic_destination'}),
   quest('dq_syn_hard','hard','delivery',3,30,{minDistanceKm:2})],
  loginRewards:[10,15,20,25,30,40,100].map((rewardMinor,i)=>({day:i+1,rewardMinor,rewardXp:0,altin:0}))};
}

test('daily quests: progress hook, claims, idempotency, rollback, callables',{timeout:240000},async t=>{
 const previous=process.env.FUNCTIONS_EMULATOR;process.env.FUNCTIONS_EMULATOR='true';
 const db=createLocalFirestore(),cleanup=[],tokens=[];
 const rulesRef=db.collection(D.DAILY_QUEST_RULES_COLLECTION).doc(D.LOCAL_DEV_DAILY_QUEST_RULES_VERSION);
 const savedRules=(await rulesRef.get()).data();
 const fault=()=>new Proxy(db,{get(target,key){if(key==='runTransaction')return cb=>target.runTransaction(async tx=>{await cb(tx);throw Error('controlled rollback');});const v=target[key];return typeof v==='function'?v.bind(target):v;}});
 async function setup(){
  const signed=await post('http://127.0.0.1:9099/identitytoolkit.googleapis.com/v1/accounts:signUp?key=synthetic-key',{returnSecureToken:true});assert.equal(signed.status,200);
  const uid=signed.body.localId,token=signed.body.idToken;tokens.push(token);const auth={uid},cid=companyIdForUid(uid),version=`daily_${randomUUID()}`;
  const root=db.doc(`v2Companies/${cid}`);cleanup.push(root,db.doc(`v2Players/${uid}`));
  const f=settlementFixtures(version);
  for(const [collection,value] of Object.entries({v2WorldConfig:f.economy,v2LogisticsCatalog:f.logistics,v2OperatingCostCatalog:f.costCatalog,v2ContractCatalog:f.config,v2DeliveryRules:f.rules})){
   const ref=db.collection(collection).doc(version);cleanup.push(ref);await ref.set(value);
  }
  await initializeIdentity(db,auth,{protocolVersion:1});await createCompanyCommand(db,auth,req('create',{name:'Synthetic Daily Company'}));
  await runEconomyCommand(db,auth,req('economy'),{kind:'initialize',id:version});await provisionStarterFleet(db,auth,req('starter'),version);
  // Real time keeps the direct calls and the callables on the same UTC+3 day.
  const x={f,uid,token,auth,cid,root,version,economy:validateConfig(f.economy,version),now:Date.now()};x.clock=()=>x.now;
  x.day=()=>M.dayWindow(x.now).dayKey;x.dayDoc=()=>root.collection('dailyQuests').doc(x.day());
  x.balance=async()=>(await root.collection('state').doc('finance').get()).data().balance;
  x.job=async key=>{const epoch=Math.floor(x.now/600000);const g=await generateContractOffers(db,auth,req(`${key}_g`),{configVersion:version,epoch,assets:candidates},x.clock);
   const id=g.result.contractIds[0];await acceptContractCommand(db,auth,req(`${key}_a`,{contractId:id}),x.clock);
   const s=await startDeliveryCommand(db,auth,req(`${key}_s`,{contractId:id,truckId:'starter_truck',driverId:'starter_driver'}),x.clock);
   x.now=Math.max(x.now,Date.parse(s.result.expectedArrivalAt));return s.result.deliveryId;};
  x.claim=(id,key='claim',database=db)=>claimDeliveryRewardCommand(database,auth,req(key,{deliveryId:id}),x.clock);
  x.read=async()=>(await D.readMyDailyState(db,auth,{protocolVersion:1},x.clock)).result;
  x.login=(payload,key)=>D.claimLoginRewardCommand(db,auth,req(key,payload),x.clock);
  x.quest=(payload,key)=>D.claimQuestRewardCommand(db,auth,req(key,payload),x.clock);
  return x;
 }
 try{
  const x=await setup();
  await t.test('without rules for this economy the system is not ready and the delivery claim writes no quest document',async()=>{
   assert.equal((await x.read()).dailyReady,false);
   await assert.rejects(x.login({dayKey:x.day()},'early_login'),code('DAILY_QUESTS_NOT_READY'));
  });
  await rulesRef.set(syntheticRules(x.economy));
  await t.test('read: three quests at 0, login day 1 claimable; reading creates nothing',async()=>{
   const s=await x.read();
   assert.equal(s.dailyReady,true);assert.equal(s.dayKey,x.day());assert.deepEqual(s.quests.map(q=>[q.questId,q.progress]),[['dq_syn_easy',0],['dq_syn_medium',0],['dq_syn_hard',0]]);
   assert.equal(s.login.claimableToday,true);assert.equal(s.login.todayRewardMinor,'10');assert.equal(s.currency,'TST');
   assert.equal((await x.dayDoc().get()).exists,false);
  });
  let id;
  await t.test('rolled-back delivery claim moves no quest',async()=>{
   id=await x.job('first');
   await assert.rejects(x.claim(id,'rollback',fault()));
   assert.equal((await x.dayDoc().get()).exists,false);
  });
  await t.test('delivery claim moves delivery and city quests in its transaction; concurrent claims count once',async()=>{
   const results=await Promise.allSettled(Array.from({length:6},(_,i)=>x.claim(id,`race_${i}`)));
   assert.equal(results.filter(r=>r.status==='fulfilled').length,1);
   const s=await x.read();
   assert.deepEqual(s.quests.map(q=>[q.progress,q.claimable]),[[1,false],[1,true],[0,false]]); // distance 1 < hard's 2 km
   const stored=(await x.dayDoc().get()).data();assert.equal(stored.level,1);assert.equal(stored.companyId,x.cid);
  });
  await t.test('quest reward: one payout under concurrency, replay returns the original, ledger row, then already claimed',async()=>{
   await assert.rejects(x.quest({dayKey:x.day(),slot:'easy'},'easy_early'),code('QUEST_NOT_COMPLETE'));
   const before=await x.balance();
   const results=await Promise.allSettled(Array.from({length:6},(_,i)=>x.quest({dayKey:x.day(),slot:'medium'},`medium_${i}`)));
   const won=results.map((r,i)=>[r,i]).filter(([r])=>r.status==='fulfilled');assert.equal(won.length,1);
   const paid=won[0][0].value;assert.equal(paid.result.rewardMinor,'15');assert.equal(await x.balance(),before+15);
   assert.deepEqual(await x.quest({dayKey:x.day(),slot:'medium'},`medium_${won[0][1]}`),paid);
   const ledger=(await x.root.collection('ledger').doc(operationId(x.cid,`daily_quest_${x.day()}_medium`)).get()).data();
   assert.equal(ledger.reason,'daily_quest_reward');assert.equal(ledger.delta,15);
   await assert.rejects(x.quest({dayKey:x.day(),slot:'medium'},'medium_again'),code('QUEST_ALREADY_CLAIMED'));
   await assert.rejects(x.quest({dayKey:M.previousDayKey(x.day()),slot:'medium'},'medium_stale'),code('QUEST_EXPIRED'));
   assert.equal(await x.balance(),before+15);
  });
  await t.test('login reward: one payout under concurrency, replay, stale day, ad deferred',async()=>{
   const before=await x.balance();
   await assert.rejects(x.login({dayKey:x.day(),adRewardId:'ad_synthetic'},'login_ad'),code('AD_VERIFICATION_UNAVAILABLE'));
   await assert.rejects(x.login({dayKey:M.previousDayKey(x.day())},'login_stale'),code('QUEST_EXPIRED'));
   const results=await Promise.allSettled(Array.from({length:6},(_,i)=>x.login({dayKey:x.day()},`login_${i}`)));
   const won=results.map((r,i)=>[r,i]).filter(([r])=>r.status==='fulfilled');assert.equal(won.length,1);
   const paid=won[0][0].value;assert.equal(paid.result.streakDay,1);assert.equal(paid.result.rewardMinor,'10');
   assert.equal(await x.balance(),before+10);
   assert.deepEqual(await x.login({dayKey:x.day()},`login_${won[0][1]}`),paid);
   await assert.rejects(x.login({dayKey:x.day()},'login_again'),code('LOGIN_REWARD_CLAIMED'));
   const streak=(await x.root.collection('state').doc('loginStreak').get()).data();assert.equal(streak.lastDayKey,x.day());assert.equal(streak.streakDay,1);
  });
  await t.test('callables: getMyDailyState for the trusted owner only; strict request; claim payload allowlist',async()=>{
   const own=await post(endpoint('getMyDailyState'),{data:{protocolVersion:1}},x.token);
   assert.equal(own.status,200);const r=own.body.result.result;
   assert.equal(r.login.claimedToday,true);assert.deepEqual(r.quests.map(q=>q.claimed),[false,true,false]);
   assert.notEqual((await post(endpoint('getMyDailyState'),{data:{protocolVersion:1,companyId:x.cid}},x.token)).status,200);
   assert.notEqual((await post(endpoint('getMyDailyState'),{data:{protocolVersion:1}})).status,200);
   const bad=await post(endpoint('claimLoginReward'),{data:req('cb_bad',{dayKey:M.dayWindow(Date.now()).dayKey,streakDay:7})},x.token);
   assert.notEqual(bad.status,200);assert.equal(bad.body.error.details.code,'INVALID_ARGUMENT');
   const again=await post(endpoint('claimLoginReward'),{data:req('cb_again',{dayKey:M.dayWindow(Date.now()).dayKey})},x.token);
   assert.equal(again.body.error.details.code,'LOGIN_REWARD_CLAIMED');
   const other=await setup();
   const foreign=await post(endpoint('getMyDailyState'),{data:{protocolVersion:1}},other.token);
   // The other company has its own economy version: the rules do not apply to it.
   assert.equal(foreign.status,200);assert.equal(foreign.body.result.result.dailyReady,false);
  });
 }finally{
  if(savedRules===undefined)await rulesRef.delete();else await rulesRef.set(savedRules);
  for(const ref of cleanup)await db.recursiveDelete(ref);
  for(const token of tokens)assert.equal((await post('http://127.0.0.1:9099/identitytoolkit.googleapis.com/v1/accounts:delete?key=synthetic-key',{idToken:token})).status,200);
  await db.terminate();if(previous===undefined)delete process.env.FUNCTIONS_EMULATOR;else process.env.FUNCTIONS_EMULATOR=previous;
 }
});
