// COMPANY_SCORE_CONTRACT against the real Firestore + Functions emulators: the delivery claim writes the score in its own
// transaction, replay and concurrent claims score once, a rolled-back claim writes nothing, reads expose the score.
import test from 'node:test';
import assert from 'node:assert/strict';
import {randomUUID} from 'node:crypto';
import {assertLocalEnvironment,LOCAL_PROJECT} from '../functions/lib/localEnvironment.js';
assertLocalEnvironment(process.env);
const {createLocalFirestore,initializeIdentity}=await import('../functions/lib/identity.js');
const {companyIdForUid,createCompanyCommand,readMyCompanyState}=await import('../functions/lib/company.js');
const {runEconomyCommand,operationId}=await import('../functions/lib/economy.js');
const {provisionStarterFleet}=await import('../functions/lib/fleet.js');
const {generateContractOffers,acceptContractCommand}=await import('../functions/lib/contracts.js');
const {startDeliveryCommand,claimDeliveryRewardCommand,readMyDeliveries}=await import('../functions/lib/deliveries.js');
const M=await import('../functions/lib/companyScoreModel.js');
const {settlementFixtures}=await import('./settlement.fixtures.mjs');
const {candidates}=await import('./contracts.fixtures.mjs');
const req=(key,payload={})=>({protocolVersion:1,idempotencyKey:key,payload});
async function post(url,data,token){const r=await fetch(url,{method:'POST',redirect:'error',headers:{'Content-Type':'application/json',...(token?{Authorization:`Bearer ${token}`}:{})},body:JSON.stringify(data),signal:AbortSignal.timeout(60000)});return {status:r.status,body:await r.json()};}
const endpoint=name=>`http://127.0.0.1:5001/${LOCAL_PROJECT}/us-central1/${name}`;

test('company score: claim transaction, idempotency, rollback, reads',{timeout:240000},async t=>{
 const previous=process.env.FUNCTIONS_EMULATOR;process.env.FUNCTIONS_EMULATOR='true';
 const db=createLocalFirestore(),cleanup=[],tokens=[];
 const fault=()=>new Proxy(db,{get(target,key){if(key==='runTransaction')return cb=>target.runTransaction(async tx=>{await cb(tx);throw Error('controlled rollback');});const v=target[key];return typeof v==='function'?v.bind(target):v;}});
 async function setup(){
  const signed=await post('http://127.0.0.1:9099/identitytoolkit.googleapis.com/v1/accounts:signUp?key=synthetic-key',{returnSecureToken:true});assert.equal(signed.status,200);
  const uid=signed.body.localId,token=signed.body.idToken;tokens.push(token);const auth={uid},cid=companyIdForUid(uid),version=`score_${randomUUID()}`;
  const root=db.doc(`v2Companies/${cid}`);cleanup.push(root,db.doc(`v2Players/${uid}`));
  const f=settlementFixtures(version);
  for(const [collection,value] of Object.entries({v2WorldConfig:f.economy,v2LogisticsCatalog:f.logistics,v2OperatingCostCatalog:f.costCatalog,v2ContractCatalog:f.config,v2DeliveryRules:f.rules})){
   const ref=db.collection(collection).doc(version);cleanup.push(ref);await ref.set(value);
  }
  await initializeIdentity(db,auth,{protocolVersion:1});await createCompanyCommand(db,auth,req('create',{name:'Synthetic Score Company'}));
  await runEconomyCommand(db,auth,req('economy'),{kind:'initialize',id:version});await provisionStarterFleet(db,auth,req('starter'),version);
  const x={f,uid,token,auth,cid,root,version,now:Math.floor(Date.now()/600000)*600000+1000};x.clock=()=>x.now;
  x.score=root.collection('state').doc('companyScore');x.ledger=id=>root.collection('scoreLedger').doc(operationId(cid,`delivery_${id}`));
  // Each job uses a fresh contract epoch so its pool is new.
  x.job=async key=>{x.now=(Math.floor(x.now/600000)+1)*600000+1000;const epoch=Math.floor(x.now/600000);const g=await generateContractOffers(db,auth,req(`${key}_g`),{configVersion:version,epoch,assets:candidates},x.clock);
   const id=g.result.contractIds[0];await acceptContractCommand(db,auth,req(`${key}_a`,{contractId:id}),x.clock);
   const s=await startDeliveryCommand(db,auth,req(`${key}_s`,{contractId:id,truckId:'starter_truck',driverId:'starter_driver'}),x.clock);
   x.now=Date.parse(s.result.expectedArrivalAt);return s.result.deliveryId;};
  x.claim=(id,key='claim',database=db)=>claimDeliveryRewardCommand(database,auth,req(key,{deliveryId:id}),x.clock);
  return x;
 }
 try{
  const x=await setup();
  await t.test('new company reads score zero; no score document exists before the first event',async()=>{
   const read=await readMyCompanyState(db,x.auth,{protocolVersion:1},x.clock);
   assert.equal(read.result.companyScore.total,0);assert.equal(read.result.companyScore.weekly,0);assert.equal(read.result.companyScore.leaderboard,'deferred_v2_1');
   assert.equal((await x.score.get()).exists,false);
  });
  let id,paid;
  await t.test('rolled-back claim writes no score, ledger or week document',async()=>{
   id=await x.job('first');
   await assert.rejects(x.claim(id,'rollback',fault()));
   assert.equal((await x.score.get()).exists,false);assert.equal((await x.ledger(id).get()).exists,false);
   assert.equal((await x.root.collection('scoreWeeks').get()).size,0);
  });
  await t.test('eight concurrent claims: one payout, one score event; result carries the delivery contribution',async()=>{
   const results=await Promise.allSettled(Array.from({length:8},(_,i)=>x.claim(id,`race_${i}`)));
   assert.equal(results.filter(r=>r.status==='fulfilled').length,1);paid=results.find(r=>r.status==='fulfilled').value;
   // Synthetic world (scoreVersion 2): distance 1, general cargo -> 25; XP 10 -> level 2 -> 150; 1.02 TST net worth -> finance 0.
   const week=M.scoreWeek(x.now).weekKey;
   assert.deepEqual(paid.result.companyScore,{scoreVersion:2,delta:175,deliveryPoints:25,total:175,weekly:175,weekKey:week});
   const score=(await x.score.get()).data();
   assert.equal(score.total,175);assert.equal(score.events,1);assert.equal(score.inputs.deliveries,1);assert.equal(score.rulesHash,M.SCORE_RULES_HASH);
   const ledger=(await x.ledger(id).get()).data();assert.equal(ledger.delta,175);assert.equal(ledger.source,`delivery_${id}`);
   const weekDoc=(await x.root.collection('scoreWeeks').doc(week).get()).data();assert.equal(weekDoc.weekly,175);assert.equal(weekDoc.companyId,x.cid);
  });
  await t.test('replay returns the original score field and writes nothing new',async()=>{
   const winner=Array.from({length:8},(_,i)=>`race_${i}`);let replayed=null;
   for(const key of winner){try{replayed=await x.claim(id,key);break;}catch{/* losers have no receipt */}}
   assert.deepEqual(replayed.result.companyScore,paid.result.companyScore);
   assert.equal((await x.score.get()).data().events,1);
  });
  await t.test('second delivery accumulates; reads expose total, weekly and per-delivery deltas',async()=>{
   const second=await x.job('second');const r=await x.claim(second,'claim_second');
   assert.equal(r.result.companyScore.delta,25);assert.equal(r.result.companyScore.total,200);assert.equal(r.result.companyScore.weekly,200);
   const items=(await readMyDeliveries(db,x.auth,{protocolVersion:1},x.clock)).result.items;
   assert.deepEqual(items.map(i=>i.companyScoreDelta).sort((a,b)=>a-b),[25,175]);
   const read=(await readMyCompanyState(db,x.auth,{protocolVersion:1},x.clock)).result.companyScore;
   assert.equal(read.total,200);assert.equal(read.deliveries,2);assert.deepEqual(read.components,{delivery:50,progression:150,assets:0,finance:0,reputation:0,penalty:0});
   x.now+=7*86400000;
   const later=(await readMyCompanyState(db,x.auth,{protocolVersion:1},x.clock)).result.companyScore;
   assert.equal(later.total,200);assert.equal(later.weekly,0);
  });
  await t.test('callable getMyCompanyState returns the score to the trusted owner only',async()=>{
   const own=await post(endpoint('getMyCompanyState'),{data:{protocolVersion:1}},x.token);
   assert.equal(own.status,200);assert.equal(own.body.result.result.companyScore.total,200);
   const spoof=await post(endpoint('getMyCompanyState'),{data:{protocolVersion:1,companyId:x.cid}},x.token);assert.notEqual(spoof.status,200);
   const other=await setup();
   const foreign=await post(endpoint('getMyCompanyState'),{data:{protocolVersion:1}},other.token);
   assert.equal(foreign.status,200);assert.equal(foreign.body.result.result.companyScore.total,0);
  });
 }finally{
  for(const ref of cleanup)await db.recursiveDelete(ref);
  for(const token of tokens)assert.equal((await post('http://127.0.0.1:9099/identitytoolkit.googleapis.com/v1/accounts:delete?key=synthetic-key',{idToken:token})).status,200);
  await db.terminate();if(previous===undefined)delete process.env.FUNCTIONS_EMULATOR;else process.env.FUNCTIONS_EMULATOR=previous;
 }
});
