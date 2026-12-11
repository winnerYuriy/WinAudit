// End-to-end check on a real local Pages runtime (not run in CI):
//   cd site && node test/e2e.mjs
// Starts a fake Telegram API, `wrangler pages dev` with a local D1, then drives /tg and /download.
// Creates .dev.vars and public/files/WinAudit.zip if missing (both are git-ignored).
import { createServer } from 'node:http';
import { spawn, execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, writeFileSync } from 'node:fs';
import assert from 'node:assert/strict';
import { REF_CODE } from './fixtures.js';
import { formatMachineCode } from '../lib/validate.js';

const REF_CODE2 = await formatMachineCode(Uint8Array.from({ length: 24 }, (_, i) => 100 + i));

const SITE = new URL('..', import.meta.url).pathname;
process.env.WRANGLER_SEND_METRICS = 'false';
const TG_PORT = 18790, DEV_PORT = 18788, SECRET = 'e2e-secret';
const ADMIN = 7802956500, CLIENT = 4242;

const calls = [];
const tgServer = createServer((req, res) => {
  let body = '';
  req.on('data', (c) => (body += c));
  req.on('end', () => {
    calls.push({ method: req.url.split('/').pop(), body: JSON.parse(body || '{}') });
    res.setHeader('Content-Type', 'application/json');
    res.end('{"ok":true,"result":{"message_id":1}}');
  });
}).listen(TG_PORT);

writeFileSync(SITE + '.dev.vars', `BOT_TOKEN=e2e-token\nWEBHOOK_SECRET=${SECRET}\nTG_API=http://127.0.0.1:${TG_PORT}\n`);
mkdirSync(SITE + 'public/files', { recursive: true });
if (!existsSync(SITE + 'public/files/WinAudit.zip')) writeFileSync(SITE + 'public/files/WinAudit.zip', 'PK-e2e');

const npx = (args) => execFileSync('npx', ['-y', 'wrangler@4', ...args], { cwd: SITE, stdio: 'pipe' }).toString();
npx(['d1', 'migrations', 'apply', 'winaudit', '--local']);
npx(['d1', 'execute', 'winaudit', '--local', '--command', 'DELETE FROM orders; DELETE FROM chats; DELETE FROM seen; DELETE FROM downloads; DELETE FROM sqlite_sequence;']);

const dev = spawn('npx', ['-y', 'wrangler@4', 'pages', 'dev', '--port', String(DEV_PORT), '--ip', '127.0.0.1'], { cwd: SITE, stdio: ['ignore', 'pipe', 'pipe'], detached: true });
let devLog = '';
dev.stdout.on('data', (d) => (devLog += d));
dev.stderr.on('data', (d) => (devLog += d));

const base = `http://127.0.0.1:${DEV_PORT}`;
let ok = false;
try {
  for (let i = 0; i < 120; i++) {
    try { if ((await fetch(base + '/')).ok) break; } catch {}
    await new Promise((r) => setTimeout(r, 500));
  }
  let id = 1;
  const post = (update, secret = SECRET) => fetch(base + '/tg', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', ...(secret ? { 'X-Telegram-Bot-Api-Secret-Token': secret } : {}) },
    body: JSON.stringify(update),
  });
  const msg = (from, extra) => ({ update_id: id++, message: { message_id: id, from: { id: from, first_name: 'Тест', username: 'tester' }, chat: { id: from, type: 'private' }, date: 0, ...extra } });

  assert.equal((await post(msg(CLIENT, { text: '/start' }), null)).status, 403, 'no secret → 403');
  assert.equal(calls.length, 0);

  for (const text of ['/start', 'Тест Тестенко', REF_CODE]) assert.equal((await post(msg(CLIENT, { text }))).status, 200);
  const card = calls.find((c) => c.method === 'sendMessage' && c.body.chat_id === ADMIN);
  assert.ok(card, 'owner got the order card');
  assert.ok(card.body.text.includes(REF_CODE));
  assert.ok(calls.some((c) => c.body.chat_id === CLIENT && /№1/.test(c.body.text ?? '')), 'client got order №1');

  await post({ update_id: id++, callback_query: { id: 'cb', from: { id: ADMIN }, data: 'send:1', message: { message_id: 7, chat: { id: ADMIN, type: 'private' } } } });
  await post(msg(ADMIN, { document: { file_id: 'LICENSE-FILE', file_name: 'license-1.key' } }));
  const doc = calls.find((c) => c.method === 'sendDocument');
  assert.equal(doc?.body.chat_id, CLIENT, 'license went to the client');
  assert.equal(doc.body.document, 'LICENSE-FILE');

  const dl = await fetch(base + '/download');
  assert.equal(dl.status, 200);
  assert.equal(await dl.text(), 'PK-e2e');
  assert.match(dl.headers.get('content-disposition') ?? '', /WinAudit\.zip/);
  await new Promise((r) => setTimeout(r, 500));
  await post(msg(ADMIN, { text: '/stats' }));
  const stats = calls.filter((c) => c.method === 'sendMessage' && c.body.chat_id === ADMIN).at(-1).body.text;
  assert.match(stats, /сьогодні: 1/);
  assert.match(stats, /видані: 1/);

  assert.equal((await fetch(base + '/')).headers.get('content-type')?.includes('text/html'), true, 'site still served');

  // English: a $25 order from a second client, then the owner writes to them through the bot.
  const EN_CLIENT = 4343;
  for (const text of ['/start en', 'John Smith', REF_CODE2]) assert.equal((await post(msg(EN_CLIENT, { text }))).status, 200);
  const enCard = calls.filter((c) => c.method === 'sendMessage' && c.body.chat_id === ADMIN).at(-1);
  assert.ok(enCard.body.text.includes('$25') && enCard.body.text.includes(REF_CODE2), 'owner got the English card');
  assert.ok(calls.some((c) => c.body.chat_id === EN_CLIENT && /order #2 is accepted/.test(c.body.text ?? '')), 'English client got order #2');
  await post({ update_id: id++, callback_query: { id: 'cb2', from: { id: ADMIN }, data: 'msg:2', message: { message_id: 8, chat: { id: ADMIN, type: 'private' } } } });
  await post(msg(ADMIN, { text: 'Payment details: …' }));
  assert.ok(calls.some((c) => c.method === 'sendMessage' && c.body.chat_id === EN_CLIENT && c.body.text === 'Message from the seller about order #2:'), 'seller header reached the client');
  const relayed = calls.find((c) => c.method === 'copyMessage' && c.body.chat_id === EN_CLIENT);
  assert.equal(relayed?.body.from_chat_id, ADMIN, 'owner message copied to the client');

  const en = await fetch(base + '/en/');
  assert.equal(en.status, 200);
  assert.match(await en.text(), /<html lang="en">/);
  assert.equal((await fetch(base + '/site.css')).status, 200);
  ok = true;
  console.log('e2e OK:', calls.length, 'Telegram calls');
} catch (e) {
  console.error('e2e FAILED:', e.message, '\n--- wrangler log ---\n', devLog.slice(-3000));
} finally {
  try { process.kill(-dev.pid, 'SIGTERM'); } catch {}
  tgServer.close();
  process.exitCode = ok ? 0 : 1;
}
