// STORE_PURCHASE_CONTRACT §4, §6, §7 for the App Store: the offline proof of a signed transaction and the refund question.
// The chain and the keys are made here; Apple's real (public) certificates prove that the pinned root is the right one.
import test from 'node:test';
import assert from 'node:assert/strict';
import { verify as verifySignature, X509Certificate } from 'node:crypto';
import { APP, appleLikeChain, certificate, DAY, decode, extension, INTERMEDIATE_OID, jws, LEAF_OID, network, newKeys, oid, REAL_APPLE_CHAIN, refused, T0 } from './storeReal.fixtures.mjs';

const { APPLE_ROOT_SHA256, appleSigningKey, appleStore } = await import('../functions/lib/storeApple.js');
const { validateClaimPayload } = await import('../functions/lib/store.js');
const { purchaseKey } = await import('../functions/lib/storeModel.js');

const chain = appleLikeChain(), keys = newKeys();
const config = { bundleId: APP, issuerId: 'issuer-for-tests', keyId: 'KEYFORTEST', privateKey: keys.privateKey.export({ type: 'pkcs8', format: 'pem' }) };
const GOLD = { transactionId: '2000000000000011', originalTransactionId: '2000000000000011', bundleId: APP, productId: 'altin_kucuk', type: 'Consumable', quantity: 1,
  inAppOwnershipType: 'PURCHASED', environment: 'Production', purchaseDate: T0 - 1000, signedDate: T0 };
const PACK = { ...GOLD, transactionId: '2000000000000022', originalTransactionId: '2000000000000021', productId: 'ege_hatti_pack', type: 'Non-Consumable' };
const nobody = () => { throw Error('nobody is asked'); };
const storeWith = (answer = nobody, change = {}, configChange = {}) => {
  const { fetch, asked } = network(answer);
  return { store: appleStore({ ...config, ...configChange }, { fetch, now: () => T0, rootSha256: chain.rootSha256, timeoutMs: 50, ...change }), asked };
};
const { store } = storeWith();
const forged = (evidence, on = store) => refused(() => on.verify(evidence), 'STORE_EVIDENCE_INVALID', evidence.length > 20 ? [evidence, evidence.slice(-40)] : []);

test('a good purchase is proven without asking anyone; Altın is named by its own number, a pack by its first one', async () => {
  const { store: offline, asked } = storeWith();
  assert.deepEqual(await offline.verify(jws(GOLD, chain)), { store: 'apple', transactionId: '2000000000000011', productId: 'altin_kucuk', quantity: 1, environment: 'production', state: 'purchased', refundMilli: 0 });
  assert.deepEqual(await offline.verify(jws(PACK, chain)), { store: 'apple', transactionId: '2000000000000021', productId: 'ege_hatti_pack', quantity: 1, environment: 'production', state: 'purchased', refundMilli: 0 });
  assert.equal((await offline.verify(jws({ ...GOLD, quantity: 3 }, chain))).quantity, 3);
  assert.equal((await offline.verify(jws({ ...GOLD, quantity: undefined, inAppOwnershipType: undefined }, chain))).quantity, 1, 'a missing number is one piece, never more than was paid');
  assert.equal((await offline.verify(jws({ ...GOLD, environment: 'Sandbox' }, chain))).environment, 'sandbox');
  assert.equal(asked.length, 0);
});

test('a wrong signature is refused, whatever the header says', async () => {
  const good = jws(GOLD, chain), [head, body, signature] = good.split('.'), other = jws({ ...GOLD, quantity: 10 }, chain).split('.')[1];
  await forged(`${head}.${other}.${signature}`);
  await forged(jws(GOLD, chain, { keys: newKeys() }));
  await forged(jws(GOLD, chain, { dsaEncoding: 'der' }));
  await forged(`${head}.${body}.${Buffer.alloc(64).toString('base64url')}`);
  for (const alg of ['none', 'HS256', 'ES384', undefined]) await forged(jws(GOLD, chain, { header: { alg } }));
  for (const curve of ['secp384r1', 'secp256k1']) { // ES256 means P-256 and nothing else
    const other = appleLikeChain({ leaf: { keys: newKeys(curve) } });
    await forged(jws(GOLD, other), storeWith(nobody, { rootSha256: other.rootSha256 }).store);
  }
});

test('only a chain that leads to the pinned root counts, and the root is Apple\'s unless a test says otherwise', async () => {
  await forged(jws(GOLD, appleLikeChain()));
  const { rootSha256, ...asLive } = { fetch: nobody, now: () => T0, rootSha256: chain.rootSha256 };
  await forged(jws(GOLD, chain), appleStore(config, asLive));
  // The right root is only laid beside a chain it never signed.
  const alien = appleLikeChain();
  await forged(jws(GOLD, alien, { header: { x5c: [alien.leaf.x5c, alien.intermediate.x5c, chain.root.x5c] } }));
  await forged(jws(GOLD, alien, { header: { x5c: [alien.leaf.x5c, chain.intermediate.x5c, chain.root.x5c] } }));
  const { x5c } = chain;
  for (const list of [undefined, [], x5c.slice(0, 2), [...x5c, x5c[2]], [x5c[1], x5c[0], x5c[2]], [x5c[0], x5c[1], 7], ['AAAA', x5c[1], x5c[2]], ['-', x5c[1], x5c[2]], x5c[0]]) {
    await forged(jws(GOLD, chain, { header: { x5c: list } }));
  }
  const notAnAuthority = appleLikeChain({ intermediate: { ca: false } });
  await forged(jws(GOLD, notAnAuthority), storeWith(nobody, { rootSha256: notAnAuthority.rootSha256 }).store);
});

test('certificates must have been valid when Apple signed, not today', async () => {
  for (const part of ['leaf', 'intermediate', 'root']) {
    const old = appleLikeChain({ [part]: { from: T0 - 300 * DAY, to: T0 - 100 * DAY } }), on = storeWith(nobody, { rootSha256: old.rootSha256 }).store;
    await forged(jws(GOLD, old), on);
    await forged(jws({ ...GOLD, signedDate: T0 - 350 * DAY }, old), on);
    for (const [signedDate, why] of [[T0 - 200 * DAY, 'signed while valid'], [T0 - 100 * DAY + 30000, 'clocks may differ by a minute']]) {
      const evidence = jws({ ...GOLD, signedDate }, old), later = storeWith(() => ({ json: { signedTransactionInfo: evidence } }), { rootSha256: old.rootSha256 }).store;
      assert.equal((await later.verify(evidence)).state, 'purchased', `${part}: ${why}`);
    }
  }
  for (const signedDate of [undefined, 'yesterday', 1.5]) await forged(jws({ ...GOLD, signedDate }, chain));
});

test('both of Apple\'s marks are needed, and only as an extension of the certificate', async () => {
  for (const change of [{ leaf: { marks: [] } }, { leaf: { marks: [INTERMEDIATE_OID] } }, { intermediate: { marks: [] } }, { intermediate: { marks: [LEAF_OID] } },
    { leaf: { marks: ['1.2.840.113635.100.6.11.2'] } }, { leaf: { marks: [], extra: [extension('1.2.3.4', oid(LEAF_OID))] } }]) {
    const other = appleLikeChain(change);
    await forged(jws(GOLD, other), storeWith(nobody, { rootSha256: other.rootSha256 }).store);
  }
});

test('another app, another kind of product, someone else\'s purchase and nonsense are refused', async () => {
  for (const change of [{ bundleId: 'com.example.other' }, { bundleId: undefined }, { type: 'Auto-Renewable Subscription' }, { type: undefined }, { environment: 'Xcode' }, { environment: 'LocalTesting' },
    { environment: undefined }, { inAppOwnershipType: 'FAMILY_SHARED' }, { inAppOwnershipType: 'ASSIGNED' }, { quantity: 0 }, { quantity: 1.5 }, { quantity: '2' }, { productId: '' }, { productId: undefined },
    { transactionId: undefined }, { transactionId: 12 }, { transactionId: '../12' }]) await forged(jws({ ...GOLD, ...change }, chain));
  const b64 = v => Buffer.from(v).toString('base64url');
  for (const evidence of ['x', '..', 'a.b.c', 'fake.apple.123456789012.0123456789abcdef0123456789abcdef', `${jws(GOLD, chain)}.x`, `${b64('null')}.${b64('null')}.${b64('null')}`, `${b64('[]')}.${b64('[]')}.AA`]) await forged(evidence);
});

test('Apple\'s real certificates pass with the pinned root, and nobody else can sign with them', async () => {
  assert.equal(new X509Certificate(Buffer.from(REAL_APPLE_CHAIN[2], 'base64')).fingerprint256, APPLE_ROOT_SHA256);
  const signedAt = Date.UTC(2025, 9, 31);
  assert.equal(appleSigningKey(REAL_APPLE_CHAIN, signedAt)?.asymmetricKeyDetails.namedCurve, 'prime256v1');
  assert.equal(appleSigningKey(REAL_APPLE_CHAIN, Date.UTC(2025, 0, 1)), null, 'before the certificate existed');
  assert.equal(appleSigningKey(REAL_APPLE_CHAIN, signedAt, chain.rootSha256), null);
  const live = appleStore(config, { fetch: nobody, now: () => T0 });
  await forged(jws({ ...GOLD, signedDate: signedAt }, chain, { header: { x5c: REAL_APPLE_CHAIN } }), live);
});

test('evidence with Apple\'s real certificates and every field of a one-time purchase stays under the claim\'s limit', () => {
  const uuid = '5f0c1a2b-3c4d-5e6f-8a9b-0c1d2e3f4a5b';
  const evidence = jws({ ...PACK, productId: 'karadeniz_hatti_pack', originalPurchaseDate: T0, deviceVerification: 'A'.repeat(64), deviceVerificationNonce: uuid, appAccountToken: uuid, transactionReason: 'PURCHASE',
    storefront: 'TUR', storefrontId: '143480', price: 999999999, currency: 'TRY', appTransactionId: '704000000000000000', revocationDate: T0, revocationReason: 0, revocationType: 'REFUND_PRORATED', revocationPercentage: 50000 },
  chain, { header: { x5c: REAL_APPLE_CHAIN } });
  assert.ok(evidence.length > 5000 && evidence.length < 6000, String(evidence.length));
  assert.equal(validateClaimPayload({ store: 'apple', evidence }).evidence, evidence);
  assert.match(purchaseKey('apple', PACK.originalTransactionId), /^[a-f0-9]{64}$/);
});

const REFUNDS = [
  [{}, 'purchased', 0],
  [{ revocationDate: T0, revocationReason: 0 }, 'refunded', 100000],
  [{ revocationDate: T0, revocationType: 'REFUND_FULL', revocationPercentage: 100000 }, 'refunded', 100000],
  [{ revocationDate: T0, revocationType: 'REFUND_FULL' }, 'refunded', 100000],
  [{ revocationDate: T0, revocationType: 'FAMILY_REVOKE' }, 'refunded', 100000],
  [{ revocationDate: T0, revocationType: 'REFUND_PRORATED', revocationPercentage: 50000 }, 'purchased', 50000],
  [{ revocationDate: T0, revocationType: 'REFUND_PRORATED', revocationPercentage: 15 }, 'purchased', 15],
  [{ revocationDate: T0, revocationType: 'REFUND_PRORATED', revocationPercentage: 100000 }, 'refunded', 100000],
  [{ revocationDate: T0, revocationPercentage: 67932 }, 'purchased', 67932],
  [{ revocationDate: null, revocationPercentage: null }, 'purchased', 0],
];
test('refunds, whole and partial, are read the same from the evidence and from the server', async () => {
  for (const [change, state, refundMilli] of REFUNDS) {
    const signed = jws({ ...GOLD, ...change }, chain), label = JSON.stringify(change);
    const seen = await store.verify(signed);
    assert.deepEqual([seen.state, seen.refundMilli], [state, refundMilli], label);
    assert.deepEqual(await storeWith(() => ({ json: { signedTransactionInfo: signed } })).store.state(GOLD.transactionId, 'production'), { state, refundMilli }, label);
  }
  for (const part of [undefined, -1, 100001, 0.5, '50000']) {
    await refused(() => store.verify(jws({ ...GOLD, revocationDate: T0, revocationType: 'REFUND_PRORATED', revocationPercentage: part }, chain)), 'STORE_UNAVAILABLE');
  }
});

test('evidence signed a while ago does not speak for today: Apple is asked, and its answer counts', async () => {
  const old = change => jws({ ...PACK, signedDate: T0 - 25 * 3600000, ...change }, chain), refund = { revocationDate: T0 - 3600000, revocationType: 'REFUND_FULL', revocationPercentage: 100000 };
  // A refunded purchase whose proof was kept from before the refund: it gives nothing, however often it is sent.
  const { store: online, asked } = storeWith(() => ({ json: { signedTransactionInfo: jws({ ...PACK, ...refund }, chain) } }));
  for (let i = 0; i < 2; i++) assert.deepEqual(await online.verify(old()), { store: 'apple', transactionId: '2000000000000021', productId: 'ege_hatti_pack', quantity: 1, environment: 'production', state: 'refunded', refundMilli: 100000 });
  // Asked about by the number of this very payment, not by the pack's first one.
  assert.deepEqual(asked.map(a => a.url), Array(2).fill('https://api.storekit.apple.com/inApps/v1/transactions/2000000000000022'));
  const kept = storeWith(() => ({ json: { signedTransactionInfo: jws(PACK, chain) } }));
  assert.equal((await kept.store.verify(old())).state, 'purchased', 'a purchase that was kept is still processed, days later too');
  // No answer gives nothing and refuses nothing: the phone sends it again later.
  for (const reply of ['silent', notFound, { status: 500, json: {} }, { json: { signedTransactionInfo: jws({ ...PACK, originalTransactionId: '2000000000000099' }, chain) } }]) {
    await refused(() => storeWith(() => reply).store.verify(old()), 'STORE_UNAVAILABLE', [PACK.transactionId]);
  }
  // Forged evidence never makes us ask.
  const forger = storeWith(nobody); await forged(jws({ ...PACK, signedDate: T0 - DAY }, appleLikeChain()), forger.store); assert.equal(forger.asked.length, 0);
  // The purchase that was just made waits for nobody.
  assert.equal((await storeWith(nobody).store.verify(old({ signedDate: T0 - 4 * 60000 }))).state, 'purchased');
});

const notFound = { status: 404, json: { errorCode: 4040010, errorMessage: 'Transaction id not found.' } };
test('the server is asked with a short-lived token of our key, at the address the purchase was made at', async () => {
  const { store: online, asked } = storeWith(() => ({ json: { signedTransactionInfo: jws(PACK, chain) } }));
  assert.deepEqual(await online.state(PACK.originalTransactionId, 'production'), { state: 'purchased', refundMilli: 0 });
  assert.equal(asked.length, 1);
  assert.equal(asked[0].url, 'https://api.storekit.apple.com/inApps/v1/transactions/2000000000000021');
  assert.equal(asked[0].redirect, 'error');
  const [head, body, signature] = asked[0].headers.Authorization.replace(/^Bearer /, '').split('.');
  assert.deepEqual(decode(head), { alg: 'ES256', kid: 'KEYFORTEST', typ: 'JWT' });
  assert.deepEqual(decode(body), { iss: 'issuer-for-tests', iat: T0 / 1000, exp: T0 / 1000 + 300, aud: 'appstoreconnect-v1', bid: APP });
  assert.ok(verifySignature('sha256', Buffer.from(`${head}.${body}`), { key: keys.publicKey, dsaEncoding: 'ieee-p1363' }, Buffer.from(signature, 'base64url')));
});

test('a TestFlight purchase is asked about at the sandbox only, one from the store at production only', async () => {
  const sandbox = jws({ ...GOLD, environment: 'Sandbox' }, chain), at = url => url.startsWith('https://api.storekit-sandbox.apple.com/');
  const { store: testFlight, asked } = storeWith(url => at(url) ? { json: { signedTransactionInfo: sandbox } } : notFound);
  assert.deepEqual(await testFlight.state(GOLD.transactionId, 'sandbox'), { state: 'purchased', refundMilli: 0 });
  assert.deepEqual(asked.map(a => a.url), ['https://api.storekit-sandbox.apple.com/inApps/v1/transactions/2000000000000011']);
  for (const environment of ['production', 'sandbox']) {
    const nowhere = storeWith(() => notFound), { log } = await refused(() => nowhere.store.state(GOLD.transactionId, environment), 'STORE_UNAVAILABLE', [GOLD.transactionId]);
    assert.equal(nowhere.asked.length, 1); assert.match(log, /"reason":"unknown"/);
  }
  const pretend = storeWith(nobody); await refused(() => pretend.store.state(GOLD.transactionId, 'fake'), 'STORE_UNAVAILABLE'); assert.equal(pretend.asked.length, 0);
  for (const reply of [{ status: 404, json: { errorCode: 4040003 } }, { status: 404, text: '<html>' }, { status: 401, text: '' }, { status: 400, json: { errorCode: 4000006 } }, { status: 403, json: {} },
    { status: 429, json: { errorCode: 4290000 } }, { status: 500, json: { errorCode: 5000000 } }, { status: 503, text: 'busy' }, { status: 200, text: 'not json' }, { status: 200, json: [] }, { status: 200, json: {} }]) {
    const other = storeWith(() => reply);
    await refused(() => other.store.state(GOLD.transactionId, 'production'), 'STORE_UNAVAILABLE', [GOLD.transactionId]);
    assert.equal(other.asked.length, 1, `${reply.status}: the sandbox is not asked`);
  }
});

test('an answer that Apple did not sign, or about another purchase, is no answer', async () => {
  for (const signed of [jws(GOLD, appleLikeChain()), jws(GOLD, chain, { keys: newKeys() }), jws({ ...GOLD, transactionId: '2000000000000099' }, chain), jws({ ...GOLD, bundleId: 'com.example.other' }, chain),
    jws({ ...GOLD, environment: 'Sandbox' }, chain), 'x.y.z', 5]) {
    await refused(() => storeWith(() => ({ json: { signedTransactionInfo: signed } })).store.state(GOLD.transactionId, 'production'), 'STORE_UNAVAILABLE', [GOLD.transactionId]);
  }
  await refused(() => store.state('../notifications/test', 'production'), 'STORE_UNAVAILABLE');
});

test('silence, a broken network and a missing or wrong key close the store; no secret reaches the error or the log', async () => {
  const pem = config.privateKey.split('\n')[1];
  let sent = '';
  const listen = reply => (url, options) => { sent = options.headers.Authorization.slice(7); if (reply instanceof Error) throw reply; return reply; };
  for (const [reply, reason] of [['silent', 'silent'], [new TypeError(`fetch failed ${GOLD.transactionId}`), 'silent'], [{ status: 401, text: '' }, 'refused'], [{ status: 429, json: {} }, 'busy']]) {
    let error;
    const { log } = await refused(async () => { try { await storeWith(listen(reply)).store.state(GOLD.transactionId, 'production'); } catch (e) { error = e; throw e; } }, 'STORE_UNAVAILABLE',
      [GOLD.transactionId, pem, config.keyId, config.issuerId]);
    assert.ok(sent && ![error.message, error.stack, log].join('\n').includes(sent));
    assert.match(log, new RegExp(`"reason":"${reason}"`));
  }
  const p384 = newKeys('secp384r1').privateKey.export({ type: 'pkcs8', format: 'pem' });
  for (const change of [{ privateKey: '' }, { privateKey: undefined }, { privateKey: `${pem} is not a key` }, { privateKey: p384 }, { keyId: '' }, { issuerId: ' ' }, { bundleId: '' }]) {
    const { store: closed, asked } = storeWith(nobody, {}, change);
    for (const work of [() => closed.verify(jws(GOLD, chain)), () => closed.state(GOLD.transactionId, 'production')]) {
      const { log } = await refused(work, 'STORE_UNAVAILABLE', [pem]);
      assert.match(log, /"reason":"not_configured"/);
    }
    assert.equal(asked.length, 0);
  }
});

test('the certificate builder of these tests makes certificates node reads', () => {
  const root = certificate({ subject: 'A', ca: true }), leaf = certificate({ subject: 'B', issuer: root, marks: [LEAF_OID] }), read = new X509Certificate(leaf.raw);
  assert.equal(read.subject, 'CN=B'); assert.equal(read.issuer, 'CN=A');
  assert.ok(read.checkIssued(new X509Certificate(root.raw)) && read.verify(root.keys.publicKey) && !read.ca);
  assert.equal(read.validToDate.getTime(), T0 + 400 * DAY);
});
