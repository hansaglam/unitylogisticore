import { DocumentData, Timestamp } from "firebase-admin/firestore";
import { CommandError } from "./commands";
import { configHash, EconomyConfig, exact, invalid, safe, versionId } from "./economyModel";
import { digest } from "./logisticsModel";
import { depotBonusChange } from "./warehouseBonus";
import { catalogApproval } from "./runtimeEnvironment";

/** FACILITY_CONTRACT §0 (v3.1 layout) pure model: catalog, fixed slot geometry, state schema and build rules.
 * No Firestore, clock or randomness. Callers pass trusted server time in milliseconds.
 */
export const STRUCTURE_TYPES = ["extra_ramp", "cold_room"] as const;
export type StructureType = typeof STRUCTURE_TYPES[number];
export const EFFECT_KEYS = ["loadingDocks", "queueSlots", "coldRoom"] as const;
export type Effects = Record<typeof EFFECT_KEYS[number], number>;
/** Fixed effects per type (contract §0.4); the catalog must state them exactly. */
const TYPE_EFFECTS: Record<StructureType, Effects> = {
  extra_ramp: { loadingDocks: 1, queueSlots: 1, coldRoom: 0 },
  cold_room: { loadingDocks: 0, queueSlots: 0, coldRoom: 1 },
};
export type Rect = { x: number; y: number; w: number; h: number };
export const MAX_DOCK_SLOTS = 5;
export const MAX_GRID = 64;
export const MAX_STRUCTURES = 4;
export const MIN_DURATION_MS = 1000;
export const MAX_DURATION_MS = 604800000;
/** Last representable millisecond of year 9999. */
export const MAX_TIME_MS = 253402300799999;

function oneOf<T extends readonly (string | number)[]>(value: unknown, allowed: T): T[number] {
  if (!(allowed as readonly unknown[]).includes(value)) invalid();
  return value as T[number];
}
function rect(data: unknown, maxW: number, maxH: number): Rect {
  exact(data as DocumentData, "x,y,w,h");
  const r = data as Rect;
  safe(r.x, maxW - 1); safe(r.y, maxH - 1); safe(r.w, maxW); safe(r.h, maxH);
  if (r.w < 1 || r.h < 1 || r.x + r.w > maxW || r.y + r.h > maxH) invalid();
  return { x: r.x, y: r.y, w: r.w, h: r.h };
}
export function overlaps(a: Rect, b: Rect): boolean {
  return a.x < b.x + b.w && b.x < a.x + a.w && a.y < b.y + b.h && b.y < a.y + a.h;
}
export function contains(outer: Rect, inner: Rect): boolean {
  return inner.x >= outer.x && inner.y >= outer.y && inner.x + inner.w <= outer.x + outer.w && inner.y + inner.h <= outer.y + outer.h;
}
function touches(a: Rect, b: Rect): boolean {
  const horizontal = a.y < b.y + b.h && b.y < a.y + a.h && (a.x + a.w === b.x || b.x + b.w === a.x);
  const vertical = a.x < b.x + b.w && b.x < a.x + a.w && (a.y + a.h === b.y || b.y + b.h === a.y);
  return horizontal || vertical;
}

/** Minimum horizontal clearance between consecutive ramps and between parked trucks (2 cells = 4 m > 2.55 m truck width). */
export const MIN_TRUCK_GAP_CELLS = 2;
export const LANE_ZONES = ["entry_lane", "exit_lane"] as const;

export function validateFacilityCatalog(data: DocumentData | undefined, version: string, economy: EconomyConfig) {
  exact(data, "schemaVersion,version,approval,economyVersion,economyHash,rulesVersion,plotId,grid,cellMeters,starterCityId,building,dockFace," +
    "gate,dockSlots,coldRoomSlot,closedZones,maxConstructionQueue,cancelRefundBps,adCancelRefund,structures");
  if (data.schemaVersion !== 3 || data.version !== versionId(version) || data.approval !== catalogApproval() ||
      data.economyVersion !== economy.version || data.economyHash !== configHash(economy) || data.rulesVersion !== economy.rulesVersion ||
      data.cellMeters !== 2 || data.dockFace !== "south") invalid();
  // Plot extension point: the plot only grows right/down in a future catalog version (new plotId, larger grid)
  // so existing coordinates stay valid. No expansion command exists in v2.0.
  const plotId = versionId(data.plotId), starterCityId = versionId(data.starterCityId);
  exact(data.grid, "width,height");
  const width = safe(data.grid.width, MAX_GRID), height = safe(data.grid.height, MAX_GRID);
  if (width < 1 || height < 1) invalid();
  const building = rect(data.building, width, height);
  const dockEdge = building.y + building.h;
  if (!Array.isArray(data.dockSlots) || data.dockSlots.length !== MAX_DOCK_SLOTS) invalid();
  let hostRight = building.x + building.w;
  const dockSlots = (data.dockSlots as unknown[]).map((entry, i) => {
    exact(entry as DocumentData, "slot,wing,ramp,bay,waiting,fixed");
    const d = entry as DocumentData;
    if (d.slot !== i + 1 || typeof d.fixed !== "boolean") invalid();
    const ramp = rect(d.ramp, width, height), bay = rect(d.bay, width, height), waiting = rect(d.waiting, width, height);
    // Fixed slots sit on the base building; every extra slot carries a wing that extends the building east along the dock face.
    let wing: Rect | null = null, host = building;
    if (d.fixed) {
      if (d.wing !== null) invalid();
    } else {
      wing = host = rect(d.wing, width, height);
      if (wing.x !== hostRight || wing.y < building.y || wing.y + wing.h !== dockEdge) invalid();
      hostRight = wing.x + wing.w;
    }
    // South dock face: the ramp sits on its host's bottom edge, the bay directly below the ramp.
    if (ramp.y !== dockEdge || ramp.x < host.x || ramp.x + ramp.w > host.x + host.w ||
        bay.y !== ramp.y + ramp.h || bay.x !== ramp.x || bay.w !== ramp.w) invalid();
    return { slot: i + 1, wing, ramp, bay, waiting, fixed: d.fixed as boolean };
  });
  const fixedRamps = dockSlots.filter(d => d.fixed).length;
  if (fixedRamps < 1 || dockSlots.some((d, i) => d.fixed !== i < fixedRamps)) invalid();
  // Ramp pitch: consecutive ramps run west to east with at least one truck width of clearance.
  dockSlots.slice(1).forEach((d, i) => { if (d.ramp.x - (dockSlots[i]!.ramp.x + dockSlots[i]!.ramp.w) < MIN_TRUCK_GAP_CELLS) invalid(); });
  const coldRoomSlot = rect(data.coldRoomSlot, width, height);
  if (!touches(coldRoomSlot, building)) invalid();
  if (!Array.isArray(data.closedZones) || data.closedZones.length < 1 || data.closedZones.length > 8) invalid();
  const closedZones = (data.closedZones as unknown[]).map(entry => {
    exact(entry as DocumentData, "zoneId,x,y,w,h");
    const z = entry as DocumentData;
    return { zoneId: versionId(z.zoneId), ...rect({ x: z.x, y: z.y, w: z.w, h: z.h }, width, height) };
  });
  if (new Set(closedZones.map(z => z.zoneId)).size !== closedZones.length) invalid();
  const lanes = LANE_ZONES.map(id => closedZones.find(z => z.zoneId === id) ?? invalid());
  // The gate sits on the plot edge; both lanes end in it and every gate cell is lane.
  const gate = rect(data.gate, width, height);
  if (!(gate.x === 0 || gate.y === 0 || gate.x + gate.w === width || gate.y + gate.h === height)) invalid();
  if (lanes.some(lane => !overlaps(lane, gate))) invalid();
  for (let x = gate.x; x < gate.x + gate.w; x++) for (let y = gate.y; y < gate.y + gate.h; y++)
    if (!lanes.some(lane => contains(lane, { x, y, w: 1, h: 1 }))) invalid();
  // Buildable cells (building, wings, ramps, cold room) never overlap each other or a closed zone; truck cells are inside closed zones.
  const solid = [building, coldRoomSlot, ...dockSlots.flatMap(d => d.wing ? [d.wing, d.ramp] : [d.ramp])];
  solid.forEach((a, i) => solid.slice(i + 1).forEach(b => { if (overlaps(a, b)) invalid(); }));
  if (solid.some(a => closedZones.some(z => overlaps(a, z)))) invalid();
  // Parked trucks (bays and waiting slots) keep a fixed horizontal safety gap from each other.
  const truckCells = [...dockSlots.map(d => d.bay), ...dockSlots.map(d => d.waiting)];
  truckCells.forEach((a, i) => truckCells.slice(i + 1).forEach(b => {
    if (overlaps({ x: a.x - MIN_TRUCK_GAP_CELLS, y: a.y, w: a.w + 2 * MIN_TRUCK_GAP_CELLS, h: a.h }, b)) invalid();
  }));
  if (truckCells.some(a => !closedZones.some(z => contains(z, a)))) invalid();
  if (data.maxConstructionQueue !== 1) invalid();
  const cancelRefundBps = safe(data.cancelRefundBps, 10000);
  exact(data.adCancelRefund, "refundBps,dailyLimit");
  const adCancelRefund = { refundBps: safe(data.adCancelRefund.refundBps, 10000), dailyLimit: safe(data.adCancelRefund.dailyLimit, 100) };
  if (adCancelRefund.refundBps < cancelRefundBps) invalid();
  if (!Array.isArray(data.structures) || data.structures.length !== STRUCTURE_TYPES.length) invalid();
  const levels = economy.thresholds.length;
  const structures = (data.structures as unknown[]).map((entry, index) => {
    exact(entry as DocumentData, "type,effects,tiers");
    const s = entry as DocumentData, type = STRUCTURE_TYPES[index]!;
    if (s.type !== type) invalid();
    exact(s.effects, EFFECT_KEYS.join(","));
    const effects = {} as Effects;
    for (const key of EFFECT_KEYS) if ((effects[key] = s.effects[key]) !== TYPE_EFFECTS[type][key]) invalid();
    const maxTiers = type === "extra_ramp" ? MAX_DOCK_SLOTS - fixedRamps : 1;
    if (!Array.isArray(s.tiers) || s.tiers.length !== maxTiers) invalid();
    const tiers = (s.tiers as unknown[]).map((t, i) => {
      exact(t as DocumentData, "ordinal,requiredLevel,price,durationMs,xp");
      const tier = t as DocumentData;
      if (tier.ordinal !== i + 1) invalid();
      const requiredLevel = safe(tier.requiredLevel, levels), price = safe(tier.price, economy.maxBalance);
      const durationMs = safe(tier.durationMs, MAX_DURATION_MS);
      if (requiredLevel < 1 || price < 1 || durationMs < MIN_DURATION_MS) invalid();
      return { ordinal: i + 1, requiredLevel, price, durationMs, xp: safe(tier.xp, economy.maxXp) };
    });
    return { type, effects, tiers };
  });
  return { schemaVersion: 3, version, approval: catalogApproval(), economyVersion: economy.version, economyHash: configHash(economy),
    rulesVersion: economy.rulesVersion, plotId, grid: { width, height }, cellMeters: 2, starterCityId, building, dockFace: "south",
    gate, dockSlots, coldRoomSlot, closedZones, maxConstructionQueue: 1, cancelRefundBps, adCancelRefund, structures };
}
export type FacilityCatalog = ReturnType<typeof validateFacilityCatalog>;
export function facilityCatalogHash(catalog: FacilityCatalog): string { return digest(catalog); }
export function structureDef(catalog: FacilityCatalog, type: StructureType) { return catalog.structures.find(s => s.type === type)!; }
export function fixedRampCount(catalog: FacilityCatalog): number { return catalog.dockSlots.filter(d => d.fixed).length; }

/** Deterministic location: extra ramp ordinal n takes the n-th non-fixed dock slot; the cold room its own slot. */
export function structureSlot(catalog: FacilityCatalog, type: StructureType, ordinal: number): { slot: number | null; rect: Rect } {
  if (type === "cold_room") return { slot: null, rect: catalog.coldRoomSlot };
  const dock = catalog.dockSlots[fixedRampCount(catalog) + ordinal - 1];
  if (!dock || dock.fixed) invalid();
  return { slot: dock.slot, rect: dock.ramp };
}

export function structureIdFor(companyId: string, type: StructureType, ordinal: number, placementSeq: number): string {
  return digest({ domain: "facility_v1", companyId, type, ordinal, placementSeq });
}

export type Structure = {
  structureId: string; placementSeq: number; type: StructureType; ordinal: number;
  status: "under_construction" | "completed"; price: number; durationMs: number; placedAt: Timestamp; finishAt: Timestamp;
  completedAt: Timestamp | null; xpClaimed: boolean; sourceId: string;
};
const STRUCTURE_KEYS = "structureId,placementSeq,type,ordinal,status,price,durationMs,placedAt,finishAt,xpClaimed,sourceId";

/** Strict canonical state; structural integrity (ordinals, pinned tiers, ids) is re-proven on every read. */
export function validateFacilityState(data: DocumentData | undefined, companyId: string, catalog: FacilityCatalog) {
  exact(data, "schemaVersion,companyId,catalogVersion,catalogHash,layoutVersion,facilityCityId,placementSeq,structures,createdAt,updatedAt");
  if (data.schemaVersion !== 2 || data.companyId !== companyId || data.catalogVersion !== catalog.version ||
      data.catalogHash !== facilityCatalogHash(catalog) || data.layoutVersion !== catalog.version ||
      data.facilityCityId !== catalog.starterCityId ||
      !(data.createdAt instanceof Timestamp) || !(data.updatedAt instanceof Timestamp)) invalid();
  const placementSeq = safe(data.placementSeq);
  if (!Array.isArray(data.structures) || data.structures.length > MAX_STRUCTURES) invalid();
  const structures: Structure[] = (data.structures as unknown[]).map(entry => {
    const s = entry as DocumentData;
    const completed = s?.status === "completed";
    exact(s, completed ? `${STRUCTURE_KEYS},completedAt` : STRUCTURE_KEYS);
    const type = oneOf(s.type, STRUCTURE_TYPES);
    const seq = safe(s.placementSeq, placementSeq), ordinal = safe(s.ordinal);
    const def = structureDef(catalog, type), tier = def.tiers[ordinal - 1];
    if (seq < 1 || !tier || s.price !== tier.price || s.durationMs !== tier.durationMs ||
        s.structureId !== structureIdFor(companyId, type, ordinal, seq) || s.sourceId !== `facility_build_${s.structureId}` ||
        !(s.placedAt instanceof Timestamp) || !(s.finishAt instanceof Timestamp) || typeof s.xpClaimed !== "boolean" ||
        !["under_construction", "completed"].includes(s.status) || s.finishAt.toMillis() !== s.placedAt.toMillis() + tier.durationMs ||
        (completed ? !(s.completedAt instanceof Timestamp) || s.completedAt.toMillis() !== s.finishAt.toMillis() : s.xpClaimed)) invalid();
    return { structureId: s.structureId, placementSeq: seq, type, ordinal, status: s.status, price: s.price,
      durationMs: s.durationMs, placedAt: s.placedAt, finishAt: s.finishAt, completedAt: completed ? s.completedAt : null,
      xpClaimed: s.xpClaimed, sourceId: s.sourceId };
  });
  if (new Set(structures.map(s => s.placementSeq)).size !== structures.length) invalid();
  for (const type of STRUCTURE_TYPES) {
    const ordinals = structures.filter(s => s.type === type).map(s => s.ordinal).sort((a, b) => a - b);
    if (ordinals.some((o, i) => o !== i + 1)) invalid();
  }
  return { placementSeq, structures, facilityCityId: catalog.starterCityId, catalogVersion: catalog.version, catalogHash: data.catalogHash as string };
}
export type FacilityState = ReturnType<typeof validateFacilityState>;

/** Effective status is derived; persisted status may lag until the next facility write (lazy completion). */
export function isEffectivelyCompleted(s: Pick<Structure, "status" | "finishAt">, nowMs: number): boolean {
  return s.status === "completed" || nowMs >= s.finishAt.toMillis();
}
export function activeConstruction(structures: Structure[], nowMs: number): Structure | undefined {
  return structures.find(s => !isEffectivelyCompleted(s, nowMs));
}
/** Persisted form after materializing every structure whose finishAt has passed. completedAt == finishAt, never the materialize time. */
export function materialize(structures: Structure[], nowMs: number): Structure[] {
  return structures.map((s): Structure => s.status === "under_construction" && nowMs >= s.finishAt.toMillis()
    ? { ...s, status: "completed", completedAt: s.finishAt } : s);
}
export function structureRecord(s: Structure): DocumentData {
  const { completedAt, ...rest } = s;
  return s.status === "completed" ? { ...rest, completedAt } : rest;
}

export type PlaceIntent = { structureType: StructureType; ordinal: number };
export function placePayload(payload: unknown): PlaceIntent {
  const p = payload as DocumentData;
  if (typeof p !== "object" || p === null || Object.keys(p).sort().join(",") !== "ordinal,structureType" ||
      !(STRUCTURE_TYPES as readonly unknown[]).includes(p.structureType) ||
      typeof p.ordinal !== "number" || !Number.isSafeInteger(p.ordinal) || p.ordinal < 1) {
    throw new CommandError("INVALID_ARGUMENT");
  }
  return { structureType: p.structureType, ordinal: p.ordinal };
}
export function structureIdPayload(payload: unknown): { structureId: string } {
  const p = payload as DocumentData;
  if (typeof p !== "object" || p === null || Object.keys(p).join(",") !== "structureId" ||
      typeof p.structureId !== "string" || !/^[a-f0-9]{64}$/.test(p.structureId)) throw new CommandError("INVALID_ARGUMENT");
  return { structureId: p.structureId };
}

export function cancelPayload(payload: unknown): { structureId: string; adRewardId?: string } {
  const p = payload as DocumentData;
  if (typeof p !== "object" || p === null) throw new CommandError("INVALID_ARGUMENT");
  const keys = Object.keys(p).sort().join(",");
  if (keys === "structureId") return structureIdPayload(p);
  if (keys !== "adRewardId,structureId" || typeof p.adRewardId !== "string" || !/^[A-Za-z0-9_-]{1,128}$/.test(p.adRewardId)) {
    throw new CommandError("INVALID_ARGUMENT");
  }
  return { ...structureIdPayload({ structureId: p.structureId }), adRewardId: p.adRewardId };
}
/** Server UTC calendar day of a trusted timestamp, used for daily limits. */
export function utcDay(nowMs: number): string { return new Date(nowMs).toISOString().slice(0, 10); }

export type PlacementCode = "FACILITY_STALE" | "FACILITY_LIMIT_REACHED" | "FACILITY_LOCKED" | "FACILITY_QUEUE_BUSY" | "INSUFFICIENT_FUNDS";
/** Contract §5.1 steps 5, 7, 8 in order (v3: no cell step, the server assigns the slot). Returns the first failing public code, or the pinned tier. */
export function checkPlacement(catalog: FacilityCatalog, state: FacilityState, intent: PlaceIntent, level: number, balance: number, nowMs: number):
  { code: PlacementCode } | { code: null; tier: FacilityCatalog["structures"][number]["tiers"][number]; slot: number | null; rect: Rect } {
  const def = structureDef(catalog, intent.structureType);
  const count = state.structures.filter(s => s.type === intent.structureType).length;
  if (count >= def.tiers.length) return { code: "FACILITY_LIMIT_REACHED" };
  if (intent.ordinal !== count + 1) return { code: "FACILITY_STALE" };
  const tier = def.tiers[count]!;
  if (tier.requiredLevel > level) return { code: "FACILITY_LOCKED" };
  if (activeConstruction(state.structures, nowMs)) return { code: "FACILITY_QUEUE_BUSY" };
  if (balance < tier.price) return { code: "INSUFFICIENT_FUNDS" };
  return { code: null, tier, ...structureSlot(catalog, intent.structureType, intent.ordinal) };
}

/** Owner rule (10 Dec): a structure counts only once claimStructureCompletion succeeded (xpClaimed). A finished but
 * unclaimed ramp or cold room is still a construction site: no ramp, queue slot, cold room, bonus, staff limit or offline rate.
 * Strict state validation guarantees xpClaimed implies completed.
 */
export function isClaimed(s: Pick<Structure, "xpClaimed">): boolean { return s.xpClaimed === true; }

/** Claimed structures only (FACILITY_CONTRACT §0.9). Fixed ramps count; queue slots always equal ramps. */
export function facilityCapacity(catalog: FacilityCatalog, structures: Pick<Structure, "type" | "xpClaimed">[]) {
  const capacity = { loadingDocks: fixedRampCount(catalog), queueSlots: fixedRampCount(catalog), coldRoom: false };
  for (const s of structures) {
    if (!isClaimed(s)) continue;
    const e = structureDef(catalog, s.type).effects;
    capacity.loadingDocks += e.loadingDocks; capacity.queueSlots += e.queueSlots;
    if (e.coldRoom === 1) capacity.coldRoom = true;
  }
  return capacity;
}

/** Presentation hints only; mutations re-validate. One row per type. */
export function nextBuilds(catalog: FacilityCatalog, structures: Pick<Structure, "type">[], level: number) {
  return catalog.structures.map(def => {
    const count = structures.filter(s => s.type === def.type).length;
    const tier = def.tiers[count];
    // Every placed structure counted as claimed, without and with the next one: the difference is this build's own.
    const owned = structures.map(s => ({ type: s.type, xpClaimed: true }));
    const depotBonus = tier ? depotBonusChange(facilityCapacity(catalog, owned), facilityCapacity(catalog, [...owned, { type: def.type, xpClaimed: true }])) : null;
    const effects = Object.fromEntries(EFFECT_KEYS.filter(k => def.effects[k] !== 0).map(k => [k, def.effects[k]]));
    return { structureType: def.type, nextOrdinal: tier ? count + 1 : null, slot: tier ? structureSlot(catalog, def.type, count + 1).slot : null,
      price: tier ? String(tier.price) : null, durationMs: tier?.durationMs ?? null, requiredLevel: tier?.requiredLevel ?? null,
      locked: tier ? tier.requiredLevel > level : false, limitReached: !tier, effects, depotBonus };
  });
}

/** Cancel refund floor(price * bps / 10000) in BigInt. */
export function cancelRefund(price: number, bps: number): number {
  return Number((BigInt(safe(price)) * BigInt(safe(bps, 10000))) / 10000n);
}
