// Minimal in-memory Firestore for unit-testing command flows without Java or the emulator.
// Supports document refs and one query shape: a collection ordered by document id with limit/startAfter
// (getMyDeliveries paging), optionally filtered by field equality. Transactions enforce "all reads before the first write",
// buffer writes, and resolve FieldValue.serverTimestamp() at commit. Not a production substitute.
import { FieldPath, FieldValue, Timestamp } from 'firebase-admin/firestore';

const SERVER_TS = FieldValue.serverTimestamp(), PLUS_ONE = FieldValue.increment(1);
/** set(..., {merge: true}): maps merge key by key, increment(1) adds to what is there. */
function merged(current, value, now) {
  if (value instanceof FieldValue && value.isEqual(PLUS_ONE)) return (typeof current === 'number' ? current : 0) + 1;
  if (value === null || typeof value !== 'object' || Array.isArray(value) || value instanceof FieldValue || value instanceof Timestamp) return clone(value, now);
  const base = current !== null && typeof current === 'object' && !Array.isArray(current) ? { ...current } : {};
  for (const [k, v] of Object.entries(value)) base[k] = merged(base[k], v, now);
  return base;
}
function clone(value, now) {
  if (value instanceof FieldValue) {
    if (value.isEqual(SERVER_TS)) return Timestamp.fromMillis(now());
    throw Error('unsupported FieldValue in fake');
  }
  if (value instanceof Timestamp || value === null || typeof value !== 'object') return value;
  if (Array.isArray(value)) {
    // The real Firestore refuses the whole write.
    if (value.some(Array.isArray)) throw Error('Nested arrays are not allowed');
    return value.map(v => clone(v, now));
  }
  return Object.fromEntries(Object.entries(value).map(([k, v]) => [k, clone(v, now)]));
}

class DocRef {
  constructor(db, path) { this.db = db; this.path = path; this.id = path.split('/').at(-1); }
  collection(name) { return new CollRef(this.db, `${this.path}/${name}`); }
  get firestore() { return this.db; }
  async get() { return this.db.snapshot(this.path); }
  async create(data) { await this.db.runTransaction(async tx => tx.create(this, data)); }
  async update(data) { await this.db.runTransaction(async tx => tx.update(this, data)); }
}
class CollRef {
  constructor(db, path) { this.db = db; this.path = path; }
  doc(id) { return new DocRef(this.db, `${this.path}/${id}`); }
  orderBy(field) {
    if (!(field instanceof FieldPath) || !field.isEqual(FieldPath.documentId())) throw Error('fake orders by document id only');
    return new Query(this.db, this.path);
  }
  where(field, op, value) { return new Query(this.db, this.path).where(field, op, value); }
  limit(n) { return new Query(this.db, this.path).limit(n); }
}
class Query {
  constructor(db, path, max = Infinity, after = null, filters = []) { this.db = db; this.path = path; this.max = max; this.after = after; this.filters = filters; }
  where(field, op, value) {
    if (typeof field !== 'string' || op !== '==') throw Error('fake filters by field equality only');
    return new Query(this.db, this.path, this.max, this.after, [...this.filters, [field, value]]);
  }
  limit(n) { return new Query(this.db, this.path, n, this.after, this.filters); }
  startAfter(id) { return new Query(this.db, this.path, this.max, id, this.filters); }
  async get() { return this.run(); }
  run() {
    const prefix = `${this.path}/`;
    const ids = [...this.db.docs.keys()].filter(k => k.startsWith(prefix) && !k.slice(prefix.length).includes('/'))
      .map(k => k.slice(prefix.length)).sort().filter(id => this.after === null || id > this.after)
      .filter(id => this.filters.every(([field, value]) => this.db.docs.get(`${prefix}${id}`)[field] === value)).slice(0, this.max);
    const docs = ids.map(id => this.db.snapshot(`${prefix}${id}`));
    return { docs, size: docs.length, empty: docs.length === 0 };
  }
}

export class FakeFirestore {
  constructor(now = () => Date.now()) { this.docs = new Map(); this.now = now; this.commits = 0; }
  collection(name) { return new CollRef(this, name); }
  snapshot(path) {
    const data = this.docs.get(path);
    return { exists: data !== undefined, id: path.split('/').at(-1), data: () => (data === undefined ? undefined : clone(data, this.now)) };
  }
  seed(path, data) { this.docs.set(path, clone(data, this.now)); }
  get(path) { const d = this.docs.get(path); return d === undefined ? undefined : clone(d, this.now); }
  async runTransaction(fn, options = {}) {
    const writes = [];
    let wrote = false;
    const read = ref => {
      if (wrote) throw Error('read after write in transaction');
      if (ref instanceof Query) return ref.run();
      if (!(ref instanceof DocRef)) throw Error('fake supports document reads and document-id queries only');
      return this.snapshot(ref.path);
    };
    const write = (kind, ref, data, merge = false) => {
      if (options.readOnly) throw Error('write in read-only transaction');
      wrote = true; writes.push({ kind, path: ref.path, data, merge });
    };
    const tx = {
      get: async ref => read(ref),
      getAll: async (...refs) => refs.map(read),
      create: (ref, data) => write('create', ref, data),
      update: (ref, data) => write('update', ref, data),
      set: (ref, data, opts) => write('set', ref, data, opts?.merge === true),
      delete: ref => write('delete', ref),
    };
    const result = await fn(tx);
    const next = new Map(this.docs);
    for (const w of writes) {
      const current = next.get(w.path);
      if (w.kind === 'create' && current !== undefined) throw Object.assign(Error('already exists'), { code: 6 });
      if (w.kind === 'update' && current === undefined) throw Object.assign(Error('not found'), { code: 5 });
      if (w.kind === 'delete') next.delete(w.path);
      else if (w.merge) next.set(w.path, merged(current, w.data, this.now));
      else next.set(w.path, clone(w.kind === 'update' ? { ...current, ...w.data } : w.data, this.now));
    }
    this.docs = next;
    if (writes.length) this.commits++;
    return result;
  }
}
