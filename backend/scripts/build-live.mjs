// Makes the folder the owners deploy to the live project: backend/.live/functions (ignored by git). It connects to nothing, asks
// for no key and deploys nothing. Steps and settings: docs/release/canli-kurulum.md.
// Usage: npm run build:live -- --project <live project id> --founder-cutoff 2027-01-15T12:00+03:00 [--apple-store] [--google-store]
//        [--always-awake]   one server kept awake, paid every month (GAME_DOOR_CONTRACT §5)
//        [--rewarded-ads --ad-units <unit>,<unit>]   the digits after the slash of the game's own rewarded units (AD_REWARD_CONTRACT §10)
import { spawnSync } from 'node:child_process';
import { cp, mkdir, readFile, rm, stat, writeFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const root = fileURLToPath(new URL('../', import.meta.url));
const MARK = '.made-by-build-live';

/** Pure: the command line as the live build file's fields, without the catalogs digest. Refuses anything it does not know. */
export function parseArguments(argv, known) {
  const values = { features: [] };
  for (let i = 0; i < argv.length; i++) {
    const name = argv[i].replace(/^--/, '');
    if (argv[i].startsWith('--') && known.includes(name)) { if (values.features.includes(name)) throw new Error(`Twice: ${argv[i]}.`); values.features.push(name); continue; }
    const field = { project: 'project', 'founder-cutoff': 'founderCutoff', 'ad-units': 'adUnits' }[name];
    if (!argv[i].startsWith('--') || !field || values[field] !== undefined || argv[i + 1] === undefined) throw new Error(`Unexpected argument: ${argv[i]}.`);
    values[field] = argv[++i];
  }
  if (!values.project || !values.founderCutoff) throw new Error('--project and --founder-cutoff are required.');
  return { ...values, adUnits: values.adUnits?.split(',') ?? [] };
}

/** Pure: the part of the workspace's lockfile that the functions package needs, as a lockfile of its own, so the live server
 * installs exactly the versions the tests ran with. */
export function functionsLockfile(lock, manifest) {
  const all = lock.packages, packages = { '': { name: manifest.name, version: manifest.version, dependencies: manifest.dependencies, engines: manifest.engines } }, queue = [];
  const find = (from, name) => {
    for (let at = from; ; at = at.includes('node_modules/') ? at.slice(0, at.lastIndexOf('node_modules/')).replace(/\/$/, '') : '') {
      const key = `${at ? `${at}/` : ''}node_modules/${name}`;
      if (all[key]) return key;
      if (!at) return null;
    }
  };
  const need = (from, names, required) => { for (const name of names) { const key = find(from, name); if (key) queue.push(key); else if (required) throw new Error(`Not in the lockfile: ${name}.`); } };
  need('', Object.keys(manifest.dependencies), true);
  while (queue.length) {
    const key = queue.pop(), entry = all[key];
    if (packages[key]) continue;
    if (entry.link) throw new Error(`Unexpected link: ${key}.`);
    const { dev, devOptional, peer, ...kept } = entry; // it is a plain runtime dependency here
    packages[key] = kept;
    need(key, Object.keys(entry.dependencies ?? {}), true);
    need(key, Object.keys(entry.optionalDependencies ?? {}), false);
    need(key, Object.keys(entry.peerDependencies ?? {}).filter(name => !entry.peerDependenciesMeta?.[name]?.optional), true);
  }
  return { name: manifest.name, version: manifest.version, lockfileVersion: 3, requires: true, packages: Object.fromEntries(Object.entries(packages).sort(([a], [b]) => a < b ? -1 : 1)) };
}

/** The digest of the catalogs as the live project will hold them: made in its own process, because a process can be in one
 * project only. No connection. */
export function liveCatalogsDigest(lib, project) {
  const code = `require(${JSON.stringify(path.join(lib, 'runtimeEnvironment.js'))}).enterLive(${JSON.stringify(project)});` +
    `process.stdout.write(require(${JSON.stringify(path.join(lib, 'liveCatalogs.js'))}).catalogsDigest());`;
  const env = { GCLOUD_PROJECT: project, PATH: process.env.PATH, SystemRoot: process.env.SystemRoot };
  const result = spawnSync(process.execPath, ['-e', code], { env, cwd: root, encoding: 'utf8', timeout: 180000, windowsHide: true });
  if (result.status !== 0 || !/^[a-f0-9]{64}$/.test(result.stdout)) throw new Error(`The catalogs could not be built: ${result.error?.message ?? result.stderr.slice(0, 400)}`);
  return result.stdout;
}

export async function buildLive(argv, { lib = path.join(root, 'functions/lib'), out = path.join(root, '.live/functions') } = {}) {
  const url = file => pathToFileURL(path.join(lib, file)).href;
  const { LIVE_LAUNCH_APPROVED, liveCalls, liveFunctions } = await import(url('liveCallables.js')), { LIVE_BUILD_FILE, LIVE_FEATURES, validateLiveBuild } = await import(url('liveBuild.js'));
  if (!LIVE_LAUNCH_APPROVED) throw new Error('LIVE_LAUNCH_APPROVED is false in functions/src/liveCallables.ts: the owners have not approved the live launch. Nothing was made.');
  const said = parseArguments(argv, LIVE_FEATURES);
  validateLiveBuild({ ...said, catalogs: '0'.repeat(64) }); // the arguments first: no half-made folder for a typing error
  const build = validateLiveBuild({ ...said, catalogs: liveCatalogsDigest(lib, said.project) });
  const exists = await stat(out).catch(() => null);
  if (exists && !await stat(path.join(out, MARK)).catch(() => null)) throw new Error(`${out} was not made by this script; it is left alone.`);
  await rm(out, { recursive: true, force: true });
  await mkdir(out, { recursive: true });
  await writeFile(path.join(out, MARK), '');
  await cp(lib, path.join(out, 'lib'), { recursive: true, filter: file => !file.endsWith('.map') });
  const { name, version, engines, dependencies } = JSON.parse(await readFile(path.join(root, 'functions/package.json'), 'utf8'));
  const manifest = { name, version, private: true, main: 'lib/live.js', engines, dependencies };
  const json = value => `${JSON.stringify(value, null, 2)}\n`;
  await writeFile(path.join(out, 'package.json'), json(manifest));
  await writeFile(path.join(out, 'package-lock.json'), json(functionsLockfile(JSON.parse(await readFile(path.join(root, 'package-lock.json'), 'utf8')), manifest)));
  await writeFile(path.join(out, 'lib', LIVE_BUILD_FILE), json(build));
  return { out, build, functions: liveFunctions(build.features), calls: liveCalls(build.features).length };
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  buildLive(process.argv.slice(2)).then(({ out, build, functions, calls }) => {
    console.log(`Made ${out}\n  project         ${build.project}\n  functions       ${functions.join(', ')}\n  calls           ${calls}\n  switched on     ${build.features.join(', ') || 'nothing (both stores closed)'}\n  founder cutoff  ${new Date(build.founderCutoff).toISOString()}\nNothing was deployed.`);
  }, error => { console.error(error.message); process.exitCode = 1; });
}
