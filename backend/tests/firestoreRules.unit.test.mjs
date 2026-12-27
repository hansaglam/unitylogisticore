// İ9 (21 Dec 2026): Firestore rules, indexes and the production config are ready for the live launch (no deploy here).
// Static checks only: no Java, no emulator, no network. The rules matrix runs in tests/firestoreRules.emulators.test.mjs.
import test from 'node:test';
import assert from 'node:assert/strict';
import { readFile, readdir } from 'node:fs/promises';
import { COLLECTIONS, COLLECTION_CONSTANTS, QUERIES, QUERIED_FIELDS } from './firestoreRules.fixtures.mjs';

const backend = new URL('../', import.meta.url);
const read = relative => readFile(new URL(relative, backend), 'utf8');
const sources = async () => {
  const dir = new URL('functions/src/', backend);
  const files = (await readdir(dir)).filter(name => name.endsWith('.ts'));
  return Promise.all(files.map(async name => ({ name, text: await readFile(new URL(name, dir), 'utf8') })));
};

test('İ9 rules: one default-deny statement, no emulator/demo/auth branch, no allowance for clients', async () => {
  const rules = await read('firestore.rules');
  const code = rules.replace(/\/\/.*$/gm, '').replace(/\/\*[\s\S]*?\*\//g, '');
  assert.match(code, /^\s*rules_version = '2';/);
  const allows = [...code.matchAll(/\ballow\b[^;]*;/g)].map(m => m[0].replace(/\s+/g, ' '));
  assert.deepEqual(allows, ['allow read, write: if false;']);
  assert.equal([...code.matchAll(/\bmatch\b/g)].length, 2);
  assert.match(code, /match \/databases\/\{database\}\/documents \{\s*match \/\{document=\*\*\} \{/);
  // Nothing that could differ between emulator and production, and no function or auth-based condition.
  assert.doesNotMatch(code, /request\.|resource\.|function |emulator|demo|localhost|127\.0\.0\.1|exists\(|get\(/i);
});

test('İ9 rules: every collection the functions touch is in the rules matrix inventory', async () => {
  const used = new Set();
  for (const { text } of await sources()) {
    for (const m of text.matchAll(/\.collection(?:Group)?\(\s*"([A-Za-z0-9_]+)"\s*\)/g)) used.add(m[1]);
    for (const m of text.matchAll(/\.collection(?:Group)?\(\s*([A-Z_]+)\s*\)/g)) {
      assert.ok(COLLECTION_CONSTANTS[m[1]], `unknown collection constant ${m[1]}`);
      used.add(COLLECTION_CONSTANTS[m[1]]);
    }
  }
  for (const text of (await sources()).map(s => s.text)) {
    for (const [constant, value] of Object.entries(COLLECTION_CONSTANTS)) {
      const declared = text.match(new RegExp(`export const ${constant} = "([^"]+)"`));
      if (declared) assert.equal(declared[1], value, constant);
    }
  }
  assert.deepEqual([...used].sort(), Object.keys(COLLECTIONS).sort());
});

test('İ9 indexes: every query in functions/src is inventoried and needs no composite index', async () => {
  const pattern = /\.(where|orderBy|startAfter|startAt|endAt|endBefore|limitToLast|offset|findNearest|collectionGroup|recursiveDelete|listDocuments|aggregate|count)\s*\(/g;
  const found = {};
  for (const { name, text } of await sources()) {
    for (const m of text.matchAll(pattern)) (found[name] ??= []).push(m[1]);
    assert.doesNotMatch(text, /\bFilter\.(or|and|where)\(/, `${name}: composite filters need an index review`);
  }
  const expected = {};
  for (const q of QUERIES) {
    (expected[q.file] ??= []).push(...q.calls);
  }
  for (const list of [...Object.values(found), ...Object.values(expected)]) list.sort();
  assert.deepEqual(found, expected);
  // Range/order only by document id; equality filters only on the two inventoried fields.
  for (const { name, text } of await sources()) {
    for (const m of text.matchAll(/\.orderBy\(/g)) assert.ok(text.startsWith('.orderBy(FieldPath.documentId())', m.index), name);
    for (const m of text.matchAll(/\.where\(\s*"([A-Za-z]+)"\s*,\s*"([^"]+)"/g)) {
      assert.equal(m[2], '==', name);
      assert.ok(QUERIED_FIELDS.some(f => f.fieldPath === m[1]), `${name}: where on ${m[1]}`);
    }
  }
  const indexes = JSON.parse(await read('firestore.indexes.json'));
  assert.deepEqual(indexes.indexes, [], 'no composite index is needed by today\'s queries');
  for (const field of QUERIED_FIELDS) {
    assert.ok(!indexes.fieldOverrides.some(o => o.collectionGroup === field.collectionGroup && o.fieldPath === field.fieldPath),
      `${field.collectionGroup}.${field.fieldPath} keeps its automatic single-field index`);
  }
});

test('İ9 config: firebase.json stays emulator-only; firebase.production.json names no project and takes the functions only from the owner\'s build folder', async () => {
  const local = JSON.parse(await read('firebase.json'));
  assert.deepEqual(Object.keys(local).sort(), ['emulators', 'firestore', 'functions']);
  assert.equal(local.functions[0].codebase, 'local-foundation');
  const raw = await read('firebase.production.json');
  const prod = JSON.parse(raw);
  assert.ok(!('emulators' in prod));
  // 27 Dec: the folder scripts/build-live.mjs makes, never the repository's own functions folder, whose entry is the emulator's.
  assert.deepEqual(prod.functions.map(f => [f.source, f.codebase, f.runtime]), [['.live/functions', 'game-v2', 'nodejs22']]);
  assert.match(await readFile(new URL('../.gitignore', backend), 'utf8'), /^\/backend\/\.live\/$/m);
  assert.deepEqual(prod.firestore, { rules: 'firestore.rules', indexes: 'firestore.indexes.json' });
  assert.deepEqual(prod.firestore, local.firestore, 'production and emulator load the same rules and indexes');
  assert.doesNotMatch(raw, /project|demo-|logisticore-|firebaseapp|web\.app|127\.0\.0\.1|localhost|us-central1|europe-/i);
  // .firebaserc is never committed: the owner passes --project <PROJECT_ID> (docs/release/firestore-ve-hosting.md).
  assert.match(await readFile(new URL('../.gitignore', backend), 'utf8'), /^\.firebaserc$/m);
});
