import { createHash } from "node:crypto";
import { DocumentData, FieldValue, Firestore, Transaction } from "firebase-admin/firestore";
import { CommandError, executeCommand, unexpectedReadError } from "./commands";
import { EconomyConfig } from "./economyModel";
import { readFoundation } from "./company";
import { FOUNDER_REASON, FOUNDER_SOURCE, founderCredit } from "./founder";
import { goldRef, planGoldMutation, readGold } from "./gold";
import { NO_GOLD } from "./goldModel";
import { requireUid, validateIdentityRequest } from "./identity";
import { assertLocalEnvironment } from "./localEnvironment";
import { checkedAdd, configHash, ECONOMY_READY, exact, invalid, levelBand, levelFor, safe, validateConfig, versionId } from "./economyModel";

export function operationId(companyId: string, source: string): string {
  return createHash("sha256").update(`${companyId}:${source}`).digest("hex");
}

/** Emulator onboarding config id. Not a production publish. */
export const LOCAL_DEV_ECONOMY_VERSION = "lc_dev_economy_v1";

/** Narrow callable wrapper. Selector is server-owned; client payload must be empty. */
export function initializeCompanyEconomyCommand(
  db: Firestore, auth: { uid: string } | undefined, data: unknown,
) {
  return runEconomyCommand(db, auth, data, { kind: "initialize", id: LOCAL_DEV_ECONOMY_VERSION });
}
/** Internal server orchestration only. Payload must be empty; selector is trusted backend input.
 * No callable exports this mechanism. Every source is permanently single-use across request keys.
 */
export function runEconomyCommand(db: Firestore, auth: { uid: string } | undefined, data: unknown,
  action: { kind: "initialize" | "entitlement"; id: string }) {
  const id = versionId(action.id);
  if (!["initialize", "entitlement"].includes(action.kind)) invalid();
  const kind = action.kind;
  const snapshots = new WeakMap<Transaction, Awaited<ReturnType<typeof readFoundation>>>();
  return executeCommand(db, auth, data, {
    name: kind === "initialize" ? "initializeEconomy" : "consumeEconomyEntitlement",
    validate(payload) {
      exact(payload as DocumentData, "");
      return { kind, id };
    },
    async resolveCompany(tx, uid) {
      const state = await readFoundation(tx, db, uid);
      if (!state.companyData) invalid();
      snapshots.set(tx, state);
      return state.companyId;
    },
    async apply(tx, uid) {
      const state = snapshots.get(tx)!;
      const source = kind === "initialize" ? "initialization" : `entitlement_${id}`;
      const claimRef = state.companyRef.collection("claims").doc(source);
      const opId = operationId(state.companyId, source);
      const ledgerRef = state.companyRef.collection("ledger").doc(opId);
      const [claim, ledger] = await tx.getAll(claimRef, ledgerRef);
      if (claim!.exists || ledger!.exists) invalid();
      let config;
      let delta: number;
      let xpDelta: number;
      let reason: string;
      let founder = { amount: 0, gold: 0 };
      if (kind === "initialize") {
        if (state.economy) invalid();
        config = validateConfig((await tx.get(db.collection("v2WorldConfig").doc(id))).data(), id);
        delta = config.startingBalance; xpDelta = config.initialXp; reason = "initialization";
        founder = await founderCredit(tx, db, uid, config);
        // An Altın wallet before the economy exists is an orphan; it is never overwritten.
        if (founder.gold > 0 && (await tx.get(goldRef(state))).exists) invalid();
      } else {
        if (!state.economy) invalid();
        config = state.economy.config;
        const entitlement = (await tx.get(state.companyRef.collection("entitlements").doc(id))).data();
        exact(entitlement, "schemaVersion,approval,ownerUid,companyId,configVersion,configHash,currency,scale,delta,xpDelta,reason");
        if (entitlement.schemaVersion !== 1 || entitlement.approval !== "synthetic_emulator_only" || entitlement.ownerUid !== uid ||
            entitlement.companyId !== state.companyId || entitlement.configVersion !== config.version || entitlement.configHash !== configHash(config) ||
            entitlement.currency !== config.currency || entitlement.scale !== config.scale || !Number.isSafeInteger(entitlement.delta)) invalid();
        safe(Math.abs(entitlement.delta), config.maxBalance); safe(entitlement.xpDelta, config.maxXp);
        if (!["synthetic_debit", "synthetic_credit", "synthetic_reward"].includes(entitlement.reason) ||
            (entitlement.reason === "synthetic_debit" ? entitlement.delta >= 0 || entitlement.xpDelta !== 0 : entitlement.delta < 0)) invalid();
        delta = entitlement.delta; xpDelta = entitlement.xpDelta; reason = entitlement.reason;
      }
      const plan = planEconomyMutation(tx, state, config, source, delta, xpDelta, reason, kind === "initialize", founder.amount), wallet = planGoldMutation(tx, state, NO_GOLD);
      wallet.income("gold_founder", founder.gold, FOUNDER_SOURCE);
      // Write phase: the founder's LGC and Altın in the same commit, or neither.
      const result = plan.apply();
      wallet.apply();
      return result;
    },
  });
}

export async function readMyEconomyState(db: Firestore, auth: { uid: string } | undefined, data: unknown) {
  assertLocalEnvironment(process.env, true);
  const uid = requireUid(auth); validateIdentityRequest(data);
  try {
    const { state, gold } = await db.runTransaction(async tx => {
      const state = await readFoundation(tx, db, uid);
      return { state, gold: state.economy ? (await readGold(tx, state)).balance : 0 };
    }, { readOnly: true });
    const economy = state.economy;
    return { protocolVersion: 1, serverTime: new Date().toISOString(), result: economy ? {
      hasCompany: true, economyReady: true, companyId: state.companyId, balance: String(economy.balance),
      currency: economy.config.currency, scale: economy.config.scale, xp: economy.xp, level: economy.level,
      ...levelBand(economy.xp, economy.config),
      configVersion: economy.config.version, rulesVersion: economy.config.rulesVersion, gold,
    } : { hasCompany: !!state.companyData, economyReady: false } };
  } catch (error) {
    if (error instanceof CommandError) throw error;
    throw unexpectedReadError(error, "getMyEconomyState");
  }
}

/** Pure calculation followed by write-only closure. Caller must verify the trusted source and read uniqueness first.
 * founder > 0 (initialization only) adds the one founder_reward row and claim to the same commit. */
export function planEconomyMutation(tx: Transaction, state: Awaited<ReturnType<typeof readFoundation>>, config: EconomyConfig,
  source: string, delta: number, xpDelta: number, reason: string, initialize = false, founder = 0) {
  assertLocalEnvironment(process.env, true);
  const opId = operationId(state.companyId, source);
  if (founder !== 0 && !initialize) invalid();
  const balanceAfter = checkedAdd(state.economy?.balance ?? 0, delta, config.maxBalance);
  const balance = checkedAdd(balanceAfter, founder, config.maxBalance);
  const xp = checkedAdd(state.economy?.xp ?? 0, xpDelta, config.maxXp);
  const level = levelFor(xp, config);
  const timestamp = FieldValue.serverTimestamp();
  const common = { schemaVersion: 1, configVersion: config.version, configHash: configHash(config), updatedAt: timestamp };
  const finance = { ...common, balance, currency: config.currency, scale: config.scale };
  const progression = { ...common, xp, level, rulesVersion: config.rulesVersion };
  return { apply: () => {
  if (initialize) {
    tx.create(state.financeRef, finance); tx.create(state.progressionRef, progression);
    tx.update(state.companyRef, { bootstrapStatus: ECONOMY_READY });
  } else {
    tx.update(state.financeRef, finance); tx.update(state.progressionRef, progression);
  }
  const record = (from: string, why: string, amount: number, after: number) => {
    const id = operationId(state.companyId, from);
    tx.create(state.companyRef.collection("claims").doc(from),
      { schemaVersion: 1, source: from, operationId: id, configVersion: config.version, committedAt: timestamp });
    // A zero delta is retained for initialization/XP-only evidence, never a second wallet.
    tx.create(state.companyRef.collection("ledger").doc(id), { schemaVersion: 1, operationId: id, reason: why, delta: amount, balanceAfter: after,
      currency: config.currency, scale: config.scale, source: from, configVersion: config.version, rulesVersion: config.rulesVersion, committedAt: timestamp });
  };
  record(source, reason, delta, balanceAfter);
  if (founder > 0) record(FOUNDER_SOURCE, FOUNDER_REASON, founder, balance);
  return { companyId: state.companyId, economyReady: true, operationId: opId, balance: String(balance), xp, level,
    currency: config.currency, scale: config.scale, configVersion: config.version, rulesVersion: config.rulesVersion };
  } };
}

/** Read/validate phase for a domain-verified reward. No generic public entitlement writer. */
export async function prepareEconomyReward(tx: Transaction, state: Awaited<ReturnType<typeof readFoundation>>,
  sourceId: string, reward: number, xp: number, currency: string, scale: number, expectedConfigHash: string,
  reason:"delivery_reward"|"delivery_net_reward"="delivery_reward") {
  assertLocalEnvironment(process.env, true);
  if (!state.economy) invalid();
  const config = state.economy.config;
  safe(reward, config.maxBalance); safe(xp, config.maxXp);
  if (currency !== config.currency || scale !== config.scale || configHash(config) !== expectedConfigHash) invalid();
  const source = `delivery_${versionId(sourceId)}`;
  const refs = [state.companyRef.collection("claims").doc(source), state.companyRef.collection("ledger").doc(operationId(state.companyId, source))];
  if ((await tx.getAll(...refs)).some(doc => doc.exists)) invalid();
  return planEconomyMutation(tx, state, config, source, reward, xp, reason);
}
