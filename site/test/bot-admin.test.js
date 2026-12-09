import { test } from 'node:test';
import assert from 'node:assert/strict';
import { makeBot, ADMIN, CLIENT } from './bot-helpers.js';
import { REF_CODE } from './fixtures.js';
import { formatMachineCode } from '../lib/validate.js';

const CODE2 = await formatMachineCode(Uint8Array.from({ length: 24 }, (_, i) => 100 + i));

async function order(b, chatId, code) {
  await b.say(chatId, '/start');
  await b.say(chatId, 'Іван');
  await b.say(chatId, code);
}

const licenseDoc = (fileId = 'LIC1') => ({ document: { file_id: fileId, file_name: 'license-1.key' } });

test('send → document: the file goes to the client by file_id and the order becomes sent', async () => {
  const b = makeBot();
  await order(b, CLIENT, REF_CODE);
  await b.click(ADMIN, 'send:1');
  assert.equal((await b.store.getChat(ADMIN)).state, 'await_license');
  assert.match(b.tg.textsTo(ADMIN).at(-1), /№1/);
  await b.sendRaw(ADMIN, licenseDoc('LIC1'));
  const doc = b.tg.calls.find((c) => c.method === 'sendDocument');
  assert.deepEqual(doc.args.slice(0, 2), [CLIENT, 'LIC1']);
  assert.match(doc.args[2], /Завантажити файл ліцензії/);
  assert.equal((await b.store.getOrder(1)).status, 'sent');
  assert.match(b.tg.textsTo(ADMIN).at(-1), /Надіслано/);
  assert.equal((await b.store.getChat(ADMIN)).state, 'idle');
});

test('the last pressed order gets the file; the earlier one stays new', async () => {
  const b = makeBot();
  await order(b, CLIENT, REF_CODE);
  await order(b, CLIENT + 1, CODE2);
  await b.click(ADMIN, 'send:1');
  await b.click(ADMIN, 'send:2');
  await b.sendRaw(ADMIN, licenseDoc('LIC2'));
  const doc = b.tg.calls.find((c) => c.method === 'sendDocument');
  assert.equal(doc.args[0], CLIENT + 1);
  assert.equal((await b.store.getOrder(1)).status, 'new');
  assert.equal((await b.store.getOrder(2)).status, 'sent');
});

test('reject tells the client, marks the order and removes the buttons', async () => {
  const b = makeBot();
  await order(b, CLIENT, REF_CODE);
  await b.click(ADMIN, 'reject:1', 77);
  assert.equal((await b.store.getOrder(1)).status, 'rejected');
  assert.match(b.tg.textsTo(CLIENT).at(-1), /\/start/);
  assert.ok(b.tg.calls.some((c) => c.method === 'editButtons' && c.args[0] === ADMIN && c.args[1] === 77 && c.args[2] == null));
  assert.match(b.tg.textsTo(ADMIN).at(-1), /Відхилено №1/);
});

test('sending the license also removes the buttons of the card that was pressed', async () => {
  const b = makeBot();
  await order(b, CLIENT, REF_CODE);
  await b.click(ADMIN, 'send:1', 88);
  await b.sendRaw(ADMIN, licenseDoc());
  assert.ok(b.tg.calls.some((c) => c.method === 'editButtons' && c.args[1] === 88));
});

test('a second press on a processed order says it is already done', async () => {
  const b = makeBot();
  await order(b, CLIENT, REF_CODE);
  await b.click(ADMIN, 'send:1');
  await b.sendRaw(ADMIN, licenseDoc());
  b.tg.clear();
  await b.click(ADMIN, 'send:1');
  assert.ok(b.tg.calls.some((c) => /уже оброблено/.test(c.args[1] ?? '')));
  assert.equal((await b.store.getChat(ADMIN)).state, 'idle');
  await b.click(ADMIN, 'reject:1');
  assert.equal((await b.store.getOrder(1)).status, 'sent');
});

test('someone else pressing an owner button only gets "Недоступно"', async () => {
  const b = makeBot();
  await order(b, CLIENT, REF_CODE);
  b.tg.clear();
  await b.click(CLIENT, 'send:1');
  await b.click(CLIENT, 'reject:1');
  assert.deepEqual(b.tg.calls.map((c) => [c.method, c.args[1]]), [['answerCallback', 'Недоступно'], ['answerCallback', 'Недоступно']]);
  assert.equal((await b.store.getOrder(1)).status, 'new');
  assert.equal((await b.store.getChat(CLIENT)).state, 'idle');
});

test('/stats and /orders from someone else show nothing private', async () => {
  const b = makeBot();
  await order(b, CLIENT, REF_CODE);
  b.tg.clear();
  await b.say(CLIENT + 5, '/stats');
  await b.say(CLIENT + 5, '/orders');
  const said = b.tg.textsTo(CLIENT + 5).join('\n');
  assert.doesNotMatch(said, /Завантаження|Заявка №1|Іван/);
  assert.equal(b.tg.to(CLIENT + 5).filter((c) => c.args[2]?.reply_markup).length, 0);
});

test('/stats for the owner shows downloads and orders', async () => {
  const b = makeBot();
  await b.store.countDownload('2026-12-09');
  await b.store.countDownload('2026-12-09');
  await order(b, CLIENT, REF_CODE);
  await b.say(ADMIN, '/stats');
  const s = b.tg.textsTo(ADMIN).at(-1);
  assert.match(s, /сьогодні: 2/);
  assert.match(s, /усього: 2/);
  assert.match(s, /нові: 1/);
});

test('/orders lists new orders with buttons, or says there are none', async () => {
  const b = makeBot();
  await b.say(ADMIN, '/orders');
  assert.match(b.tg.textsTo(ADMIN).at(-1), /немає/);
  await order(b, CLIENT, REF_CODE);
  b.tg.clear();
  await b.say(ADMIN, '/orders');
  const cards = b.tg.to(ADMIN).filter((c) => c.args[2]?.reply_markup);
  assert.equal(cards.length, 1);
  assert.match(cards[0].args[1], /Заявка №1/);
});

test('a document from the owner without a pressed order gets a hint, and /cancel drops a pending send', async () => {
  const b = makeBot();
  await b.sendRaw(ADMIN, licenseDoc());
  assert.match(b.tg.textsTo(ADMIN).at(-1), /Надіслати ліцензію/);
  await order(b, CLIENT, REF_CODE);
  await b.click(ADMIN, 'send:1');
  await b.say(ADMIN, '/cancel');
  assert.equal((await b.store.getChat(ADMIN)).state, 'idle');
  assert.equal(b.tg.calls.filter((c) => c.method === 'sendDocument').length, 0);
});

test('the owner can still run the customer flow to try the bot', async () => {
  const b = makeBot();
  await order(b, ADMIN, REF_CODE);
  assert.equal((await b.store.getOrder(1)).chat_id, ADMIN);
});

test('when Telegram cannot deliver the license, the order stays new and the owner is told', async () => {
  const b = makeBot({ fail: ['sendDocument'] });
  await order(b, CLIENT, REF_CODE);
  await b.click(ADMIN, 'send:1');
  await b.sendRaw(ADMIN, licenseDoc());
  assert.equal((await b.store.getOrder(1)).status, 'new');
  assert.match(b.tg.textsTo(ADMIN).at(-1), /Не вдалося надіслати/);
  assert.doesNotMatch(b.tg.textsTo(ADMIN).at(-1), /Надіслано клієнту/);
});
