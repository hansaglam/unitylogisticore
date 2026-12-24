import { DocumentData } from "firebase-admin/firestore";
import { exact, invalid, safe, versionId } from "./economyModel";

/** SETTLEMENT_CONTRACT "Gün 5" warehouse bonus. Pure, integer-only (bps, BigInt floor). The policy id is
 * pinned in the contract catalog and in every offer's terms, so a rule change needs a new policy id.
 */
export const WAREHOUSE_BONUS_POLICY = "warehouse_bonus_v1";
export const WAREHOUSE_BONUS_RULES = {
  baseBps: 1500, coldWithoutRoomBps: 500, coldWithRoomBps: 1500, perExtraRampBps: 200, baseRamps: 2, maxRamps: 5,
} as const;

/** Facility facts at offer time. facilityCityId null = no provisioned facility. */
export type WarehouseInputs = { facilityCityId: string | null; loadingDocks: number; coldRoom: boolean };
export const NO_WAREHOUSE: WarehouseInputs = { facilityCityId: null, loadingDocks: WAREHOUSE_BONUS_RULES.baseRamps, coldRoom: false };

export function warehouseBonusBps(inputs: WarehouseInputs, originCityId: string, coldChain: boolean): number {
  const r = WAREHOUSE_BONUS_RULES;
  if (inputs.facilityCityId === null || inputs.facilityCityId !== originCityId) return 0;
  const base = coldChain ? (inputs.coldRoom ? r.coldWithRoomBps : r.coldWithoutRoomBps) : r.baseBps;
  const ramps = Math.min(r.maxRamps, Math.max(r.baseRamps, inputs.loadingDocks));
  return base + r.perExtraRampBps * (ramps - r.baseRamps);
}
/** FACILITY_CONTRACT §0.7 depotBonus: what one more structure does to the bonus of a load leaving the facility's own city.
 * Presentation only; offers still pin their own quote from the claimed structures.
 */
export function depotBonusChange(from: Omit<WarehouseInputs, "facilityCityId">, to: Omit<WarehouseInputs, "facilityCityId">) {
  const bps = (inputs: Omit<WarehouseInputs, "facilityCityId">, coldChain: boolean) => warehouseBonusBps({ ...inputs, facilityCityId: "own" }, "own", coldChain);
  return { standard: { fromBps: bps(from, false), toBps: bps(to, false) }, coldChain: { fromBps: bps(from, true), toBps: bps(to, true) } };
}
/** floor(netProfit × bps / 10000), exact in BigInt. */
export function bonusAmount(netProfit: number, bps: number): number {
  return Number((BigInt(safe(netProfit)) * BigInt(safe(bps, 10000))) / 10000n);
}

export function warehouseQuote(inputs: WarehouseInputs, originCityId: string, coldChain: boolean, netProfit: number) {
  const bonusBps = warehouseBonusBps(inputs, originCityId, coldChain);
  return { policy: WAREHOUSE_BONUS_POLICY, facilityCityId: inputs.facilityCityId, loadingDocks: inputs.loadingDocks,
    coldRoom: inputs.coldRoom, bonusBps, bonus: bonusAmount(netProfit, bonusBps) };
}
export type WarehouseQuote = ReturnType<typeof warehouseQuote>;

/** Strict pinned block; re-derived from its own inputs (never from the live facility). */
export function validateWarehouseQuote(q: DocumentData | undefined, originCityId: string, coldChain: unknown, netProfit: number): WarehouseQuote {
  exact(q, "policy,facilityCityId,loadingDocks,coldRoom,bonusBps,bonus");
  if (q.policy !== WAREHOUSE_BONUS_POLICY || typeof coldChain !== "boolean" || typeof q.coldRoom !== "boolean") invalid();
  const loadingDocks = safe(q.loadingDocks, WAREHOUSE_BONUS_RULES.maxRamps);
  if (loadingDocks < WAREHOUSE_BONUS_RULES.baseRamps) invalid();
  const inputs: WarehouseInputs = { facilityCityId: q.facilityCityId === null ? null : versionId(q.facilityCityId), loadingDocks, coldRoom: q.coldRoom };
  if (inputs.facilityCityId === null && (loadingDocks !== WAREHOUSE_BONUS_RULES.baseRamps || inputs.coldRoom)) invalid();
  const expected = warehouseQuote(inputs, originCityId, coldChain, netProfit);
  if (q.bonusBps !== expected.bonusBps || q.bonus !== expected.bonus) invalid();
  return expected;
}
/** Inputs carried by a pinned quote, used to regenerate identical terms on accept. */
export function warehouseInputsOf(q: WarehouseQuote): WarehouseInputs {
  return { facilityCityId: q.facilityCityId, loadingDocks: q.loadingDocks, coldRoom: q.coldRoom };
}
