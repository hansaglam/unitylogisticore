// ACCOUNT_CONTRACT (İ7) against the real Auth + Firestore + Functions emulators: Google and Apple sign-in with the
// emulator's unsigned JSON ID tokens, then deleteMyAccount removes the player's company tree, legacy record, identity
// and Auth user; other players stay; a stale token call is still deleted:true; a bad confirmation deletes nothing.
import test from 'node:test';
import assert from 'node:assert/strict';
import {randomUUID} from 'node:crypto';
import {assertLocalEnvironment,LOCAL_PROJECT} from '../functions/lib/localEnvironment.js';
assertLocalEnvironment(process.env);
const {createLocalFirestore,initializeIdentity}=await import('../functions/lib/identity.js');
const {companyIdForUid,createCompanyCommand}=await import('../functions/lib/company.js');
const {runEconomyCommand}=await import('../functions/lib/economy.js');
const {provisionStarterFleet}=await import('../functions/lib/fleet.js');
const {settlementFixtures}=await import('./settlement.fixtures.mjs');
const AUTH='http://127.0.0.1:9099/identitytoolkit.googleapis.com/v1';
async function post(url,data,token){const r=await fetch(url,{method:'POST',redirect:'error',headers:{'Content-Type':'application/json',...(token?{Authorization:`Bearer ${token}`}:{})},body:JSON.stringify(data),signal:AbortSignal.timeout(60000)});return {status:r.status,body:await r.json()};}
const fn=name=>`http://127.0.0.1:5001/${LOCAL_PROJECT}/us-central1/${name}`;
const confirm={protocolVersion:1,confirmation:'DELETE_MY_ACCOUNT'};
/** The emulator accepts a literal JSON string as a Google/Apple ID token (unsigned; production rejects it). */
async function signInWithIdp(providerId,sub){
 const idToken=JSON.stringify({sub,email:`${sub}@example.test`,email_verified:true});
 const r=await post(`${AUTH}/accounts:signInWithIdp?key=synthetic-key`,{postBody:`id_token=${encodeURIComponent(idToken)}&providerId=${providerId}`,requestUri:'http://localhost',returnSecureToken:true,returnIdpCredential:true});
 assert.equal(r.status,200,JSON.stringify(r.body));
 return {uid:r.body.localId,token:r.body.idToken,providerId:r.body.providerId};
}
const lookup=async token=>(await post(`${AUTH}/accounts:lookup?key=synthetic-key`,{idToken:token})).status;

test('account deletion: provider sign-in on the emulator, full delete, idempotent, others untouched',{timeout:180000},async t=>{
 const previous=process.env.FUNCTIONS_EMULATOR;process.env.FUNCTIONS_EMULATOR='true';
 const db=createLocalFirestore(),cleanup=[],tokens=[];
 const version=`account_${randomUUID()}`,f=settlementFixtures(version);
 try{
  for(const [collection,value] of Object.entries({v2WorldConfig:f.economy,v2LogisticsCatalog:f.logistics,v2OperatingCostCatalog:f.costCatalog,v2ContractCatalog:f.config,v2DeliveryRules:f.rules})){
   const ref=db.collection(collection).doc(version);cleanup.push(ref);await ref.set(value);
  }
  const req=(key,payload={})=>({protocolVersion:1,idempotencyKey:key,payload});
  async function player(user){
   const auth={uid:user.uid};
   await initializeIdentity(db,auth,{protocolVersion:1});await createCompanyCommand(db,auth,req('create',{name:'Synthetic Account Co'}));
   await runEconomyCommand(db,auth,req('economy'),{kind:'initialize',id:version});await provisionStarterFleet(db,auth,req('starter'),version);
   return db.doc(`v2Companies/${companyIdForUid(user.uid)}`);
  }
  const google=await signInWithIdp('google.com',`g-${randomUUID()}`);tokens.push(google.token);
  const apple=await signInWithIdp('apple.com',`a-${randomUUID()}`);tokens.push(apple.token);
  const keeper=await signInWithIdp('google.com',`k-${randomUUID()}`);tokens.push(keeper.token);
  await t.test('Google and Apple JSON ID tokens sign in on the Auth emulator with their provider',async()=>{
   assert.equal(google.providerId,'google.com');assert.equal(apple.providerId,'apple.com');
   assert.notEqual(google.uid,apple.uid);
   // The callable accepts the provider user like any Auth user (identity from the token only).
   const r=await post(fn('ensurePlayerIdentity'),{data:{protocolVersion:1}},apple.token);
   assert.equal(r.status,200);assert.equal(r.body.result.result.playerId,apple.uid);
  });
  const googleCo=await player(google),keeperCo=await player(keeper);cleanup.push(keeperCo,db.doc(`v2Players/${keeper.uid}`));
  await db.doc(`users/${google.uid}`).set({legacy:true});await db.doc(`users/${google.uid}/serverState/current`).set({legacy:true});
  await db.doc(`v2MigrationRecords/${google.uid}`).set({synthetic:true});
  await t.test('a wrong confirmation or an extra field deletes nothing',async()=>{
   for(const data of [{protocolVersion:1},{protocolVersion:1,confirmation:'SIL'},{...confirm,uid:keeper.uid}]){
    const r=await post(fn('deleteMyAccount'),{data},google.token);
    assert.equal(r.status,400);assert.equal(r.body.error.details.code,'INVALID_ARGUMENT');
   }
   assert.equal((await googleCo.get()).exists,true);assert.equal(await lookup(google.token),200);
  });
  await t.test('no token: UNAUTHENTICATED',async()=>{
   const r=await post(fn('deleteMyAccount'),{data:confirm});
   assert.equal(r.status,401);assert.equal(r.body.error.details.code,'UNAUTHENTICATED');
  });
  await t.test('deleteMyAccount removes the company tree, legacy record, identity and the Auth user',async()=>{
   assert.ok((await googleCo.listCollections()).length>0);
   const r=await post(fn('deleteMyAccount'),{data:confirm},google.token);
   assert.equal(r.status,200,JSON.stringify(r.body));
   assert.deepEqual(r.body.result.result,{deleted:true});assert.equal(r.body.result.protocolVersion,1);
   assert.equal((await googleCo.get()).exists,false);
   assert.deepEqual(await googleCo.listCollections(),[]);
   for(const path of [`v2Players/${google.uid}`,`users/${google.uid}`,`users/${google.uid}/serverState/current`,`v2MigrationRecords/${google.uid}`]){
    assert.equal((await db.doc(path).get()).exists,false,path);
   }
   assert.deepEqual(await db.doc(`v2Players/${google.uid}`).listCollections(),[]);
   assert.equal(await lookup(google.token),400);
  });
  await t.test('a second call with the stale token is still deleted:true and writes nothing back',async()=>{
   const r=await post(fn('deleteMyAccount'),{data:confirm},google.token);
   assert.equal(r.status,200);assert.deepEqual(r.body.result.result,{deleted:true});
   assert.equal((await googleCo.get()).exists,false);
   assert.deepEqual(await db.doc(`v2Players/${google.uid}`).listCollections(),[]);
  });
  await t.test('the other player is untouched; an Apple user with only an identity is deleted too',async()=>{
   assert.equal((await keeperCo.get()).exists,true);assert.equal((await keeperCo.collection('state').doc('finance').get()).exists,true);
   assert.equal(await lookup(keeper.token),200);
   const r=await post(fn('deleteMyAccount'),{data:confirm},apple.token);
   assert.equal(r.status,200);assert.equal((await db.doc(`v2Players/${apple.uid}`).get()).exists,false);
   assert.equal(await lookup(apple.token),400);
  });
  await t.test('while deleting, the identity is no longer active: commands of that player are refused',async()=>{
   const {DELETING_STATUS}=await import('../functions/lib/account.js');
   await db.doc(`v2Players/${keeper.uid}`).update({identityStatus:DELETING_STATUS});
   await assert.rejects(createCompanyCommand(db,{uid:keeper.uid},req('again',{name:'Again Co'})),e=>e.details?.code==='FAILED_PRECONDITION');
   await db.doc(`v2Players/${keeper.uid}`).update({identityStatus:'active'});
  });
 }finally{
  for(const ref of cleanup) await db.recursiveDelete(ref);
  await Promise.allSettled(tokens.map(idToken=>post(`${AUTH}/accounts:delete?key=synthetic-key`,{idToken})));
  await db.terminate();
  if(previous===undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR=previous;
 }
});
