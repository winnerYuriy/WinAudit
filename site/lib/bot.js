// The order bot: one Telegram update in, replies out. No Cloudflare APIs here, so it runs in tests as is.
import { checkName, checkMachineCode } from './validate.js';
import { priceAt } from './pricing.js';
import { t, orderButtons, MAX_OPEN } from './texts.js';

const who = (from) => (from?.username ? '@' + from.username : [from?.first_name, from?.last_name].filter(Boolean).join(' ') || String(from?.id ?? '?'));

export async function handleUpdate(update, deps) {
  const { store } = deps;
  if (update?.update_id != null && !(await store.markSeen(update.update_id))) return;
  if (update.callback_query) return onCallback(update.callback_query, deps);
  const m = update.message;
  if (!m || m.chat?.type !== 'private') return;
  return onMessage(m, deps);
}

async function onMessage(m, deps) {
  const { store, tg } = deps;
  const chatId = m.chat.id;
  const text = typeof m.text === 'string' ? m.text.trim() : null;
  const command = text && text.startsWith('/') ? text.split(/[\s@]/)[0].toLowerCase() : null;
  const chat = (await store.getChat(chatId)) ?? { state: 'idle' };

  if (command === '/start') {
    await tg.send(chatId, t.welcome(priceAt(deps.now, deps.config)));
    await tg.send(chatId, t.askName);
    return store.setChat(chatId, { state: 'ask_name' });
  }
  if (command === '/cancel') {
    await store.setChat(chatId, { state: 'idle' });
    return tg.send(chatId, t.cancelled);
  }
  if (command === '/status') {
    const o = await store.lastOrder(chatId);
    return tg.send(chatId, o ? t.status(o) : t.noOrders);
  }
  if (command === '/help') return tg.send(chatId, t.help);
  if (command) return tg.send(chatId, t.hint);

  if (chat.state === 'ask_name') {
    if (text == null) return tg.send(chatId, t.needText + '\n' + t.askName);
    const r = checkName(text);
    if (!r.ok) return tg.send(chatId, r.error + '\n' + t.askName);
    await store.setChat(chatId, { state: 'ask_code', name: r.name });
    return tg.send(chatId, t.askCode);
  }
  if (chat.state === 'ask_code') {
    if (text == null) return tg.send(chatId, t.needText + '\n' + t.askCode);
    const r = await checkMachineCode(text);
    if (!r.ok) return tg.send(chatId, r.error + '\n' + t.askCode);
    if (!(await canOrder(chatId, r.code, deps))) return;
    const price = priceAt(deps.now, deps.config);
    if (price.promo) return createOrder(m, chat.name, r.code, 0, null, deps);
    if (!deps.config.JAR_URL) {
      await tg.send(chatId, t.sellerSendsDetails);
      return createOrder(m, chat.name, r.code, price.uah, null, deps);
    }
    await store.setChat(chatId, { state: 'ask_receipt', name: chat.name, code: r.code });
    return tg.send(chatId, t.pay(price, deps.config.JAR_URL));
  }
  if (chat.state === 'ask_receipt') {
    if (!m.photo && !m.document) return tg.send(chatId, t.needReceipt);
    if (!(await canOrder(chatId, chat.code, deps))) return;
    return createOrder(m, chat.name, chat.code, Number(deps.config.PRICE_UAH), m.message_id, deps);
  }
  return tg.send(chatId, t.hint);
}

/** Refuses a duplicate machine code or too many open orders; resets the chat when it refuses. */
async function canOrder(chatId, code, { store, tg }) {
  const existing = await store.openOrderByCode(code);
  if (existing) {
    await store.setChat(chatId, { state: 'idle' });
    await tg.send(chatId, t.duplicate(existing.id));
    return false;
  }
  if ((await store.openOrdersCount(chatId)) >= MAX_OPEN) {
    await store.setChat(chatId, { state: 'idle' });
    await tg.send(chatId, t.tooMany);
    return false;
  }
  return true;
}

async function createOrder(m, name, code, amountUah, receiptMessageId, deps) {
  const { store, tg, config } = deps;
  const chatId = m.chat.id;
  const order = { chat_id: chatId, who: who(m.from), name, code, amount_uah: amountUah, created: deps.now.toISOString() };
  const id = await store.createOrder(order);
  await store.setChat(chatId, { state: 'idle' });
  await tg.send(chatId, t.accepted(id));
  const admin = Number(config.ADMIN_ID);
  if (receiptMessageId != null) await tg.copy(admin, chatId, receiptMessageId);
  await tg.send(admin, t.orderCard({ id, ...order }, config), { parse_mode: 'HTML', reply_markup: orderButtons(id) });
}

async function onCallback(cb, { tg }) {
  return tg.answerCallback(cb.id, 'Недоступно');
}
