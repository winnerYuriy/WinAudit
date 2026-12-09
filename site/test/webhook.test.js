import { test } from 'node:test';
import assert from 'node:assert/strict';
import { makeD1 } from './d1-fake.js';
import { handleWebhook } from '../lib/webhook.js';
import { config } from './bot-helpers.js';

function setup({ secret = 'S3cret', header, body = { update_id: 1, message: { message_id: 1, from: { id: 5 }, chat: { id: 5, type: 'private' }, text: '/start' } }, handle } = {}) {
  const sent = [];
  const fetchFn = async (url, init) => { sent.push({ url, body: JSON.parse(init.body) }); return new Response('{"ok":true,"result":{}}'); };
  const headers = { 'Content-Type': 'application/json' };
  if (header !== undefined) headers['X-Telegram-Bot-Api-Secret-Token'] = header;
  const request = new Request('https://winaudit.pages.dev/tg', { method: 'POST', headers, body: JSON.stringify(body) });
  const env = { ...config, DB: makeD1(), BOT_TOKEN: 'T0KEN', WEBHOOK_SECRET: secret, TG_API: 'https://tg.test' };
  return { ctx: { request, env, waitUntil: () => {}, now: new Date('2026-12-09T10:00:00Z'), fetchFn, handle }, sent };
}

test('no secret header → 403 and Telegram is not called', async () => {
  const { ctx, sent } = setup();
  assert.equal((await handleWebhook(ctx)).status, 403);
  assert.equal(sent.length, 0);
});

test('wrong secret → 403', async () => {
  const { ctx } = setup({ header: 'nope' });
  assert.equal((await handleWebhook(ctx)).status, 403);
});

test('an empty configured secret never matches, even an empty header', async () => {
  const { ctx, sent } = setup({ secret: '', header: '' });
  assert.equal((await handleWebhook(ctx)).status, 403);
  assert.equal(sent.length, 0);
});

test('the right secret passes the update to the bot, which answers through the Telegram API', async () => {
  const { ctx, sent } = setup({ header: 'S3cret' });
  const res = await handleWebhook(ctx);
  assert.equal(res.status, 200);
  assert.ok(sent.length >= 1);
  assert.equal(sent[0].url, 'https://tg.test/botT0KEN/sendMessage');
  assert.equal(sent[0].body.chat_id, 5);
});

test('a bot failure still answers 200, so Telegram does not retry forever', async () => {
  const { ctx } = setup({ header: 'S3cret', handle: async () => { throw new Error('boom'); } });
  assert.equal((await handleWebhook(ctx)).status, 200);
});

test('a body that is not JSON answers 200 without calling the bot', async () => {
  const { ctx, sent } = setup({ header: 'S3cret' });
  ctx.request = new Request('https://winaudit.pages.dev/tg', { method: 'POST', headers: { 'X-Telegram-Bot-Api-Secret-Token': 'S3cret' }, body: 'not json' });
  assert.equal((await handleWebhook(ctx)).status, 200);
  assert.equal(sent.length, 0);
});
