import { test } from 'node:test';
import assert from 'node:assert/strict';
import { client, owner, langFromCode, orderButtons } from '../lib/texts.js';

const CYRILLIC = /[\u0400-\u04FF]/;
const sample = { price: { promo: false, uah: 0, usd: 25 }, order: { id: 7, name: 'John', status: 'new', lang: 'en' } };

// Every text of a set, functions called with sample arguments.
function render(set) {
  const out = {};
  const call = (fn) => fn(sample.price.promo === false && fn.length === 2 ? sample.price : sample.order.id, 'https://example.com', 60);
  for (const [k, v] of Object.entries(set)) {
    if (k === 'errors') for (const [ek, ev] of Object.entries(v)) out['errors.' + ek] = ev('U');
    else if (k === 'welcome' || k === 'pay') out[k] = v(sample.price, 'https://example.com');
    else if (k === 'status') for (const st of ['new', 'sent', 'rejected']) out['status.' + st] = v({ ...sample.order, status: st });
    else if (typeof v === 'function') out[k] = call(v);
    else out[k] = v;
  }
  return out;
}

test('client.uk and client.en have the same keys, errors included', () => {
  assert.deepEqual(Object.keys(client.en).sort(), Object.keys(client.uk).sort());
  assert.deepEqual(Object.keys(client.en.errors).sort(), Object.keys(client.uk.errors).sort());
  assert.deepEqual(Object.keys(client.uk.errors).sort(), ['code.char', 'code.checksum', 'code.length', 'code.prefix', 'name.chars', 'name.empty', 'name.long']);
});

test('no Cyrillic in any English client text', () => {
  for (const [k, v] of Object.entries(render(client.en))) assert.doesNotMatch(String(v), CYRILLIC, `${k}: ${v}`);
});

test('the English welcome always shows $25 and no promo', () => {
  const w = client.en.welcome({ promo: false, uah: 0, usd: 25 });
  assert.match(w, /Price: \$25\./);
  assert.doesNotMatch(w, /free/i);
  assert.match(w, /Ukrainian: \/language/);
});

test('English texts name the buttons of the English app', () => {
  assert.ok(client.en.askCode.includes('⚙ Settings') && client.en.askCode.includes('License') && client.en.askCode.includes('Copy'), client.en.askCode);
  assert.ok(client.en.licenseCaption.includes('Load license file…'), client.en.licenseCaption);
  assert.ok(client.en.help.includes('https://winaudit.pages.dev/en/') && client.en.help.includes('/language'));
  assert.ok(client.uk.help.includes('/language'));
});

test('seller and relay texts', () => {
  assert.equal(client.en.sellerMessage(1), 'Message from the seller about order #1:');
  assert.equal(client.uk.sellerMessage(1), 'Повідомлення від продавця щодо заявки №1:');
  assert.equal(client.en.passedOn, 'Passed on to the seller.');
  assert.equal(client.uk.passedOn, 'Передано продавцю.');
  assert.equal(client.en.acceptedUsd(3, 25), 'To pay: $25. The seller will send you payment details in this chat. Your order #3 is accepted.');
  assert.equal(owner.messageSent(4), 'Передано клієнту, заявка №4.');
  assert.match(owner.clientWrites({ id: 5, who: '@ivan' }), /^Заявка №5 \(@ivan\) пише:$/);
});

test('langFromCode: uk and ru variants are Ukrainian, others English, missing is Ukrainian', () => {
  for (const c of ['uk', 'uk-UA', 'ru', 'ru-RU', 'UK']) assert.equal(langFromCode(c), 'uk', c);
  for (const c of ['en', 'en-GB', 'pl', 'de']) assert.equal(langFromCode(c), 'en', c);
  for (const c of [undefined, null, '']) assert.equal(langFromCode(c), 'uk', String(c));
});

test('orderCard sum lines: English, Ukrainian with a receipt, Ukrainian without one, promo', () => {
  const cfg = { KEYS_DIR: 'D:\\k' };
  const base = { id: 1, who: '@a', name: 'A', code: 'WA1-X', created: '2026-12-09T10:00:00Z', amount_uah: 0, amount_usd: 0, receipt_msg: null, lang: 'uk' };
  assert.ok(owner.orderCard({ ...base, lang: 'en', amount_usd: 25 }, cfg).includes('🇬🇧 англійська · Сума: $25 — надішліть клієнту реквізити'));
  assert.ok(owner.orderCard({ ...base, amount_uah: 1050, receipt_msg: 9 }, cfg).includes('Сума: 1050 грн — перевірте квитанцію'));
  assert.ok(owner.orderCard({ ...base, amount_uah: 1050 }, cfg).includes('Сума: 1050 грн — надішліть клієнту реквізити'));
  assert.ok(owner.orderCard(base, cfg).includes('Акція: безкоштовно'));
});

test('order buttons: send and reject, then write to the client', () => {
  assert.deepEqual(orderButtons(3).inline_keyboard.flat().map((k) => k.callback_data), ['send:3', 'reject:3', 'msg:3']);
  assert.equal(orderButtons(3).inline_keyboard[1][0].text, 'Написати клієнту');
});

test('owner stats show hryvnias and dollars', () => {
  const s = owner.stats({ today: 0, d7: 0, d30: 0, total: 0 }, { new: 0, sent: 2, rejected: 0, paidUah: 1050, paidUsd: 25 });
  assert.ok(s.includes('отримано: 1050 грн · $25'), s);
});
