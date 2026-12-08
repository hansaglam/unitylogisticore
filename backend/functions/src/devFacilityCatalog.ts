import { configHash, EconomyConfig } from "./economyModel";
import { FacilityCatalog, facilityCatalogHash } from "./facilityModel";
import { LOCAL_DEV_FACILITY_VERSION, LOCAL_DEV_OFFLINE_RULES_NO_STAFF, LOCAL_DEV_OFFLINE_RULES_VERSION } from "./facility";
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
const rect = (x: number, y: number, w: number, h: number) => ({ x, y, w, h });
/** FACILITY_CONTRACT §0.3 geometry. Cell = 2 m; 30x22 plot; south dock face. */
export function devFacilityCatalogDocument(economy: EconomyConfig): Record<string, unknown> {
  const tiers = (levels: number[], deliveries: number, minutes: number) => levels.map((requiredLevel, i) =>
    ({ ordinal: i + 1, requiredLevel, price: (i + 1) * deliveries * DELIVERY_NET_UNIT_MINOR, durationMs: (i + 1) * minutes * MINUTE_MS, xp: 30 }));
  return {
    schemaVersion: 2, version: LOCAL_DEV_FACILITY_VERSION, approval: "synthetic_emulator_only",
    economyVersion: economy.version, economyHash: configHash(economy), rulesVersion: economy.rulesVersion,
    plotId: "starter_30x22",
    grid: { width: 30, height: 22 },
    cellMeters: 2,
    // Interim: the company has no start city yet (open question); the emulator dev contracts start in izmir.
    starterCityId: "izmir",
    building: rect(5, 1, 12, 8),
    dockFace: "south",
    dockSlots: [1, 2, 3, 4, 5].map(slot => ({ slot, ramp: rect(4 + 2 * slot, 9, 2, 2), bay: rect(4 + 2 * slot, 11, 2, 8),
      waiting: rect(17 + 2 * slot, 11, 2, 8), fixed: slot <= 2 })),
    coldRoomSlot: rect(1, 2, 4, 6),
    closedZones: [
      { zoneId: "truck_lane", ...rect(0, 19, 30, 2) },
      { zoneId: "dock_apron", ...rect(5, 11, 12, 8) },
      { zoneId: "waiting_yard", ...rect(19, 11, 10, 8) },
    ],
    maxConstructionQueue: 1,
    cancelRefundBps: 5000,
    adCancelRefund: { refundBps: 10000, dailyLimit: 3 },
    structures: [
      // Tier 1 = owner decision (~5 deliveries, 10 min); tier n = n x tier 1.
      { type: "extra_ramp", effects: { loadingDocks: 1, queueSlots: 1, coldRoom: 0 }, tiers: tiers([3, 6, 9], 5, 10) },
      // CANDIDATE (v2-ekonomi-tablosu.md §3): ~8 deliveries, 30 min, level 4.
      { type: "cold_room", effects: { loadingDocks: 0, queueSlots: 0, coldRoom: 1 }, tiers: tiers([4], 8, 30) },
    ],
  };
}

/** With a staff catalog: lc_dev_offline_v4 pinning it (STAFF_CONTRACT). Without: a test-only null-pin document
 * (zero staff, zero production) that is never seeded. Every other value is identical.
 * Arrivals: 0 + 3 per queue slot (2 slots = 6/h, the v2 base; 5 slots = 15/h).
 */
export function devOfflineRulesDocument(economy: EconomyConfig, facility: FacilityCatalog, staff: StaffCatalog | null = null): Record<string, unknown> {
  return {
    schemaVersion: 1, version: staff ? LOCAL_DEV_OFFLINE_RULES_VERSION : LOCAL_DEV_OFFLINE_RULES_NO_STAFF, approval: "synthetic_emulator_only",
    economyVersion: economy.version, economyHash: configHash(economy),
    facilityCatalogVersion: facility.version, facilityCatalogHash: facilityCatalogHash(facility),
    staffCatalogVersion: staff ? staff.version : null, staffCatalogHash: staff ? staffCatalogHash(staff) : null,
    policy: "offline_facility_v1",
    baseArrivalPerHour: 0, arrivalPerQueueSlot: 3, baseFeePerLoad: 50000, baseCapMs: 14400000, managerCapBonusMs: 14400000, premiumCapBonusMs: 0,
    minClaimWindowMs: 60000, maxClaimMinor: Math.min(economy.maxBalance, 10000000),
  };
}
