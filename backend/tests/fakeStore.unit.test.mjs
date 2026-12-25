// The pretend store's script (scripts/fake-store.mjs, STORE_PURCHASE_CONTRACT §6): strict arguments, the local emulators only.
import assert from 'node:assert/strict';
import test from 'node:test';
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { parseArguments } from '../scripts/fake-store.mjs';

const script = fileURLToPath(new URL('../scripts/fake-store.mjs', import.meta.url));

test('fake store script: buy and set are read, everything else refuses', () => {
  assert.deepEqual(parseArguments(['buy', 'altin_kucuk']), { action: 'buy', productId: 'altin_kucuk', store: 'apple', state: 'purchased' });
  assert.deepEqual(parseArguments(['buy', 'ege_hatti_pack', 'google', 'pending']), { action: 'buy', productId: 'ege_hatti_pack', store: 'google', state: 'pending' });
  assert.deepEqual(parseArguments(['set', 'apple', '123456789012', 'refunded', '50000']),
    { action: 'set', store: 'apple', transactionId: '123456789012', state: 'refunded', refundMilli: 50000 });
  for (const argv of [[], ['buy'], ['buy', 'x;y'], ['buy', 'altin_kucuk', 'steam'], ['buy', 'altin_kucuk', 'apple', 'refunded'], ['buy', 'altin_kucuk', 'apple', 'pending', 'more'],
    ['set', 'apple', '12', 'purchased'], ['set', 'apple', '123456789012', 'sold'], ['set', 'apple', '123456789012', 'refunded', '100001'], ['drop']]) {
    assert.throws(() => parseArguments(argv), /usage/, argv.join(' '));
  }
});

test('fake store script: without the exact local emulator hosts nothing runs', () => {
  const env = { PATH: process.env.PATH, SystemRoot: process.env.SystemRoot ?? '' };
  for (const extra of [{}, { FIRESTORE_EMULATOR_HOST: '127.0.0.1:8080' }, { FIRESTORE_EMULATOR_HOST: 'example.com:8080', FIREBASE_AUTH_EMULATOR_HOST: '127.0.0.1:9099' }]) {
    const run = spawnSync(process.execPath, [script, 'buy', 'altin_kucuk'], { env: { ...env, ...extra }, encoding: 'utf8' });
    assert.equal(run.status, 1);
    assert.match(run.stderr, /refusing to run|Local isolation/);
    assert.equal(run.stdout, '');
  }
});
