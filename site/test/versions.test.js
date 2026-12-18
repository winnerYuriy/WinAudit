import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { dirname, join } from 'node:path';
import { buildPayload, compareVersions, latestFromDirs, parseSecret, parseVersion, signFile, staleSources, verifyFile, wingetPath } from '../tools/versions-lib.mjs';

const here = dirname(fileURLToPath(import.meta.url));
// TEST-ONLY key pair (never used for the real table). The C# test VersionTableTests.Load_NodeSignedFixture_Verifies uses its public key.
const TEST_SECRET = 'Y9ej3YpSe6l9fvGR8LQeKzMZ1Jbepm4qfrNcQRDjFhdgVPWw7nnrwcGxJKfIP2F3wdwF/UHlbqKaFHEAHsLbNw17XN5/F86A5tqaER371rUUB6ac1JRkCO6PXtbiSlDt';
const TEST_PUBLIC = 'YFT1sO5568HBsSSnyD9hd8HcBf1B5W6imhRxAB7C2zcNe1zefxfOgObamhEd+9a1FAemnNSUZAjuj17W4kpQ7Q==';
const FIXTURE = join(here, '..', '..', 'tests', 'WinAudit.Core.Tests', 'Fixtures', 'versions-node.json');
const catalog = JSON.parse(readFileSync(join(here, '..', 'versions', 'catalog.json'), 'utf8'));
const NOW = new Date('2026-12-11T03:17:00Z');

test('versions: compareVersions matches the program rules', () => {
  assert.equal(compareVersions('24.09', '24.9.0'), 0);
  assert.equal(compareVersions('7.13', '7.2'), 1);
  assert.equal(compareVersions('7.01', '7.13'), -1);
  assert.equal(compareVersions('6.3.11.60501', '6.3.11 (60501)', 3), 0);
  assert.equal(compareVersions('x', '1'), null);
  assert.deepEqual(parseVersion('ad 9.0.4'), [9, 0, 4]);
  assert.deepEqual(parseVersion('v1.2'), [1, 2]);
  assert.equal(parseVersion('dev'), null);
});

test('versions: latestFromDirs skips non-version folders', () => {
  assert.equal(latestFromDirs(['26.05', '26.06', 'EXE', 'VDI']), '26.06');
  assert.equal(latestFromDirs(['7.9.0', '7.23.0', '7.13.0']), '7.23.0');
  assert.equal(latestFromDirs(['Host', 'QuickSupport']), null);
});

test('versions: wingetPath', () => {
  assert.equal(wingetPath('RARLab.WinRAR'), 'manifests/r/RARLab/WinRAR');
  assert.equal(wingetPath('Adobe.Acrobat.Reader.64-bit'), 'manifests/a/Adobe/Acrobat/Reader/64-bit');
  assert.equal(wingetPath('Notepad++.Notepad++'), 'manifests/n/Notepad++/Notepad++');
});

const cat = { programs: [
  { id: '7zip', name: '7-Zip', match: '^7-Zip', source: 'winget:7zip.7zip' },
  { id: 'skype', name: 'Skype', match: '^Skype', source: 'manual', endOfLife: '2025-05-05' },
] };

test('versions: buildPayload takes a new version with latestSince = today', () => {
  const p = buildPayload({ catalog: cat, previous: null, fetched: { '7zip': { version: '26.06' } }, now: NOW });
  assert.equal(p.generated, '2026-12-11T03:17:00Z');
  const z = p.programs[0];
  assert.equal(z.latest, '26.06');
  assert.equal(z.latestSince, '2026-12-11');
  assert.equal(z.latestChecked, '2026-12-11');
  assert.equal(z.source, undefined);
  assert.equal(p.programs[1].latest, null);
  assert.equal(p.programs[1].endOfLife, '2025-05-05');
});

test('versions: a failed source keeps the previous values', () => {
  const previous = { programs: [{ id: '7zip', latest: '26.05', latestSince: '2026-11-01', latestChecked: '2026-12-09' }] };
  const z = buildPayload({ catalog: cat, previous, fetched: { '7zip': { error: 'HTTP 500' } }, now: NOW }).programs[0];
  assert.deepEqual([z.latest, z.latestSince, z.latestChecked], ['26.05', '2026-11-01', '2026-12-09']);
});

test('versions: an unchanged version keeps latestSince', () => {
  const previous = { programs: [{ id: '7zip', latest: '26.06', latestSince: '2026-11-20', latestChecked: '2026-12-10' }] };
  const z = buildPayload({ catalog: cat, previous, fetched: { '7zip': { version: '26.06' } }, now: NOW }).programs[0];
  assert.equal(z.latestSince, '2026-11-20');
  assert.equal(z.latestChecked, '2026-12-11');
});

test('versions: staleSources after more than 3 days', () => {
  const at = (checked) => staleSources({ programs: [{ id: '7zip', latestChecked: checked }, { id: 'skype', latestChecked: null }] }, cat, NOW);
  assert.deepEqual(at('2026-12-08'), []);
  assert.deepEqual(at('2026-12-07'), ['7zip']);
  assert.deepEqual(at(null), ['7zip']);
});

test('versions: signFile/verifyFile round trip; a changed byte fails', () => {
  const { publicKeyB64 } = parseSecret(TEST_SECRET);
  assert.equal(publicKeyB64, TEST_PUBLIC);
  const text = signFile({ generated: '2026-12-11T03:17:00Z', programs: [] }, TEST_SECRET);
  assert.deepEqual(verifyFile(text, TEST_PUBLIC).programs, []);
  const f = JSON.parse(text);
  const bytes = Buffer.from(f.payload, 'base64');
  bytes[bytes.length - 3] ^= 1;
  assert.throws(() => verifyFile(JSON.stringify({ ...f, payload: bytes.toString('base64') }), TEST_PUBLIC), /bad signature/);
  assert.throws(() => verifyFile('<html></html>', TEST_PUBLIC));
});

test('versions: the C# fixture verifies with the test key', () => {
  const p = verifyFile(readFileSync(FIXTURE, 'utf8'), TEST_PUBLIC);
  assert.equal(p.programs.find((x) => x.id === 'winrar').minSafe.version, '7.13');
});

test('versions: catalog has the agreed programs only', () => {
  const ids = catalog.programs.map((p) => p.id);
  assert.equal(ids.length, 25);
  assert.equal(new Set(ids).size, ids.length);
  for (const p of catalog.programs) {
    assert.doesNotThrow(() => new RegExp(p.match), p.id);
    assert.ok(p.source === 'manual' || /^(chrome|edge|firefox|winget:.+)$/.test(p.source), p.id + ': ' + p.source);
  }
  assert.doesNotMatch(JSON.stringify(catalog), /ifobs|ІІТ|IIT|1С|1C:|BAS\b/i);
  assert.equal(catalog.programs.find((p) => p.id === 'skype').endOfLife, '2025-05-05');
  assert.equal(catalog.programs.find((p) => p.id === 'winrar').minSafe.cve, 'CVE-2025-8088');
  assert.equal(catalog.programs.find((p) => p.id === '7zip').minSafe.version, '24.09');
  for (const p of catalog.programs.filter((x) => x.category === 'browser')) assert.equal(p.outdatedAfterDays, 30, p.id);
  const reader = new RegExp(catalog.programs.find((p) => p.id === 'acrobat-reader').match);
  for (const n of ['Adobe Acrobat Reader DC', 'Adobe Acrobat Reader - Ukrainian', 'Adobe Acrobat (64-bit)']) assert.match(n, reader, n);
  assert.doesNotMatch('Adobe Acrobat DC Pro Updater', reader);
});

test('versions: the builder refuses to run without the signing key', () => {
  const env = { ...process.env };
  delete env.VERSIONS_SIGNING_KEY;
  const r = spawnSync(process.execPath, [join(here, '..', 'tools', 'versions.mjs'), '--out', '/dev/null'], { env, encoding: 'utf8' });
  assert.equal(r.status, 2);
  assert.match(r.stderr, /VERSIONS_SIGNING_KEY/);
});
