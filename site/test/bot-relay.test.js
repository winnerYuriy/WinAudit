import { test } from 'node:test';
import assert from 'node:assert/strict';
import { makeBot, ADMIN, CLIENT, AFTER, config } from './bot-helpers.js';
import { REF_CODE } from './fixtures.js';
import { formatMachineCode } from '../lib/validate.js';

const CODE2 = await formatMachineCode(Uint8Array.from({ length: 24 }, (_, i) => 100 + i));
const copies = (b) => b.tg.calls.filter((c) => c.method === 'copy');

async function order(b, { lang = 'en', chatId = CLIENT, code = REF_CODE } = {}) {
  await b.say(chatId, lang === 'en' ? '/start en' : '/start');
  await b.say(chatId, lang === 'en' ? 'John' : 'Іван');
  await b.say(chatId, code);
}

test('the owner writes to an English client through the bot', async () => {
  const b = makeBot();
  await order(b);
  await b.click(ADMIN, 'msg:1');
  const st = await b.store.getChat(ADMIN);
  assert.deepEqual([st.state, st.order_id], ['await_message', 1]);
  assert.match(b.tg.textsTo(ADMIN).at(-1), /№1/);
  b.tg.clear();
  await b.say(ADMIN, 'Pay here: https://example.com/pay');
  assert.equal(b.tg.textsTo(CLIENT).at(-1), 'Message from the seller about order #1:');
  const copy = copies(b)[0];
  assert.deepEqual(copy.args.slice(0, 2), [CLIENT, ADMIN]);
  const sendIdx = b.tg.calls.findIndex((c) => c.method === 'send' && c.args[0] === CLIENT);
  assert.ok(sendIdx < b.tg.calls.indexOf(copy), 'the header comes before the message');
  assert.equal(b.tg.textsTo(ADMIN).at(-1), 'Передано клієнту, заявка №1.');
  assert.equal((await b.store.getChat(ADMIN)).state, 'idle');
});

test('the owner sends a photo to a Ukrainian client after the promo without a jar link', async () => {
  const b = makeBot({ now: AFTER, cfg: { ...config, JAR_URL: '' } });
  await order(b, { lang: 'uk' });
  assert.ok(b.tg.textsTo(ADMIN).at(-1).includes('надішліть клієнту реквізити'));
  await b.click(ADMIN, 'msg:1');
  b.tg.clear();
  await b.sendRaw(ADMIN, { photo: [{ file_id: 'qr', width: 1, height: 1 }] });
  assert.equal(b.tg.textsTo(CLIENT).at(-1), 'Повідомлення від продавця щодо заявки №1:');
  assert.deepEqual(copies(b)[0].args.slice(0, 2), [CLIENT, ADMIN]);
});

test('a client reply reaches the owner with the order number and a reply button', async () => {
  const b = makeBot();
  await order(b);
  b.tg.clear();
  await b.say(CLIENT, 'Can I pay by PayPal?');
  const header = b.tg.calls.find((c) => c.method === 'send' && c.args[0] === ADMIN);
  assert.equal(header.args[1], 'Заявка №1 (@ivan) пише:');
  assert.deepEqual(header.args[2].reply_markup.inline_keyboard.flat().map((k) => k.callback_data), ['msg:1']);
  assert.deepEqual(copies(b)[0].args.slice(0, 2), [ADMIN, CLIENT]);
  assert.equal(b.tg.textsTo(CLIENT).at(-1), 'Passed on to the seller.');
});

test('a Ukrainian client reply is answered in Ukrainian', async () => {
  const b = makeBot();
  await order(b, { lang: 'uk' });
  await b.say(CLIENT, 'Коли буде ліцензія?');
  assert.equal(b.tg.textsTo(CLIENT).at(-1), 'Передано продавцю.');
});

test('a sticker from the client is relayed, not dropped', async () => {
  const b = makeBot();
  await order(b);
  b.tg.clear();
  await b.sendRaw(CLIENT, { sticker: { file_id: 's' } });
  assert.equal(copies(b).length, 1);
});

test('no new order: the client gets the hint and nothing is relayed', async () => {
  const b = makeBot();
  await order(b);
  await b.click(ADMIN, 'reject:1');
  b.tg.clear();
  await b.say(CLIENT, 'hello?');
  assert.equal(copies(b).length, 0);
  assert.match(b.tg.textsTo(CLIENT).at(-1), /send \/start/);
  assert.equal(b.tg.to(ADMIN).length, 0);
});

test('the relay goes to the newest new order', async () => {
  const b = makeBot();
  await order(b);
  await order(b, { code: CODE2 });
  await b.click(ADMIN, 'reject:2');
  await order(b, { code: await formatMachineCode(Uint8Array.from({ length: 24 }, (_, i) => 200 + i)) });
  b.tg.clear();
  await b.say(CLIENT, 'hi');
  assert.equal(b.tg.textsTo(ADMIN)[0], 'Заявка №3 (@ivan) пише:');
});

test('a stranger cannot press the write-to-client button', async () => {
  const b = makeBot();
  await order(b);
  await b.click(CLIENT + 5, 'msg:1');
  const ans = b.tg.calls.at(-1);
  assert.deepEqual([ans.method, ans.args[1]], ['answerCallback', 'Недоступно']);
  assert.equal((await b.store.getChat(ADMIN)), null);
});

test('/cancel ends waiting for the owner message', async () => {
  const b = makeBot();
  await order(b);
  await b.click(ADMIN, 'msg:1');
  await b.say(ADMIN, '/cancel');
  assert.equal((await b.store.getChat(ADMIN)).state, 'idle');
  b.tg.clear();
  await b.say(ADMIN, 'not for the client');
  assert.equal(b.tg.to(CLIENT).length, 0);
});

test('the button on a processed order is refused and nothing reaches the client', async () => {
  const b = makeBot();
  await order(b);
  await b.click(ADMIN, 'reject:1');
  b.tg.clear();
  await b.click(ADMIN, 'msg:1');
  assert.equal(b.tg.calls.find((c) => c.method === 'answerCallback').args[1], 'Заявку №1 уже оброблено.');
  assert.notEqual((await b.store.getChat(ADMIN))?.state, 'await_message');
});

test('an order processed while the owner was typing: the message is not sent', async () => {
  const b = makeBot();
  await order(b);
  await b.click(ADMIN, 'msg:1');
  await b.store.setOrderStatus(1, 'rejected', 'x');
  b.tg.clear();
  await b.say(ADMIN, 'details');
  assert.equal(b.tg.to(CLIENT).length, 0);
  assert.equal(b.tg.textsTo(ADMIN).at(-1), 'Заявку №1 уже оброблено.');
  assert.equal((await b.store.getChat(ADMIN)).state, 'idle');
});

test('a client who blocked the bot: the owner is told', async () => {
  const b = makeBot();
  await order(b);
  await b.click(ADMIN, 'msg:1');
  b.tg.fail.push('copy');
  await b.say(ADMIN, 'details');
  assert.equal(b.tg.textsTo(ADMIN).at(-1), 'Не вдалося передати повідомлення за заявкою №1: клієнт, можливо, заблокував бота.');
});

test('while the client is asked for a name, text is the name, not a relay', async () => {
  const b = makeBot();
  await order(b);
  await b.say(CLIENT, '/start');
  b.tg.clear();
  await b.say(CLIENT, 'Jane');
  assert.equal(copies(b).length, 0);
  assert.equal((await b.store.getChat(CLIENT)).state, 'ask_code');
});
