// COMPANY_CONTRACT "Şirket adı kuralları" (22 Aralık, owner decision 1): createCompany name rules and their reason codes, the pure
// validator, then the REAL createCompany on the in-memory Firestore: rejections write nothing, acceptance stores the normalized
// name, and an existing company keeps a name the new rules would refuse (validation on create only).
import test from 'node:test';
import assert from 'node:assert/strict';
import { Timestamp } from 'firebase-admin/firestore';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { FakeFirestore } from './fakeFirestore.mjs';

Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
const { initializeIdentity } = await import('../functions/lib/identity.js');
const {
  companyIdForUid, createCompanyCommand, readMyCompanyState, validateNewCompanyName, validateCompanyPayload, foldNameWord,
  BLOCKED_NAME_WORDS, COMPANY_NAME_MIN, COMPANY_NAME_MAX,
} = await import('../functions/lib/company.js');

const rejects = (value, code) => assert.throws(() => validateNewCompanyName(value), e => {
  assert.equal(e.details?.code, code, `${JSON.stringify(value)}: ${e.details?.code} !== ${code}`);
  assert.equal(e.code, 'invalid-argument', 'every name rejection is invalid-argument');
  assert.deepEqual(e.details, { code, messageKey: `errors.${code.toLowerCase()}` }, 'only code + messageKey');
  return true;
});

test('accepted: 3–20 code points of letters, digits and spaces; NFC, inner spaces collapse, trimmed; case kept', () => {
  assert.equal(COMPANY_NAME_MIN, 3); assert.equal(COMPANY_NAME_MAX, 20);
  const ok = {
    'Yıldız Lojistik': 'Yıldız Lojistik', '  Yıldız   Lojistik  ': 'Yıldız Lojistik', 'İstanbul  Nakliyat': 'İstanbul Nakliyat',
    'Müller Transporte': 'Müller Transporte', 'Straße 7': 'Straße 7', 'ÇĞIİÖŞÜ çğıiöşü': 'ÇĞIİÖŞÜ çğıiöşü', 'ABC': 'ABC',
    '1907': '1907', ['a'.repeat(20)]: 'a'.repeat(20), ' ab c ': 'ab c',
    // Scunthorpe: blocked words only as whole words; everyday words that fold near a blocked one stay allowed.
    'Scunthorpe Freight': 'Scunthorpe Freight', 'Sikke Lojistik': 'Sikke Lojistik', 'Classic Cargo': 'Classic Cargo',
    'Sık Sefer': 'Sık Sefer', 'Got Cargo': 'Got Cargo', 'Dick Transporte': 'Dick Transporte', 'Pic Nakliye': 'Pic Nakliye',
    'Hitlerova': 'Hitlerova', 'Shitake Kargo': 'Shitake Kargo', 'As Lojistik': 'As Lojistik', 'Analiz Kargo': 'Analiz Kargo',
  };
  for (const [input, stored] of Object.entries(ok)) assert.equal(validateNewCompanyName(input), stored, input);
  assert.deepEqual(validateCompanyPayload({ name: '  Yıldız  Lojistik ' }), { name: 'Yıldız Lojistik' });
});

test('rejected with the contract reason code, first failing step wins', () => {
  for (const value of [undefined, null, 123, ['Yıldız'], { name: 'x' }]) rejects(value, 'INVALID_ARGUMENT');
  rejects('a'.repeat(513), 'COMPANY_NAME_TOO_LONG');
  rejects('ü'.repeat(257), 'COMPANY_NAME_TOO_LONG'); // 514 bytes
  rejects('a'.repeat(21), 'COMPANY_NAME_TOO_LONG');
  rejects('Çok Uzun Lojistik Şirketi', 'COMPANY_NAME_TOO_LONG');
  for (const value of ['', ' ', '   ', 'a', 'ab', ' a b'.slice(0, 2), ' ab ']) rejects(value, 'COMPANY_NAME_TOO_SHORT');
  for (const value of ['A&B Lojistik', 'Yıldız-Lojistik', "O'Neil", 'Kargo.', 'Lojistik 🚚', 'A\tB Kargo', 'A\nB Kargo', 'A​B Kargo',
    'A‮B Kargo', 'A͏B Kargo', 'Ab́c', '½ Kargo', 'Kargo²', '\ud800Kargo', '<b>Kargo</b>', 'A_B Kargo']) {
    rejects(value, 'COMPANY_NAME_INVALID_CHARACTERS');
  }
  // Characters are checked before length: one bad character in a long name reports the character.
  rejects('Çok Uzun Lojistik Şirketi!', 'COMPANY_NAME_INVALID_CHARACTERS');
  rejects('!!', 'COMPANY_NAME_INVALID_CHARACTERS');
});

test('blocked whole words (tr/en/de): case, Turkish İ/I, ß and simple leet digits fold; never inside a longer word', () => {
  for (const value of ['Fuck Lojistik', 'FUCK Kargo', 'Kargo fuck', 'F4CK Kargo'.replace('4', 'u'), 'Sh1t Kargo', '5h1t Kargo',
    'Orospu Kargo', 'OROSPU Kargo', 'Amk Lojistik', '4MK Lojistik', 'SİK Kargo', 'SIK Kargo', 'Piç Kargo', 'PİÇ Kargo', 'Göt Nakliye',
    'Amcık Kargo', 'AMCIK Kargo', 'Scheiße Transporte', 'Scheisse Transporte', 'SCHEISSE GmbH', 'Arschloch Kargo', 'Nazi Kargo',
    'Hitler Kargo', 'Hurens0hn Kargo', 'Ibne Kargo', 'İbne Kargo']) {
    rejects(value, 'COMPANY_NAME_BLOCKED');
  }
  // The list is small, folded and unique; every entry would be caught as a whole word of a valid name.
  assert.ok(BLOCKED_NAME_WORDS.size >= 30 && BLOCKED_NAME_WORDS.size <= 80, String(BLOCKED_NAME_WORDS.size));
  for (const word of BLOCKED_NAME_WORDS) {
    assert.equal(foldNameWord(word), word, `${word} is stored folded`);
    if ([...word].length <= 15) rejects(`${word} Kargo`, 'COMPANY_NAME_BLOCKED');
  }
  // Leet only maps the simple digits; other digits stay digits.
  assert.equal(foldNameWord('5H1T'), 'shit'); assert.equal(foldNameWord('1907'), 'i9ot'); assert.equal(foldNameWord('Iİı'), 'iiı');
});

// ---- The real command ------------------------------------------------------------------------------------------------------------
const req = (key, name) => ({ protocolVersion: 1, idempotencyKey: key, payload: { name } });
async function player(uid) {
  const db = new FakeFirestore(() => 1_800_000_000_000), auth = { uid };
  await initializeIdentity(db, auth, { protocolVersion: 1 });
  return { db, auth, co: companyIdForUid(uid) };
}

test('createCompany: every rejection writes nothing (no company, no receipt, no mapping); a corrected name then succeeds', async () => {
  const { db, auth, co } = await player('synthetic-company-name');
  const before = new Map(db.docs);
  const cases = [['ab', 'COMPANY_NAME_TOO_SHORT'], ['a'.repeat(21), 'COMPANY_NAME_TOO_LONG'], ['A&B Kargo', 'COMPANY_NAME_INVALID_CHARACTERS'],
    ['Orospu Kargo', 'COMPANY_NAME_BLOCKED'], [42, 'INVALID_ARGUMENT']];
  for (const [i, [name, code]] of cases.entries()) {
    await assert.rejects(createCompanyCommand(db, auth, req(`bad_${i}`, name)), e => e.details?.code === code && e.code === 'invalid-argument');
  }
  assert.deepEqual(new Map(db.docs), before, 'nothing written');
  // Same key as a rejected request, corrected name: accepted (the rejection left no receipt).
  const out = (await createCompanyCommand(db, auth, req('bad_0', '  Yıldız   Lojistik '))).result;
  assert.equal(out.name, 'Yıldız Lojistik');
  assert.equal(db.get(`v2Companies/${co}`).name, 'Yıldız Lojistik');
  assert.deepEqual((await createCompanyCommand(db, auth, req('bad_0', 'Yıldız Lojistik'))).result, out, 'normalized-equal replays');
  assert.equal((await readMyCompanyState(db, auth, { protocolVersion: 1 })).result.name, 'Yıldız Lojistik');
});

test('an existing company keeps a name the new rules refuse (validation on create only)', async () => {
  const { db, auth, co } = await player('synthetic-company-legacy-name');
  const legacy = 'A&B Lojistik ve Nakliyat Holding A.Ş.'; // 37 code points, punctuation: valid under the stored-name rule
  db.seed(`v2Companies/${co}`, { schemaVersion: 1, ownerUid: auth.uid, name: legacy, bootstrapStatus: 'foundation_pending_economy',
    createdAt: Timestamp.fromMillis(1_800_000_000_000) });
  db.seed(`v2Players/${auth.uid}`, { ...db.get(`v2Players/${auth.uid}`), companyId: co });
  assert.equal((await readMyCompanyState(db, auth, { protocolVersion: 1 })).result.name, legacy);
  await assert.rejects(createCompanyCommand(db, auth, req('again', 'Yıldız Lojistik')), e => e.details?.code === 'COMPANY_EXISTS');
  assert.equal(db.get(`v2Companies/${co}`).name, legacy);
});

test('renameCompany (2 Jan 2027): once free, then 10,000 LGC; the same name, a bad name and too little money change nothing', async () => {
  const { initializeCompanyEconomyCommand } = await import('../functions/lib/economy.js');
  const { renameCompanyCommand, COMPANY_RENAME_V1 } = await import('../functions/lib/companyName.js');
  const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
  const { db, auth, co: cid } = await player('rename_1');
  for (const { path, data } of devWorldDocuments()) db.seed(path, data);
  const ask = (key, name) => renameCompanyCommand(db, auth, { protocolVersion: 1, idempotencyKey: key, payload: { name } });
  const fails = (promise, code) => assert.rejects(promise, e => e.details?.code === code);
  const state = async () => (await readMyCompanyState(db, auth, { protocolVersion: 1 })).result;
  const ledger = () => [...db.docs.entries()].filter(([path]) => path.startsWith(`v2Companies/${cid}/ledger/`)).map(([, row]) => row);
  await fails(ask('no_company', 'Kuzey Kargo'), 'FAILED_PRECONDITION');
  await createCompanyCommand(db, auth, req('create', 'Yıldız Lojistik'));
  await fails(ask('no_economy', 'Kuzey Kargo'), 'FAILED_PRECONDITION');
  assert.equal('nameChange' in await state(), false);
  await initializeCompanyEconomyCommand(db, auth, { protocolVersion: 1, idempotencyKey: 'economy', payload: {} });
  const finance = `v2Companies/${cid}/state/finance`, start = db.get(finance).balance, rows = ledger().length;
  assert.deepEqual((await state()).nameChange, { price: '0', laterPrice: '1000000', currency: 'LGC', scale: 2 });

  await fails(ask('same', ' Yıldız  Lojistik '), 'COMPANY_NAME_UNCHANGED');
  await fails(ask('short', 'ab'), 'COMPANY_NAME_TOO_SHORT');
  assert.deepEqual((await state()).nameChange.price, '0', 'a refusal does not use up the free change');

  const first = await ask('first', '  Kuzey   Yıldızı ');
  assert.deepEqual(first.result, { companyId: cid, name: 'Kuzey Yıldızı', price: '0', balance: String(start), currency: 'LGC', scale: 2, nextPrice: '1000000' });
  assert.equal((await state()).name, 'Kuzey Yıldızı'); assert.equal(ledger().length, rows, 'nothing was paid');
  assert.deepEqual((await ask('first', 'Kuzey Yıldızı')).result, first.result, 'the same request again is the same answer');
  assert.deepEqual((await state()).nameChange, { price: '1000000', laterPrice: '1000000', currency: 'LGC', scale: 2 });

  const poor = COMPANY_RENAME_V1.priceMinor - 1;
  db.docs.get(finance).balance = poor;
  await fails(ask('poor', 'Anka Nakliyat'), 'INSUFFICIENT_FUNDS');
  assert.equal((await state()).name, 'Kuzey Yıldızı');
  db.docs.get(finance).balance = COMPANY_RENAME_V1.priceMinor * 2 + 5;
  for (const [n, name] of [[2, 'Anka Nakliyat'], [3, 'Kuzey Yıldızı']]) {
    const paid = (await ask(`paid_${n}`, name)).result, row = ledger().find(r => r.source === `company_rename_${n}`);
    assert.equal(paid.price, '1000000'); assert.equal(paid.name, name); assert.equal(paid.operationId, row.operationId);
    assert.deepEqual([row.reason, row.delta, String(row.balanceAfter)], ['company_rename', -1000000, paid.balance]);
  }
  assert.equal(db.get(finance).balance, 5);
  assert.equal(db.get(`v2Companies/${cid}/state/name`).changes, 3);
});
