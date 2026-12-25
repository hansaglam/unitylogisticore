// İ6b (owner APPROVED 12 Dec 2026) against the real Firestore emulator: a v4 contract accepted before the switch is delivered and
// paid with its own pinned pay and XP while the dev generator issues new pools (lc_dev_contract_v9 since İ10, the v5 pay and XP); the commerce catalog
// lc_dev_commerce_v1 prices the 2nd truck + driver at 80,000 LGC (COMMERCE_CONTRACT "İ6b eki"), the purchase debits exactly that
// and is refused below level 3.
import test from 'node:test';
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { Timestamp } from 'firebase-admin/firestore';
import { assertLocalEnvironment } from '../functions/lib/localEnvironment.js';
assertLocalEnvironment(process.env);
const { createLocalFirestore, initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand } = await import('../functions/lib/company.js');
const { initializeCompanyEconomyCommand, runEconomyCommand } = await import('../functions/lib/economy.js');
const { configHash } = await import('../functions/lib/economyModel.js');
const { provisionCompanyStarterFleetCommand, STARTER_TRUCK, STARTER_DRIVER } = await import('../functions/lib/fleet.js');
const { repinCompanyLogisticsCatalogCommand } = await import('../functions/lib/repinCatalog.js');
const F = await import('../functions/lib/facility.js');
const { generateCompanyContractOffersCommand, DEV_CONTRACT_V4_POOL } = await import('../functions/lib/devContract.js');
const { generateContractOffers, acceptContractCommand } = await import('../functions/lib/contracts.js');
const { startDeliveryCommand, claimDeliveryRewardCommand, readMyDeliveries } = await import('../functions/lib/deliveries.js');
const { acquisitionCommand, readMyAcquisitionOffers } = await import('../functions/lib/commerce.js');
const { acquisitionId, acquisitionSource } = await import('../functions/lib/commerceModel.js');
const { digest } = await import('../functions/lib/logisticsModel.js');
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { canonicalJson } = await import('../functions/lib/commands.js');

const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
const code = c => e => e.details?.code === c;
const EPOCH = DEV_CONTRACT_V4_POOL.epochDurationMs;

test('İ6b on the emulator: v4 contract paid as pinned beside v5 pools; 2nd truck + driver cost 80,000 LGC from lc_dev_commerce_v1', { timeout: 300000 }, async () => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore(), created = [], cleanup = [];
  try {
    const world = devWorldDocuments();
    for (const { path, data } of world) {
      const ref = db.doc(path), current = (await ref.get()).data();
      if (current === undefined) { await ref.create(data); created.push(ref); }
      else assert.equal(canonicalJson(current, 65536), canonicalJson(data, 65536), path);
    }
    const byPath = Object.fromEntries(world.map(d => [d.path, d.data]));
    const uid = `i6b_${randomUUID().replaceAll('-', '')}`, auth = { uid }, cid = companyIdForUid(uid), root = db.doc(`v2Companies/${cid}`);
    cleanup.push(root, db.doc(`v2Players/${uid}`));
    const clock = { now: Math.floor(Date.now() / EPOCH) * EPOCH + 60000 }, tick = () => clock.now;
    await initializeIdentity(db, auth, { protocolVersion: 1 });
    await createCompanyCommand(db, auth, req('company', { name: 'Economy B Company' }));
    await initializeCompanyEconomyCommand(db, auth, req('economy'));
    await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
    await repinCompanyLogisticsCatalogCommand(db, auth, req('repin'));
    await F.provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);
    const finance = () => root.collection('state').doc('finance').get().then(d => Number(d.data().balance));
    const xp = () => root.collection('state').doc('progression').get().then(d => Number(d.data().xp));

    // A v4 pool (what an emulator seeded before İ6b holds): accept the near-Ankara job.
    const assets = [{ assetId: STARTER_DRIVER, kind: 'driver' }, { assetId: STARTER_TRUCK, kind: 'truck' }];
    const v4 = (await generateContractOffers(db, auth, req('v4_offers'), { configVersion: 'lc_dev_contract_v4', epoch: Math.floor(clock.now / EPOCH), assets }, tick)).result;
    const old = (await root.collection('contracts').doc(v4.contractIds[0]).get()).data();
    assert.equal(old.terms.configVersion, 'lc_dev_contract_v4'); assert.equal(old.terms.templateId, 'lc_tr_job_near_ankara_v4');
    await acceptContractCommand(db, auth, req('v4_accept', { contractId: old.contractId }), tick);

    // Next epoch: the dev generator issues v9 (İ10: v8 under road_events_v3; FB12: the approved v5 pay and XP under route_choice_v3, single-route jobs allowed, varied cargo).
    clock.now = (Math.floor(clock.now / EPOCH) + 1) * EPOCH + 1000;
    const v5 = (await generateCompanyContractOffersCommand(db, auth, req('v5_offers'), tick)).result;
    const fresh = await Promise.all(v5.contractIds.map(async id => (await root.collection('contracts').doc(id).get()).data()));
    assert.deepEqual(fresh.map(c => c.terms.templateId), byPath['v2ContractCatalog/lc_dev_contract_v11'].templates.slice(0, 5).map(t => t.id), 'one truck: the base slots');
    for (const c of fresh) {
      const t = byPath['v2ContractCatalog/lc_dev_contract_v11'].templates[c.slot];
      assert.equal(c.terms.configVersion, 'lc_dev_contract_v11');
      assert.equal(c.terms.routing.xp, t.xpBase + Math.floor(c.terms.route.distance * t.xpPer100Km / 100));
      assert.ok(c.terms.route.distance >= t.minKm && c.terms.route.distance <= t.maxKm);
    }

    // The v4 contract is still delivered and paid with its pinned net, bonus and XP.
    const before = await finance(), xpBefore = await xp();
    const started = (await startDeliveryCommand(db, auth, req('v4_start', { contractId: old.contractId, truckId: STARTER_TRUCK, driverId: STARTER_DRIVER }), tick)).result;
    for (;;) {
      const d = (await readMyDeliveries(db, auth, { protocolVersion: 1 }, tick)).result.items.find(x => x.deliveryId === started.deliveryId);
      if (d.arrivalReady) break;
      clock.now = Math.max(clock.now + 1, Date.parse(d.expectedArrivalAt));
    }
    const claimed = (await claimDeliveryRewardCommand(db, auth, req('v4_claim', { deliveryId: started.deliveryId }), tick)).result;
    const paid = old.terms.settlement.netReward + old.terms.warehouse.bonus;
    assert.equal(claimed.settlement.netReward, String(paid)); assert.equal(Number(claimed.balance), before + paid);
    assert.equal(await xp(), xpBefore + old.terms.routing.xp);
    assert.equal(old.terms.routing.xp, 12 + Math.floor(old.terms.route.distance * 3 / 100)); // v4 XP, not v5

    // Commerce: the seeded catalog's 2nd truck and the driver, offered by test setup (no publisher exists yet).
    const commerce = byPath['v2CommerceCatalog/lc_dev_commerce_v1'], economy = byPath['v2WorldConfig/lc_dev_economy_v1'];
    const offer = async (offerId, itemId) => {
      const item = commerce.items.find(i => i.id === itemId);
      await root.collection('acquisitionOffers').doc(offerId).set({ schemaVersion: 1, offerId, companyId: cid, catalogVersion: 'lc_dev_commerce_v1',
        catalogHash: digest(commerce), itemId, kind: item.kind, price: item.price, currency: 'LGC', scale: 2, requiredLevel: item.requiredLevel,
        expectedLevel: 0, targetId: acquisitionId(cid, offerId), sourceId: acquisitionSource(cid, offerId),
        createdAt: Timestamp.fromMillis(clock.now - 1000), expiresAt: Timestamp.fromMillis(clock.now + 3600000), status: 'available' });
    };
    await offer('i6b_truck_2', 'lc_dev_truck_2'); await offer('i6b_driver', 'lc_dev_driver');
    const listed = (await readMyAcquisitionOffers(db, auth, { protocolVersion: 1 }, tick)).result.items;
    assert.deepEqual(listed.map(o => [o.itemId, o.kind, o.price, o.requiredLevel, o.catalogVersion]).sort(),
      [['lc_dev_driver', 'hireDriver', '500000', 3, 'lc_dev_commerce_v1'], ['lc_dev_truck_2', 'buyVehicle', '7500000', 3, 'lc_dev_commerce_v1']]);
    assert.ok(listed.every(o => !o.eligible));
    // Level 1 (and not enough LGC): refused, nothing paid.
    const poor = await finance();
    await assert.rejects(acquisitionCommand(db, auth, req('buy_early', { offerId: 'i6b_truck_2' }), 'buyVehicle', tick), code('ACQUISITION_LEVEL_REQUIRED'));
    assert.equal(await finance(), poor);
    // A synthetic test entitlement (same mechanism as seed:emulator-player): level 3 and 80,000 LGC more.
    const extra = 8000000;
    await root.collection('entitlements').doc('i6b_test').create({ schemaVersion: 1, approval: 'synthetic_emulator_only', ownerUid: uid, companyId: cid,
      configVersion: economy.version, configHash: configHash(economy), currency: 'LGC', scale: 2, delta: extra, xpDelta: economy.thresholds[2], reason: 'synthetic_reward' });
    await runEconomyCommand(db, auth, req('entitle'), { kind: 'entitlement', id: 'i6b_test' });
    const rich = await finance();
    assert.equal(rich, poor + extra);
    const truck = (await acquisitionCommand(db, auth, req('buy_truck', { offerId: 'i6b_truck_2' }), 'buyVehicle', tick)).result;
    const driver = (await acquisitionCommand(db, auth, req('buy_driver', { offerId: 'i6b_driver' }), 'hireDriver', tick)).result;
    assert.equal(Number(truck.price) + Number(driver.price), 8000000);
    assert.equal(Number(driver.balance), rich - 8000000);
    assert.equal(await finance(), rich - 8000000);
  } finally {
    for (const ref of cleanup) await db.recursiveDelete(ref);
    for (const ref of created.reverse()) await ref.delete();
    await db.terminate();
    if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
