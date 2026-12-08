import { configHash, EconomyConfig } from "./economyModel";
import { FacilityCatalog, facilityCatalogHash } from "./facilityModel";
import { LOCAL_DEV_FACILITY_VERSION, LOCAL_DEV_OFFLINE_RULES_VERSION } from "./facility";

/** Immutable in-source emulator fixtures (FACILITY_CONTRACT §2/§3, OFFLINE_EARNINGS_CONTRACT §2).
 * UNAPPROVED CANDIDATE values from docs/design/v2-ekonomi-tablosu.md. Not a Firestore write and not a
 * runtime default: callables read and validate the seeded Firestore documents only.
 */
export function devFacilityCatalogDocument(economy: EconomyConfig): Record<string, unknown> {
  const tiers = (rows: [number, number, number][]) => rows.map(([requiredLevel, price, durationMs], i) =>
    ({ ordinal: i + 1, requiredLevel, price, durationMs, xp: 30 }));
  const none = { loadingDocks: 0, rampLoadsPerHour: 0, queueSlots: 0, arrivalPerHour: 0, storageUnits: 0, feePerLoadBonus: 0 };
  return {
    schemaVersion: 1, version: LOCAL_DEV_FACILITY_VERSION, approval: "synthetic_emulator_only",
    economyVersion: economy.version, economyHash: configHash(economy), rulesVersion: economy.rulesVersion,
    grid: { width: 16, height: 12 },
    fixed: [
      { fixedId: "starter_building", type: "building", x: 0, y: 4, w: 6, h: 4 },
      { fixedId: "starter_ramp", type: "ramp", x: 6, y: 0, w: 2, h: 3 },
    ],
    zones: {
      dock: [{ x: 6, y: 0, w: 2, h: 12 }],
      yard: [{ x: 8, y: 0, w: 8, h: 12 }],
      storage: [{ x: 0, y: 0, w: 6, h: 4 }, { x: 0, y: 8, w: 6, h: 4 }],
    },
    maxConstructionQueue: 1,
    cancelRefundBps: 10000,
    structures: [
      { type: "extra_ramp", zone: "dock", footprint: { w: 2, h: 3 }, allowedRotations: [0, 180],
        effects: { ...none, loadingDocks: 1, rampLoadsPerHour: 6 },
        tiers: tiers([[3, 1500000, 90000], [6, 4000000, 900000], [9, 9000000, 3600000]]) },
      { type: "waiting_area", zone: "yard", footprint: { w: 3, h: 2 }, allowedRotations: [0, 90, 180, 270],
        effects: { ...none, queueSlots: 2, arrivalPerHour: 3 },
        tiers: tiers([[1, 500000, 30000], [5, 1800000, 300000], [8, 4500000, 1800000]]) },
      { type: "storage_section", zone: "storage", footprint: { w: 3, h: 3 }, allowedRotations: [0, 90, 180, 270],
        effects: { ...none, storageUnits: 50, feePerLoadBonus: 10000 },
        tiers: tiers([[4, 2000000, 120000], [7, 5000000, 1200000], [10, 11000000, 5400000]]) },
    ],
  };
}

export function devOfflineRulesDocument(economy: EconomyConfig, facility: FacilityCatalog): Record<string, unknown> {
  return {
    schemaVersion: 1, version: LOCAL_DEV_OFFLINE_RULES_VERSION, approval: "synthetic_emulator_only",
    economyVersion: economy.version, economyHash: configHash(economy),
    facilityCatalogVersion: facility.version, facilityCatalogHash: facilityCatalogHash(facility),
    // STAFF (Day 5–6) not implemented: null pin means zero headcount and zero production.
    staffCatalogVersion: null, staffCatalogHash: null,
    policy: "offline_facility_v1",
    baseArrivalPerHour: 6, baseFeePerLoad: 50000, baseCapMs: 14400000, managerCapBonusMs: 14400000, premiumCapBonusMs: 0,
    minClaimWindowMs: 60000, maxClaimMinor: Math.min(economy.maxBalance, 10000000),
  };
}
