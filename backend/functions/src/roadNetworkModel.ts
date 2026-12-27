import { DocumentData } from "firebase-admin/firestore";
import { MAX_POOL_SLOTS } from "./offerPoolModel";
import { exact, invalid, safe, versionId } from "./economyModel";
import { digest } from "./logisticsModel";
import {
  TR_CITY_CATALOG_VERSION, TR_CITY_ROWS, TR_JUNCTION_ROWS, TR_ROAD_NETWORK_VERSION, TR_ROAD_ROWS, TR_SPEEDS_KMH,
} from "./trGeoData";
import { catalogApproval } from "./runtimeEnvironment";

/**
 * İ2 Türkiye road network (ROAD_NETWORK_CONTRACT). Immutable world graph: 81 province centres, junction nodes and
 * motorway / state road corridors. Rows are compact strings because canonicalJson caps a document at 2048 nodes.
 * Pure: no Firestore access. Distances, drive time and route choice are computed here, never on the client.
 */
export const ROAD_NETWORK_COLLECTION = "v2RoadNetworkCatalog";
export const ROAD_ROUTE_VERIFICATION = "tr_road_network";
export const ROAD_ROUTE_KIND = "shortest" as const;
export { TR_CITY_CATALOG_VERSION, TR_ROAD_NETWORK_VERSION };

const CITY_ID = /^tr-(\d{2})-[a-z]+$/;
const JUNCTION_ID = /^tr-j-[a-z]+$/;
const ROAD_CLASSES = ["motorway", "state_road"] as const;
type RoadClass = typeof ROAD_CLASSES[number];

export function trRoadNetworkDocument(): Record<string, unknown> {
  return {
    schemaVersion: 1, version: TR_ROAD_NETWORK_VERSION, approval: catalogApproval(), cityCatalogVersion: TR_CITY_CATALOG_VERSION,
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
  if (data.schemaVersion !== 1 || data.version !== versionId(version) || data.approval !== catalogApproval()) invalid();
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
  const network = { schemaVersion: 1 as const, version, approval: catalogApproval(), cityCatalogVersion, speedsKmh,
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

/** İ3 route kinds (ROUTE_CHOICE_CONTRACT §2): shortest by km, fastest by drive minutes (then km), nomotorway by km without motorways. */
export const ROUTE_KINDS = ["shortest", "fastest", "nomotorway"] as const;
export type RouteKind = typeof ROUTE_KINDS[number];
/** fastest: minutes first, km second (km < 100000 on any route). */
function weightOf(kind: RouteKind, edge: RoadEdge): number | null {
  if (kind === "nomotorway" && edge.roadClass === "motorway") return null;
  return kind === "fastest" ? edge.driveMinutes * 100000 + edge.km : edge.km;
}

type Tree = Map<string, { km: number; via: Step | null }>;
const treeCache = new WeakMap<RoadNetwork, Map<string, Tree>>();
/** Least-weight tree from one node for a route kind. Deterministic: ties go to the smaller node id, then the first relaxation.
 * (`km` holds the kind's weight; for shortest it is the distance.) */
function treeFrom(network: RoadNetwork, source: string, kind: RouteKind = "shortest"): Tree {
  let trees = treeCache.get(network);
  if (!trees) { trees = new Map(); treeCache.set(network, trees); }
  const key = `${kind}|${source}`, cached = trees.get(key);
  if (cached) return cached;
  const adjacency = adjacencyOf(network);
  if (!adjacency.has(source)) invalid();
  const best: Tree = new Map([[source, { km: 0, via: null }]]);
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
      const weight = weightOf(kind, step.edge);
      if (weight === null) continue;
      const km = base + weight, known = best.get(step.to);
      if (!done.has(step.to) && (!known || km < known.km)) best.set(step.to, { km, via: { to: current, edge: step.edge } });
    }
  }
  trees.set(key, best);
  return best;
}

/** Route id part for a node: the plate of a province centre ("06"), the name of a junction ("gerede"). */
export function nodeKey(network: RoadNetwork, nodeId: string): string {
  const city = network.cities.find(c => c.id === nodeId);
  if (city) return city.plate;
  if (!network.junctions.some(j => j.id === nodeId)) invalid();
  return nodeId.slice("tr-j-".length);
}

export type RoadPath = { nodeIds: string[]; edgeIds: string[]; distanceKm: number; motorwayKm: number; mountainPass: boolean; driveMinutes: number };
/** Facts of an edge sequence (sums over the network's edges). */
export function pathFacts(network: RoadNetwork, nodeIds: string[], edgeIds: string[]): RoadPath {
  const byId = edgeIndexOf(network);
  if (nodeIds.length < 2 || edgeIds.length !== nodeIds.length - 1) invalid();
  const edges = edgeIds.map((id, i) => {
    const edge = byId.get(id);
    if (!edge || !((edge.a === nodeIds[i] && edge.b === nodeIds[i + 1]) || (edge.b === nodeIds[i] && edge.a === nodeIds[i + 1]))) invalid();
    return edge;
  });
  return { nodeIds: [...nodeIds], edgeIds: [...edgeIds], distanceKm: edges.reduce((sum, e) => sum + e.km, 0),
    motorwayKm: edges.reduce((sum, e) => sum + (e.roadClass === "motorway" ? e.km : 0), 0),
    mountainPass: edges.some(e => e.mountainPass), driveMinutes: edges.reduce((sum, e) => sum + e.driveMinutes, 0) };
}
const edgeIndexCache = new WeakMap<RoadNetwork, Map<string, RoadEdge>>();
export function edgeIndexOf(network: RoadNetwork): Map<string, RoadEdge> {
  let index = edgeIndexCache.get(network);
  if (!index) { index = new Map(network.edges.map(e => [e.id, e])); edgeIndexCache.set(network, index); }
  return index;
}

/** Least-weight path of a kind from any node to any other node; null when unreachable (a no-motorway path may not exist). */
export function pathByKind(network: RoadNetwork, from: string, to: string, kind: RouteKind): RoadPath | null {
  if (from === to) invalid();
  const tree = treeFrom(network, from, kind);
  if (!adjacencyOf(network).has(to)) invalid();
  if (!tree.has(to)) return null;
  const nodeIds = [to], edgeIds: string[] = [];
  for (let node = to; node !== from;) {
    const entry = tree.get(node)!;
    edgeIds.push(entry.via!.edge.id); node = entry.via!.to; nodeIds.push(node);
  }
  return pathFacts(network, nodeIds.reverse(), edgeIds.reverse());
}

export function routeIdFor(network: RoadNetwork, originCityId: string, destinationCityId: string, kind: RouteKind = ROAD_ROUTE_KIND): string {
  const origin = network.cities.find(c => c.id === originCityId), destination = network.cities.find(c => c.id === destinationCityId);
  if (!origin || !destination || origin === destination) invalid();
  return `rt-${origin.plate}-${destination.plate}-${kind}`;
}

/** Shortest road route between two province centres (junctions may be on the way, never at the ends). */
export function shortestRoute(network: RoadNetwork, originCityId: string, destinationCityId: string): RoadRoute {
  const routeId = routeIdFor(network, originCityId, destinationCityId);
  const path = pathByKind(network, originCityId, destinationCityId, "shortest");
  if (!path) invalid();
  return { routeId, originCityId, destinationCityId, ...path };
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

/** Ş6 (CITY_UNLOCK_CONTRACT §8): both ends open. Origins: all open cities for "any", the template's origin when open,
 * otherwise the open city nearest to it. The band's open pairs (same weights as routeCandidates); when the band has
 * none, each origin's nearest accepted open destination (owner decision 3). Shortest-road km, ties by smaller id. */
export function openRouteCandidates(network: RoadNetwork, origin: string, minKm: number, maxKm: number, open: ReadonlySet<string>,
  accept: (c: { originCityId: string; destinationCityId: string }) => boolean) {
  const cities = new Map(network.cities.map(c => [c.id, c.tier]));
  const openIds = [...open].sort();
  if (openIds.length < 2 || openIds.some(id => !cities.has(id))) invalid();
  if (origin !== "any" && !cities.has(origin)) invalid();
  const byDistance = (from: string) => {
    const tree = treeFrom(network, from);
    return openIds.filter(id => id !== from).map(id => ({ id, km: tree.get(id)!.km }))
      .sort((a, b) => a.km - b.km || (a.id < b.id ? -1 : 1));
  };
  const origins = origin === "any" ? openIds : open.has(origin) ? [origin] : [byDistance(origin)[0]!.id];
  const pair = (o: string, d: string) => ({ originCityId: o, destinationCityId: d, weight: (5 - cities.get(o)!) * (5 - cities.get(d)!) });
  const band: ReturnType<typeof pair>[] = [];
  for (const o of origins) {
    const tree = treeFrom(network, o);
    for (const d of openIds) {
      if (d === o) continue;
      const km = tree.get(d)!.km;
      if (km >= minKm && km <= maxKm && accept(pair(o, d))) band.push(pair(o, d));
    }
  }
  if (band.length > 0) return band;
  const fallback: ReturnType<typeof pair>[] = [];
  for (const o of origins) {
    const nearest = byDistance(o).find(d => accept(pair(o, d.id)));
    if (nearest) fallback.push(pair(o, nearest.id));
  }
  return fallback;
}

/** Deterministic weighted pick for one pool slot: sha256({domain, companyId, epoch, slot}).
 * İ3: `filter` keeps only the pairs a route-choice catalog can offer (at least two route options), with its own domain. */
/**
 * CITY_UNLOCK_CONTRACT §8a new-city guarantee: a route into `destination` (no km band). The origin is `origin` when that
 * pair is accepted, otherwise the open city nearest to the destination whose pair is (shortest-road km, ties by smaller id).
 * Undefined when no open origin has an accepted pair; the caller then uses the slot's normal rule.
 */
export function pickForcedRoute(network: RoadNetwork, origin: string, destination: string, open: ReadonlySet<string>,
  filter?: { accept(originCityId: string, destinationCityId: string): boolean }): RoadRoute | undefined {
  if (!open.has(origin) || !open.has(destination) || origin === destination) invalid();
  const accept = (o: string) => !filter || filter.accept(o, destination);
  if (accept(origin)) return shortestRoute(network, origin, destination);
  const tree = treeFrom(network, destination);
  const next = [...open].filter(id => id !== destination && id !== origin).map(id => ({ id, km: tree.get(id)!.km }))
    .sort((a, b) => a.km - b.km || (a.id < b.id ? -1 : 1)).find(c => accept(c.id));
  return next ? shortestRoute(network, next.id, destination) : undefined;
}

export function pickRoute(network: RoadNetwork, origin: string, minKm: number, maxKm: number, companyId: string, epoch: number, slot: number,
  filter?: { domain: string; accept(originCityId: string, destinationCityId: string): boolean }, open?: ReadonlySet<string>): RoadRoute {
  const accept = (c: { originCityId: string; destinationCityId: string }) => !filter || filter.accept(c.originCityId, c.destinationCityId);
  const candidates = open ? openRouteCandidates(network, origin, minKm, maxKm, open, accept) : routeCandidates(network, origin, minKm, maxKm).filter(accept);
  if (candidates.length < 1) invalid();
  const total = candidates.reduce((sum, c) => sum + c.weight, 0);
  let ticket = Number(BigInt(`0x${digest({ domain: filter?.domain ?? "road_route_pick_v1", companyId, epoch: safe(epoch), slot: safe(slot, MAX_POOL_SLOTS - 1) }).slice(0, 13)}`) % BigInt(total));
  for (const c of candidates) {
    if (ticket < c.weight) return shortestRoute(network, c.originCityId, c.destinationCityId);
    ticket -= c.weight;
  }
  invalid();
}

/** CONTRACT_CONTRACT "Tır sayısıyla büyüyen havuz eki": pickRoute over the open cities without a route already in this list
 * (`listed`). `recent` holds the last lists, newest first: a route of the newest list has weight 1, one list further back
 * freshWeight times more, and a route in none of them the most. When the slot's band has no
 * unlisted route left, one of the three unlisted open pairs closest to the band is drawn; only when there is none can a route repeat. */
export function pickFreshRoute(network: RoadNetwork, origin: string, minKm: number, maxKm: number, companyId: string, epoch: number, slot: number,
  filter: { domain: string; accept(originCityId: string, destinationCityId: string): boolean } | undefined, open: ReadonlySet<string>,
  variety: { listed: readonly string[]; recent: readonly { routeIds: readonly string[] }[] }, freshWeight: number): RoadRoute {
  const accept = (c: { originCityId: string; destinationCityId: string }) => !filter || filter.accept(c.originCityId, c.destinationCityId);
  const plate = new Map(network.cities.map(c => [c.id, c.plate]));
  const idOf = (c: { originCityId: string; destinationCityId: string }) => `rt-${plate.get(c.originCityId)}-${plate.get(c.destinationCityId)}-shortest`;
  const listed = new Set(variety.listed), recent = variety.recent.map(list => new Set(list.routeIds));
  const freshness = (id: string) => { const age = recent.findIndex(list => list.has(id)); return safe(freshWeight, 10) ** (age < 0 ? recent.length : age); };
  const band = openRouteCandidates(network, origin, minKm, maxKm, open, accept);
  let candidates = band.filter(c => !listed.has(idOf(c)));
  if (candidates.length < 1) {
    const gap = (km: number) => Math.max(minKm - km, km - maxKm, 0);
    const wide = openRouteCandidates(network, origin, 1, Number.MAX_SAFE_INTEGER, open, accept).filter(c => !listed.has(idOf(c)))
      .map(c => ({ c, id: idOf(c), gap: gap(treeFrom(network, c.originCityId).get(c.destinationCityId)!.km) }))
      .sort((a, b) => a.gap - b.gap || (a.id < b.id ? -1 : 1));
    // The three nearest to the band, so a headquarters with few near cities does not show the same one in every list.
    candidates = wide.length > 0 ? wide.slice(0, 3).map(w => w.c) : band;
  }
  if (candidates.length < 1) invalid();
  const weighted = candidates.map(c => ({ c, weight: c.weight * freshness(idOf(c)) }));
  const total = weighted.reduce((sum, w) => sum + w.weight, 0);
  let ticket = Number(BigInt(`0x${digest({ domain: "road_route_pick_v3", companyId, epoch: safe(epoch), slot: safe(slot, MAX_POOL_SLOTS - 1) }).slice(0, 13)}`) % BigInt(total));
  for (const w of weighted) {
    if (ticket < w.weight) return shortestRoute(network, w.c.originCityId, w.c.destinationCityId);
    ticket -= w.weight;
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
const ID_TO_LEGACY = new Map(TR_CITY_ROWS.flatMap(r => r[6] === null ? [] : [[r[0], r[6]] as const]));
/** The inverse: a start city's İ2 id ("tr-06-ankara") as its old dev id ("ankara"); every other id unchanged. */
export function legacyCityId(id: string): string {
  return ID_TO_LEGACY.get(id) ?? id;
}
