import { createHash } from "node:crypto";
import { DocumentData, Timestamp } from "firebase-admin/firestore";
import { CommandError } from "./commands";
import { configHash, EconomyConfig, exact, invalid, safe, versionId } from "./economyModel";
import { digest } from "./logisticsModel";
import { FacilityCatalog, facilityCatalogHash, isClaimed, Structure, STRUCTURE_TYPES, StructureType } from "./facilityModel";
import { rampLoadsPerHour, StaffCapacity } from "./offlineEarningsModel";
import { catalogApproval } from "./runtimeEnvironment";

/** STAFF_CONTRACT v2.0 pure model: catalog, roster state, hire rules and aggregated capacity.
 * No Firestore, clock or randomness. Callers pass trusted server time in milliseconds.
 */
export const STAFF_ROLES = ["warehouse_worker", "forklift_operator", "warehouse_manager"] as const;
export type StaffRole = typeof STAFF_ROLES[number];
export const SPECIALTIES: Record<StaffRole, string> = {
  warehouse_worker: "preparation", forklift_operator: "loading", warehouse_manager: "management",
};
export const STAFF_EFFECT_KEYS = ["prepLoadsPerHour", "rampLoadsPerHour", "offlineCapBonus"] as const;
export type StaffEffects = Record<typeof STAFF_EFFECT_KEYS[number], number>;
/** The only nonzero effect each role may carry. */
const ROLE_EFFECT: Record<StaffRole, typeof STAFF_EFFECT_KEYS[number]> = {
  warehouse_worker: "prepLoadsPerHour", forklift_operator: "rampLoadsPerHour", warehouse_manager: "offlineCapBonus",
};
export const MAX_STAFF_TOTAL = 32;
export const MAX_STAFF_LEVELS = 5;
const MAX_EFFECT = 1000000;

export function validateStaffCatalog(data: DocumentData | undefined, version: string, economy: EconomyConfig, facility: FacilityCatalog) {
  exact(data, "schemaVersion,version,approval,economyVersion,economyHash,facilityCatalogVersion,facilityCatalogHash,maxStaffTotal,roles");
  if (data.schemaVersion !== 1 || data.version !== versionId(version) || data.approval !== catalogApproval() ||
      data.economyVersion !== economy.version || data.economyHash !== configHash(economy) ||
      data.facilityCatalogVersion !== facility.version || data.facilityCatalogHash !== facilityCatalogHash(facility)) invalid();
  const maxStaffTotal = safe(data.maxStaffTotal, MAX_STAFF_TOTAL);
  if (maxStaffTotal < 1) invalid();
  if (!Array.isArray(data.roles) || data.roles.length !== STAFF_ROLES.length) invalid();
  const levelsCount = economy.thresholds.length;
  const roles = (data.roles as unknown[]).map((entry, index) => {
    exact(entry as DocumentData, "role,specialty,limit,levels");
    const r = entry as DocumentData, role = STAFF_ROLES[index]!;
    if (r.role !== role || r.specialty !== SPECIALTIES[role]) invalid();
    exact(r.limit, "base,perStructure");
    exact(r.limit.perStructure, STRUCTURE_TYPES.join(","));
    const perStructure = {} as Record<StructureType, number>;
    for (const type of STRUCTURE_TYPES) perStructure[type] = safe(r.limit.perStructure[type], MAX_STAFF_TOTAL);
    const limit = { base: safe(r.limit.base, MAX_STAFF_TOTAL), perStructure };
    if (!Array.isArray(r.levels) || r.levels.length < 1 || r.levels.length > MAX_STAFF_LEVELS) invalid();
    let previousRequired = 1;
    const levels = (r.levels as unknown[]).map((levelEntry, i) => {
      exact(levelEntry as DocumentData, "level,requiredLevel,hirePrice,salaryPerHour,effects");
      const l = levelEntry as DocumentData;
      if (l.level !== i + 1) invalid();
      const requiredLevel = safe(l.requiredLevel, levelsCount);
      if (requiredLevel < previousRequired) invalid();
      previousRequired = requiredLevel;
      const hirePrice = safe(l.hirePrice, economy.maxBalance), salaryPerHour = safe(l.salaryPerHour, economy.maxBalance);
      if (hirePrice < 1 || salaryPerHour < 1) invalid();
      exact(l.effects, STAFF_EFFECT_KEYS.join(","));
      const effects = {} as StaffEffects;
      for (const key of STAFF_EFFECT_KEYS) {
        effects[key] = safe(l.effects[key], key === "offlineCapBonus" ? 1 : MAX_EFFECT);
        if (key === ROLE_EFFECT[role] ? effects[key] < 1 : effects[key] !== 0) invalid();
      }
      return { level: i + 1, requiredLevel, hirePrice, salaryPerHour, effects };
    });
    return { role, specialty: SPECIALTIES[role], limit, levels };
  });
  return { schemaVersion: 1, version, approval: catalogApproval(), economyVersion: economy.version, economyHash: configHash(economy),
    facilityCatalogVersion: facility.version, facilityCatalogHash: facilityCatalogHash(facility), maxStaffTotal, roles };
}
export type StaffCatalog = ReturnType<typeof validateStaffCatalog>;
export function staffCatalogHash(catalog: StaffCatalog): string { return digest(catalog); }
export function roleDef(catalog: StaffCatalog, role: StaffRole) { return catalog.roles.find(r => r.role === role)!; }
/** The hire a company can make first (OFFLINE_EARNINGS_CONTRACT §7): the lowest required level, then the lowest price. */
export function firstHire(catalog: StaffCatalog): { requiredLevel: number; priceMinor: string } {
  const first = catalog.roles.map(r => r.levels[0]!)
    .reduce((a, b) => (b.requiredLevel < a.requiredLevel || (b.requiredLevel === a.requiredLevel && b.hirePrice < a.hirePrice) ? b : a));
  return { requiredLevel: first.requiredLevel, priceMinor: String(first.hirePrice) };
}
export function levelDef(catalog: StaffCatalog, role: StaffRole, level: number) { return roleDef(catalog, role).levels.find(l => l.level === level); }

export function staffIdFor(companyId: string, hireSeq: number): string {
  return `st_${createHash("sha256").update(`${companyId}:${safe(hireSeq)}`).digest("hex").slice(0, 24)}`;
}
export function staffSourceId(staffId: string): string { return `staff_hire_${staffId}`; }

export type Employee = {
  staffId: string; hireSeq: number; role: StaffRole; specialty: string; level: number;
  hirePrice: number; salaryPerHour: number; hiredAt: Timestamp; sourceId: string;
};
export function employeeRecord(e: Employee): DocumentData {
  return { staffId: e.staffId, hireSeq: e.hireSeq, role: e.role, specialty: e.specialty, level: e.level,
    hirePrice: e.hirePrice, salaryPerHour: e.salaryPerHour, hiredAt: e.hiredAt, sourceId: e.sourceId };
}

/** Strict roster. Every employee is re-proven against its deterministic id and the pinned catalog. */
export function validateStaffState(data: DocumentData | undefined, companyId: string, catalog: StaffCatalog) {
  exact(data, "schemaVersion,companyId,catalogVersion,catalogHash,staffSeq,employees,createdAt,updatedAt");
  if (data.schemaVersion !== 1 || data.companyId !== companyId || data.catalogVersion !== catalog.version ||
      data.catalogHash !== staffCatalogHash(catalog) || !(data.createdAt instanceof Timestamp) || !(data.updatedAt instanceof Timestamp)) invalid();
  const staffSeq = safe(data.staffSeq);
  if (!Array.isArray(data.employees) || data.employees.length > catalog.maxStaffTotal) invalid();
  let previous = 0;
  const employees = (data.employees as unknown[]).map((entry): Employee => {
    exact(entry as DocumentData, "staffId,hireSeq,role,specialty,level,hirePrice,salaryPerHour,hiredAt,sourceId");
    const e = entry as DocumentData;
    const hireSeq = safe(e.hireSeq, staffSeq);
    if (hireSeq <= previous || !(STAFF_ROLES as readonly unknown[]).includes(e.role) || !(e.hiredAt instanceof Timestamp)) invalid();
    previous = hireSeq;
    const role = e.role as StaffRole, def = levelDef(catalog, role, e.level as number);
    const staffId = staffIdFor(companyId, hireSeq);
    if (!def || e.staffId !== staffId || e.specialty !== SPECIALTIES[role] || e.hirePrice !== def.hirePrice ||
        e.salaryPerHour !== def.salaryPerHour || e.sourceId !== staffSourceId(staffId)) invalid();
    return { staffId, hireSeq, role, specialty: SPECIALTIES[role], level: def.level, hirePrice: def.hirePrice,
      salaryPerHour: def.salaryPerHour, hiredAt: e.hiredAt, sourceId: e.sourceId };
  });
  return { staffSeq, employees };
}

/** Aggregates the roster into the offline-model capacity (STAFF_CONTRACT §5). */
export function staffCapacity(catalog: StaffCatalog, employees: Pick<Employee, "role" | "level">[]): StaffCapacity {
  const capacity: StaffCapacity = { prepLoadsPerHour: 0, forkliftLoadsPerHour: [], salaryPerHour: 0, capBonus: false };
  for (const e of employees) {
    const def = levelDef(catalog, e.role, e.level);
    if (!def) invalid();
    capacity.prepLoadsPerHour = safe(capacity.prepLoadsPerHour + def.effects.prepLoadsPerHour);
    capacity.salaryPerHour = safe(capacity.salaryPerHour + def.salaryPerHour);
    if (def.effects.rampLoadsPerHour > 0) capacity.forkliftLoadsPerHour.push(def.effects.rampLoadsPerHour);
    if (def.effects.offlineCapBonus === 1) capacity.capBonus = true;
  }
  return capacity;
}

/** Role headcount limit from claimed structures only (FACILITY_CONTRACT §0.9). A claimed structure cannot be removed, so it never shrinks. */
export function roleLimit(catalog: StaffCatalog, role: StaffRole, structures: Pick<Structure, "type" | "xpClaimed">[]): number {
  const { base, perStructure } = roleDef(catalog, role).limit;
  let limit = base;
  for (const s of structures) if (isClaimed(s)) limit += perStructure[s.type];
  return safe(limit);
}

export type HireCode = "STAFF_LOCKED" | "STAFF_LIMIT_REACHED" | "INSUFFICIENT_FUNDS";
/** Contract §6 step 6 and 8, in that order. Unknown role/level is INVALID_ARGUMENT. */
export function checkHire(catalog: StaffCatalog, employees: Pick<Employee, "role">[], structures: Pick<Structure, "type" | "xpClaimed">[],
  role: StaffRole, level: number, companyLevel: number, balance: number): { code: HireCode | null; def: NonNullable<ReturnType<typeof levelDef>> } {
  const def = levelDef(catalog, role, level);
  if (!def) throw new CommandError("INVALID_ARGUMENT");
  if (def.requiredLevel > companyLevel) return { code: "STAFF_LOCKED", def };
  const hired = employees.filter(e => e.role === role).length;
  if (hired >= roleLimit(catalog, role, structures) || employees.length >= catalog.maxStaffTotal) return { code: "STAFF_LIMIT_REACHED", def };
  if (balance < def.hirePrice) return { code: "INSUFFICIENT_FUNDS", def };
  return { code: null, def };
}

export function effectsDto(effects: StaffEffects): Record<string, number> {
  return Object.fromEntries(STAFF_EFFECT_KEYS.filter(k => effects[k] !== 0).map(k => [k, effects[k]]));
}
/** Display totals: ramp loads count only the best operators that have a ramp. */
export function staffTotals(capacity: StaffCapacity, ramps: number) {
  const ramp = rampLoadsPerHour(capacity.forkliftLoadsPerHour, ramps);
  return { salaryPerHour: String(capacity.salaryPerHour), prepLoadsPerHour: capacity.prepLoadsPerHour,
    rampLoadsPerHour: ramp.loadsPerHour, activeForklifts: ramp.activeForklifts, offlineCapBonus: capacity.capBonus };
}

function seq(value: unknown): number {
  if (typeof value !== "number" || !Number.isSafeInteger(value) || value < 0) throw new CommandError("INVALID_ARGUMENT");
  return value;
}
export function hirePayload(payload: unknown): { role: StaffRole; level: number; staffSeq: number } {
  const p = payload as DocumentData;
  if (typeof p !== "object" || p === null || Object.keys(p).sort().join(",") !== "level,role,staffSeq" ||
      !(STAFF_ROLES as readonly unknown[]).includes(p.role)) throw new CommandError("INVALID_ARGUMENT");
  const level = seq(p.level);
  if (level < 1 || level > MAX_STAFF_LEVELS) throw new CommandError("INVALID_ARGUMENT");
  return { role: p.role as StaffRole, level, staffSeq: seq(p.staffSeq) };
}
export function firePayload(payload: unknown): { staffId: string; staffSeq: number } {
  const p = payload as DocumentData;
  if (typeof p !== "object" || p === null || Object.keys(p).sort().join(",") !== "staffId,staffSeq" ||
      typeof p.staffId !== "string" || !/^st_[a-f0-9]{24}$/.test(p.staffId)) throw new CommandError("INVALID_ARGUMENT");
  return { staffId: p.staffId, staffSeq: seq(p.staffSeq) };
}
