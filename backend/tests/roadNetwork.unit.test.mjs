// İ2 Türkiye road network: generated data, graph model, network-driven contract terms, rate costs, routing delivery rules,
// legacy city ids, and the client copy in data/geo. Pure: no emulator.
import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import {
  validateRoadNetwork, trRoadNetworkDocument, trRoadNetwork, trRoadNetworkDigest, requireRoadNetwork, shortestRoute, pickRoute, routeCandidates,
  canonicalCityId, TR_ROAD_NETWORK_VERSION,
} from '../functions/lib/roadNetworkModel.js';
import { TR_CITY_ROWS, TR_ROAD_ROWS, TR_JUNCTION_ROWS } from '../functions/lib/trGeoData.js';
import { makeTerms, validateContract, contractDto, validateAnyContractConfig, contractIdFor } from '../functions/lib/contractModel.js';
import { assertRoadConfigOnNetwork, validateRouting } from '../functions/lib/roadContractModel.js';
import { makeCostQuote, validateCostCatalog } from '../functions/lib/operatingCosts.js';
import { validateDeliveryRules } from '../functions/lib/deliveryModel.js';
import { questMatches } from '../functions/lib/dailyQuestsModel.js';
import { devWorldDocuments, DEV_ROAD_JOBS } from '../functions/lib/devWorld.js';
import { validateConfig } from '../functions/lib/economyModel.js';
import { validateCatalog, digest } from '../functions/lib/logisticsModel.js';
import { Timestamp } from 'firebase-admin/firestore';

const network = trRoadNetwork();
const km = (a, b) => shortestRoute(network, a, b).distanceKm;
const clone = value => structuredClone(value);
/** structuredClone drops the Timestamp class: keep the instances, deep-copy the rest. */
const cloneDoc = doc => ({ ...doc, terms: structuredClone(doc.terms) });

test('catalog: 81 provinces in plate order, stable ids, 7 regions, tiers 1-4, legacy ids for the 8 old dev cities', () => {
  assert.equal(TR_CITY_ROWS.length, 81);
  TR_CITY_ROWS.forEach((row, i) => {
    assert.equal(row[1], String(i + 1).padStart(2, '0'));
    assert.match(row[0], new RegExp(`^tr-${row[1]}-[a-z]+$`));
  });
  assert.equal(new Set(TR_CITY_ROWS.map(r => r[2])).size, 7);
  assert.deepEqual([...new Set(TR_CITY_ROWS.map(r => r[3]))].sort(), [1, 2, 3, 4]);
  assert.deepEqual(TR_CITY_ROWS.filter(r => r[6]).map(r => [r[6], r[0]]).sort(), [
    ['adana', 'tr-01-adana'], ['ankara', 'tr-06-ankara'], ['antalya', 'tr-07-antalya'], ['bursa', 'tr-16-bursa'],
    ['diyarbakir', 'tr-21-diyarbakir'], ['istanbul', 'tr-34-istanbul'], ['izmir', 'tr-35-izmir'], ['trabzon', 'tr-61-trabzon']]);
  assert.equal(canonicalCityId('ankara'), 'tr-06-ankara'); assert.equal(canonicalCityId('tr-06-ankara'), 'tr-06-ankara');
  assert.equal(canonicalCityId('elsewhere'), 'elsewhere');
});

test('graph: connected, every province reachable from Ankara, spot checks within 10% of the references', () => {
  const ankara = 'tr-06-ankara';
  for (const [id] of TR_CITY_ROWS) if (id !== ankara) assert.ok(km(ankara, id) > 0, id);
  // Task brief references (ROAD_NETWORK_CONTRACT "Spot kontrolü"): Ankara–İstanbul ~450, İstanbul–İzmir ~480, Ankara–Erzurum ~880.
  for (const [a, b, ref] of [['tr-06-ankara', 'tr-34-istanbul', 450], ['tr-34-istanbul', 'tr-35-izmir', 480], ['tr-06-ankara', 'tr-25-erzurum', 880]]) {
    const d = km(a, b);
    assert.ok(Math.abs(d - ref) / ref <= 0.10, `${a}–${b} ${d} vs ${ref}`);
    assert.equal(km(b, a), d); // undirected
  }
  const route = shortestRoute(network, 'tr-06-ankara', 'tr-34-istanbul');
  assert.equal(route.routeId, 'rt-06-34-shortest');
  assert.equal(route.nodeIds[0], 'tr-06-ankara'); assert.equal(route.nodeIds.at(-1), 'tr-34-istanbul');
  assert.equal(route.edgeIds.length, route.nodeIds.length - 1);
  assert.ok(route.motorwayKm > 0 && route.motorwayKm <= route.distanceKm); assert.equal(route.mountainPass, true); // Bolu Dağı
  assert.ok(route.driveMinutes >= Math.ceil(route.distanceKm * 60 / 85));
  assert.deepEqual(shortestRoute(network, 'tr-06-ankara', 'tr-34-istanbul'), route); // deterministic
  assert.throws(() => shortestRoute(network, 'tr-06-ankara', 'tr-06-ankara'));
  assert.throws(() => shortestRoute(network, 'tr-06-ankara', 'tr-j-gebze'));
});

test('document: compact rows, canonical size, strict validation, Firestore copy must equal the source digest', () => {
  const doc = trRoadNetworkDocument();
  assert.equal(doc.cities.length, 81); assert.equal(doc.edges.length, TR_ROAD_ROWS.length); assert.equal(doc.junctions.length, TR_JUNCTION_ROWS.length);
  assert.equal(digest(doc), trRoadNetworkDigest());
  assert.equal(requireRoadNetwork(clone(doc), TR_ROAD_NETWORK_VERSION, trRoadNetworkDigest()), network);
  const tamper = [
    d => { d.edges[0] = d.edges[0].replace(/\|(\d+)\|/, (_, n) => `|${Number(n) + 1}|`); },
    d => { d.cities.pop(); },
    d => { d.cities[5] = d.cities[5].replace('tr-06-ankara', 'tr-07-ankara'); },
    d => { d.edges.push('e-06-34|tr-06-ankara|tr-34-istanbul|1|motorway|0'); },
    d => { d.edges[0] = d.edges[0].replace(/\|[a-z_]+\|([01])$/, '|toll_road|$1'); },
    d => { d.speedsKmh.motorway = 0; },
    d => { d.approval = 'production'; },
    d => { d.extra = 1; },
  ];
  for (const change of tamper) {
    const d = clone(doc); change(d);
    assert.throws(() => requireRoadNetwork(d, TR_ROAD_NETWORK_VERSION, trRoadNetworkDigest()));
  }
  // A disconnected graph is refused even with a matching shape.
  const cut = clone(doc); cut.edges = cut.edges.filter(e => !e.includes('tr-79-kilis'));
  assert.throws(() => validateRoadNetwork(cut, TR_ROAD_NETWORK_VERSION));
  assert.throws(() => requireRoadNetwork(clone(doc), 'lc_tr_roads_v2', trRoadNetworkDigest()));
});

test('client copy (data/geo) matches the backend copy: same cities, corridors, lengths and classes', () => {
  const cities = JSON.parse(readFileSync(new URL('../../data/geo/tr-cities.json', import.meta.url), 'utf8'));
  const roads = JSON.parse(readFileSync(new URL('../../data/geo/tr-roads.json', import.meta.url), 'utf8'));
  assert.equal(cities.version, 'lc_tr_cities_v1'); assert.equal(roads.version, TR_ROAD_NETWORK_VERSION);
  assert.deepEqual(cities.cities.map(c => [c.id, c.plate, c.region, c.populationTier, Math.round(c.lat * 1e5), Math.round(c.lon * 1e5), c.legacyId]),
    TR_CITY_ROWS.map(r => [...r]));
  for (const c of cities.cities) {
    assert.ok(c.name.tr && c.name.en && c.name.de && c.iconDescription && c.source.coordinates, c.id);
    assert.ok(c.populationTier === cities.populationTiers.find(t => c.population >= t.minPopulation).tier, c.id);
  }
  assert.deepEqual(roads.edges.map(e => [e.id, e.a, e.b, e.lengthKm, e.roadClass, e.mountainPass]), TR_ROAD_ROWS.map(r => [...r]));
  for (const e of roads.edges) {
    assert.ok(e.polyline.length >= 2, e.id);
    assert.equal(e.motorway, e.roadClass === 'motorway');
    assert.equal(network.edges.find(x => x.id === e.id).driveMinutes, e.driveMinutes, e.id);
  }
  assert.ok(roads.attribution.openStreetMap.includes('OpenStreetMap'));
});

// Dev world documents, validated through the same models the callables use.
const world = Object.fromEntries(devWorldDocuments().map(d => [d.path, d.data]));
const economy = validateConfig(world['v2WorldConfig/lc_dev_economy_v1'], 'lc_dev_economy_v1');
const logistics = validateCatalog(world['v2LogisticsCatalog/lc_dev_fleet_v2'], 'lc_dev_fleet_v2');
const costs = validateCostCatalog(world['v2OperatingCostCatalog/lc_dev_operating_cost_v2'], 'lc_dev_operating_cost_v2', logistics, economy);
const config = validateAnyContractConfig(world['v2ContractCatalog/lc_dev_contract_v2'], 'lc_dev_contract_v2', logistics, economy);
const assets = [{ assetId: 'lc_starter_driver', kind: 'driver' }, { assetId: 'lc_starter_truck', kind: 'truck' }];
const facility = { facilityCityId: 'ankara', loadingDocks: 2, coldRoom: false };
const road = (companyId, epoch) => ({ companyId, epoch, network, networkHash: trRoadNetworkDigest() });

test('every candidate pair of every dev slot pays a positive net; reward = quantity × floor(rate × km / 1000)', () => {
  assertRoadConfigOnNetwork(config, network);
  for (const t of config.templates) {
    for (const c of routeCandidates(network, t.originCityId, t.minKm, t.maxKm)) {
      const r = shortestRoute(network, c.originCityId, c.destinationCityId);
      const gross = t.quantity * Math.floor(t.rewardPerUnitPerKmMilli * r.distanceKm / 1000);
      const quote = makeCostQuote(costs, t.id, r.routeId, t.cargoId, gross, r); // throws unless gross > costs
      assert.ok(quote.netReward > 0);
    }
  }
});

test('offer terms: deterministic pick per company/epoch/slot, origin and distance band, pinned routing, warehouse bonus on the legacy facility id', () => {
  const terms = DEV_ROAD_JOBS.map((_, slot) => makeTerms(config, slot, assets, economy, costs, undefined, undefined, undefined, undefined, facility, road('co_a', 7)));
  terms.forEach((t, slot) => {
    const template = config.templates[slot];
    assert.equal(t.templateId, template.id);
    if (template.originCityId !== 'any') assert.equal(t.route.originCityId, template.originCityId);
    assert.ok(t.route.distance >= template.minKm && t.route.distance <= template.maxKm);
    assert.equal(t.route.verification, 'tr_road_network'); assert.equal(t.route.unit, 'km');
    assert.equal(t.reward, template.quantity * Math.floor(template.rewardPerUnitPerKmMilli * t.route.distance / 1000));
    assert.equal(t.routing.durationMs, Math.min(1800000, Math.max(30000, t.routing.driveMinutes * 600)));
    assert.equal(t.routing.xp, template.xpBase + Math.floor(t.route.distance * template.xpPer100Km / 100));
    assert.equal(t.settlement.fuelCost, 230 * t.route.distance); assert.equal(t.settlement.tollCost, 60 * t.routing.motorwayKm);
    assert.equal(t.warehouse.facilityCityId, 'tr-06-ankara');
    assert.equal(t.warehouse.bonusBps, t.route.originCityId === 'tr-06-ankara' ? (t.coldChain ? 500 : 1500) : 0);
    validateRouting(t.routing, t.route);
  });
  const again = makeTerms(config, 0, assets, economy, costs, undefined, undefined, undefined, undefined, facility, road('co_a', 7));
  assert.equal(digest(again), digest(terms[0]));
  // Other companies or epochs see other routes (weighted pick over many candidates).
  const picks = new Set();
  for (let epoch = 0; epoch < 40; epoch++) picks.add(pickRoute(network, 'any', 100, 400, 'co_b', epoch, 3).routeId);
  assert.ok(picks.size > 20, String(picks.size));
  // A route-table catalog can not be given a road context, and a road catalog needs one.
  assert.throws(() => makeTerms(config, 0, assets, economy, costs, undefined, undefined, undefined, undefined, facility, undefined));
  assert.throws(() => makeTerms(config, 0, assets, economy, costs, undefined, undefined, undefined, undefined, facility, { ...road('co_a', 7), networkHash: '0'.repeat(64) }));
});

test('contract snapshot: validates, DTO adds distanceKm and routing, tampered routing fails closed', () => {
  const companyId = 'co_a', epoch = 7, slot = 2;
  const terms = makeTerms(config, slot, assets, economy, costs, undefined, undefined, undefined, undefined, facility, road(companyId, epoch));
  const id = contractIdFor(companyId, epoch, slot);
  const doc = { schemaVersion: 2, companyId, contractId: id, status: 'offered', epoch, slot, terms, termsHash: digest(terms),
    createdAt: Timestamp.fromMillis(epoch * 3600000), expiresAt: Timestamp.fromMillis(epoch * 3600000 + 3600000) };
  const contract = validateContract(cloneDoc(doc), id, companyId);
  const dto = contractDto(contract, epoch * 3600000 + 1);
  assert.equal(dto.distanceKm, terms.route.distance); assert.equal(dto.originCityId, 'tr-06-ankara');
  assert.deepEqual(dto.routing, { routeId: terms.route.id, kind: 'shortest', networkVersion: 'lc_tr_roads_v1', nodeIds: terms.routing.nodeIds,
    edgeIds: terms.routing.edgeIds, distanceKm: terms.route.distance, motorwayKm: terms.routing.motorwayKm, mountainPass: terms.routing.mountainPass,
    driveMinutes: terms.routing.driveMinutes, durationMs: terms.routing.durationMs });
  const broken = [
    d => { d.terms.routing.nodeIds[0] = 'tr-34-istanbul'; },
    d => { d.terms.routing.edgeIds.pop(); },
    d => { d.terms.routing.kind = 'fastest'; },
    d => { d.terms.route.verification = 'kgm_ilmesafe'; },
    d => { d.terms.routing.motorwayKm = d.terms.route.distance + 1; },
    d => { delete d.terms.routing; d.termsHash = digest(d.terms); },
  ];
  for (const change of broken) {
    const d = cloneDoc(doc); change(d); d.termsHash = digest(d.terms);
    assert.throws(() => validateContract(d, id, companyId));
  }
  const rules = world['v2DeliveryRules/lc_dev_contract_v2'];
  const { rule } = validateDeliveryRules(rules, terms);
  assert.deepEqual(rule, { routeId: terms.route.id, cargoId: terms.cargo.id, durationMs: terms.routing.durationMs, xp: terms.routing.xp });
  assert.throws(() => validateDeliveryRules({ ...rules, policy: 'x' }, terms));
  assert.throws(() => validateDeliveryRules(world['v2DeliveryRules/lc_dev_contract_v1'], terms)); // v1 rules never time a network contract
});

test('rate cost catalog: strict schema; entry catalogs refuse route facts and rate catalogs require them', () => {
  const raw = world['v2OperatingCostCatalog/lc_dev_operating_cost_v2'];
  for (const change of [d => { d.rates.fuelPerKm = -1; }, d => { d.rates.extra = 1; }, d => { d.entries = []; }, d => { d.policy = 'x'; }]) {
    const d = clone(raw); change(d);
    assert.throws(() => validateCostCatalog(d, 'lc_dev_operating_cost_v2', logistics, economy));
  }
  assert.throws(() => makeCostQuote(costs, 't', 'r', 'c', 1000000)); // no route facts
  const v1 = validateCostCatalog(world['v2OperatingCostCatalog/lc_dev_operating_cost_v1'], 'lc_dev_operating_cost_v1', logistics, economy);
  const e = v1.entries[0];
  assert.throws(() => makeCostQuote(v1, e.templateId, e.routeId, e.cargoId, 10000000, { distanceKm: 1, motorwayKm: 0, driveMinutes: 1 }));
  assert.equal(makeCostQuote(v1, e.templateId, e.routeId, e.cargoId, 10000000).settlementVersion, 2);
});

test('daily city quest: the legacy quest city id matches network ids, other cities do not', () => {
  const quest = { questId: 'dq_medium_city_istanbul', type: 'city', params: { cityId: 'istanbul' } };
  const leg = (o, d) => ({ kind: 'delivery', distanceKm: 478, originCityId: o, destinationCityId: d });
  assert.equal(questMatches(quest, leg('tr-06-ankara', 'tr-34-istanbul')), true);
  assert.equal(questMatches(quest, leg('tr-34-istanbul', 'tr-06-ankara')), true);
  assert.equal(questMatches(quest, leg('istanbul', 'ankara')), true); // pre-İ2 contracts
  assert.equal(questMatches(quest, leg('tr-06-ankara', 'tr-16-bursa')), false);
});
