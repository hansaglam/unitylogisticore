// Runs in its own process, started by liveFlow.emulators.test.mjs: loads the made deploy folder as the live server would and plays a
// new player's whole first day through its callables. The folder's database.js was replaced by one that opens the emulator.
const assert = require('node:assert/strict');
const { readFileSync, writeFileSync } = require('node:fs');
const [, , folder, part] = process.argv, NOTE = `${folder}/first.json`;
// The second part is another server instance a day later: its clock is ahead from the start.
if (part === 'second') { const Real = Date, now = () => Real.now() + 26 * 3600000; global.Date = class extends Real { constructor(...at) { super(...(at.length ? at : [now()])); } static now() { return now(); } }; }
const live = require(folder), db = require(`${folder}/lib/database.js`).openDatabase();
const { companyIdForUid } = require(`${folder}/lib/company.js`);
let n = part === 'second' ? 1000 : 0;
const player = uid => {
  const run = (call, sent) => { const data = { call, data: sent }; return live.game.run({ auth: uid ? { uid } : undefined, data, rawRequest: { headers: {}, rawBody: Buffer.from(JSON.stringify({ data })) } }); };
  return { uid, run, root: uid && db.doc(`v2Companies/${companyIdForUid(uid)}`),
    read: async (name, more = {}) => { const r = await run(name, { protocolVersion: 1, ...more }); assert.equal(r.protocolVersion, 1, name); return r.result; },
    does: async (name, payload = {}) => (await run(name, { protocolVersion: 1, idempotencyKey: `live_${n++}`, payload })).result };
};
const refused = code => error => error.details?.code === code;

async function first() {
  const build = JSON.parse(readFileSync(`${folder}/lib/liveBuild.json`, 'utf8')), marker = db.doc('v2WorldConfig/live_catalogs');
  assert.equal((await marker.get()).exists, false, 'an empty live database');
  // Three calls at once on an empty database: the catalogs are written once and both players go on.
  const p = player('live_new_player'), old = player('live_old_player');
  await db.doc(`users/${old.uid}`).set({ money: 5 });
  // GAME_DOOR_CONTRACT: the game knocks before anybody has signed in, and a start asks for everything at once.
  const [knock, start] = await Promise.all([player(null).run('wake', { protocolVersion: 1 }), p.read('getMyStart'), old.read('ensurePlayerIdentity')]);
  assert.deepEqual(knock.result, { status: 'awake' });
  assert.deepEqual(start, { identity: await p.read('ensurePlayerIdentity'), company: { hasCompany: false }, fleet: null, facility: null });
  assert.equal((await marker.get()).data().digest, build.catalogs);
  const network = (await db.collection('v2RouteNetworks').limit(1).get()).docs[0]; if (network) assert.equal(network.data().approval, 'owner_approved_v2_0');

  await p.does('createCompany', { name: 'Canlı Lojistik' }); await p.does('initializeCompanyEconomy');
  await p.does('provisionCompanyStarterFleet'); await p.does('provisionCompanyStarterFacility'); await p.does('selectHeadquarters', { cityId: 'tr-06-ankara' });
  const ready = await p.read('getMyStart');
  assert.deepEqual(ready.fleet, await p.read('getMyFleetState')); assert.equal(ready.fleet.starterFleetReady, true); assert.equal(ready.facility.facilityReady, true);
  assert.deepEqual(ready.facility, await p.read('getMyFacilityState')); assert.equal(ready.company.name, 'Canlı Lojistik');
  const balance = async x => Number((await x.read('getMyEconomyState')).balance);
  assert.equal(await balance(p), 1500000);
  await old.does('createCompany', { name: 'Eski Lojistik' }); await old.does('initializeCompanyEconomy');
  assert.equal(await balance(old), 3000000, 'the founder reward setting came with the catalogs'); assert.ok((await old.read('getMyCompanyState')).founder);

  // A job from the server's own pool, driven to its end and paid.
  const offered = (await p.read('getMyContracts')).items.filter(c => c.status === 'offered'); assert.equal(offered.length, 5);
  const job = offered.find(c => c.eligibleAssets.some(a => a.kind === 'truck') && c.eligibleAssets.some(a => a.kind === 'driver')); assert.ok(job, 'a job the first truck can do');
  const asset = kind => job.eligibleAssets.find(a => a.kind === kind)?.assetId;
  await p.does('acceptContract', { contractId: job.contractId });
  const { deliveryId } = await p.does('startDelivery', { contractId: job.contractId, truckId: asset('truck'), driverId: asset('driver'), ...(asset('trailer') ? { trailerId: asset('trailer') } : {}) });
  await assert.rejects(p.does('claimDeliveryReward', { deliveryId }), refused('DELIVERY_NOT_ARRIVED'));
  writeFileSync(NOTE, JSON.stringify({ deliveryId }));
}

async function second() {
  const build = JSON.parse(readFileSync(`${folder}/lib/liveBuild.json`, 'utf8')), { deliveryId } = JSON.parse(readFileSync(NOTE, 'utf8')), p = player('live_new_player');
  await p.does('claimDeliveryReward', { deliveryId }); assert.ok(Number((await p.read('getMyEconomyState')).balance) > 1500000, 'paid');

  // Every other read a screen makes on its own answers in the live project.
  for (const name of ['getMyFleetState', 'getMyWarehouseState', 'getMyDeliveries', 'getMyAcquisitionOffers', 'getMyFacilityState', 'getMyOfflineEarnings', 'getMyStaff', 'getStaffHiringOptions', 'getMyDailyState',
    'getMyAchievements', 'getMyFacilityMoments', 'getMyRoadEvents', 'getMyCityState', 'getMyCompanyState']) await p.read(name);
  // BANK_CONTRACT: v2.0 has no bank screen, so its commands are not in the live build (owner, 27 Dec).
  for (const name of ['getMyBankState', 'quoteCompanyLoan', 'cancelCompanyLoanQuote', 'takeCompanyLoan', 'repayCompanyLoan']) await assert.rejects(p.read(name), e => e.code === 'not-found', name);
  await p.does('claimLoginReward', { dayKey: (await p.read('getMyDailyState')).dayKey }); await p.does('refreshMyAcquisitionOffers');
  const locked = (await p.read('getMyCityState')).cities.find(c => !c.open); await assert.rejects(p.does('unlockCity', { cityId: locked.cityId, payWith: 'gold' }), refused('INSUFFICIENT_GOLD'));

  // Without a store switched on the shop says so and no purchase can be claimed: nothing is given away.
  const shop = await p.read('getMyStore'); assert.equal(shop.packs.length, 3);
  await assert.rejects(p.does('claimStorePurchase', { store: 'apple', evidence: '2000000000000001' }), refused('STORE_UNAVAILABLE'));
  for (const name of ['getMyMarketState', 'getMyWorldEvents', 'generateCompanyContractOffers', 'localHealth', 'adRewardCallback', 'beginAdReward', 'game', 'constructor', '__proto__']) await assert.rejects(p.read(name), e => e.code === 'not-found', name);
  assert.deepEqual(Object.keys(live), ['game']);

  // A catalog version changed by hand is reported and left alone; the next instance goes on with what is stored.
  const { publishCatalogs } = require(`${folder}/lib/liveCatalogs.js`), first = db.doc('v2DailyQuestRules/lc_dev_daily_quests_v5'), before = (await first.get()).data(); assert.ok(before);
  assert.deepEqual(await publishCatalogs(db, build), [], 'nothing to do the second time');
  await first.set({ ...before, note: 'changed' }); assert.deepEqual(await publishCatalogs(db, build), [first.path]); assert.equal((await first.get()).data().note, 'changed'); await first.set(before);
  await first.delete(); assert.deepEqual(await publishCatalogs(db, build), []); assert.deepEqual((await first.get()).data(), before, 'a missing one is added');
}

(part === 'second' ? second() : first()).then(() => db.terminate()).then(() => console.log(`LIVE FLOW OK ${part}`)).catch(error => { console.error(error.details ?? '', error); process.exit(1); });
