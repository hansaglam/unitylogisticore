// İ9 (21 Dec 2026): account deletion web page for Firebase Hosting (Google Play "delete account URL").
// Static checks: the page makes no external request, has no script, form or tracking, carries tr/en/de,
// and the production config serves it without naming a project. Nothing here deploys.
import test from 'node:test';
import assert from 'node:assert/strict';

const SUPPORT = 'ethemsincarbusiness@gmail.com';
import { readFile, readdir } from 'node:fs/promises';

const backend = new URL('../', import.meta.url);
const pageDir = new URL('hosting/public/hesap-silme/', backend);
const html = await readFile(new URL('index.html', pageDir), 'utf8');
const css = await readFile(new URL('style.css', pageDir), 'utf8');

test('İ9 deletion page: only local files, no external request of any kind', async () => {
  // Every file Hosting would publish (hosting/public, recursively) is a reviewed text file.
  const published = (await readdir(new URL('hosting/public/', backend), { recursive: true }))
    .map(name => name.replaceAll('\\', '/')) // Windows lists hesap-silme\index.html
    .filter(name => /\.[a-z]+$/.test(name)).sort();
  assert.deepEqual(published, ['hesap-silme/index.html', 'hesap-silme/style.css']);
  // No absolute or protocol-relative URL anywhere, except the mailto the owner fills in.
  for (const [name, text] of [['index.html', html], ['style.css', css]]) {
    assert.doesNotMatch(text, /https?:|\/\/[a-z0-9]|wss?:|data:|blob:|ftp:/i, name);
    assert.doesNotMatch(text, /@import|url\(|@font-face/i, name);
  }
  const refs = [...html.matchAll(/\b(?:href|src|action|srcset|poster|data|formaction|ping)\s*=\s*"([^"]*)"/gi)].map(m => m[1]);
  for (const ref of refs) assert.match(ref, /^(#(tr|en|de)|style\.css|mailto:[^"]*)$/, ref);
  assert.deepEqual(refs.filter(ref => ref === 'style.css'), ['style.css']);
});

test('İ9 deletion page: no script, form, input, frame, image, tracking or inline style', () => {
  assert.doesNotMatch(html, /<(script|form|input|textarea|select|button|iframe|frame|object|embed|img|picture|video|audio|svg|base)\b/i);
  assert.doesNotMatch(html, /\son[a-z]+\s*=/i, 'no inline event handlers');
  assert.doesNotMatch(html, /\sstyle\s*=|<style\b/i, 'CSS stays in style.css (CSP style-src self)');
  assert.doesNotMatch(html + css, /analytics|gtag|googletagmanager|pixel|facebook|cookie|localStorage|password\s*:/i);
  assert.match(html, /<meta name="referrer" content="no-referrer">/);
  assert.match(html, /^<!DOCTYPE html>\n<html lang="tr">/);
});

test('İ9 deletion page: Turkish, English and German sections with the same content', () => {
  const section = lang => {
    const m = html.match(new RegExp(`<section id="${lang}" lang="${lang}">([\\s\\S]*?)</section>`));
    assert.ok(m, lang);
    return m[1];
  };
  const expected = {
    tr: { words: ['Ayarlar', 'Hesap', 'Hesabı sil', 'SİL', 'Kalıcı olarak sil', '30 gün', 'Apple', 'Google'] },
    en: { words: ['Settings', 'Account', 'Delete account', 'DELETE', 'Delete for good', '30 days', 'Apple', 'Google'] },
    de: { words: ['Einstellungen', 'Konto', 'Konto löschen', 'LÖSCHEN', 'Endgültig löschen', '30 Tage', 'Apple', 'Google'] },
  };
  const shape = {};
  for (const [lang, { words }] of Object.entries(expected)) {
    const body = section(lang);
    for (const word of words) assert.ok(body.includes(word), `${lang}: ${word}`);
    // The owner's support address (21 Dec), as a mailto link in every language.
    assert.ok(body.includes(`<a href="mailto:${SUPPORT}">${SUPPORT}</a>`), `${lang}: contact route`);
    shape[lang] = ['h2', 'h3', 'ol', 'li', 'p'].map(tag => (body.match(new RegExp(`<${tag}\\b`, 'g')) ?? []).length);
  }
  assert.deepEqual(shape.en, shape.tr);
  assert.deepEqual(shape.de, shape.tr);
  assert.doesNotMatch(html, /DESTEK_EPOSTA/, 'no placeholder left');
  const addresses = html.match(/[a-z0-9._+-]+@[a-z0-9-]+\.[a-z]{2,}/gi) ?? [];
  assert.deepEqual([...new Set(addresses)], [SUPPORT], 'the support address is the only e-mail address');
  assert.equal(addresses.length, 6, 'three mailto links, each with the visible address');
});

test('İ9 deletion page: served only by the production config, with a strict CSP and no project id', async () => {
  const raw = await readFile(new URL('firebase.production.json', backend), 'utf8');
  const prod = JSON.parse(raw);
  assert.equal(prod.hosting.public, 'hosting/public');
  assert.ok(!('site' in prod.hosting) && !('target' in prod.hosting), 'the site is the project default, chosen by --project');
  assert.doesNotMatch(raw, /project|demo-|logisticore-|firebaseapp|web\.app/i);
  assert.deepEqual(prod.hosting.redirects.map(r => [r.source, r.destination]),
    [['/', '/hesap-silme/'], ['/delete-account', '/hesap-silme/']]);
  const headers = Object.fromEntries(prod.hosting.headers.find(h => h.source === '**').headers.map(h => [h.key, h.value]));
  assert.match(headers['Content-Security-Policy'], /^default-src 'none'; style-src 'self';/);
  assert.match(headers['Content-Security-Policy'], /form-action 'none'; frame-ancestors 'none'/);
  assert.doesNotMatch(headers['Content-Security-Policy'], /script-src|connect-src|https?:|\*/);
  assert.equal(headers['Referrer-Policy'], 'no-referrer');
  const local = JSON.parse(await readFile(new URL('firebase.json', backend), 'utf8'));
  assert.ok(!('hosting' in local), 'the emulator config has no hosting');
});
