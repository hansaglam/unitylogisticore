// FLEET_CONTRACT "İkinci tır hediyesi" (2 Jan 2027) on the real Firestore emulator with the real dev world: two taps at once give one
// truck, a refusal writes nothing, a company past the level gets it too and the shop goes on with the next truck.
import test from 'node:test';
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { assertLocalEnvironment } from '../functions/lib/localEnvironment.js';
assertLocalEnvironment(process.env);
const { createLocalFirestore, initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand, readMyCompanyState } = await import('../functions/lib/company.js');
const { initializeCompanyEconomyCommand, runEconomyCommand } = await import('../functions/lib/economy.js');
const { configHash } = await import('../functions/lib/economyModel.js');
const { provisionCompanyStarterFleetCommand } = await import('../functions/lib/fleet.js');
const { repinCompanyLogisticsCatalogCommand } = await import('../functions/lib/repinCatalog.js');
const { refreshMyAcquisitionOffersCommand } = await import('../functions/lib/acquisitionOffers.js');
const { readMyFleetState } = await import('../functions/lib/logisticsReads.js');
const { claimTeamGiftCommand } = await import('../functions/lib/teamGift.js');
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { canonicalJson } = await import('../functions/lib/commands.js');

const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
const code = c => e => e.details?.code === c;

test('team gift: one truck with its driver, once, without money', { timeout: 120000 }, async () => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore(), created = [], cleanup = [];
  try {
    const world = devWorldDocuments(), economy = world.find(d => d.path === 'v2WorldConfig/lc_dev_economy_v1').data;
    for (const { path, data } of world) {
      const ref = db.doc(path), current = (await ref.get()).data();
      if (current === undefined) { await ref.create(data); created.push(ref); }
      else assert.equal(canonicalJson(current, 65536), canonicalJson(data, 65536), path);
    }
    const uid = `gift_${randomUUID().replaceAll('-', '')}`, auth = { uid }, cid = companyIdForUid(uid), root = db.doc(`v2Companies/${cid}`);
    cleanup.push(root, db.doc(`v2Players/${uid}`));
    const claim = key => claimTeamGiftCommand(db, auth, req(key)).then(r => r.result);
    const gift = async () => (await readMyCompanyState(db, auth, { protocolVersion: 1 })).result.teamGift;
    const sizes = async () => Promise.all(['assets', 'ledger', 'scoreLedger', 'provisioning'].map(async c => (await root.collection(c).get()).size));
    const money = async () => (await root.collection('state').doc('finance').get()).data().balance;
    const onSale = async key => (await refreshMyAcquisitionOffersCommand(db, auth, req(key))).result.offers.map(o => o.itemId);

    await initializeIdentity(db, auth, { protocolVersion: 1 });
    await createCompanyCommand(db, auth, req('company', { name: 'Gift Company' }));
    await initializeCompanyEconomyCommand(db, auth, req('economy'));
    assert.deepEqual(await gift(), { status: 'locked', requiredLevel: 2 }, 'no starter fleet yet');
    await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
    await repinCompanyLogisticsCatalogCommand(db, auth, req('repin'));
    const before = await sizes();
    await assert.rejects(claim('early'), code('TEAM_GIFT_LOCKED'));
    assert.deepEqual(await sizes(), before, 'a refusal writes nothing');

    // A company that was past the level before the gift existed.
    await root.collection('entitlements').doc('level3').create({ schemaVersion: 1, approval: 'synthetic_emulator_only', ownerUid: uid, companyId: cid,
      configVersion: economy.version, configHash: configHash(economy), currency: 'LGC', scale: 2, delta: 1, xpDelta: economy.thresholds[2], reason: 'synthetic_reward' });
    await runEconomyCommand(db, auth, req('level3'), { kind: 'entitlement', id: 'level3' });
    assert.deepEqual(await gift(), { status: 'ready', requiredLevel: 2 });
    assert.deepEqual(await onSale('shop_before'), ['lc_dev_driver']);

    const [assets, ledger, score, marks] = await sizes(), had = await money();
    const taps = await Promise.allSettled([claim('tap_1'), claim('tap_2'), claim('tap_1')]);
    const given = taps.filter(t => t.status === 'fulfilled').map(t => t.value);
    assert.ok(given.length >= 1);
    for (const g of given) assert.deepEqual(g, { companyId: cid, truckId: 'gift_truck', driverId: 'gift_driver' });
    for (const t of taps.filter(t => t.status === 'rejected')) assert.equal(t.reason.details?.code, 'TEAM_GIFT_TAKEN');
    assert.deepEqual(await sizes(), [assets + 2, ledger, score, marks + 1], 'one truck, one driver, no ledger row, no score');
    assert.equal(await money(), had);
    await assert.rejects(claim('later'), code('TEAM_GIFT_TAKEN'));
    assert.deepEqual(await gift(), { status: 'taken', requiredLevel: 2 });

    const fleet = (await readMyFleetState(db, auth, { protocolVersion: 1 })).result.items;
    assert.deepEqual(fleet.filter(a => a.kind === 'truck').map(a => a.plateText).sort(), ['06 LC 01', '06 LC 02']);
    assert.ok(fleet.find(a => a.assetId === 'gift_driver').driverName);
    assert.deepEqual(fleet.filter(a => a.kind === 'truck').map(a => [a.assetId, a.ownDriverId]).sort(),
      [['gift_truck', 'gift_driver'], ['starter_truck', 'starter_driver']], 'each truck came with its own driver');
    assert.deepEqual(await onSale('shop_after'), ['lc_dev_truck_driver_3', 'lc_dev_driver']);
  } finally {
    for (const ref of cleanup) await db.recursiveDelete(ref);
    for (const ref of created) await ref.delete();
    await db.terminate(); if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
