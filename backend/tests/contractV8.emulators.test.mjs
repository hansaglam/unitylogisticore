// FB12 (CONTRACT_CONTRACT "FB12 eki") against the real Firestore emulator: a v7 contract (placeholder cargo, 1,000 kg) accepted
// before the switch is delivered and paid as pinned beside lc_dev_contract_v8 pools: every offer has its
// own cargo (cold slots cold-chain cargo, the others general cargo) and weight in kg (500 kg steps, at most the 5,000 kg starter
// truck). A cold v8 job is accepted (the truck capacity check runs on its weight), delivered and paid with its pinned settlement;
// the delivery read shows the same cargo and weight. İ10: the dev generator issues lc_dev_contract_v9 now, so this FB12 flow
// generates its v8 pools explicitly (older catalogs keep working).
import test from 'node:test';
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { assertLocalEnvironment } from '../functions/lib/localEnvironment.js';
assertLocalEnvironment(process.env);
const { createLocalFirestore, initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand } = await import('../functions/lib/company.js');
const { initializeCompanyEconomyCommand } = await import('../functions/lib/economy.js');
const { provisionCompanyStarterFleetCommand, STARTER_TRUCK, STARTER_DRIVER } = await import('../functions/lib/fleet.js');
const { repinCompanyLogisticsCatalogCommand } = await import('../functions/lib/repinCatalog.js');
const F = await import('../functions/lib/facility.js');
const { generateCompanyContractOffersCommand, DEV_CONTRACT_V4_POOL } = await import('../functions/lib/devContract.js');
const { generateContractOffers, acceptContractCommand, readMyContracts } = await import('../functions/lib/contracts.js');
const { startDeliveryCommand, claimDeliveryRewardCommand, readMyDeliveries } = await import('../functions/lib/deliveries.js');
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { canonicalJson } = await import('../functions/lib/commands.js');
const { DEV_COLD_CARGO_V1, DEV_GENERAL_CARGO_V1 } = await import('../functions/lib/devContractIds.js');

async function allContracts(db, auth, tick) {
  const items = [];
  for (let after; ;) {
    const page = (await readMyContracts(db, auth, { protocolVersion: 1, ...(after ? { after } : {}) }, tick)).result;
    // A later page may repeat an open job of the first one (CONTRACT_CONTRACT "Açık kayıtlar ilk sayfada").
    items.push(...page.items.filter(x => !items.some(y => y.contractId === x.contractId))); if (!page.nextCursor) return items; after = page.nextCursor;
  }
}
const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
const EPOCH = DEV_CONTRACT_V4_POOL.epochDurationMs;
const RANGE = Object.fromEntries([...DEV_GENERAL_CARGO_V1, ...DEV_COLD_CARGO_V1].map(o => [o.cargoId, [o.minQuantity, o.maxQuantity]]));
const COLD = DEV_COLD_CARGO_V1.map(o => o.cargoId), GENERAL = DEV_GENERAL_CARGO_V1.map(o => o.cargoId);

test('FB12 on the emulator: v7 contract paid as pinned beside lc_dev_contract_v8 pools with varied cargo and weight', { timeout: 300000 }, async () => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore(), created = [], cleanup = [];
  try {
    for (const { path, data } of devWorldDocuments()) {
      const ref = db.doc(path), current = (await ref.get()).data();
      if (current === undefined) { await ref.create(data); created.push(ref); }
      else assert.equal(canonicalJson(current, 65536), canonicalJson(data, 65536), path);
    }
    const uid = `fb12_${randomUUID().replaceAll('-', '')}`, auth = { uid }, cid = companyIdForUid(uid), root = db.doc(`v2Companies/${cid}`);
    cleanup.push(root, db.doc(`v2Players/${uid}`));
    const clock = { now: Math.floor(Date.now() / EPOCH) * EPOCH + 60000 }, tick = () => clock.now;
    await initializeIdentity(db, auth, { protocolVersion: 1 });
    await createCompanyCommand(db, auth, req('company', { name: 'Cargo Mix Company' }));
    await initializeCompanyEconomyCommand(db, auth, req('economy'));
    await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
    await repinCompanyLogisticsCatalogCommand(db, auth, req('repin'));
    await F.provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);

    // A v7 pool (what an emulator seeded before FB12 holds): one placeholder cargo, 1,000 kg; accept slot 0.
    const assets = [{ assetId: STARTER_DRIVER, kind: 'driver' }, { assetId: STARTER_TRUCK, kind: 'truck' }];
    const v7 = (await generateContractOffers(db, auth, req('v7_offers'), { configVersion: 'lc_dev_contract_v7', epoch: Math.floor(clock.now / EPOCH), assets }, tick)).result;
    const oldItem = (await readMyContracts(db, auth, { protocolVersion: 1 }, tick)).result.items.find(x => x.contractId === v7.contractIds[0]);
    assert.equal(oldItem.configVersion, 'lc_dev_contract_v7');
    assert.equal(oldItem.cargoId, 'lc_dev_general_freight_v1'); assert.equal(oldItem.quantity, '1000'); assert.equal(oldItem.unit, 'kg');
    const oldAccepted = (await acceptContractCommand(db, auth, req('v7_accept', { contractId: oldItem.contractId }), tick)).result;
    assert.deepEqual(oldAccepted.settlement, oldItem.routeOptions[0].settlement);

    // Next epochs: v8 pools (generated explicitly since İ10); every offer names one of its slot's cargo types and a weight in range.
    const seen = new Set(); let cold = null;
    for (let i = 0; i < 4; i++) {
      clock.now = (Math.floor(clock.now / EPOCH) + 1) * EPOCH + 1000;
      const pool = (await generateContractOffers(db, auth, req(`v8_offers_${i}`), { configVersion: 'lc_dev_contract_v8', epoch: Math.floor(clock.now / EPOCH), assets }, tick)).result;
      const items = (await allContracts(db, auth, tick)).filter(x => pool.contractIds.includes(x.contractId));
      assert.equal(items.length, 5);
      for (const x of items) {
        assert.equal(x.configVersion, 'lc_dev_contract_v8'); assert.equal(x.unit, 'kg');
        assert.ok((x.coldChain ? COLD : GENERAL).includes(x.cargoId), `${x.coldChain} ${x.cargoId}`);
        const kg = Number(x.quantity), [lo, hi] = RANGE[x.cargoId];
        assert.ok(Number.isInteger(kg) && kg >= lo && kg <= hi && kg % 500 === 0, `${x.cargoId} ${x.quantity}`);
        const c = (await root.collection('contracts').doc(x.contractId).get()).data();
        assert.equal(c.terms.cargo.id, x.cargoId); assert.equal(String(c.terms.quantity), x.quantity);
        seen.add(x.cargoId);
        if (i === 3 && x.coldChain && pool.contractIds.indexOf(x.contractId) === 1) cold = x; // the live pool's cold Ankara job
      }
    }
    assert.ok(seen.size >= 4, `cargo types vary across pools (${[...seen]})`);
    assert.ok(cold, 'no cold Ankara v8 job');

    // Both are delivered and paid with their pinned settlements: the v7 contract first, then the cold v8 job.
    for (const [key, item] of [['v7', oldItem], ['v8', cold]]) {
      const settlement = item.routeOptions[0].settlement;
      if (key === 'v8') {
        const accepted = (await acceptContractCommand(db, auth, req('v8_accept', { contractId: item.contractId }), tick)).result;
        assert.deepEqual(accepted.settlement, settlement);
      }
      const before = Number((await root.collection('state').doc('finance').get()).data().balance);
      const started = (await startDeliveryCommand(db, auth, req(`${key}_start`, { contractId: item.contractId, truckId: STARTER_TRUCK, driverId: STARTER_DRIVER }), tick)).result;
      for (;;) {
        const d = (await readMyDeliveries(db, auth, { protocolVersion: 1 }, tick)).result.items.find(x => x.deliveryId === started.deliveryId);
        assert.equal(d.cargoId, item.cargoId); assert.equal(d.quantity, item.quantity); assert.equal(d.unit, 'kg');
        if (d.arrivalReady) { assert.deepEqual(d.settlement, settlement); break; }
        clock.now = Math.max(clock.now + 1, Date.parse(d.expectedArrivalAt));
      }
      const claimed = (await claimDeliveryRewardCommand(db, auth, req(`${key}_claim`, { deliveryId: started.deliveryId }), tick)).result;
      assert.deepEqual(claimed.settlement, settlement);
      assert.equal(Number(claimed.balance), before + Number(settlement.netReward));
    }
  } finally {
    for (const ref of cleanup) await db.recursiveDelete(ref);
    for (const ref of created.reverse()) await ref.delete();
    await db.terminate();
    if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
