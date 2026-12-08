import { FieldValue, Firestore, Timestamp, Transaction } from "firebase-admin/firestore";
import { CommandError, executeCommand, Json } from "./commands";
import { readFoundation } from "./company";
import { clockTime, ServerClock, serverClock } from "./contractModel";
import { planEconomyMutation } from "./economy";
import { invalid } from "./economyModel";
import { facilityCapacity } from "./facilityModel";
import { assertSourceUnused } from "./facility";
import { requireUid, validateIdentityRequest } from "./identity";
import { CompanyState } from "./logisticsContext";
import { assertLocalEnvironment } from "./localEnvironment";
import { accrualInput, readOffline, ReadyOffline } from "./offlineEarnings";
import { rebaseOffline } from "./offlineEarningsModel";
import {
  checkHire, effectsDto, Employee, employeeRecord, firePayload, hirePayload, roleLimit, staffCatalogHash, staffIdFor, staffSourceId, staffTotals,
} from "./staffModel";

/** STAFF_CONTRACT v2.0 callables (LOCAL emulator only). Identity from Auth; money integer minor units. */
type ReadyStaff = ReadyOffline & { staff: Extract<ReadyOffline["staff"], { ready: true }> };
function staffReady(loaded: Awaited<ReturnType<typeof readOffline>>): loaded is ReadyStaff {
  return loaded.ready && loaded.staff.ready;
}

function iso(ms: number): string { return new Date(ms).toISOString(); }

/** Freezes the old window into pending (STAFF_CONTRACT §4) and writes the new roster. Write phase only. */
function writeRebasedRoster(tx: Transaction, state: CompanyState, loaded: ReadyStaff, nowMs: number, employees: Employee[], staffSeq: number) {
  const rebased = rebaseOffline(accrualInput(loaded, nowMs)), timestamp = FieldValue.serverTimestamp();
  tx.update(loaded.ref, { anchorAt: Timestamp.fromMillis(rebased.anchorMs), pendingMinor: rebased.pendingMinor,
    pendingCreditedMs: rebased.pendingCreditedMs, updatedAt: timestamp });
  const { staff } = loaded;
  if (staff.exists) tx.update(staff.ref, { staffSeq, employees: employees.map(employeeRecord), updatedAt: timestamp });
  else {
    tx.create(staff.ref, { schemaVersion: 1, companyId: state.companyId, catalogVersion: staff.catalog.version,
      catalogHash: staffCatalogHash(staff.catalog), staffSeq, employees: employees.map(employeeRecord), createdAt: timestamp, updatedAt: timestamp });
  }
}

function staffCommand<P extends { [key: string]: string | number } & { staffSeq: number }>(db: Firestore, auth: { uid: string } | undefined, data: unknown,
  name: string, validate: (payload: unknown) => P,
  apply: (tx: Transaction, state: CompanyState, loaded: ReadyStaff, payload: P) => Promise<Json>) {
  const attempts = new WeakMap<Transaction, { state: CompanyState; loaded: ReadyStaff }>();
  return executeCommand(db, auth, data, {
    name, validate,
    async resolveCompany(tx, uid) {
      const state = await readFoundation(tx, db, uid);
      if (!state.economy) throw new CommandError("STAFF_NOT_READY");
      const loaded = await readOffline(tx, db, state);
      if (!staffReady(loaded)) throw new CommandError("STAFF_NOT_READY");
      attempts.set(tx, { state, loaded });
      return state.companyId;
    },
    async apply(tx, _uid, payload) {
      const { state, loaded } = attempts.get(tx)!;
      if (payload.staffSeq !== loaded.staff.staffSeq) throw new CommandError("STAFF_STALE");
      return apply(tx, state, loaded, payload);
    },
  });
}

export function hireStaffCommand(db: Firestore, auth: { uid: string } | undefined, data: unknown, clock: ServerClock = serverClock) {
  return staffCommand(db, auth, data, "hireStaff", hirePayload, async (tx, state, loaded, { role, level, staffSeq }) => {
    const economy = state.economy!, hireSeq = staffSeq + 1;
    const staffId = staffIdFor(state.companyId, hireSeq), sourceId = staffSourceId(staffId);
    // Uniqueness reads precede the trusted clock and every write.
    await assertSourceUnused(tx, state, sourceId);
    const now = clockTime(clock);
    const check = checkHire(loaded.staff.catalog, loaded.staff.employees, loaded.facility.facility.structures, role, level,
      economy.level, economy.balance, now);
    if (check.code !== null) throw new CommandError(check.code);
    const spending = planEconomyMutation(tx, state, economy.config, sourceId, -check.def.hirePrice, 0, "staff_hire");
    const employee: Employee = { staffId, hireSeq, role, specialty: loaded.staff.catalog.roles.find(r => r.role === role)!.specialty,
      level, hirePrice: check.def.hirePrice, salaryPerHour: check.def.salaryPerHour, hiredAt: Timestamp.fromMillis(now), sourceId };
    // Write phase: rebase with the old roster first, then the new roster and the debit.
    writeRebasedRoster(tx, state, loaded, now, [...loaded.staff.employees, employee], hireSeq);
    const paid = spending.apply();
    return { staffId, role, specialty: employee.specialty, level, hirePrice: String(check.def.hirePrice),
      salaryPerHour: String(check.def.salaryPerHour), hiredAt: iso(now), staffSeq: hireSeq,
      currency: paid.currency, scale: paid.scale, balance: paid.balance, operationId: paid.operationId };
  });
}

export function fireStaffCommand(db: Firestore, auth: { uid: string } | undefined, data: unknown, clock: ServerClock = serverClock) {
  return staffCommand(db, auth, data, "fireStaff", firePayload, async (tx, state, loaded, { staffId, staffSeq }) => {
    const remaining = loaded.staff.employees.filter(e => e.staffId !== staffId);
    if (remaining.length === loaded.staff.employees.length) throw new CommandError("STAFF_NOT_FOUND");
    const now = clockTime(clock);
    // No refund, severance or ledger row (STAFF_CONTRACT §7).
    writeRebasedRoster(tx, state, loaded, now, remaining, staffSeq + 1);
    return { staffId, status: "fired", staffSeq: staffSeq + 1 };
  });
}

/** Shared read-only loader for both staff reads. Never rebases, materializes or writes a receipt. */
async function readStaffView<T>(db: Firestore, auth: { uid: string } | undefined, data: unknown, clock: ServerClock,
  build: (state: CompanyState, loaded: ReadyStaff, nowMs: number) => T) {
  assertLocalEnvironment(process.env, true);
  const uid = requireUid(auth); validateIdentityRequest(data);
  try {
    return await db.runTransaction(async tx => {
      const state = await readFoundation(tx, db, uid);
      const loaded = state.economy ? await readOffline(tx, db, state) : null;
      const now = clockTime(clock);
      if (!loaded || !staffReady(loaded)) return { protocolVersion: 1, serverTime: iso(now),
        result: { hasCompany: !!state.companyData, economyReady: !!state.economy, staffReady: false } };
      const { currency, scale } = state.economy!.config;
      return { protocolVersion: 1, serverTime: iso(now), result: {
        hasCompany: true, economyReady: true, staffReady: true, catalogVersion: loaded.staff.catalog.version, staffSeq: loaded.staff.staffSeq,
        ...build(state, loaded, now), currency, scale } };
    }, { readOnly: true });
  } catch (error) {
    if (error instanceof CommandError) throw error;
    throw new CommandError("INTERNAL");
  }
}
function rolesSummary(loaded: ReadyStaff, nowMs: number) {
  const { catalog, employees } = loaded.staff, structures = loaded.facility.facility.structures;
  return catalog.roles.map(r => ({ role: r.role, specialty: r.specialty, hired: employees.filter(e => e.role === r.role).length,
    limit: roleLimit(catalog, r.role, structures, nowMs) }));
}

export function readMyStaff(db: Firestore, auth: { uid: string } | undefined, data: unknown, clock: ServerClock = serverClock) {
  return readStaffView(db, auth, data, clock, (_state, loaded, now) => {
    const { catalog, employees, capacity } = loaded.staff;
    const ramps = facilityCapacity(loaded.facility.catalog, loaded.facility.facility.structures, now).loadingDocks;
    return {
      employees: employees.map(e => {
        const def = catalog.roles.find(r => r.role === e.role)!.levels.find(l => l.level === e.level);
        if (!def) invalid();
        return { staffId: e.staffId, role: e.role, specialty: e.specialty, level: e.level, salaryPerHour: String(e.salaryPerHour),
          effects: effectsDto(def.effects), hiredAt: e.hiredAt.toDate().toISOString() };
      }),
      roles: rolesSummary(loaded, now), totalHired: employees.length, maxStaffTotal: catalog.maxStaffTotal,
      totals: staffTotals(capacity, ramps),
    };
  });
}

export function readStaffHiringOptions(db: Firestore, auth: { uid: string } | undefined, data: unknown, clock: ServerClock = serverClock) {
  return readStaffView(db, auth, data, clock, (state, loaded, now) => {
    const economy = state.economy!, { catalog, employees } = loaded.staff, structures = loaded.facility.facility.structures;
    const summary = rolesSummary(loaded, now);
    return {
      companyLevel: economy.level, balance: String(economy.balance), totalHired: employees.length, maxStaffTotal: catalog.maxStaffTotal,
      roles: catalog.roles.map((r, i) => ({ ...summary[i]!, options: r.levels.map(l => {
        const { code } = checkHire(catalog, employees, structures, r.role, l.level, economy.level, economy.balance, now);
        const blockedReason = code === "STAFF_LOCKED" ? "locked" : code === "STAFF_LIMIT_REACHED" ? "limit_reached" :
          code === "INSUFFICIENT_FUNDS" ? "insufficient_funds" : null;
        return { level: l.level, requiredLevel: l.requiredLevel, hirePrice: String(l.hirePrice), salaryPerHour: String(l.salaryPerHour),
          effects: effectsDto(l.effects), canHire: code === null, blockedReason };
      }) })),
    };
  });
}
