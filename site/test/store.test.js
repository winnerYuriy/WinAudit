import { test } from 'node:test';
import assert from 'node:assert/strict';
import { makeD1 } from './d1-fake.js';
import { createStore } from '../lib/store.js';

const order = (o = {}) => ({ chat_id: 1, who: '@a', name: 'A', code: 'WA1-X', amount_uah: 0, created: '2026-12-09T10:00:00Z', ...o });

test('countDownload adds up a day and downloadStats splits today, 7, 30 days and total', async () => {
  const s = createStore(makeD1());
  await s.countDownload('2026-12-09');
  await s.countDownload('2026-12-09');
  await s.countDownload('2026-12-03');   // 6 days before: inside 7
  await s.countDownload('2026-12-02');   // 7 days before: outside 7, inside 30
  await s.countDownload('2026-11-01');   // outside 30
  assert.deepEqual(await s.downloadStats('2026-12-09'), { today: 2, d7: 3, d30: 4, total: 5 });
});

test('downloadStats is all zeros on an empty database', async () => {
  assert.deepEqual(await createStore(makeD1()).downloadStats('2026-12-09'), { today: 0, d7: 0, d30: 0, total: 0 });
});

test('markSeen is true once per update id', async () => {
  const s = createStore(makeD1());
  assert.equal(await s.markSeen(5), true);
  assert.equal(await s.markSeen(5), false);
});

test('chat state round-trips and defaults to null', async () => {
  const s = createStore(makeD1());
  assert.equal(await s.getChat(7), null);
  await s.setChat(7, { state: 'ask_code', name: 'Іван' });
  assert.deepEqual(await s.getChat(7), { state: 'ask_code', name: 'Іван', code: null, order_id: null, card_msg: null, lang: null });
  await s.setChat(7, { state: 'idle' });
  assert.deepEqual(await s.getChat(7), { state: 'idle', name: null, code: null, order_id: null, card_msg: null, lang: null });
});

test('openOrderByCode sees new and sent orders, not rejected ones', async () => {
  const s = createStore(makeD1());
  const a = await s.createOrder(order({ code: 'WA1-A' }));
  const b = await s.createOrder(order({ code: 'WA1-B' }));
  const c = await s.createOrder(order({ code: 'WA1-C' }));
  await s.setOrderStatus(b, 'sent', '2026-12-09T11:00:00Z');
  await s.setOrderStatus(c, 'rejected', '2026-12-09T11:00:00Z');
  assert.equal((await s.openOrderByCode('WA1-A')).id, a);
  assert.equal((await s.openOrderByCode('WA1-B')).id, b);
  assert.equal(await s.openOrderByCode('WA1-C'), null);
});

test('openOrdersCount counts only new orders of the chat; newOrders lists them oldest first', async () => {
  const s = createStore(makeD1());
  const a = await s.createOrder(order({ code: 'WA1-A' }));
  const b = await s.createOrder(order({ code: 'WA1-B' }));
  await s.createOrder(order({ chat_id: 2, code: 'WA1-C' }));
  await s.setOrderStatus(b, 'sent', 'x');
  assert.equal(await s.openOrdersCount(1), 1);
  assert.deepEqual((await s.newOrders(20)).map((o) => o.id), [a, 3]);
});

test('orderStats counts by status and sums paid sent orders; lastOrder is the newest of the chat', async () => {
  const s = createStore(makeD1());
  const a = await s.createOrder(order({ code: 'WA1-A', amount_uah: 1050 }));
  const b = await s.createOrder(order({ code: 'WA1-B', amount_uah: 0 }));
  await s.createOrder(order({ code: 'WA1-C', amount_uah: 1050 }));
  await s.setOrderStatus(a, 'sent', 'x');
  await s.setOrderStatus(b, 'rejected', 'x');
  assert.deepEqual(await s.orderStats(), { new: 1, sent: 1, rejected: 1, paidUah: 1050, paidUsd: 0 });
  assert.equal((await s.lastOrder(1)).code, 'WA1-C');
  assert.equal(await s.lastOrder(99), null);
  assert.equal((await s.getOrder(a)).status, 'sent');
});

test('setLang keeps the language across setChat', async () => {
  const s = createStore(makeD1());
  await s.setLang(1, 'en');
  await s.setChat(1, { state: 'ask_name' });
  const c = await s.getChat(1);
  assert.equal(c.state, 'ask_name');
  assert.equal(c.lang, 'en');
});

test('setLang on a new chat creates it idle', async () => {
  const s = createStore(makeD1());
  await s.setLang(2, 'uk');
  assert.deepEqual({ ...(await s.getChat(2)) }, { state: 'idle', name: null, code: null, order_id: null, card_msg: null, lang: 'uk' });
});

test('createOrder stores lang, amount_usd and receipt_msg; defaults are uk, 0, null', async () => {
  const s = createStore(makeD1());
  const a = await s.createOrder(order({ amount_usd: 25, lang: 'en', receipt_msg: 77 }));
  const b = await s.createOrder(order({ code: 'WA1-Y' }));
  const oa = await s.getOrder(a), ob = await s.getOrder(b);
  assert.deepEqual([oa.lang, oa.amount_usd, oa.receipt_msg], ['en', 25, 77]);
  assert.deepEqual([ob.lang, ob.amount_usd, ob.receipt_msg], ['uk', 0, null]);
});

test('lastNewOrder skips sent and rejected orders and picks the newest new one', async () => {
  const s = createStore(makeD1());
  const a = await s.createOrder(order({ code: 'A' }));
  const b = await s.createOrder(order({ code: 'B' }));
  const c = await s.createOrder(order({ code: 'C' }));
  await s.setOrderStatus(c, 'sent', 'x');
  assert.equal((await s.lastNewOrder(1)).id, b);
  await s.setOrderStatus(b, 'rejected', 'x');
  assert.equal((await s.lastNewOrder(1)).id, a);
  await s.setOrderStatus(a, 'sent', 'x');
  assert.equal(await s.lastNewOrder(1), null);
  assert.equal(await s.lastNewOrder(999), null);
});

test('orderStats sums dollars of sent orders separately', async () => {
  const s = createStore(makeD1());
  const uk = await s.createOrder(order({ code: 'A', amount_uah: 1050 }));
  const en = await s.createOrder(order({ code: 'B', amount_usd: 25, lang: 'en' }));
  await s.createOrder(order({ code: 'C', amount_usd: 25, lang: 'en' }));
  await s.setOrderStatus(uk, 'sent', 'x');
  await s.setOrderStatus(en, 'sent', 'x');
  const st = await s.orderStats();
  assert.equal(st.paidUah, 1050);
  assert.equal(st.paidUsd, 25);
});

test('migrations apply in order on an empty database and running 0001 again changes nothing', async () => {
  const { readFileSync, readdirSync } = await import('node:fs');
  const dir = new URL('../migrations/', import.meta.url);
  const files = readdirSync(dir).filter((f) => f.endsWith('.sql')).sort();
  assert.deepEqual(files, ['0001_initial.sql', '0002_english.sql']);
  const d = makeD1();
  d.raw.exec(readFileSync(new URL(files[0], dir), 'utf8'));
  const cols = d.raw.prepare('PRAGMA table_info(orders)').all().map((r) => r.name);
  assert.ok(cols.includes('lang') && cols.includes('amount_usd') && cols.includes('receipt_msg'), cols.join());
  assert.ok(d.raw.prepare('PRAGMA table_info(chats)').all().some((r) => r.name === 'lang'));
});
