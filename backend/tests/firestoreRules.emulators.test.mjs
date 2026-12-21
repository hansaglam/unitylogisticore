// İ9 (21 Dec 2026): allowed/denied matrix for the production rules (backend/firestore.rules) on the emulator.
// Clients get nothing: unauthenticated, the owner of the documents, and another signed-in user are all denied
// on every collection the functions use (tests/firestoreRules.fixtures.mjs), for get, list, collection-group
// query, create, set, update and delete. Documents exist (seeded with rules disabled) so a denial is not a miss.
import test from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { assertLocalEnvironment, LOCAL_PROJECT } from '../functions/lib/localEnvironment.js';
import { COLLECTIONS, OWNER_UID, OTHER_UID, documentPath } from './firestoreRules.fixtures.mjs';

assertLocalEnvironment(process.env);
const { initializeTestEnvironment, assertFails, assertSucceeds } = await import('@firebase/rules-unit-testing');
const { doc, collection, collectionGroup, query, where, limit, getDoc, getDocs, setDoc, addDoc, updateDoc, deleteDoc } =
  await import('firebase/firestore');

const PROJECT = `${LOCAL_PROJECT}`;
const rules = await readFile(new URL('../firestore.rules', import.meta.url), 'utf8');

test('İ9 rules matrix: no client access to any collection, own documents included', async () => {
  const env = await initializeTestEnvironment({ projectId: PROJECT, firestore: { host: '127.0.0.1', port: 8080, rules } });
  try {
    const names = Object.keys(COLLECTIONS);
    await env.withSecurityRulesDisabled(async context => {
      const db = context.firestore();
      for (const uid of [OWNER_UID, OTHER_UID]) {
        for (const name of names) await setDoc(doc(db, documentPath(name, uid)), { status: 'active', kind: 'truck', synthetic: true });
      }
      // Seeding really wrote: the matrix below fails on existing documents, not on missing ones.
      await assertSucceeds(getDoc(doc(db, documentPath('v2Players', OWNER_UID))));
      assert.equal((await getDoc(doc(db, documentPath('deliveries', OWNER_UID)))).exists(), true);
    });

    const actors = {
      unauthenticated: env.unauthenticatedContext(),
      owner: env.authenticatedContext(OWNER_UID, { email_verified: true, firebase: { sign_in_provider: 'google.com' } }),
      other: env.authenticatedContext(OTHER_UID),
      anonymous: env.authenticatedContext('synthetic-anon', { firebase: { sign_in_provider: 'anonymous' } }),
    };
    let checks = 0;
    for (const [actor, context] of Object.entries(actors)) {
      const db = context.firestore();
      for (const name of names) {
        for (const uid of [OWNER_UID, OTHER_UID]) {
          const path = documentPath(name, uid);
          const ref = doc(db, path);
          const label = `${actor} ${path}`;
          await assertFails(getDoc(ref), label);
          await assertFails(setDoc(ref, { synthetic: 'overwrite' }), label);
          await assertFails(setDoc(ref, { synthetic: 'merge' }, { merge: true }), label);
          await assertFails(updateDoc(ref, { synthetic: false }), label);
          await assertFails(deleteDoc(ref), label);
          await assertFails(setDoc(doc(db, `${path}-new`), { synthetic: true }), label);
          const parent = path.split('/').slice(0, -1).join('/');
          await assertFails(getDocs(query(collection(db, parent), limit(1))), label);
          await assertFails(addDoc(collection(db, parent), { synthetic: true }), label);
          checks += 8;
        }
        await assertFails(getDocs(query(collectionGroup(db, name), limit(1))), `${actor} group ${name}`);
        checks += 1;
      }
      // The two equality queries the functions run, attempted by a client.
      await assertFails(getDocs(query(collectionGroup(db, 'deliveries'), where('status', '==', 'active'))));
      await assertFails(getDocs(query(collectionGroup(db, 'assets'), where('kind', '==', 'truck'))));
      // An unknown top-level collection is denied too (default deny, not a list of known paths).
      await assertFails(getDoc(doc(db, 'arbitrary/synthetic')));
      await assertFails(setDoc(doc(db, 'arbitrary/synthetic'), { synthetic: true }));
      checks += 4;
    }
    assert.equal(checks, Object.keys(actors).length * (names.length * 17 + 4));
  } finally {
    // Remove the seeded documents so later emulator tests in the same run see no synthetic catalogs.
    await env.withSecurityRulesDisabled(async context => {
      const db = context.firestore();
      for (const uid of [OWNER_UID, OTHER_UID]) {
        for (const name of Object.keys(COLLECTIONS)) await deleteDoc(doc(db, documentPath(name, uid)));
      }
    });
    await env.cleanup();
  }
});
