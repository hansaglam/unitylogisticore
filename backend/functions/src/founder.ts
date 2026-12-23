import { Firestore, Timestamp, Transaction } from "firebase-admin/firestore";
import { operationId } from "./economy";
import { EconomyConfig, exact, invalid, safe } from "./economyModel";
import { CompanyState } from "./logisticsContext";

/** ECONOMY_CONTRACT "Kurucu ödülü": players of the old game get one extra credit when their company's economy is set up. */
export const FOUNDER_SOURCE = "founder_v2";
export const FOUNDER_REASON = "founder_reward";
/** Server setting v2WorldConfig/founder_reward, written by the owners on the go-live day. Missing: nobody gets the reward. */
export const FOUNDER_CONFIG_ID = "founder_reward";

/** The credit this player is owed, minor units; 0 for none. Read phase only. Of the old records only their existence and
 * the server's createTime are used, never a field: players could write those documents themselves. */
export async function founderCredit(tx: Transaction, db: Firestore, uid: string, config: EconomyConfig): Promise<number> {
  const user = db.collection("users").doc(uid);
  const [legacy, legacyState] = await tx.getAll(user, user.collection("serverState").doc("current"));
  const created = [legacy!, legacyState!].filter(doc => doc.exists && doc.createTime).map(doc => doc.createTime!);
  if (created.length === 0) return 0;
  const setting = (await tx.get(db.collection("v2WorldConfig").doc(FOUNDER_CONFIG_ID))).data();
  if (setting === undefined) return 0;
  // A setting that is there but wrong stops the set-up: going on would lose the one-time reward for good.
  exact(setting, "schemaVersion,cutoffAt,amount,currency,scale");
  if (setting.schemaVersion !== 1 || !(setting.cutoffAt instanceof Timestamp) ||
      setting.currency !== config.currency || setting.scale !== config.scale || safe(setting.amount, config.maxBalance) === 0) invalid();
  const cutoff = setting.cutoffAt;
  return created.some(time => time.toMillis() < cutoff.toMillis()) ? setting.amount as number : 0;
}

/** What was granted, from its ledger row; null for everyone else. Read-only. */
export async function readFounder(tx: Transaction, state: CompanyState) {
  if (!state.economy) return null;
  const { currency, scale, maxBalance } = state.economy.config, id = operationId(state.companyId, FOUNDER_SOURCE);
  const row = (await tx.get(state.companyRef.collection("ledger").doc(id))).data();
  if (row === undefined) return null;
  exact(row, "schemaVersion,operationId,reason,delta,balanceAfter,currency,scale,source,configVersion,rulesVersion,committedAt");
  if (row.schemaVersion !== 1 || row.operationId !== id || row.reason !== FOUNDER_REASON || row.source !== FOUNDER_SOURCE ||
      row.currency !== currency || row.scale !== scale || !(row.committedAt instanceof Timestamp)) invalid();
  return { amount: safe(row.delta, maxBalance), currency, scale, grantedAt: row.committedAt as Timestamp };
}
