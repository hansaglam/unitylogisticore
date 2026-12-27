import { configHash, EconomyConfig } from "./economyModel";
import { FacilityCatalog, facilityCatalogHash } from "./facilityModel";
import { LOCAL_DEV_FACILITY_VERSION, LOCAL_DEV_OFFLINE_RULES_NO_STAFF, LOCAL_DEV_OFFLINE_RULES_VERSION } from "./facility";
import { StaffCatalog, staffCatalogHash } from "./staffModel";
import { catalogApproval } from "./runtimeEnvironment";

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
/** FACILITY_CONTRACT §0.3 geometry (v3.1). Cell = 2 m; 46x24 plot; south dock face; ramp pitch 4 cells;
 * one wing per extra ramp; entry/exit lanes end at the west gate.
 */
export function devFacilityCatalogDocument(economy: EconomyConfig): Record<string, unknown> {
  // Prices: tier n = n x 5 deliveries (tier 1 owner decision; tiers 2-3 candidate). Durations: 9 December owner decision.
  const tier = (ordinal: number, requiredLevel: number, deliveries: number, minutes: number) =>
    ({ ordinal, requiredLevel, price: deliveries * DELIVERY_NET_UNIT_MINOR, durationMs: minutes * MINUTE_MS, xp: 30 });
  return {
    schemaVersion: 3, version: LOCAL_DEV_FACILITY_VERSION, approval: catalogApproval(),
    economyVersion: economy.version, economyHash: configHash(economy), rulesVersion: economy.rulesVersion,
    plotId: "starter_46x24",
    grid: { width: 46, height: 24 },
    cellMeters: 2,
    // 9 December decision: everyone starts in Ankara in v2.0; city choice comes in v2.2.
    starterCityId: "ankara",
    building: rect(17, 1, 12, 8),
    dockFace: "south",
    gate: rect(0, 19, 1, 4),
    dockSlots: [1, 2, 3, 4, 5].map(slot => ({ slot, wing: slot <= 2 ? null : rect(17 + 4 * slot, 3, 4, 6),
      ramp: rect(18 + 4 * slot, 9, 2, 2), bay: rect(18 + 4 * slot, 11, 2, 8), waiting: rect(22 - 4 * slot, 11, 2, 8), fixed: slot <= 2 })),
    coldRoomSlot: rect(13, 2, 4, 6),
    closedZones: [
      { zoneId: "entry_lane", ...rect(0, 19, 45, 2) },
      { zoneId: "exit_lane", ...rect(0, 21, 45, 2) },
      { zoneId: "waiting_yard", ...rect(2, 11, 18, 8) },
      { zoneId: "dock_apron", ...rect(20, 11, 25, 8) },
    ],
    maxConstructionQueue: 1,
    cancelRefundBps: 5000,
    adCancelRefund: { refundBps: 10000, dailyLimit: 3 },
    structures: [
      { type: "extra_ramp", effects: { loadingDocks: 1, queueSlots: 1, coldRoom: 0 },
        tiers: [tier(1, 3, 5, 3), tier(2, 6, 10, 15), tier(3, 9, 15, 45)] },
      // CANDIDATE price (v2-ekonomi-tablosu.md §3): ~8 deliveries = 24800 LGC, level 4; 20 min (owner decision).
      { type: "cold_room", effects: { loadingDocks: 0, queueSlots: 0, coldRoom: 1 }, tiers: [tier(1, 4, 8, 20)] },
    ],
  };
}

/** With a staff catalog: lc_dev_offline_v5 pinning it (STAFF_CONTRACT). Without: a test-only null-pin document
 * (zero staff, zero production) that is never seeded. Every other value is identical.
 * Arrivals: 0 + 3 per queue slot (2 slots = 6/h, the v2 base; 5 slots = 15/h).
 */
export function devOfflineRulesDocument(economy: EconomyConfig, facility: FacilityCatalog, staff: StaffCatalog | null = null): Record<string, unknown> {
  return {
    schemaVersion: 1, version: staff ? LOCAL_DEV_OFFLINE_RULES_VERSION : LOCAL_DEV_OFFLINE_RULES_NO_STAFF, approval: catalogApproval(),
    economyVersion: economy.version, economyHash: configHash(economy),
    facilityCatalogVersion: facility.version, facilityCatalogHash: facilityCatalogHash(facility),
    staffCatalogVersion: staff ? staff.version : null, staffCatalogHash: staff ? staffCatalogHash(staff) : null,
    policy: "offline_facility_v1",
    baseArrivalPerHour: 0, arrivalPerQueueSlot: 3, baseFeePerLoad: 50000, baseCapMs: 14400000, managerCapBonusMs: 14400000, premiumCapBonusMs: 0,
    minClaimWindowMs: 60000, maxClaimMinor: Math.min(economy.maxBalance, 10000000),
  };
}
