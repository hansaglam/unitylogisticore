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
const { renameCompanyCommand } = await import('../functions/lib/companyName.js');
const { initializeCompanyEconomyCommand, readMyEconomyState } = await import('../functions/lib/economy.js');
const { devEconomyDocument } = await import('../functions/lib/devWorld.js');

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

// COMPANY_CONTRACT "renameCompany" (2 Jan 2027): free once, then 10 000 LGC; a repeated key answers the same change, two taps at once pay once.
test('company rename: free once, then paid once per change, with its own ledger row', { timeout: 60000 }, async () => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore();
  const uid = `synthetic-rename-${randomUUID()}`, auth = { uid }, co = companyIdForUid(uid), root = db.doc(`v2Companies/${co}`);
  const economyRef = db.doc('v2WorldConfig/lc_dev_economy_v1'), read = { protocolVersion: 1 };
  const seeded = !(await economyRef.get()).exists;
  const code = c => e => e.details?.code === c;
  const company = async () => (await readMyCompanyState(db, auth, read)).result;
  const balance = async () => (await readMyEconomyState(db, auth, read)).result.balance;
  const ledger = async () => (await root.collection('ledger').get()).docs.map(d => d.data()).filter(r => r.reason === 'company_rename').map(r => r.delta);
  try {
    if (seeded) await economyRef.create(devEconomyDocument());
    await initializeIdentity(db, auth, read);
    await assert.rejects(renameCompanyCommand(db, auth, req('rename_early', 'Anka Yolu')), code('FAILED_PRECONDITION'));
    await createCompanyCommand(db, auth, req('company', 'Yıldız Lojistik'));
    assert.equal('nameChange' in await company(), false, 'no price before the company has money');
    await initializeCompanyEconomyCommand(db, auth, { protocolVersion: 1, idempotencyKey: 'economy', payload: {} });
    assert.deepEqual((await company()).nameChange, { price: '0', laterPrice: '1000000', currency: 'LGC', scale: 2 });
    const start = await balance();

    await assert.rejects(renameCompanyCommand(db, auth, req('rename_bad', 'Kargo 🚚')), code('COMPANY_NAME_INVALID_CHARACTERS'));
    await assert.rejects(renameCompanyCommand(db, auth, req('rename_same', ' Yıldız  Lojistik ')), code('COMPANY_NAME_UNCHANGED'));
    const first = (await renameCompanyCommand(db, auth, req('rename_1', ' Anka  Yolu '))).result;
    assert.equal(first.name, 'Anka Yolu'); assert.equal(first.price, '0'); assert.equal(first.nextPrice, '1000000');
    assert.equal(await balance(), start, 'the first change is free'); assert.deepEqual(await ledger(), []);
    assert.equal((await company()).name, 'Anka Yolu');
    assert.equal((await company()).nameChange.price, '1000000');
    assert.deepEqual((await renameCompanyCommand(db, auth, req('rename_1', ' Anka  Yolu '))).result, first, 'the same key is the same change');

    // Two taps with two keys on the same name: one change is paid, the other finds the name already there.
    const race = await Promise.allSettled([renameCompanyCommand(db, auth, req('rename_2a', 'Kuzey Kargo')), renameCompanyCommand(db, auth, req('rename_2b', 'Kuzey Kargo'))]);
    assert.deepEqual(race.map(r => r.status).sort(), ['fulfilled', 'rejected']);
    assert.equal(race.find(r => r.status === 'rejected').reason.details?.code, 'COMPANY_NAME_UNCHANGED');
    assert.equal(await balance(), String(Number(start) - 1000000)); assert.deepEqual(await ledger(), [-1000000]);
    assert.equal((await company()).name, 'Kuzey Kargo');

    await assert.rejects(renameCompanyCommand(db, auth, req('rename_poor', 'Mavi Yol')), code('INSUFFICIENT_FUNDS'));
    assert.equal((await company()).name, 'Kuzey Kargo'); assert.deepEqual(await ledger(), [-1000000], 'a refusal takes nothing');
  } finally {
    for (const ref of [db.doc(`v2Players/${uid}`), root]) await db.recursiveDelete(ref);
    if (seeded) await economyRef.delete();
    await db.terminate(); if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
