import { DocumentData } from "firebase-admin/firestore";
import { exact, invalid, safe, versionId } from "./economyModel";
import { digest } from "./logisticsModel";
import {
  TR_CITY_CATALOG_VERSION, TR_CITY_ROWS, TR_JUNCTION_ROWS, TR_ROAD_NETWORK_VERSION, TR_ROAD_ROWS, TR_SPEEDS_KMH,
} from "./trGeoData";

/**
 * İ2 Türkiye road network (ROAD_NETWORK_CONTRACT). Immutable world graph: 81 province centres, junction nodes and
 * motorway / state road corridors. Rows are compact strings because canonicalJson caps a document at 2048 nodes.
 * Pure: no Firestore access. Distances, drive time and route choice are computed here, never on the client.
 */
export const ROAD_NETWORK_COLLECTION = "v2RoadNetworkCatalog";
export const ROAD_ROUTE_VERIFICATION = "tr_road_network";
export const ROAD_ROUTE_KIND = "shortest";
export { TR_CITY_CATALOG_VERSION, TR_ROAD_NETWORK_VERSION };

const CITY_ID = /^tr-(\d{2})-[a-z]+$/;
const JUNCTION_ID = /^tr-j-[a-z]+$/;
const ROAD_CLASSES = ["motorway", "state_road"] as const;
type RoadClass = typeof ROAD_CLASSES[number];

export function trRoadNetworkDocument(): Record<string, unknown> {
  return {
    schemaVersion: 1, version: TR_ROAD_NETWORK_VERSION, approval: "synthetic_emulator_only", cityCatalogVersion: TR_CITY_CATALOG_VERSION,
    speedsKmh: { ...TR_SPEEDS_KMH },
    cities: TR_CITY_ROWS.map(r => [r[0], r[1], r[2], r[3], r[4], r[5], r[6] ?? ""].join("|")),
    junctions: TR_JUNCTION_ROWS.map(r => r.join("|")),
    edges: TR_ROAD_ROWS.map(r => [r[0], r[1], r[2], r[3], r[4], r[5] ? 1 : 0].join("|")),
  };
}

function integer(text: string | undefined, min: number, max: number): number {
  if (text === undefined || !/^-?\d{1,9}$/.test(text)) invalid();
  const value = Number(text);
  if (value < min || value > max) invalid();
  return value;
}

export type RoadCity = { id: string; plate: string; region: string; tier: number; latE5: number; lonE5: number; legacyId: string | null };
export type RoadEdge = { id: string; a: string; b: string; km: number; roadClass: RoadClass; mountainPass: boolean; driveMinutes: number };

/** Strict parse of the Firestore/source document. Throws INVALID unless it is exactly the 81-province connected graph. */
export function validateRoadNetwork(data: DocumentData | undefined, version: string) {
  exact(data, "schemaVersion,version,approval,cityCatalogVersion,speedsKmh,cities,junctions,edges");
  if (data.schemaVersion !== 1 || data.version !== versionId(version) || data.approval !== "synthetic_emulator_only") invalid();
  const cityCatalogVersion = versionId(data.cityCatalogVersion);
  exact(data.speedsKmh, "motorway,state_road,mountain_pass");
  const speedsKmh = { motorway: safe(data.speedsKmh.motorway, 130), state_road: safe(data.speedsKmh.state_road, 130),
    mountain_pass: safe(data.speedsKmh.mountain_pass, 130) };
  if (speedsKmh.motorway < 1 || speedsKmh.state_road < 1 || speedsKmh.mountain_pass < 1) invalid();
  if (!Array.isArray(data.cities) || data.cities.length !== 81 || !Array.isArray(data.junctions) || data.junctions.length > 64 ||
      !Array.isArray(data.edges) || data.edges.length < 80 || data.edges.length > 512) invalid();
  const cities: RoadCity[] = (data.cities as unknown[]).map(row => {
    if (typeof row !== "string") invalid();
    const parts = row.split("|");
    if (parts.length !== 7) invalid();
    const [id, plate, region, tier, lat, lon, legacy] = parts as [string, string, string, string, string, string, string];
    const match = CITY_ID.exec(versionId(id));
    if (!match || match[1] !== plate) invalid();
    return { id, plate, region: versionId(region), tier: integer(tier, 1, 4), latE5: integer(lat, 3500000, 4300000),
      lonE5: integer(lon, 2500000, 4500000), legacyId: legacy === "" ? null : versionId(legacy) };
  });
  const plates = cities.map(c => Number(c.plate));
  if (plates.some((p, i) => p !== i + 1)) invalid();
  const junctions = (data.junctions as unknown[]).map(row => {
    if (typeof row !== "string") invalid();
    const parts = row.split("|");
    if (parts.length !== 3 || !JUNCTION_ID.test(versionId(parts[0]))) invalid();
    return { id: parts[0]!, latE5: integer(parts[1], 3500000, 4300000), lonE5: integer(parts[2], 2500000, 4500000) };
  });
  const nodeIds = [...cities.map(c => c.id), ...junctions.map(j => j.id)];
  const legacy = cities.flatMap(c => c.legacyId === null ? [] : [c.legacyId]);
  if (new Set(nodeIds).size !== nodeIds.length || new Set(legacy).size !== legacy.length) invalid();
  const edges: RoadEdge[] = (data.edges as unknown[]).map(row => {
    if (typeof row !== "string") invalid();
    const parts = row.split("|");
    if (parts.length !== 6) invalid();
    const [id, a, b, km, roadClass, pass] = parts as [string, string, string, string, string, string];
    if (!/^e-[a-z0-9]+-[a-z0-9]+$/.test(versionId(id)) || a === b || !nodeIds.includes(a) || !nodeIds.includes(b) ||
        !(ROAD_CLASSES as readonly string[]).includes(roadClass) || (pass !== "0" && pass !== "1")) invalid();
    const length = integer(km, 1, 2000), mountainPass = pass === "1";
    const speed = mountainPass ? speedsKmh.mountain_pass : speedsKmh[roadClass as RoadClass];
    return { id, a, b, km: length, roadClass: roadClass as RoadClass, mountainPass, driveMinutes: Math.ceil(length * 60 / speed) };
  });
  if (new Set(edges.map(e => e.id)).size !== edges.length ||
      new Set(edges.map(e => [e.a, e.b].sort().join("|"))).size !== edges.length) invalid();
  const network = { schemaVersion: 1 as const, version, approval: "synthetic_emulator_only" as const, cityCatalogVersion, speedsKmh,
    cities, junctions, edges };
  // Every node reaches every other node (one component).
  const adjacency = adjacencyOf(network);
  const seen = new Set([nodeIds[0]!]); const stack = [nodeIds[0]!];
  while (stack.length) for (const next of adjacency.get(stack.pop()!)!) if (!seen.has(next.to)) { seen.add(next.to); stack.push(next.to); }
  if (seen.size !== nodeIds.length) invalid();
  return network;
}
export type RoadNetwork = ReturnType<typeof validateRoadNetwork>;

type Step = { to: string; edge: RoadEdge };
const adjacencyCache = new WeakMap<RoadNetwork, Map<string, Step[]>>();
function adjacencyOf(network: RoadNetwork): Map<string, Step[]> {
  let adjacency = adjacencyCache.get(network);
  if (adjacency) return adjacency;
  adjacency = new Map();
  for (const node of [...network.cities.map(c => c.id), ...network.junctions.map(j => j.id)]) adjacency.set(node, []);
  for (const edge of network.edges) {
    adjacency.get(edge.a)!.push({ to: edge.b, edge });
    adjacency.get(edge.b)!.push({ to: edge.a, edge });
  }
  for (const steps of adjacency.values()) steps.sort((x, y) => x.to < y.to ? -1 : x.to > y.to ? 1 : 0);
  adjacencyCache.set(network, adjacency);
  return adjacency;
}

export type RoadRoute = {
  routeId: string; originCityId: string; destinationCityId: string; nodeIds: string[]; edgeIds: string[];
  distanceKm: number; motorwayKm: number; mountainPass: boolean; driveMinutes: number;
};

const treeCache = new WeakMap<RoadNetwork, Map<string, Map<string, { km: number; via: Step | null }>>>();
/** Shortest-distance tree from one node. Deterministic: ties go to the smaller node id, then the first relaxation. */
function treeFrom(network: RoadNetwork, source: string) {
  let trees = treeCache.get(network);
  if (!trees) { trees = new Map(); treeCache.set(network, trees); }
  const cached = trees.get(source);
  if (cached) return cached;
  const adjacency = adjacencyOf(network);
  if (!adjacency.has(source)) invalid();
  const best = new Map<string, { km: number; via: Step | null }>([[source, { km: 0, via: null }]]);
  const done = new Set<string>();
  for (;;) {
    let current: string | null = null;
    for (const [node, entry] of best) {
      if (done.has(node)) continue;
      if (current === null || entry.km < best.get(current)!.km || (entry.km === best.get(current)!.km && node < current)) current = node;
    }
    if (current === null) break;
    done.add(current);
    const base = best.get(current)!.km;
    for (const step of adjacency.get(current)!) {
      const km = base + step.edge.km, known = best.get(step.to);
      if (!done.has(step.to) && (!known || km < known.km)) best.set(step.to, { km, via: { to: current, edge: step.edge } });
    }
  }
  trees.set(source, best);
  return best;
}

export function routeIdFor(network: RoadNetwork, originCityId: string, destinationCityId: string): string {
  const origin = network.cities.find(c => c.id === originCityId), destination = network.cities.find(c => c.id === destinationCityId);
  if (!origin || !destination || origin === destination) invalid();
  return `rt-${origin.plate}-${destination.plate}-${ROAD_ROUTE_KIND}`;
}

/** Shortest road route between two province centres (junctions may be on the way, never at the ends). */
export function shortestRoute(network: RoadNetwork, originCityId: string, destinationCityId: string): RoadRoute {
  const routeId = routeIdFor(network, originCityId, destinationCityId);
  const tree = treeFrom(network, originCityId);
  const nodeIds = [destinationCityId], edges: RoadEdge[] = [];
  for (let node = destinationCityId; node !== originCityId;) {
    const entry = tree.get(node);
    if (!entry?.via) invalid();
    edges.push(entry.via.edge); node = entry.via.to; nodeIds.push(node);
  }
  nodeIds.reverse(); edges.reverse();
  return {
    routeId, originCityId, destinationCityId, nodeIds, edgeIds: edges.map(e => e.id),
    distanceKm: edges.reduce((sum, e) => sum + e.km, 0),
    motorwayKm: edges.reduce((sum, e) => sum + (e.roadClass === "motorway" ? e.km : 0), 0),
    mountainPass: edges.some(e => e.mountainPass), driveMinutes: edges.reduce((sum, e) => sum + e.driveMinutes, 0),
  };
}

/** Province-centre pairs whose shortest route length is within [minKm, maxKm], in (origin, destination) id order. */
export function routeCandidates(network: RoadNetwork, origin: string, minKm: number, maxKm: number) {
  const origins = origin === "any" ? network.cities : network.cities.filter(c => c.id === origin);
  if (origins.length !== 1 && origin !== "any") invalid();
  const tier = new Map(network.cities.map(c => [c.id, c.tier]));
  const out: { originCityId: string; destinationCityId: string; weight: number }[] = [];
  for (const o of [...origins].sort((x, y) => x.id < y.id ? -1 : 1)) {
    const tree = treeFrom(network, o.id);
    for (const d of [...network.cities].sort((x, y) => x.id < y.id ? -1 : 1)) {
      if (d.id === o.id) continue;
      const km = tree.get(d.id)!.km;
      if (km >= minKm && km <= maxKm) out.push({ originCityId: o.id, destinationCityId: d.id, weight: (5 - o.tier) * (5 - tier.get(d.id)!) });
    }
  }
  return out;
}

/** Deterministic weighted pick for one pool slot: sha256({domain, companyId, epoch, slot}). */
export function pickRoute(network: RoadNetwork, origin: string, minKm: number, maxKm: number, companyId: string, epoch: number, slot: number): RoadRoute {
  const candidates = routeCandidates(network, origin, minKm, maxKm);
  if (candidates.length < 1) invalid();
  const total = candidates.reduce((sum, c) => sum + c.weight, 0);
  let ticket = Number(BigInt(`0x${digest({ domain: "road_route_pick_v1", companyId, epoch: safe(epoch), slot: safe(slot, 4) }).slice(0, 13)}`) % BigInt(total));
  for (const c of candidates) {
    if (ticket < c.weight) return shortestRoute(network, c.originCityId, c.destinationCityId);
    ticket -= c.weight;
  }
  invalid();
}

/** Source-of-truth network (from the generated module). The pinned hash is the digest of the compact document. */
let sourceNetwork: RoadNetwork | undefined, sourceDigest: string | undefined;
export function trRoadNetwork(): RoadNetwork {
  sourceNetwork ??= validateRoadNetwork(trRoadNetworkDocument(), TR_ROAD_NETWORK_VERSION);
  return sourceNetwork;
}
export function trRoadNetworkDigest(): string {
  sourceDigest ??= digest(trRoadNetworkDocument());
  return sourceDigest;
}
/** The Firestore copy must equal the source document exactly; returns the (cached) source network. */
export function requireRoadNetwork(data: DocumentData | undefined, version: string, expectedHash: string): RoadNetwork {
  if (version !== TR_ROAD_NETWORK_VERSION || expectedHash !== trRoadNetworkDigest()) invalid();
  validateRoadNetwork(data, version);
  if (digest(data) !== expectedHash) invalid();
  return trRoadNetwork();
}

const LEGACY_TO_ID = new Map(TR_CITY_ROWS.flatMap(r => r[6] === null ? [] : [[r[6], r[0]] as const]));
/** Old dev city ids ("ankara") map to the İ2 ids ("tr-06-ankara"); everything else is returned unchanged. */
export function canonicalCityId(id: string): string {
  return LEGACY_TO_ID.get(id) ?? id;
}
