// COMMERCE_CONTRACT "Mağaza eki" on the real Firestore emulator with the real dev world: atomic truck + driver purchase,
// concurrency, refusals that change nothing, the next offer after a purchase, no offer after the 4th truck.
import test from 'node:test';
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { assertLocalEnvironment } from '../functions/lib/localEnvironment.js';
assertLocalEnvironment(process.env);
const { createLocalFirestore, initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand } = await import('../functions/lib/company.js');
const { initializeCompanyEconomyCommand, runEconomyCommand } = await import('../functions/lib/economy.js');
const { configHash } = await import('../functions/lib/economyModel.js');
const { provisionCompanyStarterFleetCommand } = await import('../functions/lib/fleet.js');
const { repinCompanyLogisticsCatalogCommand } = await import('../functions/lib/repinCatalog.js');
const { acquisitionCommand, readMyAcquisitionOffers } = await import('../functions/lib/commerce.js');
const { refreshMyAcquisitionOffersCommand, ACQUISITION_OFFER_TTL_MS } = await import('../functions/lib/acquisitionOffers.js');
const { readMyFleetState } = await import('../functions/lib/logisticsReads.js');
const { claimTeamGiftCommand } = await import('../functions/lib/teamGift.js');
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { canonicalJson } = await import('../functions/lib/commands.js');

const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
const code = c => e => e.details?.code === c;

test('shop: truck + driver purchase is one atomic payment; the publisher keeps one offer per slot', { timeout: 240000 }, async t => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore(), created = [], cleanup = [];
  try {
    const world = devWorldDocuments(), economy = world.find(d => d.path === 'v2WorldConfig/lc_dev_economy_v1').data;
    for (const { path, data } of world) {
      const ref = db.doc(path), current = (await ref.get()).data();
      if (current === undefined) { await ref.create(data); created.push(ref); }
      else assert.equal(canonicalJson(current, 65536), canonicalJson(data, 65536), path);
    }
    const uid = `shop_${randomUUID().replaceAll('-', '')}`, auth = { uid }, cid = companyIdForUid(uid), root = db.doc(`v2Companies/${cid}`);
    cleanup.push(root, db.doc(`v2Players/${uid}`));
    const clock = { now: Date.now() }, tick = () => clock.now;
    await initializeIdentity(db, auth, { protocolVersion: 1 });
    await createCompanyCommand(db, auth, req('company', { name: 'Shop Company' }));
    await initializeCompanyEconomyCommand(db, auth, req('economy'));
    let n = 0;
    const refresh = () => refreshMyAcquisitionOffersCommand(db, auth, req(`refresh_${n++}`), tick).then(r => r.result);
    await assert.rejects(refresh(), code('STARTER_FLEET_PENDING'));
    await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
    await repinCompanyLogisticsCatalogCommand(db, auth, req('repin'));

    const COLLECTIONS = ['state', 'assets', 'acquisitionOffers', 'claims', 'ledger', 'scoreLedger', 'dailyQuests'];
    const dump = async () => { const out = {}; for (const c of COLLECTIONS) for (const d of (await root.collection(c).get()).docs) out[d.ref.path] = [d.data(), d.updateTime.toMillis()]; return out; };
    const unchanged = async (action, expected) => { const before = await dump(); await assert.rejects(action(), expected); assert.deepEqual(await dump(), before); };
    const balance = async () => (await root.collection('state').doc('finance').get()).data().balance;
    const fleet = async kind => (await readMyFleetState(db, auth, { protocolVersion: 1 })).result.items.filter(a => a.kind === kind);
    const list = async () => (await readMyAcquisitionOffers(db, auth, { protocolVersion: 1 }, tick)).result.items;
    const open = async kind => (await list()).filter(o => o.status === 'available' && !o.expired && o.kind === kind);
    const buy = (key, offerId, kind = 'buyTruckWithDriver', database = db) => acquisitionCommand(database, auth, req(key, { offerId }), kind, tick).then(r => r.result);
    const grant = async (id, delta, xpDelta) => { await root.collection('entitlements').doc(id).create({ schemaVersion: 1, approval: 'synthetic_emulator_only', ownerUid: uid,
      companyId: cid, configVersion: economy.version, configHash: configHash(economy), currency: 'LGC', scale: 2, delta, xpDelta, reason: 'synthetic_reward' });
      await runEconomyCommand(db, auth, req(id), { kind: 'entitlement', id }); };

    await t.test('concurrent refreshes publish one offer per slot', async () => {
      const results = await Promise.all([refresh(), refresh(), refresh()]);
      assert.equal(results.reduce((sum, r) => sum + r.created, 0), 2);
      assert.equal((await list()).length, 2);
      assert.deepEqual(results[1].offers, results[0].offers); assert.deepEqual(results[2].offers, results[0].offers);
    });
    const [second] = await open('buyTruckWithDriver');
    await t.test('low level, then too little LGC: nothing changes', async () => {
      assert.deepEqual([second.price, second.requiredLevel, second.eligible, second.ineligibilityCode], ['8000000', 3, false, 'ACQUISITION_LEVEL_REQUIRED']);
      await unchanged(() => buy('low_level', second.offerId), code('ACQUISITION_LEVEL_REQUIRED'));
      await grant('level3', 1, economy.thresholds[2]);
      assert.equal((await open('buyTruckWithDriver'))[0].ineligibilityCode, 'INSUFFICIENT_FUNDS');
      await unchanged(() => buy('poor', second.offerId), code('INSUFFICIENT_FUNDS'));
      await unchanged(() => buy('wrong_kind', second.offerId, 'buyVehicle'));
    });
    await grant('rich', 40000000, 0);
    let next;
    await t.test('the second truck is a gift: the shop waits for it, then sells the third', async () => {
      clock.now += ACQUISITION_OFFER_TTL_MS;
      assert.deepEqual((await refresh()).offers.map(o => o.kind), ['hireDriver']);
      await claimTeamGiftCommand(db, auth, req('gift'));
      [next] = (await refresh()).offers;
      assert.equal(next.itemId, 'lc_dev_truck_driver_3');
    });
    await t.test('a failed transaction leaves no half purchase', async () => {
      const broken = new Proxy(db, { get(target, key) {
        if (key === 'runTransaction') return cb => target.runTransaction(async tx => { await cb(tx); throw Error('synthetic rollback'); });
        const value = target[key]; return typeof value === 'function' ? value.bind(target) : value; } });
      await unchanged(() => buy('rollback', next.offerId, 'buyTruckWithDriver', broken));
    });
    await t.test('two concurrent purchases: one truck, one driver, one payment, one ledger row', async () => {
      const before = await balance(), ledger = (await root.collection('ledger').get()).size;
      const results = await Promise.allSettled([buy('race_a', next.offerId), buy('race_b', next.offerId)]);
      const won = results.filter(r => r.status === 'fulfilled'), lost = results.filter(r => r.status === 'rejected');
      assert.equal(won.length, 1); assert.ok(code('OFFER_CONSUMED')(lost[0].reason) || code('RETRY_LATER')(lost[0].reason));
      const bought = won[0].value, trucks = await fleet('truck'), drivers = await fleet('driver');
      assert.equal(await balance(), before - 12000000); assert.equal(bought.balance, String(before - 12000000));
      assert.equal((await root.collection('ledger').get()).size, ledger + 1);
      assert.equal(trucks.length, 3); assert.equal(drivers.length, 3);
      const truck = trucks.find(a => a.assetId === bought.truckId), driver = drivers.find(a => a.assetId === bought.driverId);
      assert.equal(truck.plate, '06 LX 003'); assert.ok(truck.available && driver.available && driver.driverName.length > 0);
      assert.equal(bought.targetId, bought.truckId);
      // COMPANY_SCORE_CONTRACT §1.3: only the truck's share counts.
      const score = (await root.collection('state').doc('companyScore').get()).data();
      assert.equal(score.inputs.fleetValue, 11500000); assert.equal(bought.companyScore.total, score.total);
      // The same key replays, another key is refused; neither pays again.
      const key = results[0].status === 'fulfilled' ? 'race_a' : 'race_b';
      assert.deepEqual(await buy(key, next.offerId), bought);
      await unchanged(() => buy('later', next.offerId), code('OFFER_CONSUMED'));
    });
    await t.test('the next truck costs the next price; a stale offer cannot be used; none after the 4th truck', async () => {
      const [stale] = (await refresh()).offers;
      assert.equal(stale.itemId, 'lc_dev_truck_driver_4');
      clock.now += ACQUISITION_OFFER_TTL_MS;
      await unchanged(() => buy('expired', stale.offerId), code('OFFER_EXPIRED'));
      const fresh = await refresh(); assert.equal(fresh.created, 2); assert.notEqual(fresh.offers[0].offerId, stale.offerId);
      const [fourth, spare] = fresh.offers;
      // A truck gained another way: the 4th truck's offer no longer matches.
      const extra = root.collection('assets').doc('synthetic_truck'), model = (await root.collection('assets').doc('starter_truck').get()).data();
      await extra.set({ ...model, assetId: extra.id, plate: '06 LX 900' });
      await unchanged(() => buy('mismatch', fourth.offerId), code('ACQUISITION_INELIGIBLE')); await extra.delete();
      const rich = await balance(); await buy('fourth', fourth.offerId); assert.equal(await balance(), rich - 17000000);
      const last = await refresh(); assert.equal(last.created, 0); assert.deepEqual(last.offers.map(o => o.offerId), [spare.offerId]);
      assert.equal((await open('buyTruckWithDriver')).length, 0);
      assert.equal((await fleet('truck')).length, 4); assert.equal((await fleet('driver')).length, 4);
      const spareBefore = await balance(); await buy('spare', spare.offerId, 'hireDriver'); assert.equal(await balance(), spareBefore - 500000);
      assert.equal((await root.collection('state').doc('companyScore').get()).data().inputs.fleetValue, 11500000 + 16500000);
      assert.equal((await refresh()).created, 1);
    });
  } finally {
    for (const ref of cleanup) await db.recursiveDelete(ref);
    for (const ref of created.reverse()) await ref.delete();
    await db.terminate();
    if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
