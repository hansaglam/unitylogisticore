// Helpers for the real stores' tests: certificates built and signed here (node:crypto reads certificates but cannot make
// them), signed transactions, and a pretend network. No openssl, no download, no key outside this process.
import assert from 'node:assert/strict';
import { generateKeyPairSync, sign, X509Certificate } from 'node:crypto';

export const APP = 'com.ethemsincar.logisticore';
export const T0 = 1_800_000_000_000, DAY = 86400000;
export const LEAF_OID = '1.2.840.113635.100.6.11.1', INTERMEDIATE_OID = '1.2.840.113635.100.6.2.1';

// ---- DER, only as much as a certificate needs ----
const der = (tag, ...parts) => {
  const body = Buffer.concat(parts), n = body.length;
  return Buffer.concat([Buffer.from(n < 128 ? [tag, n] : n < 256 ? [tag, 0x81, n] : [tag, 0x82, n >> 8, n & 255]), body]);
};
const seq = (...parts) => der(0x30, ...parts), TRUE = Buffer.from([1, 1, 255]);
export const oid = text => {
  const [a, b, ...rest] = text.split('.').map(Number), bytes = [a * 40 + b];
  for (const value of rest) { const part = [value & 127]; for (let v = value >>> 7; v; v >>>= 7) part.unshift((v & 127) | 128); bytes.push(...part); }
  return der(6, Buffer.from(bytes));
};
const name = text => seq(der(0x31, seq(oid('2.5.4.3'), der(0x0c, Buffer.from(text, 'utf8')))));
const time = ms => der(0x18, Buffer.from(new Date(ms).toISOString().replace(/[-:T]|\.\d{3}/g, '')));
export const extension = (id, value, critical = false) => seq(oid(id), ...(critical ? [TRUE] : []), der(4, value));
const ECDSA_SHA256 = seq(oid('1.2.840.10045.4.3.2'));

export const newKeys = (namedCurve = 'prime256v1') => generateKeyPairSync('ec', { namedCurve });
/** One certificate. `issuer`: { name, keys } of the one that signs it; without it the certificate signs itself. */
export function certificate({ subject, keys = newKeys(), issuer, from = T0 - 400 * DAY, to = T0 + 400 * DAY, ca = false, marks = [], extra = [] }) {
  const signer = issuer ?? { name: subject, keys };
  const body = seq(der(0xa0, der(2, Buffer.from([2]))), der(2, Buffer.from([1])), ECDSA_SHA256, name(signer.name), seq(time(from), time(to)), name(subject),
    keys.publicKey.export({ type: 'spki', format: 'der' }),
    der(0xa3, seq(extension('2.5.29.19', ca ? seq(TRUE) : seq(), true), ...marks.map(m => extension(m, der(5))), ...extra)));
  const raw = seq(body, ECDSA_SHA256, der(3, Buffer.from([0]), sign('sha256', body, signer.keys.privateKey)));
  return { name: subject, keys, raw, x5c: raw.toString('base64'), fingerprint: new X509Certificate(raw).fingerprint256 };
}
/** Root, intermediate and leaf the way Apple's are made. Each part can be changed. */
export function appleLikeChain({ root = {}, intermediate = {}, leaf = {} } = {}) {
  const top = certificate({ subject: 'Test Root', ca: true, ...root });
  const middle = certificate({ subject: 'Test Intermediate', issuer: top, ca: true, marks: [INTERMEDIATE_OID], ...intermediate });
  const end = certificate({ subject: 'Test Leaf', issuer: middle, marks: [LEAF_OID], ...leaf });
  return { root: top, intermediate: middle, leaf: end, x5c: [end.x5c, middle.x5c, top.x5c], rootSha256: top.fingerprint };
}

const b64 = value => Buffer.from(typeof value === 'string' ? value : JSON.stringify(value)).toString('base64url');
/** A signed JWS; `header` replaces parts of the header, `keys` signs in place of the leaf. */
export function jws(payload, chain, { header = {}, keys = chain.leaf.keys, dsaEncoding = 'ieee-p1363' } = {}) {
  const text = `${b64({ alg: 'ES256', x5c: chain.x5c, ...header })}.${b64(payload)}`;
  return `${text}.${sign('sha256', Buffer.from(text), { key: keys.privateKey, dsaEncoding }).toString('base64url')}`;
}
export const decode = part => JSON.parse(Buffer.from(part, 'base64url').toString('utf8'));

/** A pretend network: `answer(url, options)` gives { status, json } or { status, text }, throws, or stays silent ('silent'). */
export function network(answer) {
  const asked = [];
  const fetch = async (url, options) => {
    asked.push({ url: String(url), headers: { ...options.headers }, redirect: options.redirect });
    assert.ok(options.signal instanceof AbortSignal, 'every request has a time limit');
    const reply = await answer(String(url), options);
    if (reply !== 'silent') return new Response(reply.text ?? JSON.stringify(reply.json), { status: reply.status ?? 200 });
    return new Promise((_, reject) => {
      const alive = setTimeout(() => {}, 60000); // the time limit itself does not keep the process alive
      options.signal.addEventListener('abort', () => { clearTimeout(alive); reject(options.signal.reason); });
    });
  };
  return { fetch, asked };
}

/** Runs `work`, returns its error, and proves that neither the error nor the log holds one of the secrets. */
export async function refused(work, code, secrets = []) {
  const written = [], real = [process.stdout.write, process.stderr.write];
  const listen = original => function (chunk, ...rest) { written.push(String(chunk)); return original.call(this, chunk, ...rest); };
  process.stdout.write = listen(real[0]); process.stderr.write = listen(real[1]);
  let error;
  try { await work(); } catch (e) { error = e; } finally { [process.stdout.write, process.stderr.write] = real; }
  assert.ok(error, `expected ${code}`);
  assert.equal(error.details?.code, code, error.stack);
  assert.equal(error.cause, undefined);
  const told = [error.message, error.stack, JSON.stringify(error), ...written].join('\n');
  for (const secret of secrets) assert.ok(secret && !told.includes(secret), `leaked: ${secret.slice(0, 12)}`);
  return { error, log: written.join('') };
}

/** Apple's real certificates: public, printed in Apple's own tests (github.com/apple/app-store-server-library-node,
 * tests/unit-tests/jws_verification.test.ts, Copyright (c) 2023 Apple Inc., MIT). Leaf, intermediate (WWDR G6), root (G3). */
export const REAL_APPLE_CHAIN = [
  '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',
];
