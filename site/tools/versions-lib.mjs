// Software version table: build the payload from the catalog and the fetched latest versions, sign and verify it.
// Format: {"payload": base64(JSON bytes), "signature": base64(r||s)}, ECDSA P-256 / SHA-256 (as in the program: VersionTable.Load).
import { createPrivateKey, createPublicKey, sign, verify } from 'node:crypto';

/** Numeric parts of a version, as VersionNumber.Parse in the program: leading non-digits and anything from the first space or "(" are dropped. */
export function parseVersion(s) {
  if (typeof s !== 'string') return null;
  let t = s.trim().replace(/^[^0-9]+/, '');
  const cut = t.search(/[ (]/);
  if (cut >= 0) t = t.slice(0, cut);
  if (!/^\d{1,9}(\.\d{1,9})*$/.test(t)) return null;
  return t.split('.').map(Number);
}

/** Sign of a - b (-1, 0, 1); parts > 0 compares only the first parts numbers; null when either is not a version. */
export function compareVersions(a, b, parts = 0) {
  const x = parseVersion(a), y = parseVersion(b);
  if (!x || !y) return null;
  const n = parts > 0 ? parts : Math.max(x.length, y.length);
  for (let i = 0; i < n; i++) {
    const xi = x[i] ?? 0, yi = y[i] ?? 0;
    if (xi !== yi) return xi < yi ? -1 : 1;
  }
  return 0;
}

/** The highest version among winget folder names; folders that are not versions (EXE, VDI, Host…) are skipped. */
export function latestFromDirs(names) {
  let best = null;
  for (const n of names) {
    if (!parseVersion(n)) continue;
    if (best === null || compareVersions(n, best) > 0) best = n;
  }
  return best;
}

const day = (d) => d.toISOString().slice(0, 10);

/** Payload for the program: catalog fields plus latest, latestSince (first day this latest was seen) and latestChecked (last successful check).
 * fetched[id] is {version} or {error}; on an error the previous table's values are kept. */
export function buildPayload({ catalog, previous, fetched, now }) {
  const prev = new Map((previous?.programs ?? []).map((p) => [p.id, p]));
  const today = day(now);
  const programs = catalog.programs.map((c) => {
    const { source, ...entry } = c;
    const old = prev.get(c.id);
    let latest = c.latest ?? null, checked = old?.latestChecked ?? null;
    if (source && source !== 'manual') {
      const f = fetched?.[c.id];
      if (f && f.version) { latest = f.version; checked = today; }
      else latest = old?.latest ?? null;
    }
    const since = latest == null ? null : (old && old.latest === latest && old.latestSince ? old.latestSince : (c.latestSince ?? today));
    return { ...entry, latest, latestSince: since, latestChecked: checked };
  });
  return { generated: now.toISOString().replace(/\.\d{3}Z$/, 'Z'), programs };
}

/** Ids of automatically checked programs whose source has not answered for more than 3 days. */
export function staleSources(payload, catalog, now) {
  const auto = new Set(catalog.programs.filter((p) => p.source && p.source !== 'manual').map((p) => p.id));
  return payload.programs
    .filter((p) => auto.has(p.id) && (!p.latestChecked || (new Date(day(now) + 'T00:00:00Z') - new Date(p.latestChecked + 'T00:00:00Z')) / 86400000 > 3))
    .map((p) => p.id);
}

const b64url = (buf) => buf.toString('base64url');

/** The secret VERSIONS_SIGNING_KEY: base64(d || X || Y), 96 bytes. */
export function parseSecret(secret) {
  const raw = Buffer.from(String(secret ?? '').trim(), 'base64');
  if (raw.length !== 96) throw new Error('VERSIONS_SIGNING_KEY must be base64 of 96 bytes (d||X||Y)');
  const [d, x, y] = [raw.subarray(0, 32), raw.subarray(32, 64), raw.subarray(64)];
  const privateKey = createPrivateKey({ key: { kty: 'EC', crv: 'P-256', d: b64url(d), x: b64url(x), y: b64url(y) }, format: 'jwk' });
  return { privateKey, publicKeyB64: Buffer.concat([x, y]).toString('base64') };
}

function publicKeyFrom(b64) {
  const raw = Buffer.from(b64, 'base64');
  if (raw.length !== 64) throw new Error('public key must be base64 of 64 bytes (X||Y)');
  return createPublicKey({ key: { kty: 'EC', crv: 'P-256', x: b64url(raw.subarray(0, 32)), y: b64url(raw.subarray(32)) }, format: 'jwk' });
}

export function signFile(payload, secret) {
  const { privateKey } = parseSecret(secret);
  const bytes = Buffer.from(JSON.stringify(payload), 'utf8');
  const signature = sign('sha256', bytes, { key: privateKey, dsaEncoding: 'ieee-p1363' });
  return JSON.stringify({ payload: bytes.toString('base64'), signature: signature.toString('base64') });
}

/** The payload object of a signed file; throws when the format or the signature is wrong. */
export function verifyFile(text, publicKeyB64) {
  const f = JSON.parse(text);
  if (typeof f?.payload !== 'string' || typeof f?.signature !== 'string') throw new Error('not a version table');
  const bytes = Buffer.from(f.payload, 'base64');
  const ok = verify('sha256', bytes, { key: publicKeyFrom(publicKeyB64), dsaEncoding: 'ieee-p1363' }, Buffer.from(f.signature, 'base64'));
  if (!ok) throw new Error('bad signature');
  return JSON.parse(bytes.toString('utf8'));
}

/** winget-pkgs folder of a package id: "RARLab.WinRAR" -> "manifests/r/RARLab/WinRAR". */
export function wingetPath(id) {
  return `manifests/${id[0].toLowerCase()}/${id.split('.').join('/')}`;
}
