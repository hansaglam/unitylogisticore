// PRODUCTION_ENTRYPOINT_PLAN: the very folder the owners deploy, started as the live server starts it, against the Firestore emulator under an
// invented project id. Only two files of the copy are changed: the approval and the module that opens the database.
import test from 'node:test';
import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { cp, mkdtemp, readFile, rm, writeFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { assertLocalEnvironment, LOCAL_ENDPOINTS } from '../functions/lib/localEnvironment.js';
import { buildLive } from '../scripts/build-live.mjs';
assertLocalEnvironment(process.env);
const root = fileURLToPath(new URL('../', import.meta.url)), PROJECT = 'synthetic-live-flow';

test('the live deploy folder: an empty database fills itself and a new player can play the first day', { timeout: 240000 }, async () => {
  const work = await mkdtemp(path.join(root, '.live-test-')), lib = path.join(work, 'lib'), out = path.join(work, 'out');
  const wipe = () => fetch(`http://${LOCAL_ENDPOINTS.FIRESTORE_EMULATOR_HOST}/emulator/v1/projects/${PROJECT}/databases/(default)/documents`, { method: 'DELETE' });
  try {
    assert.equal((await wipe()).status, 200);
    await cp(path.join(root, 'functions/lib'), lib, { recursive: true });
    const file = path.join(lib, 'liveCallables.js'), code = await readFile(file, 'utf8');
    await writeFile(file, code.replace('exports.LIVE_LAUNCH_APPROVED = false;', 'exports.LIVE_LAUNCH_APPROVED = true;'));
    await buildLive(['--project', PROJECT, '--founder-cutoff', '2099-01-01T00:00Z'], { lib, out });
    await writeFile(path.join(out, 'lib/database.js'), `const { Firestore } = require('firebase-admin/firestore'); process.env.FIRESTORE_ENABLE_TRACING = 'off'; let db;
exports.openDatabase = () => db ??= new Firestore({ projectId: ${JSON.stringify(PROJECT)}, host: '127.0.0.1:8080', ssl: false, customHeaders: { Authorization: 'Bearer owner' } });`);
    const env = { GCLOUD_PROJECT: PROJECT, FIREBASE_CONFIG: JSON.stringify({ projectId: PROJECT }), METADATA_SERVER_DETECTION: 'none', SystemRoot: process.env.SystemRoot, PATH: process.env.PATH };
    for (const part of ['first', 'second']) {
      const child = spawn(process.execPath, [fileURLToPath(new URL('./liveFlow.child.cjs', import.meta.url)), out, part], { env, cwd: root, windowsHide: true }); let text = '';
      child.stdout.on('data', d => { text += d; }); child.stderr.on('data', d => { text += d; });
      const status = await new Promise(resolve => child.on('exit', resolve));
      assert.equal(status, 0, text.slice(-3000)); assert.match(text, new RegExp(`LIVE FLOW OK ${part}`));
    }
  } finally { await wipe(); await rm(work, { recursive: true, force: true }); }
});
