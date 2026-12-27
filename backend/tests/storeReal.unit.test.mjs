// STORE_PURCHASE_CONTRACT §6: both real stores behind the one gateway the claim and the daily refund question use.
import test from 'node:test';
import assert from 'node:assert/strict';
import { APP, appleLikeChain, jws, network, newKeys, refused, T0 } from './storeReal.fixtures.mjs';

const { realStores, STORE_TIMEOUT_MS } = await import('../functions/lib/storeReal.js');
const { appleStore } = await import('../functions/lib/storeApple.js');
const { googleStore } = await import('../functions/lib/storeGoogle.js');

const chain = appleLikeChain(), TOKEN = 'abcdefghijklmnopqrstuvwx.AO-J1OxyzXYZ0123456789', ID = '2000000000000011';
const evidence = jws({ transactionId: ID, originalTransactionId: ID, bundleId: APP, productId: 'altin_orta', type: 'Consumable', quantity: 1, environment: 'Sandbox', signedDate: T0 }, chain);
const answer = url => url.includes('storekit') ? url.includes('sandbox') ? { json: { signedTransactionInfo: evidence } } : { status: 404, json: { errorCode: 4040010 } }
  : { json: { purchaseStateContext: { purchaseState: 'PENDING' }, productLineItem: [{ productId: 'altin_buyuk' }] } };
const { fetch, asked } = network(answer), deps = { fetch, now: () => T0 };
const apple = appleStore({ bundleId: APP, issuerId: 'issuer', keyId: 'KEY', privateKey: newKeys().privateKey.export({ type: 'pkcs8', format: 'pem' }) }, { ...deps, rootSha256: chain.rootSha256 });
const google = googleStore({ packageName: APP }, { ...deps, accessToken: async () => 'access' });

test('each question goes to the store it names', async () => {
  const gateway = realStores({ apple, google });
  assert.deepEqual(await gateway.verify('apple', evidence), { store: 'apple', transactionId: ID, productId: 'altin_orta', quantity: 1, environment: 'sandbox', state: 'purchased', refundMilli: 0 });
  assert.deepEqual(await gateway.state('apple', ID, 'sandbox'), { state: 'purchased', refundMilli: 0 });
  assert.deepEqual(await gateway.verify('google', TOKEN), { store: 'google', transactionId: TOKEN, productId: 'altin_buyuk', quantity: 1, environment: 'production', state: 'pending', refundMilli: 0 });
  assert.deepEqual(await gateway.state('google', TOKEN, 'production'), { state: 'pending', refundMilli: 0 });
  // One store's evidence at the other store's door.
  await refused(() => gateway.verify('google', evidence), 'STORE_EVIDENCE_INVALID', [evidence]);
  await refused(() => gateway.verify('apple', TOKEN), 'STORE_EVIDENCE_INVALID', [TOKEN]);
});

test('a store that is not configured is closed; the other one works', async () => {
  const before = asked.length;
  for (const gateway of [realStores({}), realStores({ apple: null, google: null })]) {
    for (const [store, proof, number] of [['apple', evidence, ID], ['google', TOKEN, TOKEN]]) {
      await refused(() => gateway.verify(store, proof), 'STORE_UNAVAILABLE', [proof]);
      await refused(() => gateway.state(store, number, 'production'), 'STORE_UNAVAILABLE', [number]);
    }
  }
  await refused(() => realStores({ google }).verify('apple', evidence), 'STORE_UNAVAILABLE', [evidence]);
  assert.equal(asked.length, before);
  assert.equal((await realStores({ google }).verify('google', TOKEN)).productId, 'altin_buyuk');
  assert.equal((await realStores({ apple }).verify('apple', evidence)).productId, 'altin_orta');
});

test('a player never waits long for a silent store', () => { assert.ok(STORE_TIMEOUT_MS <= 5000); });
