import { configHash, EconomyConfig } from "./economyModel";
import { FacilityCatalog, facilityCatalogHash } from "./facilityModel";
import { LOCAL_DEV_STAFF_VERSION } from "./facility";

/** Immutable in-source emulator fixture (STAFF_CONTRACT §2). UNAPPROVED CANDIDATE values from
 * docs/design/v2-ekonomi-tablosu.md §4 (level 1); levels 2–3 are new candidates. Not a Firestore write and
 * not a runtime default: callables read and validate the seeded Firestore document only.
 * Money is integer minor units (LGC scale 2): 3000 LGC = 300000.
 */
const level = (n: number, requiredLevel: number, hirePrice: number, salaryPerHour: number,
  effects: { prepLoadsPerHour?: number; rampLoadsPerHour?: number; offlineCapBonus?: number }) =>
  ({ level: n, requiredLevel, hirePrice, salaryPerHour,
    effects: { prepLoadsPerHour: 0, rampLoadsPerHour: 0, offlineCapBonus: 0, ...effects } });

export function devStaffCatalogDocument(economy: EconomyConfig, facility: FacilityCatalog): Record<string, unknown> {
  return {
    schemaVersion: 1, version: LOCAL_DEV_STAFF_VERSION, approval: "synthetic_emulator_only",
    economyVersion: economy.version, economyHash: configHash(economy),
    facilityCatalogVersion: facility.version, facilityCatalogHash: facilityCatalogHash(facility),
    maxStaffTotal: 16,
    roles: [
      { role: "warehouse_worker", specialty: "preparation",
        limit: { base: 2, perStructure: { extra_ramp: 0, waiting_area: 0, storage_section: 2 } },
        levels: [
          level(1, 2, 300000, 30000, { prepLoadsPerHour: 4 }),
          level(2, 5, 600000, 45000, { prepLoadsPerHour: 6 }),
          level(3, 8, 1000000, 60000, { prepLoadsPerHour: 8 }),
        ] },
      // One operator per forklift/ramp: base 1 = the fixed starter ramp, +1 per completed extra ramp.
      { role: "forklift_operator", specialty: "loading",
        limit: { base: 1, perStructure: { extra_ramp: 1, waiting_area: 0, storage_section: 0 } },
        levels: [
          level(1, 3, 400000, 45000, { rampLoadsPerHour: 6 }),
          level(2, 6, 800000, 65000, { rampLoadsPerHour: 8 }),
          level(3, 9, 1300000, 85000, { rampLoadsPerHour: 10 }),
        ] },
      { role: "warehouse_manager", specialty: "management",
        limit: { base: 1, perStructure: { extra_ramp: 0, waiting_area: 0, storage_section: 0 } },
        levels: [level(1, 6, 1500000, 90000, { offlineCapBonus: 1 })] },
    ],
  };
}
