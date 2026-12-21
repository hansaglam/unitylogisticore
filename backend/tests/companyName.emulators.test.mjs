// COMPANY_CONTRACT "Şirket adı kuralları" (22 Aralık) against the real Firestore emulator: each rejection reason writes nothing
// (no company, no receipt, no player mapping), concurrent creates with a blocked and a valid name end with the valid one only,
// and the accepted name is stored and read back normalized.
import test from 'node:test';
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { assertLocalEnvironment } from '../functions/lib/localEnvironment.js';
assertLocalEnvironment(process.env);
const { createLocalFirestore, initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand, readMyCompanyState } = await import('../functions/lib/company.js');

const req = (key, name) => ({ protocolVersion: 1, idempotencyKey: key, payload: { name } });

test('company name: real emulator rejections write nothing; a valid name is stored normalized', { timeout: 60000 }, async () => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore();
  const uid = `synthetic-company-name-${randomUUID()}`, auth = { uid }, co = companyIdForUid(uid);
  const cleanup = [db.doc(`v2Players/${uid}`), db.doc(`v2Companies/${co}`)];
  try {
    await initializeIdentity(db, auth, { protocolVersion: 1 });
    const player = async () => (await db.doc(`v2Players/${uid}`).get()).data();
    const before = await player();
    const cases = [['  a  ', 'COMPANY_NAME_TOO_SHORT'], ['\u00a0ab\u00a0', 'COMPANY_NAME_TOO_SHORT'], ['Yıldız Lojistik ve Nakliyat', 'COMPANY_NAME_TOO_LONG'],
      ['x'.repeat(600), 'COMPANY_NAME_TOO_LONG'], ['Yıldız & Lojistik', 'COMPANY_NAME_INVALID_CHARACTERS'],
      ['Kargo 🚚', 'COMPANY_NAME_INVALID_CHARACTERS'], ['Scheiße Transporte', 'COMPANY_NAME_BLOCKED'], ['SİK Kargo', 'COMPANY_NAME_BLOCKED']];
    for (const [i, [name, code]] of cases.entries()) {
      await assert.rejects(createCompanyCommand(db, auth, req(`name_bad_${i}`, name)),
        e => e.code === 'invalid-argument' && e.details?.code === code && e.details?.messageKey === `errors.${code.toLowerCase()}`, name);
      assert.equal((await db.doc(`v2Players/${uid}/commands/name_bad_${i}`).get()).exists, false, `${name}: no receipt`);
    }
    assert.equal((await db.doc(`v2Companies/${co}`).get()).exists, false, 'no company');
    assert.deepEqual(await player(), before, 'no player mapping');
    assert.equal((await readMyCompanyState(db, auth, { protocolVersion: 1 })).result.hasCompany, false);

    // A blocked and a valid name race with different keys: only the valid one can create the company.
    const race = await Promise.allSettled([createCompanyCommand(db, auth, req('name_race_bad', 'Fuck Kargo')),
      createCompanyCommand(db, auth, req('name_race_ok', '  Yıldız   Lojistik  '))]);
    assert.equal(race[0].status, 'rejected'); assert.equal(race[0].reason.details?.code, 'COMPANY_NAME_BLOCKED');
    assert.equal(race[1].status, 'fulfilled'); assert.equal(race[1].value.result.name, 'Yıldız Lojistik');
    cleanup.push(db.doc(`v2Players/${uid}/commands/name_race_ok`));
    assert.equal((await db.doc(`v2Companies/${co}`).get()).data().name, 'Yıldız Lojistik');
    const read = (await readMyCompanyState(db, auth, { protocolVersion: 1 })).result;
    assert.equal(read.hasCompany, true); assert.equal(read.name, 'Yıldız Lojistik');
    // A later valid name with a new key cannot rename: the company exists.
    await assert.rejects(createCompanyCommand(db, auth, req('name_again', 'Anka Lojistik')), e => e.details?.code === 'COMPANY_EXISTS');
    assert.equal((await db.doc(`v2Companies/${co}`).get()).data().name, 'Yıldız Lojistik');
  } finally {
    for (const ref of cleanup) await db.recursiveDelete(ref);
    await db.terminate(); if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
