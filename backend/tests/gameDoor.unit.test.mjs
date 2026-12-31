// GAME_DOOR_CONTRACT: the door hands a call over unchanged and lets nothing else through. No emulator.
import test from 'node:test';
import assert from 'node:assert/strict';
const { callsOf, doorHandler, SLOW_CALL_MS, WAKE } = await import('../functions/lib/gameDoor.js');

const callable = run => Object.assign(() => {}, { run, __endpoint: { callableTrigger: {} } });
const ask = (data, more = {}) => ({ data, auth: { uid: 'u-1', token: {} }, app: undefined, rawRequest: { headers: {}, rawBody: Buffer.from(JSON.stringify({ data })) }, acceptsStreaming: false, ...more });
const refused = code => error => error.details?.code === code;

test('a call gets its own request: the same player, the same raw request, only the data unpacked; its answer comes back as it is', async () => {
  let got; const answer = { protocolVersion: 1, serverTime: 'x', result: { a: 1 } };
  const door = doorHandler({}, callsOf({ one: callable(request => { got = request; return answer; }) }));
  const request = ask({ call: 'one', data: { protocolVersion: 1, idempotencyKey: 'k', payload: { contractId: 'c' } } });
  assert.equal(await door(request), answer);
  assert.deepEqual(got.data, request.data.data); assert.equal(got.auth, request.auth); assert.equal(got.rawRequest, request.rawRequest);
  assert.equal(request.data.call, 'one', 'the request itself is left alone');
  await door(ask({ call: 'one', data: { protocolVersion: 1 } }, { auth: undefined })); assert.equal(got.auth, undefined, 'a missing player stays missing: the call refuses it');
});

test('an error of the call is the error of the door', async () => {
  const wrong = Object.assign(new Error('OFFER_EXPIRED'), { details: { code: 'OFFER_EXPIRED' } });
  const door = doorHandler({}, callsOf({ one: callable(async () => { throw wrong; }) }));
  await assert.rejects(door(ask({ call: 'one', data: {} })), error => error === wrong);
});

test('only callables stand behind the door, and a list names them exactly', () => {
  const module = { one: callable(() => 1), two: callable(() => 2), openDoor() {}, page: Object.assign(() => {}, { run() {}, __endpoint: { httpsTrigger: {} } }), text: 'x', none: null, [WAKE]: callable(() => 3) };
  assert.deepEqual([...callsOf(module).keys()], ['one', 'two']); assert.deepEqual([...callsOf(module, ['two']).keys()], ['two']);
  for (const name of ['page', 'missing', 'constructor', 'toString', WAKE]) assert.throws(() => callsOf(module, [name]), /is missing/, name);
});

test('an unknown name is not found; a malformed or oversized request reaches no call', async () => {
  let runs = 0; const door = doorHandler({}, callsOf({ one: callable(() => { runs++; }) }));
  for (const call of ['two', '', 'constructor', '__proto__', 'ONE']) await assert.rejects(door(ask({ call, data: {} })), error => error.code === 'not-found' && refused('NOT_FOUND')(error), call);
  for (const data of [null, undefined, 'one', [], {}, { call: 'one' }, { data: {} }, { call: 1, data: {} }, { call: ['one'], data: {} }, { call: 'one', data: {}, uid: 'u-2' }]) await assert.rejects(door(ask(data)), refused('INVALID_ARGUMENT'), JSON.stringify(data));
  await assert.rejects(door(ask({ call: 'one', data: 'x'.repeat(17000) })), refused('INVALID_ARGUMENT'));
  assert.equal(runs, 0);
});

test('the knock needs nobody, reads and writes nothing on the emulator and takes no other field', async () => {
  const untouched = new Proxy({}, { get(_, name) { throw new Error(`database touched: ${String(name)}`); } }), door = doorHandler(untouched, new Map());
  const answer = await door(ask({ call: WAKE, data: { protocolVersion: 1 } }, { auth: undefined }));
  assert.deepEqual(answer.result, { status: 'awake' }); assert.equal(answer.protocolVersion, 1); assert.ok(Number.isFinite(Date.parse(answer.serverTime)));
  for (const data of [null, {}, { protocolVersion: 2 }, { protocolVersion: 1, uid: 'x' }]) await assert.rejects(door(ask({ call: WAKE, data })), refused('INVALID_ARGUMENT'));
});

test('a slow call is written down with its name, its time and whether it was the first; never the player or the request', async () => {
  const lines = [], write = process.stdout.write; let now = 0;
  const door = doorHandler({}, callsOf({ one: callable(() => { now += 1; }), slow: callable(() => { now += SLOW_CALL_MS; throw new Error('secret u-1'); }) }), () => now);
  process.stdout.write = text => { lines.push(String(text)); return true; };
  try { await door(ask({ call: 'one', data: { secret: 1 } })); await door(ask({ call: 'slow', data: { secret: 1 } })).catch(() => {}); } finally { process.stdout.write = write; }
  const written = lines.filter(l => l.includes('slow_call')); assert.equal(written.length, 1);
  const { event, call, ms, cold } = JSON.parse(written[0]); assert.deepEqual([event, call, ms, cold], ['slow_call', 'slow', SLOW_CALL_MS, false]);
  assert.ok(!written[0].includes('u-1') && !written[0].includes('secret'));
});
