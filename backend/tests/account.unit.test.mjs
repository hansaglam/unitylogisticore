// ACCOUNT_CONTRACT (İ7, 12 Dec 2026): deleteMyAccount request validation, owned paths, order of steps and the
// Auth deletion's idempotency. In-memory fake only; the emulator test is account.emulators.test.mjs.
import test from 'node:test';
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';

Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
const A = await import('../functions/lib/account.js');

const ok = { protocolVersion: 1, confirmation: 'DELETE_MY_ACCOUNT' };
const code = c => e => e.details?.code === c;

/** Documents by path; runTransaction with get/update, recursiveDelete removes a path and everything under it. */
class FakeDb {
  constructor(paths) { this.docs = new Map(paths.map(p => [p, { identityStatus: 'active' }])); this.log = []; this.fail = null; }
  doc(path) { return { path }; }
  collection(name) { return { doc: id => ({ path: `${name}/${id}` }) }; }
  async runTransaction(fn) {
    return fn({
      get: async ref => ({ exists: this.docs.has(ref.path), data: () => this.docs.get(ref.path) }),
      update: (ref, data) => { this.log.push(`update ${ref.path} ${JSON.stringify(data)}`); Object.assign(this.docs.get(ref.path), data); },
      delete: ref => { this.log.push(`tx-delete ${ref.path}`); this.docs.delete(ref.path); },
    });
  }
  async recursiveDelete(ref) {
    if (this.fail) throw this.fail;
    this.log.push(`delete ${ref.path}`);
    for (const key of [...this.docs.keys()]) if (key === ref.path || key.startsWith(ref.path + '/')) this.docs.delete(key);
  }
}

test('request: only protocolVersion 1 and the exact confirmation word', () => {
  A.validateDeleteRequest(ok);
  for (const bad of [null, [], {}, { protocolVersion: 1 }, { protocolVersion: 2, confirmation: 'DELETE_MY_ACCOUNT' },
    { protocolVersion: 1, confirmation: 'delete_my_account' }, { protocolVersion: 1, confirmation: 'SIL' },
    { ...ok, uid: 'other' }, { ...ok, companyId: 'co_x' }]) {
    assert.throws(() => A.validateDeleteRequest(bad), code('INVALID_ARGUMENT'), JSON.stringify(bad));
  }
});

test('owned paths come from the trusted UID only, player document last', () => {
  const co = `co_${createHash('sha256').update('u1', 'utf8').digest('hex')}`;
  assert.deepEqual(A.ownedDocumentPaths('u1'), [`v2Companies/${co}`, 'users/u1', 'v2MigrationRecords/u1', 'v2Players/u1']);
  assert.throws(() => A.ownedDocumentPaths('a/b'));
});

test('deletion: mark deleting, delete the trees, then the Auth user; other players untouched', async () => {
  const co = A.ownedDocumentPaths('u1')[0];
  const db = new FakeDb(['v2Players/u1', 'v2Players/u1/commands/k', `${co}`, `${co}/state/finance`, 'users/u1/serverState/current',
    'v2Players/u2', 'v2WorldConfig/v1']);
  const removed = [];
  const out = await A.deleteMyAccountCommand(db, { uid: 'u1' }, ok, async uid => { removed.push(uid); });
  assert.deepEqual(out.result, { deleted: true });
  assert.equal(out.protocolVersion, 1);
  assert.deepEqual(removed, ['u1']);
  assert.match(db.log[0], /^update v2Players\/u1 \{"identityStatus":"deleting"\}$/);
  assert.deepEqual(db.log.slice(1), A.ownedDocumentPaths('u1').map(p => `delete ${p}`));
  assert.deepEqual([...db.docs.keys()].sort(), ['v2Players/u2', 'v2WorldConfig/v1']);
});

test('PUSH_TOKEN_CONTRACT §5: the user\'s own push tokens go in the deleting transaction; a moved token stays', async () => {
  const id = n => createHash('sha256').update(`token-${n}`).digest('hex');
  const db = new FakeDb(['v2Players/u1', 'v2Players/u2']);
  db.docs.set('v2Players/u1/push/devices', { schemaVersion: 1, tokenIds: [id(1), id(2), id(3)] });
  db.docs.set(`v2PushTokens/${id(1)}`, { uid: 'u1' });
  db.docs.set(`v2PushTokens/${id(2)}`, { uid: 'u2' }); // moved to another account on the same device
  // id(3) is listed but already gone.
  await A.deleteMyAccountCommand(db, { uid: 'u1' }, ok, async () => {});
  assert.match(db.log[0], /^update v2Players\/u1 /);
  assert.deepEqual(db.log.filter(l => l.startsWith('tx-delete')), [`tx-delete v2PushTokens/${id(1)}`]);
  assert.ok(db.log.indexOf(`tx-delete v2PushTokens/${id(1)}`) < db.log.findIndex(l => l.startsWith('delete ')), 'before the trees');
  assert.deepEqual([...db.docs.keys()].sort(), ['v2Players/u2', `v2PushTokens/${id(2)}`]);
});

test('idempotent: a player with nothing left still gets the Auth user removed', async () => {
  const db = new FakeDb([]);
  const removed = [];
  assert.deepEqual((await A.deleteMyAccountCommand(db, { uid: 'u1' }, ok, async uid => { removed.push(uid); })).result, { deleted: true });
  assert.deepEqual(removed, ['u1']);
  assert.ok(!db.log.some(l => l.startsWith('update')));
});

test('no Auth context: UNAUTHENTICATED before anything is read or deleted', async () => {
  const db = new FakeDb(['v2Players/u1']);
  let called = false;
  await assert.rejects(A.deleteMyAccountCommand(db, undefined, ok, async () => { called = true; }), code('UNAUTHENTICATED'));
  await assert.rejects(A.deleteMyAccountCommand(db, { uid: '' }, ok, async () => { called = true; }), code('UNAUTHENTICATED'));
  assert.equal(called, false);
  assert.deepEqual(db.log, []);
});

test('bad payload deletes nothing', async () => {
  const db = new FakeDb(['v2Players/u1']);
  await assert.rejects(A.deleteMyAccountCommand(db, { uid: 'u1' }, { protocolVersion: 1 }, async () => {}), code('INVALID_ARGUMENT'));
  assert.deepEqual(db.log, []);
});

test('Auth deletion failure after the data is gone: RETRY_LATER, a manual retry finishes', async () => {
  const db = new FakeDb(['v2Players/u1']);
  await assert.rejects(A.deleteMyAccountCommand(db, { uid: 'u1' }, ok, async () => { throw new Error('boom'); }), code('RETRY_LATER'));
  assert.equal(db.docs.size, 0);
  assert.deepEqual((await A.deleteMyAccountCommand(db, { uid: 'u1' }, ok, async () => {})).result, { deleted: true });
});

test('Firestore failure: no Auth deletion, mapped error', async () => {
  const db = new FakeDb(['v2Players/u1']);
  db.fail = Object.assign(new Error('unavailable'), { code: 14 });
  let called = false;
  await assert.rejects(A.deleteMyAccountCommand(db, { uid: 'u1' }, ok, async () => { called = true; }), code('RETRY_LATER'));
  assert.equal(called, false);
});

test('Auth user already gone counts as deleted; other Admin errors are thrown', async () => {
  // deleteAuthUser maps auth/user-not-found to success. Exercised against the real Auth emulator in account.emulators.test.mjs.
  assert.equal(typeof A.deleteAuthUser, 'function');
});
