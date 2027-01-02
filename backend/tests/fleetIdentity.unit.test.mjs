import test from 'node:test';
import assert from 'node:assert/strict';
const { Timestamp } = await import('firebase-admin/firestore');
const { DRIVER_GIVEN_NAMES, DRIVER_SURNAME_INITIALS, driverName, effectivePlate, formatPlate, legacyPlate, nextPlate, plateCountry, plateNumber, plateText, shownPlate } = await import('../functions/lib/fleetIdentity.js');
const { digest, validateAsset, validateCatalog } = await import('../functions/lib/logisticsModel.js');

// FLEET_CONTRACT "Plaka ve sürücü adı eki" (13 Dec 2026).
test('plate format: 06 LX NNN, 001-999, fictional letter group', () => {
  assert.equal(formatPlate(1), '06 LX 001');assert.equal(formatPlate(21), '06 LX 021');assert.equal(formatPlate(999), '06 LX 999');
  for (const n of [0, 1000, -1, 1.5]) assert.throws(() => formatPlate(n));
  assert.equal(plateNumber('06 LX 021'), 21);
  for (const bad of ['06 LX 000', '06 LX 1000', '06 LX 21', '06 lx 021', ' 06 LX 021', '34 LX 021', '06 LC 021', null, 21]) assert.equal(plateNumber(bad), null);
});
test('next plate is the smallest free number, deterministic, and refuses a full fleet', () => {
  assert.equal(nextPlate([]), '06 LX 001');
  assert.equal(nextPlate(['06 LX 001']), '06 LX 002');
  assert.equal(nextPlate(['06 LX 003', '06 LX 001', '06 LX 742']), '06 LX 002');
  assert.equal(nextPlate(['06 LX 001', '06 LX 002', 'junk']), '06 LX 003');
  assert.throws(() => nextPlate(Array.from({ length: 999 }, (_, i) => formatPlate(i + 1))));
});
test('legacy trucks derive a stable plate: starter 001, others 500-999', () => {
  assert.equal(legacyPlate('c1', 'starter_truck'), '06 LX 001');
  const seen = new Set();
  for (let i = 0; i < 200; i++) {
    const p = legacyPlate('c1', `t${i}`);assert.equal(p, legacyPlate('c1', `t${i}`));
    const n = plateNumber(p);assert.ok(n >= 500 && n <= 999);seen.add(p);
  }
  assert.ok(seen.size > 100);
  assert.equal(effectivePlate('c1', 'starter_truck', undefined), '06 LX 001');
  assert.equal(effectivePlate('c1', 'x', '06 LX 007'), '06 LX 007');
  assert.throws(() => effectivePlate('c1', 'x', 'bad'));
});
test('the player reads the plate under the headquarters province; the stored number stays', () => {
  assert.equal(shownPlate('06 LX 001', null), '06 LX 001', 'no headquarters yet');
  assert.equal(shownPlate('06 LX 001', 'tr-35-izmir'), '35 LX 001');
  assert.equal(shownPlate('06 LX 014', 'tr-01-adana'), '01 LX 014');
});

test('the plate in the game: two letters and two digits, which no real plate has; every stored number has its own', () => {
  assert.equal(plateText('06 LX 001', null), '06 LC 01');
  assert.equal(plateText('06 LX 001', 'tr-35-izmir'), '35 LC 01');
  assert.equal(plateText('06 LX 099', 'tr-35-izmir'), '35 LC 99');
  assert.equal(plateText('06 LX 100', 'tr-35-izmir'), '35 LD 01');
  const all = new Set();
  for (let n = 1; n <= 999; n++) all.add(plateText(formatPlate(n), 'tr-06-ankara'));
  assert.equal(all.size, 999);
  for (const plate of all) assert.match(plate, /^06 L[C-HJ-N] (0[1-9]|[1-9][0-9])$/);
  assert.throws(() => plateText('06 LX 000', null));
  assert.equal(plateCountry('tr-35-izmir'), 'TR'); assert.equal(plateCountry(null), 'TR'); assert.equal(plateCountry('de-10-berlin'), 'DE');
});
test('driver names are fictional given name + surname initial, deterministic per company and driver', () => {
  assert.equal(DRIVER_GIVEN_NAMES.length, 20);assert.equal(DRIVER_SURNAME_INITIALS.length, 15);
  const names = new Set();
  for (let i = 0; i < 300; i++) {
    const n = driverName('c1', `d${i}`);assert.equal(n, driverName('c1', `d${i}`));
    const [given, initial] = n.split(' ');
    assert.ok(DRIVER_GIVEN_NAMES.includes(given));assert.ok(DRIVER_SURNAME_INITIALS.includes(initial.slice(0, -1)));assert.equal(initial.at(-1), '.');
    names.add(n);
  }
  assert.ok(names.size > 100);
  assert.equal(driverName('c1', 'starter_driver'), driverName('c1', 'starter_driver'));
});
test('validateAsset: stored plate on trucks, derived plate and name, fail-closed on misplaced or bad plates', () => {
  const catalog = validateCatalog({ schemaVersion: 1, version: 'v1', approval: 'synthetic_emulator_only',
    assets: [{ id: 'tt', kind: 'truck' }, { id: 'dd', kind: 'driver' }, { id: 'rr', kind: 'trailer' }],
    starter: { packageVersion: 'p1', truck: 'tt', driver: 'dd' }, cities: [], warehouses: [] }, 'v1');
  const doc = (id, kind, catalogId, extra = {}) => ({ schemaVersion: 1, assetId: id, kind, companyId: 'c1', catalogId, catalogVersion: 'v1',
    catalogHash: digest(catalog), status: 'operational', assignmentId: null, acquiredAt: Timestamp.now(), ...extra });
  assert.equal(validateAsset(doc('starter_truck', 'truck', 'tt', { plate: '06 LX 001' }), 'starter_truck', 'c1', catalog).plate, '06 LX 001');
  assert.equal(validateAsset(doc('starter_truck', 'truck', 'tt'), 'starter_truck', 'c1', catalog).plate, '06 LX 001');
  assert.equal(validateAsset(doc('b', 'truck', 'tt', { plate: '06 LX 004' }), 'b', 'c1', catalog).plate, '06 LX 004');
  assert.equal(validateAsset(doc('old', 'truck', 'tt'), 'old', 'c1', catalog).plate, legacyPlate('c1', 'old'));
  const driver = validateAsset(doc('starter_driver', 'driver', 'dd'), 'starter_driver', 'c1', catalog);
  assert.equal(driver.driverName, driverName('c1', 'starter_driver'));assert.equal(Object.hasOwn(driver, 'plate'), false);
  const trailer = validateAsset(doc('r', 'trailer', 'rr'), 'r', 'c1', catalog);
  assert.equal(Object.hasOwn(trailer, 'plate'), false);assert.equal(Object.hasOwn(trailer, 'driverName'), false);
  for (const bad of ['06 LX 000', '06 LX 1000', '', null, 5, 'VK-21']) assert.throws(() => validateAsset(doc('b', 'truck', 'tt', { plate: bad }), 'b', 'c1', catalog));
  assert.throws(() => validateAsset(doc('d', 'driver', 'dd', { plate: '06 LX 002' }), 'd', 'c1', catalog));
  assert.throws(() => validateAsset(doc('r', 'trailer', 'rr', { plate: '06 LX 002' }), 'r', 'c1', catalog));
  assert.throws(() => validateAsset(doc('d', 'driver', 'dd', { driverName: 'Murat K.' }), 'd', 'c1', catalog));
});

test('ownDrivers: a truck belongs to the driver that came with it, one bought alone to nobody (FLEET_CONTRACT "Tırın kendi şoförü")', async () => {
  const { ownDrivers } = await import('../functions/lib/fleet.js');
  const { Timestamp } = await import('firebase-admin/firestore');
  const asset = (assetId, kind, seconds, nanos = 0) => ({ assetId, kind, acquiredAt: new Timestamp(seconds, nanos) });
  const own = ownDrivers([asset('starter_truck', 'truck', 10), asset('starter_driver', 'driver', 10), asset('gift_truck', 'truck', 20, 5), asset('gift_driver', 'driver', 20, 5),
    asset('lone_truck', 'truck', 30), asset('lone_driver', 'driver', 20, 6), asset('trailer', 'trailer', 30)]);
  assert.deepEqual([...own], [['starter_truck', 'starter_driver'], ['gift_truck', 'gift_driver']]);
  // Two trucks in one moment: nobody knows whose the driver is.
  assert.equal(ownDrivers([asset('a', 'truck', 1), asset('b', 'truck', 1), asset('c', 'driver', 1)]).size, 0);
  assert.equal(ownDrivers([{ assetId: 'a', kind: 'truck', acquiredAt: undefined }]).size, 0);
});
