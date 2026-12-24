// Görev 8 (ROUTE_CHOICE_CONTRACT "Görev 8 eki", 21 Dec): the client writes every extra time in real time, so the server gives it
// in ms. getMyContracts route options carry activeEvents [{eventId, extraMs}] (extraMinutes × the contract's own msPerDriveMinute);
// getMyRoadEvents events carry extraMs with the timing of new offers. Pure: no emulator.
import test from 'node:test';
import assert from 'node:assert/strict';
import { trRoadNetwork, trRoadNetworkDigest } from '../functions/lib/roadNetworkModel.js';
import { makeTerms, validateAnyContractConfig, routeOptionsDto } from '../functions/lib/contractModel.js';
import { validateCostCatalog } from '../functions/lib/operatingCosts.js';
import { devWorldDocuments } from '../functions/lib/devWorld.js';
import { NEW_OFFER_CONTRACT_VERSION, NEW_OFFER_MS_PER_DRIVE_MINUTE } from '../functions/lib/devContractIds.js';
import { eventIdsOnRoute, eventsOnRoute } from '../functions/lib/routePlanModel.js';
import { activeEventAt, activeEvents, roadEventDto } from '../functions/lib/roadEventsModel.js';
import { validateConfig } from '../functions/lib/economyModel.js';
import { validateCatalog } from '../functions/lib/logisticsModel.js';

const H = 3600000;
const network = trRoadNetwork();
const world = Object.fromEntries(devWorldDocuments().map(d => [d.path, d.data]));
const economy = validateConfig(world['v2WorldConfig/lc_dev_economy_v1'], 'lc_dev_economy_v1');
const logistics = validateCatalog(world['v2LogisticsCatalog/lc_dev_fleet_v2'], 'lc_dev_fleet_v2');
const costsV2 = validateCostCatalog(world['v2OperatingCostCatalog/lc_dev_operating_cost_v2'], 'lc_dev_operating_cost_v2', logistics, economy);
const costsV3 = validateCostCatalog(world['v2OperatingCostCatalog/lc_dev_operating_cost_v3'], 'lc_dev_operating_cost_v3', logistics, economy);
const v3 = validateAnyContractConfig(world['v2ContractCatalog/lc_dev_contract_v3'], 'lc_dev_contract_v3', logistics, economy);
const v9 = validateAnyContractConfig(world['v2ContractCatalog/lc_dev_contract_v9'], 'lc_dev_contract_v9', logistics, economy);
const assets = [{ assetId: 'lc_starter_driver', kind: 'driver' }, { assetId: 'lc_starter_truck', kind: 'truck' }];
const facility = { facilityCityId: 'ankara', loadingDocks: 2, coldRoom: false };
const offer = (config, costs, slot) => makeTerms(config, slot, assets, economy, costs, undefined, undefined, undefined, undefined,
  facility, { companyId: 'co_a', epoch: 7, network, networkHash: trRoadNetworkDigest() });

test('route options: activeEvents give each event its extraMs = extraMinutes × the contract\'s own msPerDriveMinute; a clear road is negative', () => {
  for (const [config, costs, ms] of [[v9, costsV3, 800], [v3, costsV2, 600]]) {
    const terms = offer(config, costs, 0);
    assert.equal(terms.routeChoice.msPerDriveMinute, ms, config.version);
    const eventsOn = edgeIds => [{ eventId: `ev-a-${edgeIds[0]}`, extraMinutes: 90 }, { eventId: 'ev-b', extraMinutes: -12 }];
    const dto = routeOptionsDto(terms, undefined, eventsOn);
    assert.equal(dto.routeOptions.length, terms.routeChoice.options.length);
    dto.routeOptions.forEach((o, i) => {
      const first = terms.routeChoice.options[i].edgeIds[0];
      assert.deepEqual(o.activeEventIds, [`ev-a-${first}`, 'ev-b'], 'the ids stay as they were');
      assert.deepEqual(o.activeEvents, [{ eventId: `ev-a-${first}`, extraMs: 90 * ms }, { eventId: 'ev-b', extraMs: -12 * ms }]);
    });
    const quiet = routeOptionsDto(terms, undefined, () => []);
    for (const o of quiet.routeOptions) { assert.deepEqual(o.activeEventIds, []); assert.deepEqual(o.activeEvents, []); }
  }
});

test('eventsOnRoute: the same events as eventIdsOnRoute, each with the extraMinutes its edge has now', () => {
  const terms = offer(v9, costsV3, 0);
  let seen = 0;
  for (let hour = Math.floor(Date.UTC(2026, 11, 1) / H), end = hour + 24 * 30; hour < end && seen < 3; hour++) {
    const now = hour * H + 60000;
    for (const option of terms.routeChoice.options) {
      const ids = eventIdsOnRoute(terms, now)(option.edgeIds), events = eventsOnRoute(terms, now)(option.edgeIds);
      assert.deepEqual(events.map(e => e.eventId), ids);
      if (!events.length) continue;
      seen++;
      for (const e of events) {
        const edge = network.edges.find(x => e.eventId.endsWith(`-${x.id}`));
        assert.equal(e.extraMinutes, activeEventAt(network.version, edge, now, 'road_events_v3').extraMinutes);
      }
    }
  }
  assert.ok(seen > 0, 'no event on the offer\'s routes in December');
  assert.equal(eventsOnRoute({ ...terms, routeChoice: undefined }, 0), undefined, 'no route choice, no events');
});

test('road event summary: extraMs = extraMinutes × the new offers\' msPerDriveMinute, the catalog the offer generator uses', () => {
  assert.equal(NEW_OFFER_CONTRACT_VERSION, 'lc_dev_contract_v10');
  assert.equal(world[`v2ContractCatalog/${NEW_OFFER_CONTRACT_VERSION}`].roadNetwork.msPerDriveMinute, NEW_OFFER_MS_PER_DRIVE_MINUTE,
    'the server constant follows the new offers\' catalog');
  const events = activeEvents(network, Date.UTC(2026, 11, 21, 12), 'road_events_v3');
  assert.ok(events.length > 0);
  for (const e of events) {
    const dto = roadEventDto(e, NEW_OFFER_MS_PER_DRIVE_MINUTE);
    assert.equal(dto.extraMs, e.extraMinutes * NEW_OFFER_MS_PER_DRIVE_MINUTE);
    assert.equal(dto.extraMinutes, e.extraMinutes);
  }
  assert.ok(!('extraMs' in roadEventDto(events[0])), 'without a timing nothing is invented');
});
