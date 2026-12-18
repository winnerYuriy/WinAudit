#!/usr/bin/env node
// Creates the key pair of the software version table (not the license key).
//   node tools/versions-keygen.mjs --out <file outside the repository>
// The file gets the secret for the repository secret VERSIONS_SIGNING_KEY; the public key printed here goes into
// src/WinAudit.Core/Versions/VersionKeys.cs (PublicKey).
import { generateKeyPairSync } from 'node:crypto';
import { existsSync, writeFileSync } from 'node:fs';
import { dirname, resolve, relative, isAbsolute, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const i = process.argv.indexOf('--out');
const out = i > 0 ? process.argv[i + 1] : undefined;
if (!out) { console.error('usage: node tools/versions-keygen.mjs --out <file outside the repository>'); process.exit(1); }
const repo = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..');
const target = resolve(out);
const rel = relative(repo, target);
if (!rel.startsWith('..') && !isAbsolute(rel)) { console.error('Refusing to write the private key inside the repository: ' + target); process.exit(1); }
if (existsSync(target)) { console.error('File already exists, not overwriting: ' + target); process.exit(1); }

const { privateKey } = generateKeyPairSync('ec', { namedCurve: 'prime256v1' });
const jwk = privateKey.export({ format: 'jwk' });
const [d, x, y] = [jwk.d, jwk.x, jwk.y].map((v) => Buffer.from(v, 'base64url'));
writeFileSync(target, Buffer.concat([d, x, y]).toString('base64') + '\n', { mode: 0o600 });
console.log('Secret for VERSIONS_SIGNING_KEY written to: ' + target);
console.log('Public key for VersionKeys.PublicKey:');
console.log(Buffer.concat([x, y]).toString('base64'));
