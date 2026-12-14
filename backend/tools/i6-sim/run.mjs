// İ6 economy simulation (docs/design/v2-ekonomi-tablosu.md "İ6"). Offline, deterministic, no Firebase, no network.
// It runs the REAL backend formulas from functions/lib (build first: `npm run build` in backend/): the seeded dev world
// documents, makeTerms for the contract pools (routes, costs, warehouse bonus, speed premium), the road event
// schedule (road_events_v2, server time), the offline earnings accrual, the level thresholds and the 2nd–4th truck + driver
// prices of the commerce catalog. Only the player's choices are assumptions.
//
// Usage (from backend/):  node tools/i6-sim/run.mjs [--days 7] [--start 2026-12-22] [--v7 | --v6 | --v5 | --before | --candidate <file>] [--summary]
// Default: the owner-APPROVED İ6b economy (12 Dec 2026) under FB8 route_choice_v3 (13 Dec) with FB11 single-route jobs in every slot
// (14 Dec) and FB12 varied cargo (14 Dec, presentation only: same pay, XP and costs): lc_dev_contract_v8, lc_dev_daily_quests_v2,
// lc_dev_commerce_v1 truck + driver prices. --v7: before FB12 (lc_dev_contract_v7, one placeholder cargo, 1,000 kg). --v6: before FB11 (lc_dev_contract_v6,
// slots 1–4 need two meaningful routes). --v5: the same economy before FB8 (lc_dev_contract_v5, route_choice_v2). --before: the İ6 world before İ6b (lc_dev_contract_v4, lc_dev_daily_quests_v1, ECONOMY table §8 truck
// candidates 50000/65000/85000 LGC). --candidate applies a PROPOSAL file in memory on top of --before (template pay/km/XP, quest
// XP, truck prices; i6b-candidate.json is the İ6b proposal, kept as history: it gives the same numbers as the default).
// --summary prints only the compact milestone/balance/pay table.
import { readFileSync } from 'node:fs';
import { parseArgs } from 'node:util';

const lib = new URL('../../functions/lib/', import.meta.url);
const load = name => import(new URL(name, lib).href);
const { devWorldDocuments } = await load('devWorld.js');
const { DEV_TRUCK_WITH_DRIVER_PRICES } = await load('devCommerceCatalog.js');
const { validateConfig } = await load('economyModel.js');
const { validateCatalog } = await load('logisticsModel.js');
const { validateCostCatalog, paidNetReward } = await load('operatingCosts.js');
const { validateAnyContractConfig, makeTerms } = await load('contractModel.js');
const { trRoadNetwork, trRoadNetworkDigest } = await load('roadNetworkModel.js');
const { optionTerms, schedule, firstLeg } = await load('routePlanModel.js');
const { speedPremiumOf } = await load('speedPremium.js');
const { validateFacilityCatalog } = await load('facilityModel.js');
const { validateStaffCatalog } = await load('staffModel.js');
const { validateOfflineRules, computeOfflineAccrual } = await load('offlineEarningsModel.js');
const { assertRoadConfigOnNetwork } = await load('roadContractModel.js');

const { values: args } = parseArgs({ options: { days: { type: 'string', default: '7' }, start: { type: 'string', default: '2026-12-22' },
  candidate: { type: 'string' }, before: { type: 'boolean', default: false }, v5: { type: 'boolean', default: false }, v6: { type: 'boolean', default: false }, v7: { type: 'boolean', default: false }, summary: { type: 'boolean', default: false } } });
const candidate = args.candidate ? JSON.parse(readFileSync(args.candidate, 'utf8')) : null;
/** Catalog versions the run uses: the approved İ6b world, or the İ6 world before it (--before, and under --candidate). */
const BEFORE = args.before || candidate !== null;
const CONTRACT = BEFORE ? 'lc_dev_contract_v4' : args.v5 ? 'lc_dev_contract_v5' : args.v6 ? 'lc_dev_contract_v6' : args.v7 ? 'lc_dev_contract_v7' : 'lc_dev_contract_v8';
const QUESTS = BEFORE ? 'lc_dev_daily_quests_v1' : 'lc_dev_daily_quests_v2';
const DAYS = Number(args.days);
const START = Date.parse(`${args.start}T00:00:00+03:00`); // Türkiye midnight (the daily-quest day boundary)
if (!Number.isInteger(DAYS) || DAYS < 1 || DAYS > 60 || !Number.isFinite(START)) throw new Error('--days 1..60, --start YYYY-MM-DD');

// ---- The seeded dev world (same validation the callables use) -------------------------------------------------------------
const world = Object.fromEntries(devWorldDocuments().map(d => [d.path, d.data]));
// Candidate overrides (in memory): the contract document is re-validated with the same validator the callables use.
const pick_ = (o, keys) => Object.fromEntries(keys.filter(k => k in o).map(k => [k, o[k]]));
if (candidate) {
  const doc = structuredClone(world[`v2ContractCatalog/${CONTRACT}`]);
  for (const [id, o] of Object.entries(candidate.templates ?? {})) {
    const t = doc.templates.find(x => x.id === id);
    if (!t) throw new Error(`candidate: unknown template ${id}`);
    Object.assign(t, pick_(o, ['minKm', 'maxKm', 'rewardPerUnitPerKmMilli', 'xpBase', 'xpPer100Km']));
  }
  world[`v2ContractCatalog/${CONTRACT}`] = doc;
  const q = structuredClone(world[`v2DailyQuestRules/${QUESTS}`]);
  for (const [id, o] of Object.entries(candidate.quests ?? {})) {
    const x = q.quests.find(y => y.questId === id);
    if (!x) throw new Error(`candidate: unknown quest ${id}`);
    Object.assign(x, pick_(o, ['rewardMinor', 'rewardXp']));
  }
  world[`v2DailyQuestRules/${QUESTS}`] = q;
}
const economy = validateConfig(world['v2WorldConfig/lc_dev_economy_v1'], 'lc_dev_economy_v1');
const logistics = validateCatalog(world['v2LogisticsCatalog/lc_dev_fleet_v2'], 'lc_dev_fleet_v2');
const costs = validateCostCatalog(world['v2OperatingCostCatalog/lc_dev_operating_cost_v3'], 'lc_dev_operating_cost_v3', logistics, economy);
const config = validateAnyContractConfig(world[`v2ContractCatalog/${CONTRACT}`], CONTRACT, logistics, economy);
const facilityCatalog = validateFacilityCatalog(world['v2FacilityCatalog/lc_dev_facility_v4'], 'lc_dev_facility_v4', economy);
const staffCatalog = validateStaffCatalog(world['v2StaffCatalog/lc_dev_staff_v3'], 'lc_dev_staff_v3', economy, facilityCatalog);
const offlineRules = validateOfflineRules(world['v2OfflineEarningsRules/lc_dev_offline_v5'], 'lc_dev_offline_v5', economy, facilityCatalog);
const quests = world[`v2DailyQuestRules/${QUESTS}`];
const network = trRoadNetwork();
assertRoadConfigOnNetwork(config, network, costs, economy.maxXp);
const assets = [{ assetId: 'lc_starter_driver', kind: 'driver' }, { assetId: 'lc_starter_truck', kind: 'truck' }];
const MIN = 60000, H = 3600000, LGC = 100;
const level = xp => economy.thresholds.filter(t => xp >= t).length;
const structure = type => facilityCatalog.structures.find(s => s.type === type);
const role = r => staffCatalog.roles.find(x => x.role === r).levels[0];

// ---- Assumptions (player behaviour and prices without a dev catalog) -----------------------------------------------------
/** 2nd–4th truck + driver, opened at level 3: lc_dev_commerce_v1 (approved İ6b) or, before İ6b, the ECONOMY table §8
 * candidates (45000/60000/80000 + driver 5000). */
const TRUCK_PRICES = candidate?.truckPricesMinor ?? (BEFORE ? [5000000, 6500000, 8500000] : [...DEV_TRUCK_WITH_DRIVER_PRICES]);
const PROFILES = {
  light: { sessions: [[20 * 60, 15]], quests: ['easy'] },
  average: { sessions: [[9 * 60, 20], [20 * 60, 20]], quests: ['easy', 'medium', 'hard'] },
  heavy: { sessions: [[8 * 60, 25], [13 * 60, 25], [21 * 60, 25]], quests: ['easy', 'medium', 'hard'] },
};
const questReward = slot => quests.quests.find(q => q.difficulty === slot);
const loginReward = day => quests.loginRewards[day % 7];

// ---- One player ----------------------------------------------------------------------------------------------------------
function simulate(profileName, strategy = 'best') {
  const profile = PROFILES[profileName];
  const s = { balance: economy.startingBalance, xp: 0, trucks: [{ freeAt: 0 }], ramps: 2, coldRoom: false, building: null,
    workers: 0, operators: 0, manager: false, offlineAnchor: null, log: [], milestones: {}, days: [], structures: [] };
  const company = `sim_${profileName}_${strategy}`;
  const inFlight = [];
  const mark = (name, t) => { if (!(name in s.milestones)) s.milestones[name] = t; };
  let day = null;
  const add = (key, v) => { day[key] = (day[key] ?? 0) + v; };

  const staffCapacity = () => ({ prepLoadsPerHour: s.workers * role('warehouse_worker').effects.prepLoadsPerHour,
    forkliftLoadsPerHour: Array(s.operators).fill(role('forklift_operator').effects.rampLoadsPerHour),
    salaryPerHour: s.workers * role('warehouse_worker').salaryPerHour + s.operators * role('forklift_operator').salaryPerHour +
      (s.manager ? staffCatalog.roles.find(x => x.role === 'warehouse_manager').levels[0].salaryPerHour : 0), capBonus: s.manager });
  const claimOffline = now => {
    if (s.offlineAnchor === null) { s.offlineAnchor = now; return; }
    const a = computeOfflineAccrual({ rules: offlineRules, facilityCatalog, staff: staffCapacity(),
      structures: s.structures.map(x => ({ type: x.type, finishAtMs: x.finishAt })), anchorMs: s.offlineAnchor, nowMs: now, pendingMinor: 0, pendingCreditedMs: 0 });
    s.balance += a.claimableMinor; add('offline', a.claimableMinor); s.offlineAnchor = now;
  };
  const finishBuild = now => {
    if (s.building && s.building.finishAt <= now) {
      const b = s.building; s.building = null; s.xp += b.xp; add('xp', b.xp);
      if (b.type === 'extra_ramp') { s.ramps++; mark(`rampa ${s.ramps}`, b.finishAt); } else { s.coldRoom = true; mark('soğuk oda', b.finishAt); }
    }
  };
  const buy = (name, price, minLevel, now, apply) => {
    if (level(s.xp) < minLevel || s.balance < price) return false;
    s.balance -= price; add('spend', price); apply(); mark(name, now); return true;
  };
  const shop = now => {
    finishBuild(now);
    const lv = level(s.xp), extra = s.ramps - 2;
    for (let l = 2; l <= lv; l++) mark(`seviye ${l}`, now);
    for (let again = true; again;) {
      again = false;
      // Build queue: one structure at a time (ramp #1 → cold room → ramp #2 → ramp #3).
      if (!s.building) {
        const next = extra === 0 && s.ramps === 2 ? ['extra_ramp', 0] : !s.coldRoom && s.ramps >= 3 ? ['cold_room', 0] :
          s.coldRoom && s.ramps < 5 ? ['extra_ramp', s.ramps - 2] : null;
        if (next) {
          const tier = structure(next[0]).tiers[next[1]];
          if (lv >= tier.requiredLevel && s.balance >= tier.price) {
            s.balance -= tier.price; add('spend', tier.price);
            s.building = { type: next[0], finishAt: now + tier.durationMs, xp: tier.xp }; s.structures.push({ type: next[0], finishAt: now + tier.durationMs });
            again = true; continue;
          }
        }
      }
      // Staff: one worker and one operator per ramp for offline earnings (worker L2, operator L3), then a manager (L6).
      if (s.workers < Math.min(s.ramps, 2 + extra) && buy(`işçi ${s.workers + 1}`, role('warehouse_worker').hirePrice, role('warehouse_worker').requiredLevel, now, () => s.workers++)) { again = true; continue; }
      if (s.operators < s.ramps && s.operators < s.workers && buy(`operatör ${s.operators + 1}`, role('forklift_operator').hirePrice, role('forklift_operator').requiredLevel, now, () => s.operators++)) { again = true; continue; }
      // Trucks after the first ramp is placed (the 2nd truck is the Day-1 target of the ECONOMY table).
      const t = s.trucks.length - 1;
      if (t < TRUCK_PRICES.length && s.structures.length >= 1 + t && buy(`${s.trucks.length + 1}. tır`, TRUCK_PRICES[t], 3, now, () => s.trucks.push({ freeAt: now }))) { again = true; continue; }
      if (!s.manager && s.ramps >= 4 && buy('depo müdürü', staffCatalog.roles.find(x => x.role === 'warehouse_manager').levels[0].hirePrice, 6, now, () => { s.manager = true; })) { again = true; continue; }
    }
  };
  const claimArrived = now => {
    for (let i = inFlight.length - 1; i >= 0; i--) {
      const d = inFlight[i];
      if (d.arrival > now) continue;
      inFlight.splice(i, 1);
      const paid = paidNetReward(d.terms);
      s.balance += paid; s.xp += d.terms.routing.xp;
      add('deliveries', 1); add('net', d.terms.settlement.netReward); add('bonus', d.terms.warehouse.bonus);
      add('premium', speedPremiumOf(d.terms)?.amount ?? 0); add('xp', d.terms.routing.xp); add('driveMs', d.arrival - d.start);
      mark('ilk teslimat', now);
      shop(now);
    }
  };
  const pick = (pool, now) => {
    let best = null;
    for (const offer of pool) {
      if (offer.taken) continue;
      const options = offer.terms.routeChoice.options.filter(o => strategy === 'best' || o.kind === strategy || o.kind === 'shortest');
      for (const o of options) {
        if (strategy !== 'best' && options.some(x => x.kind === strategy) && o.kind !== strategy) continue;
        const terms = optionTerms(offer.terms, o), paid = paidNetReward(terms);
        const arrival = schedule(network, o.nodeIds, o.edgeIds, firstLeg(o.routeId, now).legs, config.roadNetwork.msPerDriveMinute, Number.MAX_SAFE_INTEGER,
          'road_events_v2').arrival;
        const score = paid / (arrival - now);
        if (!best || score > best.score) best = { offer, terms, arrival, score };
      }
    }
    return best;
  };

  for (let d = 0; d < DAYS; d++) {
    day = { day: d + 1, deliveries: 0, net: 0, bonus: 0, premium: 0, quests: 0, login: 0, offline: 0, spend: 0, xp: 0, driveMs: 0, sessionMs: 0 };
    const dayStart = START + d * 24 * H;
    // Login reward and quests (claimed in the first session; quests assumed completed by the end of the day's play).
    for (const [startMin, length] of profile.sessions) {
      const begin = dayStart + startMin * MIN, end = begin + length * MIN;
      claimOffline(begin); claimArrived(begin);
      if (startMin === profile.sessions[0][0]) { const r = loginReward(d); s.balance += r.rewardMinor; add('login', r.rewardMinor); }
      shop(begin);
      for (let t = begin; t < end; t += 5000) {
        claimArrived(t); finishBuild(t);
        const epoch = Math.floor(t / config.epochDurationMs);
        s.pools ??= new Map();
        if (!s.pools.has(epoch)) {
          const warehouse = { facilityCityId: 'ankara', loadingDocks: s.ramps, coldRoom: s.coldRoom };
          s.pools.set(epoch, { accepted: 0, offers: config.templates.map((_, slot) => ({ slot, terms: makeTerms(config, slot, assets, economy, costs,
            undefined, undefined, undefined, undefined, warehouse, { companyId: company, epoch, network, networkHash: trRoadNetworkDigest() }) })) });
        }
        const pool = s.pools.get(epoch);
        for (const truck of s.trucks) {
          if (truck.freeAt > t || pool.accepted >= config.maxAcceptedPerEpoch) continue;
          const job = pick(pool.offers, t);
          if (!job) break;
          job.offer.taken = true; pool.accepted++; truck.freeAt = job.arrival;
          inFlight.push({ terms: job.terms, start: t, arrival: job.arrival });
        }
      }
      claimArrived(end); add('sessionMs', end - begin);
      if (startMin === profile.sessions.at(-1)[0]) for (const slot of profile.quests) {
        const q = questReward(slot); s.balance += q.rewardMinor; s.xp += q.rewardXp; add('quests', q.rewardMinor); add('xp', q.rewardXp);
      }
      shop(end);
    }
    finishBuild(dayStart + 24 * H);
    s.days.push({ ...day, balance: s.balance, level: level(s.xp), xpTotal: s.xp, trucks: s.trucks.length, ramps: s.ramps + (s.building?.type === 'extra_ramp' ? '+' : ''),
      coldRoom: s.coldRoom, staff: `${s.workers}/${s.operators}${s.manager ? '/M' : ''}` });
  }
  return s;
}

// ---- Offer analysis per slot ---------------------------------------------------------------------------------------------
function offerAnalysis(warehouse, samples = 400) {
  return config.templates.map((t, slot) => {
    const acc = { offers: 0, positive: 0, net: 0, minutes: 0, km: 0, xp: 0, options: 0, single: 0, fastest: 0, fastestBetterPerMin: 0, fastestMoreMoney: 0,
      nomotorway: 0, nomotorwayCheaper: 0, dests: new Set(), fastestSavedBps: 0, fastestSavedMs: 0, fastestPremiumBps: 0, nomotorwayGainBps: 0, nomotorwayExtraMs: 0 };
    for (let i = 0; i < samples; i++) {
      const terms = makeTerms(config, slot, assets, economy, costs, undefined, undefined, undefined, undefined, warehouse,
        { companyId: `analysis_${i}`, epoch: 1000 + i, network, networkHash: trRoadNetworkDigest() });
      const opts = terms.routeChoice.options, base = optionTerms(terms, opts[0]), basePaid = paidNetReward(base);
      acc.offers++; acc.net += basePaid; acc.minutes += opts[0].durationMs / MIN; acc.km += terms.route.distance; acc.xp += opts[0].xp; acc.options += opts.length; acc.dests.add(terms.route.destinationCityId);
      if (opts.every(o => paidNetReward(optionTerms(terms, o)) > 0)) acc.positive++;
      if (opts.length === 1) acc.single++;
      for (const o of opts.slice(1)) {
        const paid = paidNetReward(optionTerms(terms, o));
        if (o.kind === 'fastest') { acc.fastest++; if (paid / o.durationMs > basePaid / opts[0].durationMs) acc.fastestBetterPerMin++; if (paid >= basePaid) acc.fastestMoreMoney++;
          acc.fastestSavedBps += Math.floor((opts[0].driveMinutes - o.driveMinutes) * 10000 / opts[0].driveMinutes); acc.fastestSavedMs += opts[0].durationMs - o.durationMs;
          acc.fastestPremiumBps += speedPremiumOf(optionTerms(terms, o)).bps; }
        if (o.kind === 'nomotorway') { acc.nomotorway++; if (paid > basePaid) acc.nomotorwayCheaper++;
          acc.nomotorwayGainBps += Math.floor((paid - basePaid) * 10000 / basePaid); acc.nomotorwayExtraMs += o.durationMs - opts[0].durationMs; }
      }
    }
    return { slot, id: t.id, ...acc, dests: acc.dests.size };
  });
}

// ---- Report --------------------------------------------------------------------------------------------------------------
const lgc = minor => (minor / LGC).toLocaleString('tr-TR', { maximumFractionDigits: 0 });
const pct = (a, b) => b ? `%${Math.round(100 * a / b)}` : '—';
const out = [];
const table = (head, rows) => { out.push(`| ${head.join(' | ')} |`, `| ${head.map(() => '---').join(' | ')} |`, ...rows.map(r => `| ${r.join(' | ')} |`), ''); };
out.push(`İ6 ekonomi simülasyonu — ${DAYS} gün, başlangıç ${args.start} (kış, road_events_v2), katalog ${config.version}, gider ${costs.version}, ` +
  `${config.roadNetwork.msPerDriveMinute} ms/sürüş dk, havuz ${config.epochDurationMs / MIN} dk × ${config.maxOffers}.`, '');
if (!BEFORE) out.push(`Onaylı İ6b (12 Aralık): görevler ${QUESTS}, 2.–4. tır + şoför (lc_dev_commerce_v1): ${TRUCK_PRICES.map(lgc).join(' / ')} LGC.`, '');
if (candidate) out.push(`Aday: ${candidate.label} (yalnız bellek içi; tohum kataloglar değişmedi). 2.–4. tır: ${TRUCK_PRICES.map(lgc).join(' / ')} LGC.`, '');

if (args.summary) {
  const when = t => t === undefined ? '—' : (() => { const m = Math.floor((t - START) / MIN); return `gün ${Math.floor(m / 1440) + 1} ${String(Math.floor(m % 1440 / 60)).padStart(2, '0')}:${String(m % 60).padStart(2, '0')}`; })();
  const bal = (s, d) => s.days[d - 1] ? lgc(s.days[d - 1].balance) : '—';
  table(['Oyuncu', '3. rampa', '2. tır', 'Soğuk oda', 'Seviye 5', 'Seviye 8', 'Kasa gün 1', 'Kasa gün 7', `Kasa gün ${DAYS}`, `Seviye gün 7 / ${DAYS}`, 'Tır/rampa son gün', 'Aktif LGC/saat'],
    Object.keys(PROFILES).map(name => {
      const s = simulate(name), m = s.milestones, last = s.days.at(-1);
      const earned = s.days.reduce((a, d) => a + d.net + d.bonus + d.premium, 0), ms = s.days.reduce((a, d) => a + d.sessionMs, 0);
      return [name, when(m['rampa 3']), when(m['2. tır']), when(m['soğuk oda']), when(m['seviye 5']), when(m['seviye 8']), bal(s, 1), bal(s, 7), bal(s, DAYS),
        `${s.days[Math.min(6, DAYS - 1)].level} / ${last.level}`, `${last.trucks} / ${String(last.ramps)}`, lgc(earned / (ms / H))];
    }));
  const a = offerAnalysis({ facilityCityId: 'ankara', loadingDocks: 2, coldRoom: false });
  const avg = slots => slots.reduce((x, i) => x + a[i].net / a[i].offers, 0) / slots.length;
  const perMin = slots => slots.reduce((x, i) => x + a[i].net / a[i].minutes, 0) / slots.length;
  const mins = slots => slots.reduce((x, i) => x + a[i].minutes / a[i].offers, 0) / slots.length;
  const xp = slots => slots.reduce((x, i) => x + a[i].xp / a[i].offers, 0) / slots.length;
  const km = slots => slots.reduce((x, i) => x + a[i].km / a[i].offers, 0) / slots.length;
  const near = avg([0]);
  table(['İş (yeni oyuncu, en kısa rota, bonus dahil, 400 havuz)', 'Ort. km', 'Ort. süre dk', 'LGC/iş', 'Yakın işe oran', 'LGC/dk', 'XP/iş'],
    [['yakın (slot 0)', [0]], ['bölgesel (slot 1, 3)', [1, 3]], ['uzun (slot 2, 4)', [2, 4]]].map(([n, sl]) =>
      [n, km(sl).toFixed(0), mins(sl).toFixed(1), lgc(avg(sl)), `${(avg(sl) / near).toFixed(2)}×`, lgc(perMin(sl)), xp(sl).toFixed(1)]));
  // FB8: what the route options are worth (same 400 pools, all slots together and per slot).
  const all = a.reduce((x, y) => Object.fromEntries(Object.keys(y).map(k => [k, typeof y[k] === 'number' ? (x[k] ?? 0) + y[k] : y[k]])), {});
  const routeRow = (n, s) => [n, pct(s.fastest, s.offers), s.fastest ? `${(s.fastestSavedBps / s.fastest / 100).toFixed(1)} % / ${(s.fastestSavedMs / s.fastest / 1000).toFixed(0)} sn` : '—',
    s.fastest ? `%${(s.fastestPremiumBps / s.fastest / 100).toFixed(1)}` : '—', pct(s.fastestBetterPerMin, s.fastest), pct(s.nomotorway, s.offers),
    s.nomotorway ? `${(s.nomotorwayGainBps / s.nomotorway / 100).toFixed(1)} % / +${(s.nomotorwayExtraMs / s.nomotorway / 1000).toFixed(0)} sn` : '—', pct(s.single, s.offers), s.dests ?? '—'];
  table(['Rota seçenekleri (400 havuz)', 'En hızlı var', 'En hızlı: kazanılan süre (ort.)', 'Ort. hız primi', 'En hızlı daha iyi LGC/dk', 'Otoyolsuz var',
    'Otoyolsuz: para farkı / ek süre (ort.)', 'Tek rota', 'Varış ili'],
    [routeRow('bütün slotlar', { ...all, dests: undefined }), ...a.map(s => routeRow(`slot ${s.slot}`, s))]);
  table(['Strateji (ortalama oyuncu, ' + DAYS + ' gün)', 'Teslimat', 'Net + bonus + prim', 'LGC/aktif dk', `Kasa gün ${DAYS}`, 'Seviye son gün'],
    ['best', 'shortest', 'fastest', 'nomotorway'].map(st => {
      const s = simulate('average', st), earned = s.days.reduce((x, d) => x + d.net + d.bonus + d.premium, 0), ms = s.days.reduce((x, d) => x + d.sessionMs, 0);
      return [st === 'best' ? 'en iyi LGC/dk' : `hep ${st} (yoksa en kısa)`, s.days.reduce((x, d) => x + d.deliveries, 0), lgc(earned), lgc(earned / (ms / MIN)),
        lgc(s.days.at(-1).balance), s.days.at(-1).level];
    }));
  console.log(out.join('\n'));
  process.exit(0);
}

for (const name of Object.keys(PROFILES)) {
  const s = simulate(name);
  out.push(`### Oyuncu: ${name} (${PROFILES[name].sessions.map(([m, l]) => `${String(Math.floor(m / 60)).padStart(2, '0')}:${String(m % 60).padStart(2, '0')} ${l} dk`).join(', ')})`, '');
  table(['Gün', 'Teslimat', 'Net (gider sonrası)', 'Depo bonusu', 'Hız primi', 'Görev + giriş', 'Çevrimdışı', 'Harcama', 'Aktif LGC/saat', 'Gün sonu kasa', 'Seviye (XP)', 'Tır', 'Rampa', 'Soğuk oda', 'İşçi/Op./Müdür'],
    s.days.map(d => [d.day, d.deliveries, lgc(d.net), lgc(d.bonus), lgc(d.premium), lgc(d.quests + d.login), lgc(d.offline), lgc(d.spend),
      lgc((d.net + d.bonus + d.premium) / (d.sessionMs / H)), lgc(d.balance), `${d.level} (${d.xpTotal})`, d.trucks, d.ramps, d.coldRoom ? 'var' : '—', d.staff]));
  const when = t => { const dd = Math.floor((t - START) / (24 * H)); const m = Math.floor(((t - START) % (24 * H)) / MIN); return `gün ${dd + 1} ${String(Math.floor(m / 60)).padStart(2, '0')}:${String(m % 60).padStart(2, '0')}`; };
  table(['Kilometre taşı', 'Ne zaman'], Object.entries(s.milestones).sort((a, b) => a[1] - b[1]).map(([k, t]) => [k, when(t)]));
}

out.push('### Rota stratejisi (ortalama oyuncu, ilk 3 gün)', '');
table(['Strateji', 'Teslimat', 'Net + bonus + prim', 'Aktif LGC/saat', '3. gün sonu kasa'], ['best', 'shortest', 'fastest', 'nomotorway'].map(st => {
  const s = simulate('average', st), d3 = s.days.slice(0, 3);
  const earned = d3.reduce((a, d) => a + d.net + d.bonus + d.premium, 0), ms = d3.reduce((a, d) => a + d.sessionMs, 0);
  return [st === 'best' ? 'en iyi LGC/dk' : `hep ${st} (yoksa en kısa)`, d3.reduce((a, d) => a + d.deliveries, 0), lgc(earned), lgc(earned / (ms / H)), lgc(s.days[Math.min(2, s.days.length - 1)].balance)];
}));

for (const [label, warehouse] of [['yeni oyuncu (Ankara, 2 rampa, soğuk oda yok)', { facilityCityId: 'ankara', loadingDocks: 2, coldRoom: false }],
  ['gelişmiş tesis (5 rampa, soğuk oda)', { facilityCityId: 'ankara', loadingDocks: 5, coldRoom: true }]]) {
  out.push(`### Teklif analizi — ${label}, 400 havuz`, '');
  table(['Slot', 'Şablon', 'Varış ili', 'Kârlı (bütün rotalar net > 0)', 'Ort. net (en kısa, bonus dahil)', 'Ort. süre dk', 'LGC/dk', 'Ort. rota', 'Tek rota',
    'Fastest var', 'Fastest daha iyi LGC/dk', 'Fastest ≥ para', 'Otoyolsuz var', 'Otoyolsuz daha çok para'],
    offerAnalysis(warehouse).map(a => [a.slot, a.id, a.dests, pct(a.positive, a.offers), lgc(a.net / a.offers), (a.minutes / a.offers).toFixed(1),
      lgc(a.net / a.minutes), (a.options / a.offers).toFixed(2), pct(a.single, a.offers), pct(a.fastest, a.offers), pct(a.fastestBetterPerMin, a.fastest),
      pct(a.fastestMoreMoney, a.fastest), pct(a.nomotorway, a.offers), pct(a.nomotorwayCheaper, a.nomotorway)]));
}
console.log(out.join('\n'));
