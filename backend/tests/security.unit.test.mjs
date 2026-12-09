// SECURITY_AUDIT_V2 (9 Dec 2026): per-UID command rate limit, INTERNAL log redaction and callable wiring. No Java/emulator.
import test from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { FieldValue, Timestamp } from 'firebase-admin/firestore';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';

Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
const { enforceCommandRate, commandRateRef, COMMAND_RATE_LIMIT } = await import('../functions/lib/rateLimit.js');
const { unexpectedCommandError, CommandError } = await import('../functions/lib/commands.js');

const INCREMENT_ONE = FieldValue.increment(1);
/** Document refs with set(merge) + increment(1) + get only; optional injected failure. */
class CounterStore {
  constructor() { this.docs = new Map(); this.fail = null; this.writes = 0; }
  collection(name) { return this.#coll(name); }
  #coll(path) { return { doc: id => this.#doc(`${path}/${id}`) }; }
  #doc(path) {
    return {
      path, id: path.split('/').at(-1),
      collection: name => this.#coll(`${path}/${name}`),
      set: async (data, options) => {
        if (this.fail) throw this.fail;
        assert.deepEqual(options, { merge: true });
        const next = { ...(this.docs.get(path) ?? {}) };
        for (const [key, value] of Object.entries(data)) {
          if (value instanceof FieldValue) {
            assert.ok(value.isEqual(INCREMENT_ONE));
            next[key] = (next[key] ?? 0) + 1;
          } else next[key] = value;
        }
        this.docs.set(path, next); this.writes++;
      },
      get: async () => ({ data: () => this.docs.get(path) }),
    };
  }
}
const W = COMMAND_RATE_LIMIT.windowMs, T0 = 1_800_000_000_000 - (1_800_000_000_000 % W);
const auth = uid => ({ uid });
const rejectsWith = (promise, code, status) => assert.rejects(promise, e =>
  e instanceof CommandError && e.code === status && e.message === code &&
  e.details.code === code && e.details.messageKey === `errors.${code.toLowerCase()}`);

function captureStderr() {
  const lines = [], original = process.stderr.write;
  process.stderr.write = (chunk, ...rest) => { lines.push(String(chunk)); return typeof rest.at(-1) === 'function' ? (rest.at(-1)(), true) : true; };
  return { lines, restore: () => { process.stderr.write = original; } };
}

test('the documented limit: 60 commands per 60 s window per trusted UID', () => {
  assert.deepEqual({ ...COMMAND_RATE_LIMIT }, { windowMs: 60000, maxCommands: 60 });
});

test('command rate: the limit passes, the next call is COMMAND_RATE_LIMITED, other UIDs and the next window are independent', async () => {
  const db = new CounterStore(), clock = () => T0 + 1234;
  for (let i = 0; i < COMMAND_RATE_LIMIT.maxCommands; i++) await enforceCommandRate(db, auth('player-a'), clock);
  await rejectsWith(enforceCommandRate(db, auth('player-a'), clock), 'COMMAND_RATE_LIMITED', 'resource-exhausted');
  await rejectsWith(enforceCommandRate(db, auth('player-a'), clock), 'COMMAND_RATE_LIMITED', 'resource-exhausted');
  await enforceCommandRate(db, auth('player-b'), clock);
  await enforceCommandRate(db, auth('player-a'), () => T0 + W);
  const window = T0 / W, doc = db.docs.get(`v2Players/player-a/rateLimits/commands_${window}`);
  assert.equal(commandRateRef(db, 'player-a', window).path, `v2Players/player-a/rateLimits/commands_${window}`);
  assert.deepEqual(Object.keys(doc).sort(), ['count', 'expiresAt', 'schemaVersion', 'windowStartsAt']);
  assert.equal(doc.schemaVersion, 1);
  assert.equal(doc.count, COMMAND_RATE_LIMIT.maxCommands + 2);
  assert.ok(doc.windowStartsAt.isEqual(Timestamp.fromMillis(T0)));
  assert.ok(doc.expiresAt.isEqual(Timestamp.fromMillis(T0 + 2 * W)));
  assert.equal(db.docs.get(`v2Players/player-a/rateLimits/commands_${window + 1}`).count, 1);
  assert.equal(db.docs.get(`v2Players/player-b/rateLimits/commands_${window}`).count, 1);
});

test('command rate: a custom small limit and the boundary of the window', async () => {
  const db = new CounterStore(), limit = { windowMs: 1000, maxCommands: 2 };
  await enforceCommandRate(db, auth('p'), () => 999, limit);
  await enforceCommandRate(db, auth('p'), () => 999, limit);
  await rejectsWith(enforceCommandRate(db, auth('p'), () => 999, limit), 'COMMAND_RATE_LIMITED', 'resource-exhausted');
  await enforceCommandRate(db, auth('p'), () => 1000, limit);
});

test('command rate: without a valid Auth UID nothing is written (the command itself rejects UNAUTHENTICATED)', async () => {
  const db = new CounterStore();
  for (const value of [undefined, null, {}, { uid: '' }, { uid: 'a/b' }, { uid: '__x__' }, { uid: 'x'.repeat(129) }]) {
    await enforceCommandRate(db, value, () => T0);
  }
  assert.equal(db.writes, 0);
});

test('command rate: store failures fail closed: transient RETRY_LATER, otherwise INTERNAL with a redacted log', async () => {
  const db = new CounterStore();
  for (const code of [4, 10, 14, 'unavailable', 'aborted', 'deadline-exceeded']) {
    db.fail = Object.assign(Error('transient'), { code });
    await rejectsWith(enforceCommandRate(db, auth('p'), () => T0), 'RETRY_LATER', 'unavailable');
  }
  const uid = 'secret-player-uid-123';
  db.fail = Object.assign(Error(`boom at v2Players/${uid}/rateLimits/x token=abc`), { code: 13 });
  const capture = captureStderr();
  try { await rejectsWith(enforceCommandRate(db, auth(uid), () => T0), 'INTERNAL', 'internal'); }
  finally { capture.restore(); }
  const logged = capture.lines.join('');
  assert.ok(!logged.includes(uid) && !logged.includes('token') && !logged.includes('v2Players') && !logged.includes('boom'));
  const entry = JSON.parse(capture.lines.find(l => l.includes('command_internal_failure')));
  assert.equal(entry.severity, 'ERROR');
  assert.deepEqual({ event: entry.event, command: entry.command, errorName: entry.errorName, grpcCode: entry.grpcCode },
    { event: 'command_internal_failure', command: 'commandRateLimit', errorName: 'Error', grpcCode: 13 });
  await assert.rejects(enforceCommandRate(new CounterStore(), auth('p'), () => Number.NaN), e => e.details?.code === 'INTERNAL');
});

test('unexpected command errors: public error carries only the fixed code; the log carries only fixed fields', () => {
  const capture = captureStderr();
  let error;
  try { error = unexpectedCommandError(Object.assign(new TypeError('uid=u-777 path=v2Companies/co_x'), { code: 'weird' }), 'hireStaff'); }
  finally { capture.restore(); }
  assert.equal(error.code, 'internal');
  assert.equal(error.message, 'INTERNAL');
  assert.deepEqual(error.details, { code: 'INTERNAL', messageKey: 'errors.internal' });
  const entry = JSON.parse(capture.lines.find(l => l.includes('command_internal_failure')));
  assert.deepEqual(Object.keys(entry).filter(k => !['severity', 'message'].includes(k)).sort(), ['command', 'errorName', 'event', 'grpcCode']);
  assert.deepEqual([entry.command, entry.errorName, entry.grpcCode], ['hireStaff', 'TypeError', null]);
  assert.ok(!capture.lines.join('').includes('u-777') && !capture.lines.join('').includes('co_x'));
  // Non-Error throwables and unsafe names are reduced to fixed tokens.
  const second = captureStderr();
  try { unexpectedCommandError('raw string with uid', 'bad name!'); } finally { second.restore(); }
  const raw = JSON.parse(second.lines.find(l => l.includes('command_internal_failure')));
  assert.deepEqual([raw.command, raw.errorName], ['invalid', 'string']);
  assert.equal(unexpectedCommandError({ code: 14 }, 'x').details.code, 'RETRY_LATER');
});

test('callable wiring: every state-changing callable is rate-limited, reads are not, all share CALLABLE_OPTIONS', async () => {
  const source = await readFile(new URL('../functions/src/index.ts', import.meta.url), 'utf8');
  const exports = new Map([...source.matchAll(/^export const (\w+) = (\w+)\(/gm)].map(m => [m[1], m[2]]));
  const commands = ['quoteCompanyLoan', 'cancelCompanyLoanQuote', 'takeCompanyLoan', 'repayCompanyLoan', 'createCompany',
    'initializeCompanyEconomy', 'provisionCompanyStarterFleet', 'generateCompanyContractOffers', 'acceptContract', 'startDelivery',
    'claimDeliveryReward', 'buyVehicle', 'hireDriver', 'acquireTrailer', 'openWarehouse', 'upgradeWarehouse', 'provisionCompanyStarterFacility',
    'placeStructure', 'cancelConstruction', 'claimStructureCompletion', 'claimOfflineEarnings', 'hireStaff', 'fireStaff',
    'claimLoginReward', 'claimQuestReward'];
  for (const name of commands) assert.equal(exports.get(name), 'command', name);
  for (const [name, wrapper] of exports) {
    if (!commands.includes(name)) assert.ok(wrapper === 'read' || name === 'localHealth', `${name} uses ${wrapper}`);
    if (wrapper === 'read') assert.ok(/^(get|ensure)/.test(name), `${name} is a read`);
  }
  assert.equal(exports.size, 42);
  // Every onCall goes through the one options constant (App Check is switched there for the live launch).
  const onCalls = [...source.matchAll(/onCall\(([^,]+),/g)].map(m => m[1]);
  assert.ok(onCalls.length >= 3 && onCalls.every(arg => arg === 'CALLABLE_OPTIONS'), onCalls.join(' '));
  assert.match(source, /const CALLABLE_OPTIONS: CallableOptions = \{ region: "us-central1", maxInstances: 1, enforceAppCheck: false \};/);
  assert.match(source, /await enforceCommandRate\(localFirestore, request\.auth\);\s*return handler/);
});
