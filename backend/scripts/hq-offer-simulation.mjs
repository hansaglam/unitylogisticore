// CITY_UNLOCK_CONTRACT §8a (owner option B, 22 Dec): the far-HQ check. For EACH of the 81 provinces as headquarters, a fresh
// player (HQ + its two free neighbours + the 8 start cities open, starter fleet and facility, nothing delivered yet) runs
// the REAL first-setup chain on the in-memory Firestore over the real dev world. selectHeadquarters builds the first pool,
// then every following epoch the first getMyContracts page builds the next one. Per HQ it reports the offers per refresh,
// the HQ slots, the new-city guarantee and the earnings (net claim + warehouse bonus, LGC).
// No emulator, no network: everything runs in this process. Usage, from backend/ after `npm run build`:
//   node scripts/hq-offer-simulation.mjs [--epochs 24] [--markdown]
// tests/hqOfferSimulation.unit.test.mjs runs the same function and asserts the floors.
import { pathToFileURL } from 'node:url';
import { LOCAL_ENDPOINTS, LOCAL_PROJECT } from '../functions/lib/localEnvironment.js';

Object.assign(process.env, { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' });
const { FakeFirestore } = await import('../tests/fakeFirestore.mjs');
const C = await import('../functions/lib/cities.js');
const R = await import('../functions/lib/roadNetworkModel.js');
const { devWorldDocuments } = await import('../functions/lib/devWorld.js');
const { initializeIdentity } = await import('../functions/lib/identity.js');
const { companyIdForUid, createCompanyCommand } = await import('../functions/lib/company.js');
const { initializeCompanyEconomyCommand } = await import('../functions/lib/economy.js');
const { provisionCompanyStarterFleetCommand } = await import('../functions/lib/fleet.js');
const { provisionCompanyStarterFacilityCommand } = await import('../functions/lib/facility.js');
const { readMyContracts } = await import('../functions/lib/contracts.js');
const { DEV_CONTRACT_V4_POOL, NEW_OFFER_CONTRACT_VERSION } = await import('../functions/lib/devContractIds.js');

const EPOCH_MS = DEV_CONTRACT_V4_POOL.epochDurationMs;
const SCALE = 100; // LGC scale 2

/** One row per HQ. `epochs` pools per HQ (the first from selectHeadquarters, the rest from getMyContracts). */
export async function simulateHeadquarters({ epochs = 24, cityIds } = {}) {
  const network = R.trRoadNetwork();
  const world = devWorldDocuments();
  const catalog = world.find(d => d.path === `v2ContractCatalog/${NEW_OFFER_CONTRACT_VERSION}`).data;
  const band = catalog.templates.map(t => [t.minKm, t.maxKm]);
  const hqSlots = catalog.templates.flatMap((t, slot) => t.originCityId === 'any' ? [] : [slot]);
  const rows = [];
  for (const hq of cityIds ?? network.cities.map(c => c.id).sort()) {
    // A fresh store per HQ keeps every run independent and small.
    const clock = { now: Date.parse('2027-01-11T06:00:30Z') }, tick = () => clock.now;
    const db = new FakeFirestore(() => clock.now);
    for (const { path, data } of world) db.seed(path, data);
    const auth = { uid: `hqsim_${hq}` }, req = (k, p = {}) => ({ protocolVersion: 1, idempotencyKey: k, payload: p });
    await initializeIdentity(db, auth, { protocolVersion: 1 });
    await createCompanyCommand(db, auth, req('company', { name: 'Simulasyon Kargo' }));
    await initializeCompanyEconomyCommand(db, auth, req('economy'));
    await provisionCompanyStarterFleetCommand(db, auth, req('fleet'));
    await provisionCompanyStarterFacilityCommand(db, auth, req('facility'), tick);
    await C.selectHeadquartersCommand(db, auth, req('hq', { cityId: hq }), tick);
    for (let i = 1; i < epochs; i++) {
      clock.now = (Math.floor(clock.now / EPOCH_MS) + 1) * EPOCH_MS + 30_000;
      await readMyContracts(db, auth, { protocolVersion: 1 }, tick);
    }
    const cid = companyIdForUid(auth.uid), prefix = `v2Companies/${cid}/contracts/`;
    const cities = C.validateCityState(db.get(`v2Companies/${cid}/state/cities`));
    const open = C.openCityIds(cities), free = cities.freeNeighbourCityIds;
    const pools = new Map();
    for (const [path] of db.docs) if (path.startsWith(prefix)) {
      const d = db.get(path);
      if (!pools.has(d.epoch)) pools.set(d.epoch, []);
      pools.get(d.epoch).push(d);
    }
    let minOffers = Infinity, minHq = Infinity, guaranteeMissed = 0, fallbacks = 0, hqFallbacks = 0, minEarn = Infinity, maxEarn = 0,
      minPool = Infinity, maxHqKm = 0, outside = 0;
    const moved = new Set(), routes = [];
    for (const docs of pools.values()) {
      const valid = docs.filter(d => open.has(d.terms.route.originCityId) && open.has(d.terms.route.destinationCityId));
      outside += docs.length - valid.length;
      minOffers = Math.min(minOffers, valid.length);
      const fromHq = docs.filter(d => hqSlots.includes(d.slot) && d.terms.route.originCityId === hq);
      minHq = Math.min(minHq, fromHq.length);
      const bonus = docs[0].terms.cityAccess.bonusCityIds;
      for (const city of bonus) if (!docs.some(d => d.terms.route.destinationCityId === city)) guaranteeMissed++;
      let pool = 0;
      routes.push([...docs].sort((a, b) => a.slot - b.slot).map(d => `${d.terms.route.originCityId}>${d.terms.route.destinationCityId}`).join(' '));
      for (const d of docs) {
        const km = d.terms.route.distance, [lo, hi] = band[d.slot];
        // The guarantee job of a pending city: the first slot (slot order) going there (an HQ slot, or a variety slot under v3).
        const forced = bonus.includes(d.terms.route.destinationCityId) && docs.filter(x => x.terms.route.destinationCityId === d.terms.route.destinationCityId).sort((a, b) => a.slot - b.slot)[0] === d;
        // lc_dev_contract_v11: no route twice in a list, so a slot may leave its band when every route of the band is in the list already.
        const spare = () => R.openRouteCandidates(network, hq, lo, hi, open, () => true).some(c => !docs.some(x =>
          x.terms.route.originCityId === c.originCityId && x.terms.route.destinationCityId === c.destinationCityId));
        if (!forced && (km < lo || km > hi)) { fallbacks++; if (hqSlots.includes(d.slot) && spare()) hqFallbacks++; }
        if (forced && d.terms.route.originCityId !== hq) moved.add(`${d.terms.route.originCityId} → ${d.terms.route.destinationCityId} (${km} km)`);
        if (d.terms.route.originCityId === hq) maxHqKm = Math.max(maxHqKm, km);
        const earn = d.terms.settlement.netReward + d.terms.warehouse.bonus;
        minEarn = Math.min(minEarn, earn); maxEarn = Math.max(maxEarn, earn); pool += earn;
      }
      minPool = Math.min(minPool, pool);
    }
    rows.push({ hq, pools: pools.size, free, minOffers: pools.size === epochs ? minOffers : 0, outside, minHq, guaranteeMissed, fallbacks, hqFallbacks,
      maxHqKm, minEarn, maxEarn, minPool, guaranteeFromElsewhere: [...moved].sort(), routes });
  }
  return rows;
}

const lgc = minor => (minor / SCALE).toLocaleString('en-US', { maximumFractionDigits: 0 });
/** Weak: a missing pool, an offer outside the open set, a missed guarantee, or an HQ slot out of its km band while the band had a route to spare. */
export const weakReasons = r => [r.minOffers < 5 && 'missing offers', r.outside > 0 && 'offer outside open cities',
  r.guaranteeMissed > 0 && 'new-city guarantee missed', r.hqFallbacks > 0 && 'HQ slot out of its km band'].filter(Boolean);

export function markdownTable(rows) {
  const lines = ['| HQ | free neighbours | offers / refresh (min) | from HQ (min) | longest HQ job km | per offer LGC (min–max) | per refresh LGC (min) | band fallbacks (HQ slots) | guarantee job not from HQ | flag |',
    '|---|---|---|---|---|---|---|---|---|---|'];
  for (const r of rows) lines.push(`| ${r.hq} | ${r.free.join(', ')} | ${r.minOffers} | ${r.minHq} | ${r.maxHqKm} | ${lgc(r.minEarn)}–${lgc(r.maxEarn)} | ${lgc(r.minPool)} | ${r.fallbacks} (${r.hqFallbacks}) | ${r.guaranteeFromElsewhere.join('; ')} | ${weakReasons(r).join('; ')} |`);
  return lines.join('\n');
}

if (import.meta.url === pathToFileURL(process.argv[1] ?? '').href) {
  const i = process.argv.indexOf('--epochs');
  const rows = await simulateHeadquarters({ epochs: i > 0 ? Number(process.argv[i + 1]) : 24 });
  if (process.argv.includes('--markdown')) console.log(markdownTable(rows));
  else console.log(JSON.stringify(rows, null, 1));
}
