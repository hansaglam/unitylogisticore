import { FieldValue, Firestore, Timestamp, Transaction } from "firebase-admin/firestore";
import { readBank } from "./bank";
import { operationId } from "./economy";
import { exact, invalid, safe } from "./economyModel";
import { CompanyState } from "./logisticsContext";
import { assertLocalEnvironment } from "./localEnvironment";
import {
  applyScoreEvent, ScoreEconomy, ScoreEvent, scoreDto, SCORE_REASONS, SCORE_RULES_HASH, SCORE_VERSION, validateScoreDoc,
} from "./companyScoreModel";

/** COMPANY_SCORE_CONTRACT §3 paths. */
export function scoreRef(state: CompanyState) { return state.companyRef.collection("state").doc("companyScore"); }
export function scoreLedgerRef(state: CompanyState, source: string) {
  return state.companyRef.collection("scoreLedger").doc(operationId(state.companyId, source));
}
function scoreEconomy(state: CompanyState): ScoreEconomy {
  if (!state.economy) invalid();
  return { scale: state.economy.config.scale, startingBalance: state.economy.config.startingBalance };
}

/** Read phase: current score and the uniqueness of this source. Call before the command's first write.
 * The returned apply() is write-only (no reads) and returns the settlement field (§5.1).
 */
export async function prepareCompanyScore(tx: Transaction, state: CompanyState, source: string) {
  assertLocalEnvironment(process.env, true);
  const economy = scoreEconomy(state), ref = scoreRef(state), ledgerRef = scoreLedgerRef(state, source);
  const [doc, ledger] = await tx.getAll(ref, ledgerRef);
  if (ledger!.exists) invalid();
  const prev = validateScoreDoc(doc!.data(), state.companyId, economy);
  return {
    apply(event: ScoreEvent) {
      if (!SCORE_REASONS.includes(event.reason)) invalid();
      const { next, delta, deliveryPoints, week } = applyScoreEvent(prev, event, economy);
      const time = FieldValue.serverTimestamp(), opId = operationId(state.companyId, source);
      tx.set(ref, { schemaVersion: 1, companyId: state.companyId, scoreVersion: SCORE_VERSION, rulesHash: SCORE_RULES_HASH,
        inputs: next.inputs, components: next.components, total: next.total, weekKey: next.weekKey, weekly: next.weekly,
        weekEvents: next.weekEvents, events: next.events, updatedAt: time });
      tx.create(ledgerRef, { schemaVersion: 1, companyId: state.companyId, operationId: opId, source, reason: event.reason, delta,
        deliveryPoints, totalAfter: next.total, weekKey: week.weekKey, weeklyAfter: next.weekly, scoreVersion: SCORE_VERSION, committedAt: time });
      // Full overwrite is safe: the score document's week counter is the authoritative weekly total for its weekKey.
      tx.set(state.companyRef.collection("scoreWeeks").doc(week.weekKey), { schemaVersion: 1, companyId: state.companyId, weekKey: week.weekKey,
        weekStartsAt: Timestamp.fromMillis(week.startsAt), weekEndsAt: Timestamp.fromMillis(week.endsAt), weekly: next.weekly,
        totalAfter: next.total, events: next.weekEvents,
        scoreVersion: SCORE_VERSION, updatedAt: time });
      return { scoreVersion: SCORE_VERSION, delta, deliveryPoints, total: next.total, weekly: next.weekly, weekKey: week.weekKey };
    },
  };
}
/** Open bank liability (principal + fee) or 0 when the bank is not provisioned. Read phase only. */
export async function outstandingDebt(tx: Transaction, db: Firestore, state: CompanyState): Promise<number> {
  if (!(await tx.get(state.companyRef.collection("bank").doc("current"))).exists) return 0;
  const bank = await readBank(tx, db, state);
  return bank.loan ? safe(bank.loan.remainingPrincipal) + safe(bank.loan.remainingFee) : 0;
}

/** Score ledger delta for a completed delivery, or null (active, or completed before the Company Score existed). */
export async function deliveryScoreDelta(tx: Transaction, state: CompanyState, deliveryId: string): Promise<number | null> {
  const raw = (await tx.get(scoreLedgerRef(state, `delivery_${deliveryId}`))).data();
  if (raw === undefined) return null;
  exact(raw, "schemaVersion,companyId,operationId,source,reason,delta,deliveryPoints,totalAfter,weekKey,weeklyAfter,scoreVersion,committedAt");
  if (raw.schemaVersion !== 1 || raw.companyId !== state.companyId || raw.source !== `delivery_${deliveryId}` || raw.reason !== "delivery" ||
      raw.scoreVersion !== SCORE_VERSION || !(raw.committedAt instanceof Timestamp)) invalid();
  return safe(raw.delta);
}

/** getMyCompanyState field (§5.3). Read-only. */
export async function readCompanyScore(tx: Transaction, state: CompanyState, nowMs: number) {
  const economy = scoreEconomy(state);
  return scoreDto(validateScoreDoc((await tx.get(scoreRef(state))).data(), state.companyId, economy), nowMs);
}
