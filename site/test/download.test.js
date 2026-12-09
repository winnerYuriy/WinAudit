import { test } from 'node:test';
import assert from 'node:assert/strict';
import { makeD1 } from './d1-fake.js';
import { handleDownload } from '../lib/download.js';
import { createStore } from '../lib/store.js';

function setup(db) {
  const fetched = [];
  const pending = [];
  const env = { DB: db, ASSETS: { fetch: async (req) => { fetched.push(new URL(req.url ?? req).pathname); return new Response('ZIP', { headers: { 'Content-Type': 'application/zip' } }); } } };
  const ctx = { request: new Request('https://winaudit.pages.dev/download'), env, waitUntil: (p) => pending.push(p), now: new Date('2026-12-31T22:30:00Z') };
  return { ctx, fetched, pending };
}

test('/download serves the zip as an attachment and counts the Kyiv day', async () => {
  const db = makeD1();
  const { ctx, fetched, pending } = setup(db);
  const res = await handleDownload(ctx);
  await Promise.all(pending);
  assert.equal(res.status, 200);
  assert.equal(await res.text(), 'ZIP');
  assert.equal(res.headers.get('Content-Disposition'), 'attachment; filename="WinAudit.zip"');
  assert.deepEqual(fetched, ['/files/WinAudit.zip']);
  assert.equal((await createStore(db).downloadStats('2027-01-01')).today, 1);
});

test('/download still serves the file when the database fails', async () => {
  const broken = { prepare() { throw new Error('D1 down'); } };
  const { ctx, pending } = setup(broken);
  const res = await handleDownload(ctx);
  await Promise.allSettled(pending);
  assert.equal(res.status, 200);
  assert.equal(await res.text(), 'ZIP');
});
