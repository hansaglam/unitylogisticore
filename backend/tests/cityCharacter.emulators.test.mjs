// City character (CONTRACT_CONTRACT "Şehir karakteri eki", 24 Dec) against the real Firestore emulator: a v9 contract accepted before
// the switch keeps its cargo and terms and is delivered and paid as pinned, while the server issues lc_dev_contract_v11 pools: 2 of 5
// cold, every cargo the deterministic cargo_draw_v2 draw of its origin city. A v10 job is delivered and paid its own settlement, and
// getMyCityState names both typical cargos of all 81 cities, before a headquarters is chosen too.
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
const { provisionCompanyStarterFacilityCommand } = await import('../functions/lib/facility.js');
const { generateCompanyContractOffersCommand, DEV_CONTRACT_V4_POOL } = await import('../functions/lib/devContract.js');
const { generateContractOffers, acceptContractCommand, readMyContracts } = await import('../functions/lib/contracts.js');
const { startDeliveryCommand, claimDeliveryRewardCommand, readMyDeliveries } = await import('../functions/lib/deliveries.js');
const { readMyCityState } = await import('../functions/lib/cities.js');
const { typicalCargoIds } = await import('../functions/lib/cityCargo.js');
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { canonicalJson } = await import('../functions/lib/commands.js');
const { drawCargo } = await import('../functions/lib/roadContractModel.js');

const req = (key, payload = {}) => ({ protocolVersion: 1, idempotencyKey: key, payload });
const EPOCH = DEV_CONTRACT_V4_POOL.epochDurationMs;

test('city character on the emulator: v9 contract paid as pinned beside v10 pools, typical cargos in getMyCityState', { timeout: 300000 }, async () => {
  const previous = process.env.FUNCTIONS_EMULATOR; process.env.FUNCTIONS_EMULATOR = 'true';
  const db = createLocalFirestore(), created = [], cleanup = [];
  try {
    for (const { path, data } of devWorldDocuments()) {
      const ref = db.doc(path), current = (await ref.get()).data();
      if (current === undefined) { await ref.create(data); created.push(ref); }
      else assert.equal(canonicalJson(current, 65536), canonicalJson(data, 65536), path);
    }
    const uid = `city_${randomUUID().replaceAll('-', '')}`, auth = { uid }, cid = companyIdForUid(uid), root = db.doc(`v2Companies/${cid}`);
    cleanup.push(root, db.doc(`v2Players/${uid}`));
    const clock = { now: Math.floor(Date.now() / EPOCH) * EPOCH + 60000 }, tick = () => clock.now;
    await initializeIdentity(db, auth, { protocolVersion: 1 });
    await createCompanyCommand(db, auth, req('company', { name: 'City Character' }));
    await initializeCompanyEconomyCommand(db, auth, req('economy'));
    await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
    await repinCompanyLogisticsCatalogCommand(db, auth, req('repin'));
    await provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);

    const stored = async id => (await root.collection('contracts').doc(id).get()).data();
    const finance = async () => Number((await root.collection('state').doc('finance').get()).data().balance);
    const deliverAndClaim = async (key, item, option) => {
      const { deliveryId } = (await startDeliveryCommand(db, auth, req(`${key}_start`, { contractId: item.contractId, truckId: STARTER_TRUCK, driverId: STARTER_DRIVER }), tick)).result;
      for (;;) {
        const d = (await readMyDeliveries(db, auth, { protocolVersion: 1 }, tick)).result.items.find(x => x.deliveryId === deliveryId);
        assert.equal(d.cargoId, item.cargoId); assert.equal(d.quantity, item.quantity);
        if (d.arrivalReady) { assert.deepEqual(d.settlement, option.settlement); break; }
        clock.now = Math.max(clock.now + 1, Date.parse(d.expectedArrivalAt));
      }
      const before = await finance();
      const claimed = (await claimDeliveryRewardCommand(db, auth, req(`${key}_claim`, { deliveryId }), tick)).result;
      assert.deepEqual(claimed.settlement, option.settlement);
      assert.equal(Number(claimed.balance), before + Number(option.settlement.netReward));
    };

    // No headquarters yet: all 81 rows already name their dry and cold cargo.
    const cities = (await readMyCityState(db, auth, { protocolVersion: 1 }, tick)).result;
    assert.equal(cities.headquartersCityId, null); assert.equal(cities.cities.length, 81);
    for (const c of cities.cities) assert.deepEqual(c.typicalCargoIds, typicalCargoIds(c.cityId), c.cityId);

    // A v9 pool (what an emulator seeded before the city character holds): accept slot 0 before the switch.
    const assets = [{ assetId: STARTER_DRIVER, kind: 'driver' }, { assetId: STARTER_TRUCK, kind: 'truck' }];
    const v9 = (await generateContractOffers(db, auth, req('v9_offers'), { configVersion: 'lc_dev_contract_v9', epoch: Math.floor(clock.now / EPOCH), assets }, tick)).result;
    const oldItem = (await readMyContracts(db, auth, { protocolVersion: 1 }, tick)).result.items.find(x => x.contractId === v9.contractIds[0]);
    assert.equal(oldItem.configVersion, 'lc_dev_contract_v9'); assert.notEqual(oldItem.cargoId, 'lc_cargo_dry_food_v1');
    await acceptContractCommand(db, auth, req('v9_accept', { contractId: oldItem.contractId }), tick);
    const oldTerms = canonicalJson((await stored(oldItem.contractId)).terms, 65536);

    // Next epochs: the server issues v11 (slots 0-4 are v10's). Every cargo is the pinned catalog's draw for the city the job leaves; the cold slots stay 1 and 4.
    const v10Catalog = (await db.doc('v2ContractCatalog/lc_dev_contract_v11').get()).data();
    let pick = null;
    for (let i = 0; i < 4; i++) {
      clock.now = (Math.floor(clock.now / EPOCH) + 1) * EPOCH + 1000;
      const pool = (await generateCompanyContractOffersCommand(db, auth, req(`v10_offers_${i}`), tick)).result;
      const docs = (await Promise.all(pool.contractIds.map(stored))).sort((a, b) => a.slot - b.slot);
      assert.deepEqual(docs.map(d => d.terms.configVersion), Array(5).fill('lc_dev_contract_v11'));
      assert.deepEqual(docs.map(d => d.terms.coldChain), [false, true, false, false, true]);
      for (const { terms, slot, epoch } of docs) {
        assert.deepEqual({ cargoId: terms.cargo.id, quantity: terms.quantity }, drawCargo(v10Catalog, slot, cid, epoch, terms.route.originCityId));
      }
      pick = pool.contractIds[docs.findIndex(d => d.slot === 0)];
    }

    assert.equal(canonicalJson((await stored(oldItem.contractId)).terms, 65536), oldTerms, 'the accepted v9 contract is untouched');
    let item, after;
    do { const page = (await readMyContracts(db, auth, { protocolVersion: 1, ...(after ? { after } : {}) }, tick)).result; item = page.items.find(x => x.contractId === pick); after = page.nextCursor; } while (!item && after);
    assert.equal(item.configVersion, 'lc_dev_contract_v11');
    await acceptContractCommand(db, auth, req('v10_accept', { contractId: item.contractId }), tick);
    await deliverAndClaim('v9', oldItem, oldItem.routeOptions[0]);
    await deliverAndClaim('v10', item, item.routeOptions[0]);
  } finally {
    for (const ref of cleanup) await db.recursiveDelete(ref);
    for (const ref of created.reverse()) await ref.delete();
    await db.terminate();
    if (previous === undefined) delete process.env.FUNCTIONS_EMULATOR; else process.env.FUNCTIONS_EMULATOR = previous;
  }
});
