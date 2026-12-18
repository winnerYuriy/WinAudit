#!/usr/bin/env node
// Builds the signed software version table (see site/README.md, "Таблиця версій програм").
//   node tools/versions.mjs --out public/versions.json [--previous https://winaudit.pages.dev/versions.json]
// Env: VERSIONS_SIGNING_KEY (required), GITHUB_TOKEN (optional, raises the GitHub API limit).
// A source that fails keeps the previous version and prints ::warning::; a source silent for over 3 days prints ::error::.
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { buildPayload, latestFromDirs, parseSecret, signFile, staleSources, verifyFile, wingetPath } from './versions-lib.mjs';

const here = dirname(fileURLToPath(import.meta.url));
const arg = (name) => { const i = process.argv.indexOf(name); return i > 0 ? process.argv[i + 1] : undefined; };
const out = arg('--out');
const previousUrl = arg('--previous');
const secret = process.env.VERSIONS_SIGNING_KEY;

if (!out) { console.error('usage: node tools/versions.mjs --out <file> [--previous <url>]'); process.exit(1); }
if (!secret) { console.error('::error::VERSIONS_SIGNING_KEY is not set: create it with tools/versions-keygen.mjs and add it as a repository secret.'); process.exit(2); }

const { publicKeyB64 } = parseSecret(secret);
const catalog = JSON.parse(readFileSync(join(here, '..', 'versions', 'catalog.json'), 'utf8'));
const headers = { 'User-Agent': 'winaudit-versions', Accept: 'application/json' };

async function getJson(url, extra = {}) {
  const r = await fetch(url, { headers: { ...headers, ...extra }, signal: AbortSignal.timeout(20000) });
  if (!r.ok) throw new Error(`HTTP ${r.status} for ${url}`);
  return r.json();
}

const sources = {
  async winget(id) {
    const auth = process.env.GITHUB_TOKEN ? { Authorization: `Bearer ${process.env.GITHUB_TOKEN}` } : {};
    const list = await getJson(`https://api.github.com/repos/microsoft/winget-pkgs/contents/${wingetPath(id)}`, auth);
    const v = latestFromDirs(list.filter((e) => e.type === 'dir').map((e) => e.name));
    if (!v) throw new Error('no version folders');
    return v;
  },
  async chrome() {
    const j = await getJson('https://versionhistory.googleapis.com/v1/chrome/platforms/win64/channels/stable/versions?pageSize=1');
    return j.versions[0].version;
  },
  async edge() {
    const j = await getJson('https://edgeupdates.microsoft.com/api/products');
    const rel = j.find((p) => p.Product === 'Stable').Releases.find((r) => r.Platform === 'Windows' && r.Architecture === 'x64');
    return rel.ProductVersion;
  },
  async firefox() {
    return (await getJson('https://product-details.mozilla.org/1.0/firefox_versions.json')).LATEST_FIREFOX_VERSION;
  },
};

let previous = null;
if (previousUrl) {
  try {
    const r = await fetch(previousUrl, { headers, signal: AbortSignal.timeout(20000) });
    if (r.ok) previous = verifyFile(await r.text(), publicKeyB64);
    else console.log(`::warning::previous table not available (HTTP ${r.status}); starting fresh`);
  } catch (e) { console.log(`::warning::previous table not used: ${e.message}`); }
}

const fetched = {};
for (const p of catalog.programs) {
  if (!p.source || p.source === 'manual') continue;
  const [kind, id] = p.source.split(':');
  try {
    fetched[p.id] = { version: String(await sources[kind](id)) };
  } catch (e) {
    fetched[p.id] = { error: e.message };
    console.log(`::warning::${p.id}: ${e.message}; the previous version is kept`);
  }
}

const now = new Date();
const payload = buildPayload({ catalog, previous, fetched, now });
for (const id of staleSources(payload, catalog, now)) console.log(`::error::${id}: the version source has not answered for more than 3 days`);
mkdirSync(dirname(out), { recursive: true });
writeFileSync(out, signFile(payload, secret));
console.log(`version table: ${payload.programs.length} programs, ${Object.values(fetched).filter((f) => f.version).length} sources answered, written to ${out}`);
