// Warehouse bonus + cold chain (SETTLEMENT_CONTRACT / CONTRACT_CONTRACT "Gün 5"): pure rule, pinned terms, DTO and payout.
import test from 'node:test';
import assert from 'node:assert/strict';
import { Timestamp } from 'firebase-admin/firestore';
import { LOCAL_PROJECT, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { settlementFixtures } from './settlement.fixtures.mjs';

Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
const W = await import('../functions/lib/warehouseBonus.js');
const { validateConfig } = await import('../functions/lib/economyModel.js');
const { validateCatalog, digest } = await import('../functions/lib/logisticsModel.js');
const { validateCostCatalog, settlementDto, paidNetReward } = await import('../functions/lib/operatingCosts.js');
const { validateContractConfig, makeTerms, validateContract, contractDto, contractIdFor } = await import('../functions/lib/contractModel.js');
const { settlementAccounting } = await import('../functions/lib/settlement.js');
const { candidates } = await import('./contracts.fixtures.mjs');

const at = (facilityCityId, loadingDocks = 2, coldRoom = false) => ({ facilityCityId, loadingDocks, coldRoom });

test('bonus bps: origin city only, +200 per ramp above 2, cold chain 500/1500 by cold room', () => {
  const bps = W.warehouseBonusBps;
  assert.equal(bps(W.NO_WAREHOUSE, 'izmir', false), 0);
  assert.equal(bps(at('izmir'), 'istanbul', false), 0);
  assert.equal(bps(at('izmir'), 'izmir', false), 1500);
  assert.equal(bps(at('izmir', 3), 'izmir', false), 1700);
  assert.equal(bps(at('izmir', 5), 'izmir', false), 2100);
  assert.equal(bps(at('izmir', 5, true), 'izmir', false), 2100);   // cold room does not change dry cargo
  assert.equal(bps(at('izmir', 2), 'izmir', true), 500);            // cold chain without a cold room
  assert.equal(bps(at('izmir', 5), 'izmir', true), 1100);           // ramp share also applies to cold chain (owner decision)
  assert.equal(bps(at('izmir', 2, true), 'izmir', true), 1500);
  assert.equal(bps(at('izmir', 5, true), 'izmir', true), 2100);
  assert.equal(bps(at('izmir', 9), 'izmir', false), 2100);          // clamped to 5 ramps
});

test('bonus amount floors in BigInt', () => {
  assert.equal(W.bonusAmount(310000, 1500), 46500);
  assert.equal(W.bonusAmount(3, 1500), 0);
  assert.equal(W.bonusAmount(7, 2100), 1);
  assert.equal(W.bonusAmount(Number.MAX_SAFE_INTEGER, 2100), Number(BigInt(Number.MAX_SAFE_INTEGER) * 2100n / 10000n));
  assert.throws(() => W.bonusAmount(1.5, 1500)); assert.throws(() => W.bonusAmount(1, 10001));
});

test('pinned quote is strict and re-derived from its own inputs', () => {
  const q = W.warehouseQuote(at('izmir', 3), 'izmir', false, 10000);
  assert.deepEqual(q, { policy: 'warehouse_bonus_v1', facilityCityId: 'izmir', loadingDocks: 3, coldRoom: false, bonusBps: 1700, bonus: 1700 });
  assert.deepEqual(W.validateWarehouseQuote(q, 'izmir', false, 10000), q);
  assert.deepEqual(W.warehouseInputsOf(q), at('izmir', 3));
  for (const [mutate, origin, cold, net] of [
    [x => { x.bonus = 1701; }, 'izmir', false, 10000],
    [x => { x.bonusBps = 1500; }, 'izmir', false, 10000],
    [x => { x.policy = 'warehouse_bonus_v2'; }, 'izmir', false, 10000],
    [x => { x.extra = 1; }, 'izmir', false, 10000],
    [x => { x.loadingDocks = 6; }, 'izmir', false, 10000],
    [x => { x.loadingDocks = 1; }, 'izmir', false, 10000],
    [x => { x.coldRoom = 'yes'; }, 'izmir', false, 10000],
    [() => {}, 'izmir', true, 10000],                                // cold flag changed under the quote
    [() => {}, 'ankara', false, 10000],                              // origin changed
    [() => {}, 'izmir', false, 20000],                               // net changed
    [() => {}, 'izmir', 'true', 10000],
    [x => { x.facilityCityId = null; }, 'izmir', false, 10000],      // null facility must carry the neutral inputs
  ]) {
    const copy = structuredClone(q); mutate(copy);
    assert.throws(() => W.validateWarehouseQuote(copy, origin, cold, net), { code: 'failed-precondition' }, mutate.toString());
  }
  assert.deepEqual(W.validateWarehouseQuote(W.warehouseQuote(W.NO_WAREHOUSE, 'izmir', true, 10000), 'izmir', true, 10000).bonus, 0);
});

// Contract catalog with the policy: origin synthetic_city, gross 10000, costs 4 x 1000 -> net 6000.
const V = 'synthetic_wh';
function world({ policy = true, cold = [false, true, false] } = {}) {
  const f = settlementFixtures(V, { gross: 10000, costs: { fuelCost: 1000, driverCost: 1000, maintenanceCost: 1000, tollCost: 1000 } });
  const economy = validateConfig(f.economy, V), logistics = validateCatalog(f.logistics, V);
  const costs = validateCostCatalog(f.costCatalog, V, logistics, economy);
  const raw = structuredClone(f.config);
  if (policy) { raw.warehouseBonusPolicy = 'warehouse_bonus_v1'; raw.templates.forEach((t, i) => { t.coldChain = cold[i]; }); }
  return { f, economy, logistics, costs, raw, config: validateContractConfig(raw, V, logistics, economy) };
}

test('catalog: warehouseBonusPolicy requires coldChain on every template (and only then); legacy hash unchanged', () => {
  const legacy = world({ policy: false });
  assert.equal(legacy.config.warehouseBonusPolicy, undefined);
  assert.equal('coldChain' in legacy.config.templates[0], false);
  const w = world();
  assert.equal(w.config.warehouseBonusPolicy, 'warehouse_bonus_v1');
  assert.deepEqual(w.config.templates.map(t => t.coldChain), [false, true, false]);
  for (const mutate of [
    r => { delete r.templates[0].coldChain; },
    r => { r.templates[0].coldChain = 1; },
    r => { r.warehouseBonusPolicy = 'other'; },
    r => { r.schemaVersion = 1; delete r.costCatalogVersion; delete r.costCatalogHash; },
  ]) {
    const raw = structuredClone(w.raw); mutate(raw);
    assert.throws(() => validateContractConfig(raw, V, w.logistics, w.economy), { code: 'failed-precondition' }, mutate.toString());
  }
  const sneaky = structuredClone(legacy.raw); sneaky.templates[0].coldChain = true;
  assert.throws(() => validateContractConfig(sneaky, V, legacy.logistics, legacy.economy), { code: 'failed-precondition' });
});

function contractDoc(terms, slot = 0) {
  return { schemaVersion: 2, companyId: 'co_x', contractId: contractIdFor('co_x', 1, slot), status: 'offered', epoch: 1, slot, terms,
    termsHash: digest(terms), createdAt: Timestamp.fromMillis(600000), expiresAt: Timestamp.fromMillis(1200000) };
}

test('terms pin coldChain + warehouse; DTO shows bps/bonus and netReward includes it; payout = net + bonus', () => {
  const w = world();
  const terms = makeTerms(w.config, 0, candidates, w.economy, w.costs, undefined, undefined, undefined, undefined, at('synthetic_city', 5));
  assert.equal(terms.coldChain, false);
  assert.deepEqual(terms.warehouse, { policy: 'warehouse_bonus_v1', facilityCityId: 'synthetic_city', loadingDocks: 5, coldRoom: false, bonusBps: 2100, bonus: 1260 });
  assert.equal(terms.settlement.netReward, 6000);                     // cost quote itself unchanged
  assert.equal(paidNetReward(terms), 7260);
  const dto = settlementDto(terms).settlement;
  assert.equal(dto.warehouseBonusBps, 2100); assert.equal(dto.warehouseBonus, '1260'); assert.equal(dto.netReward, '7260');
  assert.equal(dto.grossReward, '10000'); assert.equal(dto.totalOperatingCosts, '4000');
  assert.equal(settlementAccounting(terms, 10, 'd'.repeat(64)).finalWalletDelta, 7260);
  const valid = validateContract(contractDoc(terms), contractIdFor('co_x', 1, 0), 'co_x');
  assert.equal(contractDto(valid, 600001).coldChain, false);
  assert.equal(contractDto(valid, 600001).settlement.netReward, '7260');
  // Cold chain template without a cold room: 500 + 3 x 200 = 1100 bps.
  const cold = makeTerms(w.config, 1, candidates, w.economy, w.costs, undefined, undefined, undefined, undefined, at('synthetic_city', 5));
  assert.equal(cold.coldChain, true); assert.equal(cold.warehouse.bonusBps, 1100); assert.equal(cold.warehouse.bonus, 660);
  assert.equal(contractDto(validateContract(contractDoc(cold, 1), contractIdFor('co_x', 1, 1), 'co_x'), 600001).coldChain, true);
  // No facility / other city: zero bonus, unchanged net.
  const none = makeTerms(w.config, 0, candidates, w.economy, w.costs, undefined, undefined, undefined, undefined, W.NO_WAREHOUSE);
  assert.equal(settlementDto(none).settlement.warehouseBonus, '0'); assert.equal(settlementDto(none).settlement.netReward, '6000');
  // Missing facility facts for a policy catalog is a server bug, not a zero bonus.
  assert.throws(() => makeTerms(w.config, 0, candidates, w.economy, w.costs), { code: 'failed-precondition' });
});

test('legacy contracts: no coldChain/warehouse keys, DTO reports zero bonus and the old net', () => {
  const legacy = world({ policy: false });
  const terms = makeTerms(legacy.config, 0, candidates, legacy.economy, legacy.costs, undefined, undefined, undefined, undefined, at('synthetic_city', 5));
  assert.equal('warehouse' in terms, false); assert.equal('coldChain' in terms, false);
  const dto = contractDto(validateContract(contractDoc(terms), contractIdFor('co_x', 1, 0), 'co_x'), 600001);
  assert.equal(dto.coldChain, false); assert.equal(dto.settlement.warehouseBonusBps, 0); assert.equal(dto.settlement.netReward, '6000');
});

test('tampered pinned warehouse blocks fail closed on read', () => {
  const w = world();
  const terms = makeTerms(w.config, 0, candidates, w.economy, w.costs, undefined, undefined, undefined, undefined, at('synthetic_city', 3));
  for (const mutate of [
    t => { t.warehouse.bonus += 1; },
    t => { t.warehouse.loadingDocks = 5; },
    t => { t.coldChain = true; },
    t => { delete t.coldChain; },
    t => { delete t.warehouse; t.coldChain = false; },
  ]) {
    const copy = structuredClone(terms); mutate(copy);
    assert.throws(() => validateContract(contractDoc(copy), contractIdFor('co_x', 1, 0), 'co_x'), { code: 'failed-precondition' }, mutate.toString());
  }
});
