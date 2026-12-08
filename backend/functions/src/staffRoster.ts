import { DocumentReference, Firestore, Transaction } from "firebase-admin/firestore";
import { invalid } from "./economyModel";
import { CompanyState } from "./logisticsContext";
import { NO_STAFF, OfflineRules, StaffCapacity } from "./offlineEarningsModel";
import { FacilityCatalog } from "./facilityModel";
import { Employee, StaffCatalog, staffCatalogHash, staffCapacity, validateStaffCatalog, validateStaffState } from "./staffModel";

/** Result of the STAFF read used by offline earnings and the staff callables. A null staff pin in the
 * offline rules means "no STAFF catalog": zero capacity and no hiring (STAFF_NOT_READY).
 */
export type StaffRead =
  | { ready: false; capacity: StaffCapacity }
  | { ready: true; capacity: StaffCapacity; catalog: StaffCatalog; ref: DocumentReference; exists: boolean;
      staffSeq: number; employees: Employee[] };

export function staffStateRef(state: CompanyState) { return state.companyRef.collection("staff").doc("state"); }

/** Reads v2StaffCatalog/{rules.staffCatalogVersion} (hash-pinned by the rules) and the company roster. */
export async function readStaffRoster(tx: Transaction, db: Firestore, state: CompanyState, rules: OfflineRules,
  facilityCatalog: FacilityCatalog): Promise<StaffRead> {
  if (rules.staffCatalogVersion === null) return { ready: false, capacity: NO_STAFF };
  if (!state.economy) invalid();
  const ref = staffStateRef(state);
  const [catalogDoc, doc] = await tx.getAll(db.collection("v2StaffCatalog").doc(rules.staffCatalogVersion), ref);
  const catalog = validateStaffCatalog(catalogDoc!.data(), rules.staffCatalogVersion, state.economy.config, facilityCatalog);
  if (staffCatalogHash(catalog) !== rules.staffCatalogHash) invalid();
  const roster = doc!.exists ? validateStaffState(doc!.data(), state.companyId, catalog) : { staffSeq: 0, employees: [] };
  return { ready: true, capacity: staffCapacity(catalog, roster.employees), catalog, ref, exists: doc!.exists, ...roster };
}
