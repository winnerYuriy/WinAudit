import { test } from 'node:test';
import assert from 'node:assert/strict';
import { makeBot, ADMIN, CLIENT, AFTER } from './bot-helpers.js';
import { REF_CODE } from './fixtures.js';


test('promo: /start → name → code creates a free order and notifies the owner with the license command', async () => {
  const b = makeBot();
  await b.say(CLIENT, '/start');
  assert.match(b.tg.textsTo(CLIENT).join('\n'), /безкоштовно/);
  assert.equal((await b.store.getChat(CLIENT)).state, 'ask_name');
  await b.say(CLIENT, 'Іван Петренко');
  assert.equal((await b.store.getChat(CLIENT)).state, 'ask_code');
  await b.say(CLIENT, REF_CODE.toLowerCase());
  const order = await b.store.getOrder(1);
  assert.equal(order.status, 'new');
  assert.equal(order.amount_uah, 0);
  assert.equal(order.code, REF_CODE);
  assert.equal(order.name, 'Іван Петренко');
  assert.match(b.tg.textsTo(CLIENT).at(-1), /№1/);
  const card = b.tg.to(ADMIN).find((c) => c.method === 'send');
  assert.ok(card.args[1].includes(`--code ${REF_CODE}`), card.args[1]);
  assert.ok(card.args[1].includes('--name &quot;Іван Петренко&quot;') || card.args[1].includes('--name "Іван Петренко"'), card.args[1]);
  assert.ok(card.args[1].includes('D:\\.my\\WinAudit-keys'));
  assert.equal(card.args[2].parse_mode, 'HTML');
  assert.deepEqual(card.args[2].reply_markup.inline_keyboard.flat().map((k) => k.callback_data), ['send:1', 'reject:1', 'msg:1']);
  assert.equal((await b.store.getChat(CLIENT)).state, 'idle');
});

test('after the promo: the code step asks for payment, text is not a receipt, a photo creates a paid order', async () => {
  const b = makeBot({ now: AFTER });
  await b.say(CLIENT, '/start');
  assert.match(b.tg.textsTo(CLIENT).join('\n'), /1050/);
  await b.say(CLIENT, 'Іван');
  await b.say(CLIENT, REF_CODE);
  assert.equal(await b.store.getOrder(1), null);
  const pay = b.tg.textsTo(CLIENT).at(-1);
  assert.match(pay, /1050/);
  assert.ok(pay.includes('https://send.monobank.ua/jar/TEST'));
  assert.equal((await b.store.getChat(CLIENT)).state, 'ask_receipt');
  await b.say(CLIENT, 'оплатив');
  assert.equal(await b.store.getOrder(1), null);
  assert.match(b.tg.textsTo(CLIENT).at(-1), /квитанці/);
  await b.sendRaw(CLIENT, { photo: [{ file_id: 'p1', width: 1, height: 1 }] });
  const order = await b.store.getOrder(1);
  assert.equal(order.amount_uah, 1050);
  const copy = b.tg.calls.find((c) => c.method === 'copy');
  assert.deepEqual(copy.args.slice(0, 2), [ADMIN, CLIENT]);
});

test('after the promo without a jar link the order is taken and the seller sends the details', async () => {
  const b = makeBot({ now: AFTER, cfg: { ...makeBot().deps.config, JAR_URL: '' } });
  await b.say(CLIENT, '/start');
  await b.say(CLIENT, 'Іван');
  await b.say(CLIENT, REF_CODE);
  assert.equal((await b.store.getOrder(1)).amount_uah, 1050);
  assert.match(b.tg.textsTo(CLIENT).at(-1), /№1/);
  assert.match(b.tg.textsTo(CLIENT).join('\n'), /реквізити/i);
});

test('a bad name is explained and asked again', async () => {
  const b = makeBot();
  await b.say(CLIENT, '/start');
  await b.say(CLIENT, '<b>Іван</b>');
  assert.equal((await b.store.getChat(CLIENT)).state, 'ask_name');
  assert.match(b.tg.textsTo(CLIENT).at(-1), /не підходить/);
});

test('a sticker instead of the name or the code gets an explanation, not a crash', async () => {
  const b = makeBot();
  await b.say(CLIENT, '/start');
  await b.sendRaw(CLIENT, { sticker: { file_id: 's' } });
  assert.equal((await b.store.getChat(CLIENT)).state, 'ask_name');
  await b.say(CLIENT, 'Іван');
  await b.sendRaw(CLIENT, { sticker: { file_id: 's' } });
  assert.equal((await b.store.getChat(CLIENT)).state, 'ask_code');
  assert.match(b.tg.textsTo(CLIENT).at(-1), /код/i);
});

test('a code with a typo shows the checksum error and stays on the code step', async () => {
  const b = makeBot();
  await b.say(CLIENT, '/start');
  await b.say(CLIENT, 'Іван');
  await b.say(CLIENT, REF_CODE.replace('3GG28', '3GG29'));
  assert.match(b.tg.textsTo(CLIENT).at(-1), /контрольна сума/);
  assert.equal((await b.store.getChat(CLIENT)).state, 'ask_code');
});

test('the same machine code cannot be ordered twice', async () => {
  const b = makeBot();
  for (const who of [CLIENT, CLIENT + 1]) {
    await b.say(who, '/start');
    await b.say(who, 'Іван');
    await b.say(who, REF_CODE);
  }
  assert.equal(await b.store.getOrder(2), null);
  assert.match(b.tg.textsTo(CLIENT + 1).at(-1), /уже є заявка №1/);
});

test('a fourth open order from one account is refused', async () => {
  const b = makeBot();
  for (let i = 0; i < 3; i++) await b.store.createOrder({ chat_id: CLIENT, who: '@ivan', name: 'І', code: 'WA1-X' + i, amount_uah: 0, created: 'x' });
  await b.say(CLIENT, '/start');
  await b.say(CLIENT, 'Іван');
  await b.say(CLIENT, REF_CODE);
  assert.equal(await b.store.getOrder(4), null);
  assert.match(b.tg.textsTo(CLIENT).at(-1), /3/);
  assert.equal((await b.store.getChat(CLIENT)).state, 'idle');
});

test('a retried Telegram update does not create a second order', async () => {
  const b = makeBot();
  await b.say(CLIENT, '/start');
  await b.say(CLIENT, 'Іван');
  const u = { update_id: 999, message: { message_id: 9, from: { id: CLIENT, first_name: 'І' }, chat: { id: CLIENT, type: 'private' }, date: 0, text: REF_CODE } };
  await b.update(u);
  await b.update(u);
  assert.equal(b.tg.textsTo(CLIENT).filter((t) => /№1/.test(t)).length, 1);
  assert.equal(b.tg.to(ADMIN).filter((c) => c.method === 'send').length, 1);
});

test('names with an apostrophe do not break the HTML card', async () => {
  const b = makeBot();
  await b.say(CLIENT, '/start');
  await b.say(CLIENT, "О'Коннор");
  await b.say(CLIENT, REF_CODE);
  const card = b.tg.to(ADMIN).find((c) => c.method === 'send').args[1];
  assert.ok(card.includes('О&#39;Коннор') || card.includes("О'Коннор"));
  assert.ok(!/<(?!\/?(b|code|i)>)/.test(card), card);
});

test('/status, /cancel and /help answer; an idle message gets a hint', async () => {
  const b = makeBot();
  await b.say(CLIENT, '/status');
  assert.match(b.tg.textsTo(CLIENT).at(-1), /немає/);
  await b.say(CLIENT, '/start');
  await b.say(CLIENT, '/cancel');
  assert.equal((await b.store.getChat(CLIENT)).state, 'idle');
  await b.say(CLIENT, '/help');
  assert.match(b.tg.textsTo(CLIENT).at(-1), /\/start/);
  await b.say(CLIENT, 'привіт');
  assert.match(b.tg.textsTo(CLIENT).at(-1), /\/start/);
  await b.say(CLIENT, '/start');
  await b.say(CLIENT, 'Іван');
  await b.say(CLIENT, REF_CODE);
  await b.say(CLIENT, '/status');
  assert.match(b.tg.textsTo(CLIENT).at(-1), /№1/);
});

test('messages from groups are ignored', async () => {
  const b = makeBot();
  await b.update({ update_id: 5, message: { message_id: 1, from: { id: CLIENT }, chat: { id: -5, type: 'group' }, text: '/start' } });
  assert.equal(b.tg.calls.length, 0);
});
