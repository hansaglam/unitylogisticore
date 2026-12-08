import { DocumentData, Timestamp } from "firebase-admin/firestore";
import { CommandError } from "./commands";
import { configHash, EconomyConfig, exact, invalid, safe, versionId } from "./economyModel";
import { digest } from "./logisticsModel";

/** FACILITY_CONTRACT v2.0 pure model: catalog, grid geometry, state schema and placement rules.
 * No Firestore, clock or randomness. Callers pass trusted server time in milliseconds.
 */
export const STRUCTURE_TYPES = ["extra_ramp", "waiting_area", "storage_section"] as const;
export type StructureType = typeof STRUCTURE_TYPES[number];
export const ZONES = ["dock", "yard", "storage"] as const;
export type Zone = typeof ZONES[number];
export const ROTATIONS = [0, 90, 180, 270] as const;
export type Rotation = typeof ROTATIONS[number];
export const EFFECT_KEYS = ["loadingDocks", "rampLoadsPerHour", "queueSlots", "arrivalPerHour", "storageUnits", "feePerLoadBonus"] as const;
export type Effects = Record<typeof EFFECT_KEYS[number], number>;
export type Rect = { x: number; y: number; w: number; h: number };
export const MAX_STRUCTURES = 16;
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

export function validateFacilityCatalog(data: DocumentData | undefined, version: string, economy: EconomyConfig) {
  exact(data, "schemaVersion,version,approval,economyVersion,economyHash,rulesVersion,plotId,grid,fixed,zones,maxConstructionQueue,cancelRefundBps,adCancelRefund,structures");
  if (data.schemaVersion !== 1 || data.version !== versionId(version) || data.approval !== "synthetic_emulator_only" ||
      data.economyVersion !== economy.version || data.economyHash !== configHash(economy) || data.rulesVersion !== economy.rulesVersion) invalid();
  // Plot extension point: the plot only grows right/down in a future catalog version (new plotId, larger grid,
  // extra zone rects) so existing coordinates stay valid. No expansion command exists in v2.0.
  const plotId = versionId(data.plotId);
  exact(data.grid, "width,height");
  const width = safe(data.grid.width, 32), height = safe(data.grid.height, 32);
  if (width < 1 || height < 1) invalid();
  if (!Array.isArray(data.fixed) || data.fixed.length < 1 || data.fixed.length > 8) invalid();
  const fixed = (data.fixed as unknown[]).map(entry => {
    exact(entry as DocumentData, "fixedId,type,x,y,w,h");
    const f = entry as DocumentData;
    const r = rect({ x: f.x, y: f.y, w: f.w, h: f.h }, width, height);
    return { fixedId: versionId(f.fixedId), type: oneOf(f.type, ["building", "ramp"] as const), ...r };
  });
  if (new Set(fixed.map(f => f.fixedId)).size !== fixed.length) invalid();
  fixed.forEach((a, i) => fixed.slice(i + 1).forEach(b => { if (overlaps(a, b)) invalid(); }));
  exact(data.zones, "dock,yard,storage");
  const zones = {} as Record<Zone, Rect[]>;
  for (const zone of ZONES) {
    const list = data.zones[zone];
    if (!Array.isArray(list) || list.length < 1 || list.length > 8) invalid();
    zones[zone] = list.map((r: unknown) => rect(r, width, height));
  }
  if (data.maxConstructionQueue !== 1) invalid();
  const cancelRefundBps = safe(data.cancelRefundBps, 10000);
  exact(data.adCancelRefund, "refundBps,dailyLimit");
  const adCancelRefund = { refundBps: safe(data.adCancelRefund.refundBps, 10000), dailyLimit: safe(data.adCancelRefund.dailyLimit, 100) };
  if (adCancelRefund.refundBps < cancelRefundBps) invalid();
  if (!Array.isArray(data.structures) || data.structures.length !== STRUCTURE_TYPES.length) invalid();
  const levels = economy.thresholds.length;
  const structures = (data.structures as unknown[]).map(entry => {
    exact(entry as DocumentData, "type,zone,footprint,allowedRotations,effects,tiers");
    const s = entry as DocumentData;
    exact(s.footprint, "w,h");
    const w = safe(s.footprint.w, 8), h = safe(s.footprint.h, 8);
    if (w < 1 || h < 1) invalid();
    if (!Array.isArray(s.allowedRotations) || s.allowedRotations.length < 1 || s.allowedRotations.length > 4) invalid();
    const allowedRotations = (s.allowedRotations as unknown[]).map(r => oneOf(r, ROTATIONS));
    if (new Set(allowedRotations).size !== allowedRotations.length) invalid();
    allowedRotations.sort((a, b) => a - b);
    exact(s.effects, EFFECT_KEYS.join(","));
    const effects = {} as Effects;
    for (const key of EFFECT_KEYS) effects[key] = safe(s.effects[key], key === "feePerLoadBonus" ? economy.maxBalance : 1000000);
    if (!Array.isArray(s.tiers) || s.tiers.length < 1 || s.tiers.length > 8) invalid();
    const tiers = (s.tiers as unknown[]).map((t, i) => {
      exact(t as DocumentData, "ordinal,requiredLevel,price,durationMs,xp");
      const tier = t as DocumentData;
      if (tier.ordinal !== i + 1) invalid();
      const requiredLevel = safe(tier.requiredLevel, levels), price = safe(tier.price, economy.maxBalance);
      const durationMs = safe(tier.durationMs, MAX_DURATION_MS);
      if (requiredLevel < 1 || price < 1 || durationMs < MIN_DURATION_MS) invalid();
      return { ordinal: i + 1, requiredLevel, price, durationMs, xp: safe(tier.xp, economy.maxXp) };
    });
    return { type: oneOf(s.type, STRUCTURE_TYPES), zone: oneOf(s.zone, ZONES), footprint: { w, h }, allowedRotations, effects, tiers };
  });
  if (new Set(structures.map(s => s.type)).size !== structures.length) invalid();
  structures.sort((a, b) => STRUCTURE_TYPES.indexOf(a.type) - STRUCTURE_TYPES.indexOf(b.type));
  if (structures.reduce((n, s) => n + s.tiers.length, 0) > MAX_STRUCTURES) invalid();
  return { schemaVersion: 1, version, approval: "synthetic_emulator_only", economyVersion: economy.version, economyHash: configHash(economy),
    rulesVersion: economy.rulesVersion, plotId, grid: { width, height }, fixed, zones, maxConstructionQueue: 1, cancelRefundBps, adCancelRefund, structures };
}
export type FacilityCatalog = ReturnType<typeof validateFacilityCatalog>;
export function facilityCatalogHash(catalog: FacilityCatalog): string { return digest(catalog); }
export function structureDef(catalog: FacilityCatalog, type: StructureType) { return catalog.structures.find(s => s.type === type)!; }
export function fixedRampCount(catalog: FacilityCatalog): number { return catalog.fixed.filter(f => f.type === "ramp").length; }

/** Rotated rectangle; the anchor is always the top-left cell of the rotated footprint. */
export function footprintRect(catalog: FacilityCatalog, type: StructureType, x: number, y: number, rotation: Rotation): Rect {
  const { w, h } = structureDef(catalog, type).footprint;
  return rotation === 90 || rotation === 270 ? { x, y, w: h, h: w } : { x, y, w, h };
}

export function structureIdFor(companyId: string, type: StructureType, ordinal: number, placementSeq: number): string {
  return digest({ domain: "facility_v1", companyId, type, ordinal, placementSeq });
}

export type Structure = {
  structureId: string; placementSeq: number; type: StructureType; ordinal: number; x: number; y: number; rotation: Rotation;
  status: "under_construction" | "completed"; price: number; durationMs: number; placedAt: Timestamp; finishAt: Timestamp;
  completedAt: Timestamp | null; xpClaimed: boolean; sourceId: string;
};
const STRUCTURE_KEYS = "structureId,placementSeq,type,ordinal,x,y,rotation,status,price,durationMs,placedAt,finishAt,xpClaimed,sourceId";

/** Strict canonical state; structural integrity (ordinals, overlap, zones, pinned tiers) is re-proven on every read. */
export function validateFacilityState(data: DocumentData | undefined, companyId: string, catalog: FacilityCatalog) {
  exact(data, "schemaVersion,companyId,catalogVersion,catalogHash,layoutVersion,placementSeq,structures,createdAt,updatedAt");
  if (data.schemaVersion !== 1 || data.companyId !== companyId || data.catalogVersion !== catalog.version ||
      data.catalogHash !== facilityCatalogHash(catalog) || data.layoutVersion !== catalog.version ||
      !(data.createdAt instanceof Timestamp) || !(data.updatedAt instanceof Timestamp)) invalid();
  const placementSeq = safe(data.placementSeq);
  if (!Array.isArray(data.structures) || data.structures.length > MAX_STRUCTURES) invalid();
  const structures: Structure[] = (data.structures as unknown[]).map(entry => {
    const s = entry as DocumentData;
    const completed = s?.status === "completed";
    exact(s, completed ? `${STRUCTURE_KEYS},completedAt` : STRUCTURE_KEYS);
    const type = oneOf(s.type, STRUCTURE_TYPES), rotation = oneOf(s.rotation, ROTATIONS);
    const seq = safe(s.placementSeq, placementSeq), ordinal = safe(s.ordinal);
    const def = structureDef(catalog, type), tier = def.tiers[ordinal - 1];
    if (seq < 1 || !tier || s.price !== tier.price || s.durationMs !== tier.durationMs ||
        s.structureId !== structureIdFor(companyId, type, ordinal, seq) || s.sourceId !== `facility_build_${s.structureId}` ||
        !(s.placedAt instanceof Timestamp) || !(s.finishAt instanceof Timestamp) || typeof s.xpClaimed !== "boolean" ||
        !["under_construction", "completed"].includes(s.status) || s.finishAt.toMillis() !== s.placedAt.toMillis() + tier.durationMs ||
        (completed ? !(s.completedAt instanceof Timestamp) || s.completedAt.toMillis() !== s.finishAt.toMillis() : s.xpClaimed)) invalid();
    if (!allowedPlacement(catalog, type, safe(s.x), safe(s.y), rotation)) invalid();
    return { structureId: s.structureId, placementSeq: seq, type, ordinal, x: s.x, y: s.y, rotation, status: s.status, price: s.price,
      durationMs: s.durationMs, placedAt: s.placedAt, finishAt: s.finishAt, completedAt: completed ? s.completedAt : null,
      xpClaimed: s.xpClaimed, sourceId: s.sourceId };
  });
  if (new Set(structures.map(s => s.placementSeq)).size !== structures.length) invalid();
  for (const type of STRUCTURE_TYPES) {
    const ordinals = structures.filter(s => s.type === type).map(s => s.ordinal).sort((a, b) => a - b);
    if (ordinals.some((o, i) => o !== i + 1)) invalid();
  }
  const rects = structures.map(s => footprintRect(catalog, s.type, s.x, s.y, s.rotation));
  rects.forEach((a, i) => {
    if (catalog.fixed.some(f => overlaps(a, f)) || rects.slice(i + 1).some(b => overlaps(a, b))) invalid();
  });
  return { placementSeq, structures, catalogVersion: catalog.version, catalogHash: data.catalogHash as string };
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

function allowedPlacement(catalog: FacilityCatalog, type: StructureType, x: number, y: number, rotation: Rotation): boolean {
  const def = structureDef(catalog, type);
  if (!def.allowedRotations.includes(rotation)) return false;
  const r = footprintRect(catalog, type, x, y, rotation);
  if (r.x + r.w > catalog.grid.width || r.y + r.h > catalog.grid.height) return false;
  return catalog.zones[def.zone].some(zone => contains(zone, r));
}

export type PlaceIntent = { structureType: StructureType; ordinal: number; x: number; y: number; rotation: Rotation };
export function placePayload(payload: unknown): PlaceIntent {
  const p = payload as DocumentData;
  if (typeof p !== "object" || p === null || Object.keys(p).sort().join(",") !== "ordinal,rotation,structureType,x,y" ||
      !(STRUCTURE_TYPES as readonly unknown[]).includes(p.structureType) || !(ROTATIONS as readonly unknown[]).includes(p.rotation) ||
      [p.ordinal, p.x, p.y].some(n => typeof n !== "number" || !Number.isSafeInteger(n) || n < 0) || p.ordinal < 1) {
    throw new CommandError("INVALID_ARGUMENT");
  }
  return { structureType: p.structureType, ordinal: p.ordinal, x: p.x, y: p.y, rotation: p.rotation };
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

export type PlacementCode = "FACILITY_STALE" | "FACILITY_LIMIT_REACHED" | "FACILITY_LOCKED" | "FACILITY_PLACEMENT_INVALID" |
  "FACILITY_CELL_OCCUPIED" | "FACILITY_QUEUE_BUSY" | "INSUFFICIENT_FUNDS";
/** Contract §5.1 steps 5–8 in order. Returns the first failing public code, or the pinned tier. */
export function checkPlacement(catalog: FacilityCatalog, state: FacilityState, intent: PlaceIntent, level: number, balance: number, nowMs: number):
  { code: PlacementCode } | { code: null; tier: FacilityCatalog["structures"][number]["tiers"][number]; rect: Rect } {
  const def = structureDef(catalog, intent.structureType);
  const count = state.structures.filter(s => s.type === intent.structureType).length;
  if (count >= def.tiers.length) return { code: "FACILITY_LIMIT_REACHED" };
  if (intent.ordinal !== count + 1) return { code: "FACILITY_STALE" };
  const tier = def.tiers[count]!;
  if (tier.requiredLevel > level) return { code: "FACILITY_LOCKED" };
  if (!allowedPlacement(catalog, intent.structureType, intent.x, intent.y, intent.rotation)) return { code: "FACILITY_PLACEMENT_INVALID" };
  const r = footprintRect(catalog, intent.structureType, intent.x, intent.y, intent.rotation);
  if (catalog.fixed.some(f => overlaps(f, r)) ||
      state.structures.some(s => overlaps(footprintRect(catalog, s.type, s.x, s.y, s.rotation), r))) return { code: "FACILITY_CELL_OCCUPIED" };
  if (activeConstruction(state.structures, nowMs)) return { code: "FACILITY_QUEUE_BUSY" };
  if (balance < tier.price) return { code: "INSUFFICIENT_FUNDS" };
  return { code: null, tier, rect: r };
}

/** Effective completed structures at nowMs; fixed ramps count as loading docks. */
export function facilityCapacity(catalog: FacilityCatalog, structures: Pick<Structure, "type" | "status" | "finishAt">[], nowMs: number) {
  const capacity = { loadingDocks: fixedRampCount(catalog), queueSlots: 0, storageUnits: 0 };
  for (const s of structures) {
    if (!isEffectivelyCompleted(s, nowMs)) continue;
    const e = structureDef(catalog, s.type).effects;
    capacity.loadingDocks += e.loadingDocks; capacity.queueSlots += e.queueSlots; capacity.storageUnits += e.storageUnits;
  }
  return capacity;
}

/** Presentation hints only; mutations re-validate. One row per type. */
export function nextBuilds(catalog: FacilityCatalog, structures: Pick<Structure, "type">[], level: number) {
  return catalog.structures.map(def => {
    const count = structures.filter(s => s.type === def.type).length;
    const tier = def.tiers[count];
    const effects = Object.fromEntries(EFFECT_KEYS.filter(k => def.effects[k] !== 0).map(k =>
      [k, k === "feePerLoadBonus" ? String(def.effects[k]) : def.effects[k]]));
    return { structureType: def.type, nextOrdinal: tier ? count + 1 : null, price: tier ? String(tier.price) : null,
      durationMs: tier?.durationMs ?? null, requiredLevel: tier?.requiredLevel ?? null, w: def.footprint.w, h: def.footprint.h,
      allowedRotations: def.allowedRotations, zone: def.zone, locked: tier ? tier.requiredLevel > level : false, limitReached: !tier, effects };
  });
}

/** Cancel refund floor(price * bps / 10000) in BigInt. */
export function cancelRefund(price: number, bps: number): number {
  return Number((BigInt(safe(price)) * BigInt(safe(bps, 10000))) / 10000n);
}
