import { test } from 'node:test';
import assert from 'node:assert/strict';
import { makeBot, ADMIN, CLIENT, AFTER } from './bot-helpers.js';
import { REF_CODE } from './fixtures.js';
import { formatMachineCode } from '../lib/validate.js';

const CYRILLIC = /[Ѐ-ӿ]/;
const CODE2 = await formatMachineCode(Uint8Array.from({ length: 24 }, (_, i) => 100 + i));
const noCyrillic = (b, chatId = CLIENT) => {
  for (const text of b.tg.textsTo(chatId)) assert.doesNotMatch(text, CYRILLIC, text);
  for (const c of b.tg.to(chatId).filter((c) => c.method === 'sendDocument')) assert.doesNotMatch(c.args[2], CYRILLIC, c.args[2]);
};

async function enOrder(b, chatId = CLIENT, code = REF_CODE) {
  await b.say(chatId, '/start en');
  await b.say(chatId, 'John Smith');
  await b.say(chatId, code);
}

test('/start en → name → code: a $25 order, English texts, the seller sends details', async () => {
  const b = makeBot();
  await b.say(CLIENT, '/start en');
  assert.match(b.tg.textsTo(CLIENT).join('\n'), /Price: \$25\./);
  await b.say(CLIENT, 'John Smith');
  await b.say(CLIENT, REF_CODE);
  const o = await b.store.getOrder(1);
  assert.deepEqual([o.lang, o.amount_usd, o.amount_uah, o.status], ['en', 25, 0, 'new']);
  assert.equal(b.tg.textsTo(CLIENT).at(-1), 'To pay: $25. The seller will send you payment details in this chat. Your order #1 is accepted.');
  noCyrillic(b);
  const card = b.tg.to(ADMIN).find((c) => c.method === 'send');
  assert.ok(card.args[1].includes('🇬🇧') && card.args[1].includes('$25'), card.args[1]);
  assert.equal((await b.store.getChat(CLIENT)).state, 'idle');
});

test('language from Telegram: English interface gets English, Ukrainian, Russian or none gets Ukrainian', async () => {
  const b = makeBot();
  await b.say(CLIENT, '/start', { language_code: 'en-GB' });
  assert.match(b.tg.textsTo(CLIENT).at(-2), /^Hi!/);
  for (const [i, code] of ['uk-UA', 'ru', undefined].entries()) {
    const id = CLIENT + 10 + i;
    await b.say(id, '/start', code ? { language_code: code } : {});
    assert.match(b.tg.textsTo(id).join('\n'), /безкоштовно/, String(code));
  }
});

test('the start payload is case-insensitive and survives @bot', async () => {
  const b = makeBot();
  await b.say(CLIENT, '/start EN');
  await b.say(CLIENT + 1, '/start@WinAuditProBot en');
  for (const id of [CLIENT, CLIENT + 1]) {
    assert.match(b.tg.textsTo(id).join('\n'), /Price: \$25/);
    assert.equal((await b.store.getChat(id)).lang, 'en');
  }
});

test('a stored language beats the Telegram interface language', async () => {
  const b = makeBot();
  await b.say(CLIENT, '/start en');
  b.tg.clear();
  await b.say(CLIENT, '/start', { language_code: 'uk' });
  assert.match(b.tg.textsTo(CLIENT).join('\n'), /Price: \$25/);
});

test('/start uk switches an English chat back to Ukrainian', async () => {
  const b = makeBot();
  await b.say(CLIENT, '/start en');
  b.tg.clear();
  await b.say(CLIENT, '/start uk', { language_code: 'en' });
  assert.match(b.tg.textsTo(CLIENT).join('\n'), /безкоштовно/);
});

test('/language mid-order resets to idle and switches the language', async () => {
  const b = makeBot();
  await b.say(CLIENT, '/start');
  await b.say(CLIENT, 'Іван');
  assert.equal((await b.store.getChat(CLIENT)).state, 'ask_code');
  await b.say(CLIENT, '/language');
  const c = await b.store.getChat(CLIENT);
  assert.deepEqual([c.state, c.lang], ['idle', 'en']);
  assert.equal(b.tg.textsTo(CLIENT).at(-1), 'Language: English. To place an order, send /start.');
  await b.say(CLIENT, '/language');
  assert.equal((await b.store.getChat(CLIENT)).lang, 'uk');
  assert.equal(b.tg.textsTo(CLIENT).at(-1), 'Мова: українська. Щоб оформити заявку, надішліть /start.');
});

test('English after the promo: still $25, no jar link, the order is taken at once', async () => {
  const b = makeBot({ now: AFTER });
  await enOrder(b);
  const o = await b.store.getOrder(1);
  assert.deepEqual([o.amount_usd, o.amount_uah], [25, 0]);
  assert.ok(!b.tg.textsTo(CLIENT).some((t) => t.includes('monobank')));
  noCyrillic(b);
});

test('English duplicate and too-many refusals are English', async () => {
  const b = makeBot();
  await enOrder(b);
  await enOrder(b, CLIENT + 1, REF_CODE);
  assert.equal(b.tg.textsTo(CLIENT + 1).at(-1), 'There is already order #1 for this computer code. Send /status to check it.');
  const codes = [CODE2, ...await Promise.all([200, 300, 400].map((n) => formatMachineCode(Uint8Array.from({ length: 24 }, (_, i) => (n + i) % 256))))];
  for (const code of codes.slice(0, 2)) await enOrder(b, CLIENT, code);
  await enOrder(b, CLIENT, codes[2]);
  assert.match(b.tg.textsTo(CLIENT).at(-1), /^You already have 3 orders waiting/);
  noCyrillic(b);
  noCyrillic(b, CLIENT + 1);
});

test('English validation errors and status are English', async () => {
  const b = makeBot();
  await b.say(CLIENT, '/start en');
  await b.say(CLIENT, '<b>x</b>');
  assert.match(b.tg.textsTo(CLIENT).at(-1), /^This name will not work/);
  await b.say(CLIENT, 'John');
  await b.say(CLIENT, REF_CODE.replace('3GG28', '3GG29'));
  assert.match(b.tg.textsTo(CLIENT).at(-1), /checksum/);
  await b.say(CLIENT, REF_CODE);
  await b.say(CLIENT, '/status');
  assert.equal(b.tg.textsTo(CLIENT).at(-1), 'Order #1 (John): being checked.');
  await b.say(CLIENT, '/help');
  noCyrillic(b);
});

test('rejection and the license caption use the order language, not the chat language', async () => {
  const b = makeBot();
  await enOrder(b);
  await enOrder(b, CLIENT, CODE2);
  await b.say(CLIENT, '/language');   // the client switched to Ukrainian afterwards
  b.tg.clear();
  await b.click(ADMIN, 'reject:1');
  assert.equal(b.tg.textsTo(CLIENT).at(-1), 'Sorry, order #1 was rejected. If this is a mistake, place the order again: /start');
  await b.click(ADMIN, 'send:2');
  await b.sendRaw(ADMIN, { document: { file_id: 'LIC', file_name: 'license-2.key' } });
  const doc = b.tg.calls.find((c) => c.method === 'sendDocument');
  assert.ok(doc.args[2].includes('Load license file…'), doc.args[2]);
});

test('/stats counts dollars of sent English orders', async () => {
  const b = makeBot();
  await enOrder(b);
  await b.click(ADMIN, 'send:1');
  await b.sendRaw(ADMIN, { document: { file_id: 'LIC', file_name: 'license-1.key' } });
  await b.say(ADMIN, '/stats');
  assert.match(b.tg.textsTo(ADMIN).at(-1), /отримано: 0 грн · \$25/);
});

test('a Ukrainian paid order remembers its receipt for the card', async () => {
  const b = makeBot({ now: AFTER });
  await b.say(CLIENT, '/start');
  await b.say(CLIENT, 'Іван');
  await b.say(CLIENT, REF_CODE);
  await b.sendRaw(CLIENT, { photo: [{ file_id: 'p1', width: 1, height: 1 }] });
  const o = await b.store.getOrder(1);
  assert.ok(o.receipt_msg != null);
  assert.equal(o.lang, 'uk');
  assert.ok(b.tg.textsTo(ADMIN).at(-1).includes('перевірте квитанцію'));
});
