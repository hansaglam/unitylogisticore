// PUSH_TOKEN_CONTRACT (B2) against the real Firestore emulator: concurrent registrations of one token by two users
// leave one owner and one listing; clear; deleteMyAccount removes the user's tokens and keeps a moved one.
import test from 'node:test';
import assert from 'node:assert/strict';
import { createHash, randomUUID } from 'node:crypto';
import { assertLocalEnvironment } from '../functions/lib/localEnvironment.js';
assertLocalEnvironment(process.env);
const { createLocalFirestore, initializeIdentity } = await import('../functions/lib/identity.js');
const P = await import('../functions/lib/pushTokens.js');
const { deleteMyAccountCommand } = await import('../functions/lib/account.js');

const idOf = t => createHash('sha256').update(t, 'utf8').digest('hex');
const token = () => `fcm_${randomUUID()}:APA91b${'y'.repeat(140)}`;
const reg = (t, platform = 'ios') => ({ protocolVersion: 1, token: t, platform });

test('push tokens: real emulator transactions, one owner per token, account deletion removes them', { timeout: 120000 }, async t => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore();
  const a = `synthetic-push-${randomUUID()}`, b = `synthetic-push-${randomUUID()}`;
  const shared = token(), own = token(), other = token();
  const cleanup = [a, b].map(uid => db.doc(`v2Players/${uid}`)).concat([shared, own, other].map(x => db.doc(`v2PushTokens/${idOf(x)}`)));
  const listOf = async uid => (await db.doc(`v2Players/${uid}/push/devices`).get()).data()?.tokenIds ?? [];
  const owner = async x => (await db.doc(`v2PushTokens/${idOf(x)}`).get()).data()?.uid;
  try {
    for (const uid of [a, b]) await initializeIdentity(db, { uid }, { protocolVersion: 1 });
    await t.test('two users register the same token at once: exactly one owner, listed only by that owner', async () => {
      await Promise.all([P.registerMyPushTokenCommand(db, { uid: a }, reg(shared)), P.registerMyPushTokenCommand(db, { uid: b }, reg(shared, 'android'))]);
      const winner = await owner(shared);
      assert.ok(winner === a || winner === b);
      const loser = winner === a ? b : a;
      assert.deepEqual(await listOf(winner), [idOf(shared)]);
      assert.deepEqual(await listOf(loser), []);
      // Whoever registered last owns it; the other's list never keeps a token it does not own.
      await P.registerMyPushTokenCommand(db, { uid: a }, reg(shared));
      assert.equal(await owner(shared), a);
      assert.deepEqual(await listOf(b), []);
    });
    await t.test('clear: only the caller\'s own token; the row and the listing go together', async () => {
      await P.registerMyPushTokenCommand(db, { uid: b }, reg(other, 'android'));
      assert.deepEqual((await P.clearMyPushTokenCommand(db, { uid: a }, { protocolVersion: 1, token: other })).result, { cleared: true });
      assert.equal(await owner(other), b);
      await P.clearMyPushTokenCommand(db, { uid: b }, { protocolVersion: 1, token: other });
      assert.equal((await db.doc(`v2PushTokens/${idOf(other)}`).get()).exists, false);
      assert.deepEqual(await listOf(b), []);
    });
    await t.test('deleteMyAccount removes the user\'s tokens and list; another user\'s token stays; then register is refused', async () => {
      await P.registerMyPushTokenCommand(db, { uid: a }, reg(own));
      await P.registerMyPushTokenCommand(db, { uid: b }, reg(other));
      assert.deepEqual(await listOf(a), [idOf(shared), idOf(own)]);
      assert.deepEqual((await deleteMyAccountCommand(db, { uid: a }, { protocolVersion: 1, confirmation: 'DELETE_MY_ACCOUNT' }, async () => {})).result, { deleted: true });
      for (const x of [shared, own]) assert.equal((await db.doc(`v2PushTokens/${idOf(x)}`).get()).exists, false);
      assert.equal((await db.doc(`v2Players/${a}/push/devices`).get()).exists, false);
      assert.equal(await owner(other), b);
      await assert.rejects(P.registerMyPushTokenCommand(db, { uid: a }, reg(own)), e => e.details?.code === 'IDENTITY_CONFLICT');
      assert.equal((await db.doc(`v2PushTokens/${idOf(own)}`).get()).exists, false);
    });
  } finally {
    for (const ref of cleanup) await db.recursiveDelete(ref);
    await db.terminate(); if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
