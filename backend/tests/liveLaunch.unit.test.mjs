// 10 Dec 2026 live-launch decisions (docs/design/yil-sonu-plani.md "10 Aralık kararları"): maxInstances 10,
// 30-day receipt TTL policy, callables open in live. No Java/emulator; nothing here deploys or names a live project.
import test from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';

const { LIVE_CALLABLES, LIVE_CLOSED_CALLABLES, LIVE_LAUNCH_APPROVED, LIVE_LAUNCH_CALLABLES, LIVE_MAX_INSTANCES, liveCalls, liveFunctions } = await import('../functions/lib/liveCallables.js');

test('10 Dec: live callables run with maxInstances 10; the emulator entrypoint keeps 1', async () => {
  assert.equal(LIVE_MAX_INSTANCES, 10);
  // LOCAL_OPTIONS are the emulator's; the live ones are read from the loaded live entry in liveEntry.unit.test.mjs. More than one instance makes the Functions emulator start extra workers,
  // whose cold start exceeded the 20 s request timeout of the emulator tests on Windows.
  const source = await readFile(new URL('../functions/src/callables.ts', import.meta.url), 'utf8');
  const options = source.match(/const LOCAL_OPTIONS: CallableOptions = \{([^}]*)\};/);
  assert.ok(options, 'LOCAL_OPTIONS literal');
  assert.match(options[1], /\bmaxInstances: 1\b/);
  assert.match(options[1], /\bregion: "us-central1"/);
  assert.match(options[1], /\benforceAppCheck: false\b/);
});

test('10 Dec: Firestore TTL on expiresAt for command receipts, command rate counters and ad numbers, nothing else', async () => {
  const indexes = JSON.parse(await readFile(new URL('../firestore.indexes.json', import.meta.url), 'utf8'));
  assert.deepEqual(indexes.indexes, []);
  const ttl = indexes.fieldOverrides.filter(override => override.ttl === true);
  assert.deepEqual(ttl.map(o => o.collectionGroup).sort(), ['commands', 'rateLimits', 'v2AdRewards']);
  for (const override of indexes.fieldOverrides) {
    assert.deepEqual(Object.keys(override).sort(), ['collectionGroup', 'fieldPath', 'indexes', 'ttl']);
    assert.equal(override.fieldPath, 'expiresAt');
    assert.equal(override.ttl, true);
    // A monotonic timestamp that is never queried: no single-field index (PRODUCTION_ENTRYPOINT_PLAN §5).
    assert.deepEqual(override.indexes, []);
  }
  // The collection group names are the ones the code writes expiresAt into.
  const commands = await readFile(new URL('../functions/src/commands.ts', import.meta.url), 'utf8');
  assert.match(commands, /\.collection\("v2Players"\)\.doc\(uid\)\.collection\("commands"\)/);
  assert.match(commands, /expiresAt: Timestamp\.fromMillis\(Date\.now\(\) \+ RECEIPT_RETENTION_MS\)/);
  const rateLimit = await readFile(new URL('../functions/src/rateLimit.ts', import.meta.url), 'utf8');
  assert.match(rateLimit, /\.collection\("v2Players"\)\.doc\(uid\)\.collection\("rateLimits"\)/);
  assert.match(rateLimit, /expiresAt/);
});

test('10 Dec: live callable list closes getMyMarketState, getMyWorldEvents (unused by the client), the dev offer generator and localHealth; İ3 reroute and road events stay closed until İ9', async () => {
  const source = await readFile(new URL('../functions/src/callables.ts', import.meta.url), 'utf8');
  const exported = [...source.matchAll(/^export const (\w+) = /gm)].map(m => m[1]);
  assert.equal(exported.length, 64);
  assert.ok(Object.isFrozen(LIVE_CALLABLES) && Object.isFrozen(LIVE_CLOSED_CALLABLES));
  assert.deepEqual(Object.keys(LIVE_CLOSED_CALLABLES).sort(), ['adRewardCallback', 'beginAdReward', 'buyTruckWithDriver', 'cancelCompanyLoanQuote', 'claimAdReward', 'claimStorePurchase', 'clearMyPushToken', 'deleteMyAccount', 'generateCompanyContractOffers', 'getMyAchievements', 'getMyAdRewards', 'getMyBankState', 'getMyCityState',
    'getMyFacilityMoments', 'getMyMarketState', 'getMyRoadEvents', 'getMyStore', 'getMyWorldEvents', 'localHealth', 'quoteCompanyLoan', 'refreshMyAcquisitionOffers', 'registerMyPushToken', 'repayCompanyLoan', 'rerouteDelivery',
    'resolveFacilityMoment', 'resolveRoadMoment', 'selectHeadquarters', 'takeCompanyLoan', 'unlockCity']);
  for (const name of Object.keys(LIVE_CLOSED_CALLABLES)) assert.ok(!LIVE_CALLABLES.includes(name), name);
  assert.equal(new Set(LIVE_CALLABLES).size, LIVE_CALLABLES.length);
  assert.equal(LIVE_CALLABLES.length, 35);
  // Every export is decided exactly once: open in live or closed with a reason. A new callable must be added to one side.
  assert.deepEqual([...LIVE_CALLABLES, ...Object.keys(LIVE_CLOSED_CALLABLES)].sort(), [...exported].sort());
  for (const reason of Object.values(LIVE_CLOSED_CALLABLES)) assert.ok(typeof reason === 'string' && reason.length > 0);
  // 27 Dec: what the launch opens is written down, and what stays closed after it (the five bank commands since the owner's word that day, the ads' four since 29 Dec); the owner gave the word on 30 Dec.
  assert.equal(LIVE_LAUNCH_APPROVED, true, 'the owner opened the live launch on 30 Dec 2026 for the internal test');
  assert.ok(Object.isFrozen(LIVE_LAUNCH_CALLABLES)); assert.equal(new Set(LIVE_LAUNCH_CALLABLES).size, 16);
  assert.deepEqual(Object.keys(LIVE_CLOSED_CALLABLES).filter(name => !LIVE_LAUNCH_CALLABLES.includes(name)).sort(), ['adRewardCallback', 'beginAdReward', 'cancelCompanyLoanQuote', 'claimAdReward', 'generateCompanyContractOffers', 'getMyAdRewards', 'getMyBankState', 'getMyMarketState', 'getMyWorldEvents', 'localHealth',
    'quoteCompanyLoan', 'repayCompanyLoan', 'takeCompanyLoan']);
  for (const name of LIVE_LAUNCH_CALLABLES) assert.ok(name in LIVE_CLOSED_CALLABLES, name);
  assert.deepEqual(liveCalls(), [...LIVE_CALLABLES, ...LIVE_LAUNCH_CALLABLES]);
  // 31 Dec (GAME_DOOR_CONTRACT): they all come in through one function.
  assert.deepEqual(liveFunctions(), ['game']); assert.deepEqual(liveFunctions(['apple-store', 'google-store', 'always-awake']), ['game']);
  // 29 Dec: the ads' four never come with the launch by themselves, only with their own feature.
  assert.deepEqual(liveCalls(['rewarded-ads']).slice(liveCalls().length), ['getMyAdRewards', 'beginAdReward', 'claimAdReward']);
  assert.deepEqual(liveFunctions(['rewarded-ads']), ['game', 'adRewardCallback']);
  assert.deepEqual(liveCalls(['apple-store', 'google-store', 'always-awake']), liveCalls());
  // No production configuration is written before the owner approves it (CLAUDE.md HOLD).
  const live = await readFile(new URL('../functions/src/liveCallables.ts', import.meta.url), 'utf8');
  assert.doesNotMatch(live, /projectId|GCLOUD_PROJECT|region|europe-|us-central1|initializeApp|onCall/);
});
