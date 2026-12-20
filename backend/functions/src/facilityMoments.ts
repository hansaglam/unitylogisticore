import { Firestore, Transaction } from "firebase-admin/firestore";
import { CommandError, executeCommand, unexpectedReadError } from "./commands";
import { readFoundation } from "./company";
import { clockTime, ServerClock, serverClock } from "./contractModel";
import { prepareDailyQuestProgress } from "./dailyQuests";
import { previousDayKey } from "./dailyQuestsModel";
import { operationId, planEconomyMutation } from "./economy";
import { invalid } from "./economyModel";
import { readFacility } from "./facility";
import {
  FACILITY_MOMENT_POLICY, FACILITY_MOMENT_RULES, MomentFacility, momentById, momentDayKey, momentDto, momentPayload, momentsAt, momentSource,
  validateMomentDay, visibleMoments,
} from "./facilityMomentsModel";
import { facilityCapacity } from "./facilityModel";
import { requireUid, validateIdentityRequest } from "./identity";
import { CompanyState } from "./logisticsContext";
import { assertLocalEnvironment } from "./localEnvironment";
import { readOffline, readOfflineStaff } from "./offlineEarnings";

/** FACILITY_MOMENTS_CONTRACT callables (LOCAL emulator only). Identity from Auth; moments are computed, never stored. */

function iso(ms: number): string { return new Date(ms).toISOString(); }
function dayRef(state: CompanyState, dayKey: string) { return state.companyRef.collection("facilityMoments").doc(dayKey); }

/** §2.1 inputs from existing server state, or null when the facility is not ready. Claimed ramps (FACILITY_CONTRACT §0.9,
 * 2 fixed ramps included) and the staff roster (role, in hireSeq order). Read phase only.
 */
async function readMomentFacility(tx: Transaction, db: Firestore, state: CompanyState): Promise<MomentFacility | null> {
  if (!state.economy) return null;
  // Rewards are LGC minor units at scale 2 (§2); any other economy fails closed.
  const { currency, scale } = state.economy.config;
  if (currency !== FACILITY_MOMENT_RULES.currency || scale !== FACILITY_MOMENT_RULES.scale) invalid();
  const facility = await readFacility(tx, db, state);
  if (!facility.ready) return null;
  const offline = await readOffline(tx, db, state, readOfflineStaff, facility);
  if (!offline.ready) invalid();
  const employees = offline.staff.ready ? offline.staff.employees : [];
  return { loadingDocks: facilityCapacity(facility.catalog, facility.facility.structures).loadingDocks,
    forkliftOperators: employees.filter(e => e.role === "forklift_operator").length, staff: employees.length };
}

/** §3 getMyFacilityMoments. Read-only: never writes the counter or a receipt. */
export async function readMyFacilityMoments(db: Firestore, auth: { uid: string } | undefined, data: unknown, clock: ServerClock = serverClock) {
  assertLocalEnvironment(process.env, true);
  const uid = requireUid(auth); validateIdentityRequest(data);
  try {
    return await db.runTransaction(async tx => {
      const state = await readFoundation(tx, db, uid);
      if (!state.companyData) invalid();
      const facility = await readMomentFacility(tx, db, state);
      const now = clockTime(clock), dayKey = momentDayKey(now);
      // A moment lasts 30 minutes, so it crosses at most one day boundary: today's and yesterday's counters hold every payment.
      const [today, yesterday] = await tx.getAll(dayRef(state, dayKey), dayRef(state, previousDayKey(dayKey)));
      const todayDay = validateMomentDay(today!.data()), yesterdayDay = validateMomentDay(yesterday!.data());
      const moments = facility === null ? [] : visibleMoments(momentsAt(state.companyId, facility, now),
        new Set([...todayDay.resolvedIds, ...yesterdayDay.resolvedIds]), todayDay.count);
      return { protocolVersion: 1, serverTime: iso(now), result: { policy: FACILITY_MOMENT_POLICY, dayKey, resolvedToday: todayDay.count,
        dailyLimit: FACILITY_MOMENT_RULES.dailyLimit, moments: moments.map(momentDto) } };
    }, { readOnly: true });
  } catch (error) {
    if (error instanceof CommandError) throw error;
    throw unexpectedReadError(error, "getMyFacilityMoments");
  }
}

/** §4 resolveFacilityMoment: a financial command; one idempotency key, never retried automatically by the client.
 * Order: facility ready → already paid → active now under the current state → daily limit → pay (LGC + XP in this transaction).
 */
export function resolveFacilityMomentCommand(db: Firestore, auth: { uid: string } | undefined, data: unknown, clock: ServerClock = serverClock) {
  const attempts = new WeakMap<Transaction, { state: CompanyState; facility: MomentFacility }>();
  return executeCommand(db, auth, data, {
    name: "resolveFacilityMoment", validate: momentPayload,
    async resolveCompany(tx, uid) {
      const state = await readFoundation(tx, db, uid);
      if (!state.economy) throw new CommandError("FACILITY_NOT_READY");
      const facility = await readMomentFacility(tx, db, state);
      if (facility === null) throw new CommandError("FACILITY_NOT_READY");
      attempts.set(tx, { state, facility });
      return state.companyId;
    },
    async apply(tx, _uid, { momentId }) {
      const { state, facility } = attempts.get(tx)!, economy = state.economy!;
      const source = momentSource(momentId);
      // Permanent source ids: a second payment is refused under any idempotency key, even after the moment ended.
      const paid = await tx.getAll(state.companyRef.collection("claims").doc(source),
        state.companyRef.collection("ledger").doc(operationId(state.companyId, source)));
      if (paid.some(doc => doc.exists)) throw new CommandError("MOMENT_ALREADY_RESOLVED");
      const now = clockTime(clock);
      const moment = momentById(state.companyId, facility, momentId, now);
      if (moment === null) throw new CommandError("MOMENT_NOT_ACTIVE");
      const ref = dayRef(state, momentDayKey(now)), day = validateMomentDay((await tx.get(ref)).data());
      if (day.count >= FACILITY_MOMENT_RULES.dailyLimit) throw new CommandError("MOMENT_DAILY_LIMIT");
      // Listed but unpaid: the counter and the claims disagree (fail closed).
      if (day.resolvedIds.includes(momentId)) invalid();
      const plan = planEconomyMutation(tx, state, economy.config, source, moment.rewardMinor, moment.rewardXp, "facility_moment");
      // DAILY_QUESTS_CONTRACT "İ10 eki": a paid moment is facility progress. Read before any write.
      const quests = await prepareDailyQuestProgress(tx, db, state, now);
      // Write phase: no further reads. No Company Score event (COMPANY_SCORE_CONTRACT).
      tx.set(ref, { schemaVersion: 1, resolvedIds: [...day.resolvedIds, momentId], count: day.count + 1 });
      const result = plan.apply();
      quests.apply({ kind: "facility" });
      // §4: the client shows the reward from this receipt only.
      return { momentId, type: moment.type, status: "resolved", rewardMinor: String(moment.rewardMinor), rewardXp: moment.rewardXp,
        currency: result.currency, scale: result.scale, balance: result.balance, xp: result.xp, level: result.level, resolvedToday: day.count + 1 };
    },
  });
}
