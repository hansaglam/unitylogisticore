// PUSH_TOKEN_CONTRACT (B2, 21 Dec 2026): request validation, one owner per token, the per-user list (at most 10),
// clear only the caller's token, identity must be active. In-memory fake; the emulator test is pushTokens.emulators.test.mjs.
import test from 'node:test';
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { Timestamp } from 'firebase-admin/firestore';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { FakeFirestore } from './fakeFirestore.mjs';

Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
const P = await import('../functions/lib/pushTokens.js');

const code = c => e => e.details?.code === c;
const tok = n => `fcm_${String(n).padStart(3, '0')}:APA91b${'x'.repeat(140)}`;
const idOf = t => createHash('sha256').update(t, 'utf8').digest('hex');
const reg = (token, platform = 'ios') => ({ protocolVersion: 1, token, platform });
const clr = token => ({ protocolVersion: 1, token });
function world(...uids) {
  const db = new FakeFirestore();
  for (const uid of uids) db.seed(`v2Players/${uid}`, { schemaVersion: 1, authUid: uid, identityStatus: 'active', createdAt: Timestamp.fromMillis(1) });
  return db;
}
const list = (db, uid) => db.get(`v2Players/${uid}/push/devices`)?.tokenIds;

test('requests: exact fields, FCM token alphabet and bounds, ios/android only', () => {
  assert.deepEqual(P.validateRegisterPushTokenRequest(reg(tok(1), 'android')), { token: tok(1), platform: 'android' });
  assert.deepEqual(P.validateClearPushTokenRequest(clr(tok(1))), { token: tok(1) });
  const bad = [null, [], {}, { protocolVersion: 1, token: tok(1) }, reg(tok(1), 'web'), reg(tok(1), 'IOS'), { ...reg(tok(1)), protocolVersion: 2 },
    { ...reg(tok(1)), uid: 'other' }, reg('short'), reg('x'.repeat(4097)), reg(`${tok(1)} `), reg(`${tok(1)}\n`), reg(`${tok(1)}/a`), reg(42)];
  for (const b of bad) assert.throws(() => P.validateRegisterPushTokenRequest(b), code('INVALID_ARGUMENT'), JSON.stringify(b)?.slice(0, 60));
  for (const b of [null, {}, reg(tok(1)), clr('short'), { ...clr(tok(1)), companyId: 'co' }, { protocolVersion: 2, token: tok(1) }])
    assert.throws(() => P.validateClearPushTokenRequest(b), code('INVALID_ARGUMENT'));
  assert.equal(P.pushTokenId(tok(1)), idOf(tok(1)));
  assert.match(P.pushTokenId(tok(1)), /^[0-9a-f]{64}$/);
});

test('register: binds the token to the trusted user, no token in the result, repeat only refreshes', async () => {
  const db = world('u1');
  const out = await P.registerMyPushTokenCommand(db, { uid: 'u1' }, reg(tok(1)));
  assert.deepEqual(out.result, { registered: true });
  assert.ok(!JSON.stringify(out).includes(tok(1)), 'the token is never echoed');
  const row = db.get(`v2PushTokens/${idOf(tok(1))}`);
  assert.deepEqual(Object.keys(row).sort(), ['createdAt', 'platform', 'schemaVersion', 'token', 'uid', 'updatedAt']);
  assert.equal(row.uid, 'u1'); assert.equal(row.token, tok(1)); assert.equal(row.platform, 'ios');
  assert.deepEqual(list(db, 'u1'), [idOf(tok(1))]);
  await P.registerMyPushTokenCommand(db, { uid: 'u1' }, reg(tok(2), 'android'));
  await P.registerMyPushTokenCommand(db, { uid: 'u1' }, reg(tok(1)));
  assert.deepEqual(list(db, 'u1'), [idOf(tok(2)), idOf(tok(1))], 'a repeat moves to the newest end, no duplicate');
  assert.equal(db.get(`v2PushTokens/${idOf(tok(1))}`).createdAt.toMillis(), row.createdAt.toMillis(), 'createdAt kept');
});

test('register: a token on another account moves to this one; the old owner stops listing it', async () => {
  const db = world('u1', 'u2');
  await P.registerMyPushTokenCommand(db, { uid: 'u1' }, reg(tok(1)));
  await P.registerMyPushTokenCommand(db, { uid: 'u1' }, reg(tok(2)));
  await P.registerMyPushTokenCommand(db, { uid: 'u2' }, reg(tok(1), 'android'));
  assert.equal(db.get(`v2PushTokens/${idOf(tok(1))}`).uid, 'u2');
  assert.equal(db.get(`v2PushTokens/${idOf(tok(1))}`).platform, 'android');
  assert.deepEqual(list(db, 'u1'), [idOf(tok(2))]);
  assert.deepEqual(list(db, 'u2'), [idOf(tok(1))]);
});

test('register: at most 10 tokens; the oldest is dropped with its row', async () => {
  const db = world('u1');
  for (let i = 1; i <= 11; i++) await P.registerMyPushTokenCommand(db, { uid: 'u1' }, reg(tok(i)));
  assert.equal(P.MAX_PUSH_TOKENS, 10);
  assert.deepEqual(list(db, 'u1'), Array.from({ length: 10 }, (_, i) => idOf(tok(i + 2))));
  assert.equal(db.get(`v2PushTokens/${idOf(tok(1))}`), undefined);
  assert.equal(db.get(`v2PushTokens/${idOf(tok(11))}`).uid, 'u1');
});

test('clear: removes only the caller\'s token; someone else\'s or unknown is a silent no-op', async () => {
  const db = world('u1', 'u2');
  await P.registerMyPushTokenCommand(db, { uid: 'u1' }, reg(tok(1)));
  await P.registerMyPushTokenCommand(db, { uid: 'u2' }, reg(tok(2)));
  assert.deepEqual((await P.clearMyPushTokenCommand(db, { uid: 'u1' }, clr(tok(2)))).result, { cleared: true });
  assert.equal(db.get(`v2PushTokens/${idOf(tok(2))}`).uid, 'u2', 'u1 cannot clear u2\'s token');
  assert.deepEqual((await P.clearMyPushTokenCommand(db, { uid: 'u1' }, clr(tok(9)))).result, { cleared: true });
  assert.deepEqual((await P.clearMyPushTokenCommand(db, { uid: 'u1' }, clr(tok(1)))).result, { cleared: true });
  assert.equal(db.get(`v2PushTokens/${idOf(tok(1))}`), undefined);
  assert.deepEqual(list(db, 'u1'), []);
  assert.deepEqual(list(db, 'u2'), [idOf(tok(2))]);
});

test('identity: no auth, no identity, a deleting account or a corrupt list writes nothing', async () => {
  const db = world('u1');
  for (const auth of [undefined, { uid: '' }, { uid: 'a/b' }]) {
    await assert.rejects(P.registerMyPushTokenCommand(db, auth, reg(tok(1))), code('UNAUTHENTICATED'));
    await assert.rejects(P.clearMyPushTokenCommand(db, auth, clr(tok(1))), code('UNAUTHENTICATED'));
  }
  await assert.rejects(P.registerMyPushTokenCommand(db, { uid: 'ghost' }, reg(tok(1))), code('IDENTITY_CONFLICT'));
  db.seed('v2Players/u1', { ...db.get('v2Players/u1'), identityStatus: 'deleting' });
  await assert.rejects(P.registerMyPushTokenCommand(db, { uid: 'u1' }, reg(tok(1))), code('IDENTITY_CONFLICT'));
  await assert.rejects(P.clearMyPushTokenCommand(db, { uid: 'u1' }, clr(tok(1))), code('IDENTITY_CONFLICT'));
  const other = world('u3');
  other.seed('v2Players/u3/push/devices', { schemaVersion: 1, tokenIds: ['not-a-hash'] });
  await assert.rejects(P.registerMyPushTokenCommand(other, { uid: 'u3' }, reg(tok(1))), code('FAILED_PRECONDITION'));
  assert.equal(db.commits + other.commits, 0, 'nothing was written');
  await assert.rejects(P.registerMyPushTokenCommand(db, { uid: 'u1' }, { protocolVersion: 1 }), code('INVALID_ARGUMENT'));
});

test('token ids of a list: strict for the caller, tolerant for others', () => {
  const a = idOf(tok(1));
  assert.deepEqual(P.pushTokenIdsOf(undefined, true), []);
  assert.deepEqual(P.pushTokenIdsOf({ schemaVersion: 1, tokenIds: [a] }, true), [a]);
  for (const bad of [{ tokenIds: [a] }, { schemaVersion: 1, tokenIds: 'x' }, { schemaVersion: 1, tokenIds: [a, a] },
    { schemaVersion: 1, tokenIds: Array.from({ length: 11 }, (_, i) => idOf(tok(i))) }, { schemaVersion: 1, tokenIds: ['../x'] }])
    assert.throws(() => P.pushTokenIdsOf(bad, true), code('FAILED_PRECONDITION'));
  assert.deepEqual(P.pushTokenIdsOf({ tokenIds: [a, 'bad', a, 7] }, false), [a]);
  assert.deepEqual(P.pushTokenIdsOf({ tokenIds: 'x' }, false), []);
});
