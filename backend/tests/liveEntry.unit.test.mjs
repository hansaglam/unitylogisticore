// PRODUCTION_ENTRYPOINT_PLAN: the live entry point and the folder the owners deploy. No connection, no key, no real project: the
// "live" project here is an invented one, and the approval is given in a copy of the compiled code only.
import test from 'node:test';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { cp, mkdtemp, readFile, readdir, rm, writeFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { LOCAL_ENDPOINTS, LOCAL_PROJECT } from '../functions/lib/localEnvironment.js';
import { buildLive, functionsLockfile, parseArguments } from '../scripts/build-live.mjs';

const root = fileURLToPath(new URL('../', import.meta.url)), LIB = path.join(root, 'functions/lib'), PROJECT = 'synthetic-live', CUTOFF = '2027-01-15T12:00+03:00';
const Env = await import('../functions/lib/runtimeEnvironment.js'), Build = await import('../functions/lib/liveBuild.js'), Live = await import('../functions/lib/liveCallables.js');
const valid = { GCLOUD_PROJECT: PROJECT, FIREBASE_CONFIG: JSON.stringify({ projectId: PROJECT }) };
const local = { GCLOUD_PROJECT: LOCAL_PROJECT, ...LOCAL_ENDPOINTS, FUNCTIONS_EMULATOR: 'true' };
const digest = 'a'.repeat(64);

test('live environment: only the project the build was made for, no emulator setting, no key file, no token', () => {
  assert.doesNotThrow(() => Env.assertLiveEnvironment(PROJECT, valid));
  assert.doesNotThrow(() => Env.assertLiveEnvironment(PROJECT, { GCLOUD_PROJECT: PROJECT, GOOGLE_CLOUD_PROJECT: PROJECT }));
  for (const change of [{ GCLOUD_PROJECT: undefined }, { GCLOUD_PROJECT: 'synthetic-other' }, { GCLOUD_PROJECT: LOCAL_PROJECT }, { GOOGLE_CLOUD_PROJECT: 'synthetic-other' }, { GCP_PROJECT: 'x' }, { FIREBASE_PROJECT_ID: '' },
    { FIREBASE_CONFIG: 'file.json' }, { FIREBASE_CONFIG: 'null' }, { FIREBASE_CONFIG: '{"projectId":"synthetic-other"}' }, { FUNCTIONS_EMULATOR: 'true' }, { FUNCTIONS_EMULATOR: 'false' },
    ...Object.entries(LOCAL_ENDPOINTS).map(([key, value]) => ({ [key]: value })), { FIREBASE_STORAGE_EMULATOR_HOST: '127.0.0.1:9199' },
    { GOOGLE_APPLICATION_CREDENTIALS: 'x' }, { FIREBASE_TOKEN: 'x' }, { GOOGLE_OAUTH_ACCESS_TOKEN: 'x' }]) {
    assert.throws(() => Env.assertLiveEnvironment(PROJECT, { ...valid, ...change }), /Live isolation/, JSON.stringify(change));
  }
  for (const project of [LOCAL_PROJECT, 'demo-anything', '', 'UPPER-case', 'a', 'has space', undefined]) assert.throws(() => Env.assertLiveEnvironment(project, { GCLOUD_PROJECT: project }), /not a live project id/);
});

test('without the live entry point every handler keeps the emulator\'s rules, whatever the project is called', () => {
  assert.equal(Env.isLive(), false); assert.equal(Env.catalogApproval(), 'synthetic_emulator_only');
  assert.doesNotThrow(() => Env.assertRuntimeEnvironment(local));
  for (const env of [valid, {}, { ...local, GCLOUD_PROJECT: PROJECT }, { ...local, FUNCTIONS_EMULATOR: undefined }]) assert.throws(() => Env.assertRuntimeEnvironment(env), /Local isolation/);
  assert.throws(() => Build.liveBuild(), /no live build/);
});

test('every handler file asks the shared guard; only what must never leave the emulator keeps the emulator\'s own', async () => {
  const src = path.join(root, 'functions/src'), own = {};
  for (const file of (await readdir(src)).filter(f => f.endsWith('.ts'))) {
    const n = [...(await readFile(path.join(src, file), 'utf8')).matchAll(/assertLocalEnvironment\((?!env: )/g)].length;
    if (n) own[file] = n;
  }
  // localHealth, the dev generator, the two closed reads, the pretend store and ad network, a pretend purchase record and the emulator's database.
  assert.deepEqual(own, { 'adFake.ts': 3, 'adGateway.ts': 1, 'callables.ts': 1, 'devContract.ts': 1, 'identity.ts': 1, 'index.ts': 1, 'liveOps.ts': 1, 'market.ts': 1, 'runtimeEnvironment.ts': 1, 'storeFake.ts': 4, 'storeGateway.ts': 1, 'storeModel.ts': 1 });
});

test('the build file: exact fields, a time with its zone, known features', () => {
  const good = { project: PROJECT, founderCutoff: CUTOFF, features: ['apple-store'], adUnits: [], catalogs: digest };
  assert.deepEqual(Build.validateLiveBuild(good), good);
  for (const change of [{ project: LOCAL_PROJECT }, { founderCutoff: '2027-01-15' }, { founderCutoff: '2027-01-15T12:00' }, { founderCutoff: '2027-13-45T12:00Z' }, { features: ['anything'] }, { features: ['apple-store', 'apple-store'] },
    { features: 'apple-store' }, { catalogs: '' }, { extra: 1 },
    { features: ['rewarded-ads'] }, { adUnits: ['1234567890'] }, { features: ['rewarded-ads'], adUnits: ['ca-app-pub-1/2'] }, { features: ['rewarded-ads'], adUnits: ['1234567890', '1234567890'] }]) assert.throws(() => Build.validateLiveBuild({ ...good, ...change }), /Live build/, JSON.stringify(change));
  for (const value of [null, [], 'x', {}]) assert.throws(() => Build.validateLiveBuild(value), /Live build/);
  assert.deepEqual(parseArguments(['--project', PROJECT, '--google-store', '--founder-cutoff', CUTOFF], Build.LIVE_FEATURES), { project: PROJECT, founderCutoff: CUTOFF, features: ['google-store'], adUnits: [] });
  assert.deepEqual(parseArguments(['--project', PROJECT, '--founder-cutoff', CUTOFF, '--rewarded-ads', '--ad-units', '1234567890,2234567890'], Build.LIVE_FEATURES),
    { project: PROJECT, founderCutoff: CUTOFF, features: ['rewarded-ads'], adUnits: ['1234567890', '2234567890'] });
  for (const argv of [[], ['--project', PROJECT], ['--project'], ['--project', PROJECT, '--project', PROJECT, '--founder-cutoff', CUTOFF], ['x'], ['--force'], ['--apple-store', '--apple-store']]) assert.throws(() => parseArguments(argv, Build.LIVE_FEATURES));
});

test('closed again in a copy: no folder is made and the live entry point does not start', async () => {
  assert.equal(Live.LIVE_LAUNCH_APPROVED, true);
  const work = await mkdtemp(path.join(root, '.live-test-')), lib = path.join(work, 'lib'), out = path.join(work, 'out');
  try {
    await cp(LIB, lib, { recursive: true });
    const file = path.join(lib, 'liveCallables.js'), code = await readFile(file, 'utf8');
    assert.equal(code.split('exports.LIVE_LAUNCH_APPROVED = true;').length, 2); await writeFile(file, code.replace('exports.LIVE_LAUNCH_APPROVED = true;', 'exports.LIVE_LAUNCH_APPROVED = false;'));
    await assert.rejects(buildLive(['--project', PROJECT, '--founder-cutoff', CUTOFF], { lib, out }), /have not approved/);
    assert.deepEqual(await readdir(work), ['lib']);
    const result = spawnSync(process.execPath, [path.join(lib, 'live.js')], { env: valid, encoding: 'utf8', timeout: 15000 });
    assert.equal(result.status, 1); assert.match(result.stderr, /LIVE_LAUNCH_APPROVED is false/);
  } finally { await rm(work, { recursive: true, force: true }); }
});

test('approved: the folder starts in its own project only and exports exactly the launch list with the live settings', { timeout: 120000 }, async () => {
  // Inside backend/ so that the SDK is found the way the deploy tool finds it.
  const work = await mkdtemp(path.join(root, '.live-test-')), lib = path.join(work, 'lib'), out = path.join(work, 'out');
  try {
    await cp(LIB, lib, { recursive: true });
    const { build } = await buildLive(['--project', PROJECT, '--founder-cutoff', CUTOFF, '--apple-store'], { lib, out });
    assert.deepEqual([build.project, build.founderCutoff, build.features], [PROJECT, CUTOFF, ['apple-store']]); assert.match(build.catalogs, /^[a-f0-9]{64}$/);
    await buildLive(['--project', PROJECT, '--founder-cutoff', CUTOFF, '--apple-store'], { lib, out }); // its own folder is made anew
    await rm(path.join(out, '.made-by-build-live'));
    await assert.rejects(buildLive(['--project', PROJECT, '--founder-cutoff', CUTOFF], { lib, out }), /left alone/);
    const manifest = JSON.parse(await readFile(path.join(out, 'package.json'), 'utf8'));
    assert.equal(manifest.main, 'lib/live.js'); assert.deepEqual(manifest.dependencies, JSON.parse(await readFile(path.join(root, 'functions/package.json'), 'utf8')).dependencies);

    const show = `const m=require(${JSON.stringify(out)});process.stdout.write(JSON.stringify(Object.fromEntries(Object.entries(m).map(([k,v])=>[k,v.__endpoint]))))`;
    const run = env => spawnSync(process.execPath, ['-e', show], { env: { ...env, SystemRoot: process.env.SystemRoot }, encoding: 'utf8', timeout: 30000, maxBuffer: 1 << 24 });
    const live = run(valid); assert.equal(live.status, 0, live.stderr.slice(0, 800));
    const endpoints = JSON.parse(live.stdout);
    assert.deepEqual(Object.keys(endpoints), ['game'], 'one function for the whole game (GAME_DOOR_CONTRACT)');
    for (const [name, e] of Object.entries(endpoints)) {
      assert.deepEqual([e.platform, e.region, e.maxInstances, e.concurrency, e.cpu, e.availableMemoryMb, e.timeoutSeconds], ['gcfv2', ['europe-west1'], 10, 80, 1, 512, 60], `${name}: beside its database (eur3), 1 Jan 2027`);
      assert.ok(e.callableTrigger, name); assert.equal(typeof e.minInstances, 'object', 'nothing is kept awake unless the owners say so'); assert.deepEqual(e.secretEnvironmentVariables.map(s => s.key), Build.FEATURE_SECRETS['apple-store'], name);
    }
    const paid = path.join(work, 'paid'); await buildLive(['--project', PROJECT, '--founder-cutoff', CUTOFF, '--always-awake', '--rewarded-ads', '--ad-units', '1234567890'], { lib, out: paid });
    const awake = spawnSync(process.execPath, ['-e', show.replace(JSON.stringify(out), JSON.stringify(paid))], { env: { ...valid, SystemRoot: process.env.SystemRoot }, encoding: 'utf8', timeout: 30000, maxBuffer: 1 << 24 });
    assert.equal(awake.status, 0, awake.stderr.slice(0, 800)); const two = JSON.parse(awake.stdout);
    assert.deepEqual(Object.keys(two).sort(), ['adRewardCallback', 'game']); assert.equal(two.game.minInstances, 1); assert.ok(two.adRewardCallback.httpsTrigger); assert.deepEqual(two.adRewardCallback.region, ['europe-west1']);
    for (const env of [local, { ...valid, GCLOUD_PROJECT: 'synthetic-other', FIREBASE_CONFIG: undefined }, { ...valid, ...LOCAL_ENDPOINTS }, { ...valid, GOOGLE_APPLICATION_CREDENTIALS: 'x' }]) {
      const refused = run(Object.fromEntries(Object.entries(env).filter(([, v]) => v !== undefined))); assert.equal(refused.status, 1); assert.match(refused.stderr, /Live isolation/);
    }
  } finally { await rm(work, { recursive: true, force: true }); }
});

test('the live lockfile holds the tested version of everything the server needs and nothing of the tools', async () => {
  const lock = JSON.parse(await readFile(path.join(root, 'package-lock.json'), 'utf8')), manifest = JSON.parse(await readFile(path.join(root, 'functions/package.json'), 'utf8'));
  const live = functionsLockfile(lock, manifest), names = Object.keys(live.packages).filter(Boolean);
  for (const name of names) { assert.equal(live.packages[name].version, lock.packages[name].version, name); assert.match(live.packages[name].integrity, /^sha512-/, name); }
  assert.ok(names.includes('node_modules/firebase-admin') && names.includes('node_modules/firebase-functions') && names.includes('node_modules/@google-cloud/firestore'));
  for (const tool of ['firebase-tools', 'typescript', 'firebase', '@firebase/rules-unit-testing']) assert.ok(!names.includes(`node_modules/${tool}`), tool);
  assert.throws(() => functionsLockfile({ packages: {} }, manifest), /Not in the lockfile/);
});
