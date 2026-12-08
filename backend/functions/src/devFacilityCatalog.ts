import { configHash, EconomyConfig } from "./economyModel";
import { FacilityCatalog, facilityCatalogHash } from "./facilityModel";
import { LOCAL_DEV_FACILITY_VERSION, LOCAL_DEV_OFFLINE_RULES_V2, LOCAL_DEV_OFFLINE_RULES_VERSION } from "./facility";
import { StaffCatalog, staffCatalogHash } from "./staffModel";

/** Immutable in-source emulator fixtures (FACILITY_CONTRACT §2/§3, OFFLINE_EARNINGS_CONTRACT §2).
 * UNAPPROVED CANDIDATE values from docs/design/v2-ekonomi-tablosu.md. Not a Firestore write and not a
 * runtime default: callables read and validate the seeded Firestore documents only.
 */
/** Price unit: one early-game delivery = typical R1 net earning 3100 LGC = 310000 minor
 * (v2-ekonomi-tablosu.md §2). Tier 1 is the owner decision; tier n = n × tier 1 (candidate).
 */
export const DELIVERY_NET_UNIT_MINOR = 310000;
const MINUTE_MS = 60000;
export function devFacilityCatalogDocument(economy: EconomyConfig): Record<string, unknown> {
  const tiers = (levels: number[], deliveries: number, minutes: number) => levels.map((requiredLevel, i) =>
    ({ ordinal: i + 1, requiredLevel, price: (i + 1) * deliveries * DELIVERY_NET_UNIT_MINOR, durationMs: (i + 1) * minutes * MINUTE_MS, xp: 30 }));
  const none = { loadingDocks: 0, rampLoadsPerHour: 0, queueSlots: 0, arrivalPerHour: 0, storageUnits: 0, feePerLoadBonus: 0 };
  return {
    schemaVersion: 1, version: LOCAL_DEV_FACILITY_VERSION, approval: "synthetic_emulator_only",
    economyVersion: economy.version, economyHash: configHash(economy), rulesVersion: economy.rulesVersion,
    plotId: "starter_12x12",
    grid: { width: 12, height: 12 },
    fixed: [
      { fixedId: "starter_building", type: "building", x: 0, y: 4, w: 5, h: 4 },
      { fixedId: "starter_ramp", type: "ramp", x: 5, y: 5, w: 3, h: 2 },
    ],
    zones: {
      dock: [{ x: 5, y: 0, w: 3, h: 12 }],
      yard: [{ x: 8, y: 0, w: 4, h: 12 }],
      storage: [{ x: 0, y: 0, w: 5, h: 4 }, { x: 0, y: 8, w: 5, h: 4 }],
    },
    maxConstructionQueue: 1,
    cancelRefundBps: 5000,
    adCancelRefund: { refundBps: 10000, dailyLimit: 3 },
    structures: [
      { type: "extra_ramp", zone: "dock", footprint: { w: 3, h: 2 }, allowedRotations: [0, 180],
        effects: { ...none, loadingDocks: 1, rampLoadsPerHour: 6 }, tiers: tiers([3, 6, 9], 5, 10) },
      { type: "waiting_area", zone: "yard", footprint: { w: 4, h: 3 }, allowedRotations: [0, 90, 180, 270],
        effects: { ...none, queueSlots: 2, arrivalPerHour: 3 }, tiers: tiers([1, 5, 8], 3, 5) },
      { type: "storage_section", zone: "storage", footprint: { w: 4, h: 4 }, allowedRotations: [0, 90, 180, 270],
        effects: { ...none, storageUnits: 50, feePerLoadBonus: 10000 }, tiers: tiers([4, 7], 8, 30) },
    ],
  };
}

/** With a staff catalog: lc_dev_offline_v3 pinning it (STAFF_CONTRACT). Without: the pre-STAFF lc_dev_offline_v2
 * whose null pin means zero staff and zero production. Every other value is identical.
 */
export function devOfflineRulesDocument(economy: EconomyConfig, facility: FacilityCatalog, staff: StaffCatalog | null = null): Record<string, unknown> {
  return {
    schemaVersion: 1, version: staff ? LOCAL_DEV_OFFLINE_RULES_VERSION : LOCAL_DEV_OFFLINE_RULES_V2, approval: "synthetic_emulator_only",
    economyVersion: economy.version, economyHash: configHash(economy),
    facilityCatalogVersion: facility.version, facilityCatalogHash: facilityCatalogHash(facility),
    staffCatalogVersion: staff ? staff.version : null, staffCatalogHash: staff ? staffCatalogHash(staff) : null,
    policy: "offline_facility_v1",
    baseArrivalPerHour: 6, baseFeePerLoad: 50000, baseCapMs: 14400000, managerCapBonusMs: 14400000, premiumCapBonusMs: 0,
    minClaimWindowMs: 60000, maxClaimMinor: Math.min(economy.maxBalance, 10000000),
  };
}
