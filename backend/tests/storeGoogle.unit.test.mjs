// STORE_PURCHASE_CONTRACT §4, §6, §7 for Google Play: what the purchase token alone brings back, and the access token.
import test from 'node:test';
import assert from 'node:assert/strict';
import { APP, network, refused, T0 } from './storeReal.fixtures.mjs';

const { googleStore, metadataAccessToken } = await import('../functions/lib/storeGoogle.js');
const { validateClaimPayload } = await import('../functions/lib/store.js');
const { purchaseKey } = await import('../functions/lib/storeModel.js');

const TOKEN = `${'abcdefghijklmnopqrstuvwx'}.AO-J1O${'Zz09_-'.repeat(18)}`, ACCESS = 'ya29.access-token-of-the-test';
const line = (details = {}, productId = 'altin_kucuk') => ({ productId, productOfferDetails: { purchaseOptionId: 'buy', quantity: 1, refundableQuantity: 1, consumptionState: 'CONSUMPTION_STATE_YET_TO_BE_CONSUMED', ...details } });
const bought = (change = {}, details) => ({ kind: 'androidpublisher#productPurchaseV2', purchaseStateContext: { purchaseState: 'PURCHASED' }, productLineItem: [line(details)], orderId: 'GPA.0000-0000-0000-00000',
  regionCode: 'TR', purchaseCompletionTime: '2027-01-15T08:00:00Z', acknowledgementState: 'ACKNOWLEDGEMENT_STATE_PENDING', ...change });
const storeWith = (answer, change = {}, packageName = APP) => {
  const { fetch, asked } = network(answer);
  return { store: googleStore({ packageName }, { fetch, now: () => T0, accessToken: async () => ACCESS, timeoutMs: 50, ...change }), asked };
};
const says = json => storeWith(() => ({ json })).store;

test('the token alone brings the product, the number of pieces and the state', async () => {
  const { store, asked } = storeWith(() => ({ json: bought() }));
  assert.deepEqual(await store.verify(TOKEN), { store: 'google', transactionId: TOKEN, productId: 'altin_kucuk', quantity: 1, environment: 'production', state: 'purchased', refundMilli: 0 });
  assert.deepEqual(asked, [{ url: `https://androidpublisher.googleapis.com/androidpublisher/v3/applications/${APP}/purchases/productsv2/tokens/${TOKEN}`,
    headers: { Authorization: `Bearer ${ACCESS}`, Accept: 'application/json' }, redirect: 'error' }]);
  assert.equal(validateClaimPayload({ store: 'google', evidence: TOKEN }).evidence, TOKEN);
  assert.match(purchaseKey('google', TOKEN), /^[a-f0-9]{64}$/);
  assert.equal((await says(bought({}, { quantity: 3, refundableQuantity: 3 })).verify(TOKEN)).quantity, 3);
  assert.equal((await says(bought({ productLineItem: [{ productId: 'ege_hatti_pack' }] })).verify(TOKEN)).quantity, 1, 'no number means one piece');
  assert.equal((await says(bought({ acknowledgementState: 'ACKNOWLEDGEMENT_STATE_ACKNOWLEDGED' }, { consumptionState: 'CONSUMPTION_STATE_CONSUMED' })).verify(TOKEN)).state, 'purchased', 'a used one can be asked about again');
});

test('a licence tester\'s purchase is marked as a test', async () => {
  for (const context of [{ fopType: 'TEST' }, {}]) assert.equal((await says(bought({ testPurchaseContext: context })).verify(TOKEN)).environment, 'sandbox');
});

test('pending, cancelled and refunded purchases, whole and in part', async () => {
  const cases = [
    [bought({ purchaseStateContext: { purchaseState: 'PENDING' } }), 'pending', 0],
    [bought({ purchaseStateContext: { purchaseState: 'PENDING' } }, { refundableQuantity: 0 }), 'pending', 0],
    [bought({ purchaseStateContext: { purchaseState: 'CANCELLED' } }), 'refunded', 100000],
    [bought({}, { refundableQuantity: 0 }), 'refunded', 100000],
    [bought({}, { quantity: 4, refundableQuantity: 3 }), 'purchased', 25000],
    [bought({}, { quantity: 3, refundableQuantity: 1 }), 'purchased', 66666],
    [bought({}, { quantity: 10, refundableQuantity: 0 }), 'refunded', 100000],
    [bought({}, { quantity: 2, refundableQuantity: undefined }), 'purchased', 0],
  ];
  for (const [answer, state, refundMilli] of cases) {
    const purchase = await says(answer).verify(TOKEN);
    assert.deepEqual([purchase.state, purchase.refundMilli], [state, refundMilli]);
    assert.deepEqual(await says(answer).state(TOKEN), { state, refundMilli });
  }
});

const error = (code, reason) => ({ status: code, json: { error: { code, message: `${reason} ${TOKEN}`, errors: [{ reason, domain: 'global' }] } } });
test('a token Google does not know for this app is refused; for the refund question it is no answer', async () => {
  for (const reply of [error(400, 'invalidValue'), error(400, 'purchaseTokenMismatch'), error(404, 'notFound'), error(410, 'purchaseTokenNoLongerValid')]) {
    await refused(() => storeWith(() => reply).store.verify(TOKEN), 'STORE_EVIDENCE_INVALID', [TOKEN, ACCESS]);
    const { log } = await refused(() => storeWith(() => reply).store.state(TOKEN), 'STORE_UNAVAILABLE', [TOKEN, ACCESS]);
    assert.match(log, /"reason":"unknown"/);
  }
  const two = bought({ productLineItem: [line(), line({}, 'ege_hatti_pack')] });
  await refused(() => says(two).verify(TOKEN), 'STORE_EVIDENCE_INVALID', [TOKEN]);
  await refused(() => says(two).state(TOKEN), 'STORE_UNAVAILABLE', [TOKEN]);
});

test('evidence that is no token never becomes an address', async () => {
  for (const evidence of ['', '.', '..', 'a b', 'ş', 'x'.repeat(2001)]) {
    const { store, asked } = storeWith(() => ({ json: bought() }));
    await refused(() => store.verify(evidence), 'STORE_EVIDENCE_INVALID');
    assert.equal(asked.length, 0);
  }
  // Anything else stays one piece of the address, whatever it holds.
  for (const token of ['a/b', '../a', 'a?b', 'a%2Fb', 'x'.repeat(2000)]) {
    const { store, asked } = storeWith(() => ({ json: bought() }));
    await store.verify(token);
    const { pathname, search } = new URL(asked[0].url);
    assert.equal(decodeURIComponent(pathname.split('/tokens/')[1]), token); assert.equal(search, '');
  }
});

test('refusals, limits, silence, unreadable answers and missing settings: the store did not answer', async () => {
  const cases = [
    [() => error(401, 'authError'), 'refused'], [() => error(403, 'userInsufficientPermission'), 'refused'], [() => error(429, 'rateLimitExceeded'), 'busy'], [() => error(500, 'backendError'), 'busy'], [() => ({ status: 503, text: '' }), 'busy'],
    [() => error(409, 'concurrentUpdate'), 'unreadable'], [() => ({ status: 404, text: '<html>not here</html>' }), 'unreadable'], [() => ({ status: 200, text: 'x' }), 'unreadable'],
    [() => 'silent', 'silent'], [() => { throw new TypeError(`fetch failed ${TOKEN}`); }, 'silent'],
    ...[{}, [], bought({ purchaseStateContext: undefined }), bought({ purchaseStateContext: { purchaseState: 'constructor' } }), bought({ purchaseStateContext: { purchaseState: 'PURCHASE_STATE_UNSPECIFIED' } }), bought({ productLineItem: [] }), bought({ productLineItem: [{}] }),
      bought({}, { quantity: 0 }), bought({}, { quantity: '1' }), bought({}, { refundableQuantity: 2 }), bought({}, { refundableQuantity: -1 })].map(json => [() => ({ json }), 'unreadable']),
  ];
  for (const [answer, reason] of cases) for (const question of ['verify', 'state']) {
    const { log } = await refused(() => storeWith(answer).store[question](TOKEN), 'STORE_UNAVAILABLE', [TOKEN, ACCESS]);
    assert.match(log, new RegExp(`"reason":"${reason}"`), question);
  }
  const noKey = storeWith(() => ({ json: bought() }), { accessToken: async () => { throw Error(`secret ${ACCESS}`); } });
  await refused(() => noKey.store.verify(TOKEN), 'STORE_UNAVAILABLE', [TOKEN, ACCESS]);
  assert.equal(noKey.asked.length, 0);
  for (const name of ['', undefined, 'app', '../x', 'com.example/other']) {
    const closed = storeWith(() => ({ json: bought() }), {}, name === undefined ? null : name);
    await refused(() => closed.store.verify(TOKEN), 'STORE_UNAVAILABLE', [TOKEN]);
    assert.equal(closed.asked.length, 0);
  }
});

test('the access token is asked for the Play scope, shared, and kept until shortly before it runs out', async () => {
  let now = T0, n = 0;
  const { fetch, asked } = network(() => ({ json: { access_token: `token-${++n}`, expires_in: 3599, token_type: 'Bearer' } }));
  const accessToken = metadataAccessToken({ fetch, now: () => now });
  assert.deepEqual(await Promise.all([accessToken(), accessToken(), accessToken()]), ['token-1', 'token-1', 'token-1']);
  assert.equal(asked.length, 1);
  assert.equal(asked[0].url, 'http://metadata.google.internal/computeMetadata/v1/instance/service-accounts/default/token?scopes=https%3A%2F%2Fwww.googleapis.com%2Fauth%2Fandroidpublisher');
  assert.equal(asked[0].headers['Metadata-Flavor'], 'Google');
  now = T0 + (3599 - 240) * 1000 - 1;
  assert.equal(await accessToken(), 'token-1');
  now += 1;
  assert.equal(await accessToken(), 'token-2');
  assert.equal(await accessToken(), 'token-2');
  assert.equal(asked.length, 2);
});

test('a failed access token is not kept, and closes the store without a word about it', async () => {
  const good = { json: { access_token: ACCESS, expires_in: 3599 } };
  const bad = [{ status: 404, text: 'no scope' }, { status: 500, json: {} }, 'silent', { json: {} }, { json: { access_token: `${ACCESS}\n`, expires_in: 3599 } }, { json: { access_token: ACCESS } }, { json: { access_token: ACCESS, expires_in: -5 } }, { text: ACCESS }];
  const replies = [...bad, good], { fetch, asked } = network(() => replies.shift());
  const accessToken = metadataAccessToken({ fetch, now: () => T0, timeoutMs: 50 });
  const store = googleStore({ packageName: APP }, { fetch: async () => { throw Error('Google is not asked without a token'); }, now: () => T0, accessToken });
  for (let i = 0; i < bad.length; i++) await refused(() => store.verify(TOKEN), 'STORE_UNAVAILABLE', [ACCESS, TOKEN]);
  assert.equal(await accessToken(), ACCESS);
  assert.equal(asked.length, bad.length + 1);
});
