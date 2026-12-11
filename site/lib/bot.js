// The order bot: one Telegram update in, replies out. No Cloudflare APIs here, so it runs in tests as is.
import { checkName, checkMachineCode } from './validate.js';
import { priceAt, kyivDay } from './pricing.js';
import { client, owner, orderButtons, langFromCode, MAX_OPEN } from './texts.js';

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

  if (isOwner(m.from, deps.config) && (await onOwnerMessage(m, chat, command, deps))) return;

  let lang = chat.lang ?? langFromCode(m.from?.language_code);
  if (command === '/start') {
    const payload = (text.split(/\s+/)[1] ?? '').toLowerCase();
    if (payload === 'en' || payload === 'uk') {
      lang = payload;
      await store.setLang(chatId, lang);
    }
  }
  if (command === '/language') {
    lang = lang === 'en' ? 'uk' : 'en';
    await store.setLang(chatId, lang);
    await store.setChat(chatId, { state: 'idle' });
    return tg.send(chatId, client[lang].languageSet);
  }
  const t = client[lang];

  if (command === '/start') {
    await tg.send(chatId, t.welcome(priceAt(deps.now, deps.config, lang)));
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
    if (!r.ok) return tg.send(chatId, t.errors[r.error.key](r.error.arg) + '\n' + t.askName);
    await store.setChat(chatId, { state: 'ask_code', name: r.name });
    return tg.send(chatId, t.askCode);
  }
  if (chat.state === 'ask_code') {
    if (text == null) return tg.send(chatId, t.needText + '\n' + t.askCode);
    const r = await checkMachineCode(text);
    if (!r.ok) return tg.send(chatId, t.errors[r.error.key](r.error.arg) + '\n' + t.askCode);
    if (!(await canOrder(chatId, r.code, t, deps))) return;
    const price = priceAt(deps.now, deps.config, lang);
    if (lang === 'en') return createOrder(m, chat.name, r.code, { amount_usd: price.usd, lang }, deps);
    if (price.promo) return createOrder(m, chat.name, r.code, {}, deps);
    if (!deps.config.JAR_URL) {
      await tg.send(chatId, t.sellerSendsDetails);
      return createOrder(m, chat.name, r.code, { amount_uah: price.uah }, deps);
    }
    await store.setChat(chatId, { state: 'ask_receipt', name: chat.name, code: r.code });
    return tg.send(chatId, t.pay(price, deps.config.JAR_URL));
  }
  if (chat.state === 'ask_receipt') {
    if (!m.photo && !m.document) return tg.send(chatId, t.needReceipt);
    if (!(await canOrder(chatId, chat.code, t, deps))) return;
    return createOrder(m, chat.name, chat.code, { amount_uah: Number(deps.config.PRICE_UAH), receipt_msg: m.message_id }, deps);
  }
  return relayToOwner(m, t, deps);
}

/** A client's message while they have a new order goes to the owner; otherwise they get the hint. */
async function relayToOwner(m, t, { store, tg, config }) {
  const chatId = m.chat.id;
  const order = await store.lastNewOrder(chatId);
  if (!order) return tg.send(chatId, t.hint);
  const admin = Number(config.ADMIN_ID);
  await tg.send(admin, owner.clientWrites(order), { reply_markup: writeButton(order.id) });
  await tg.copy(admin, chatId, m.message_id);
  return tg.send(chatId, client[order.lang].passedOn);
}

const writeButton = (id) => ({ inline_keyboard: [[orderButtons(id).inline_keyboard[1][0]]] });

/** Refuses a duplicate machine code or too many open orders; resets the chat when it refuses. */
async function canOrder(chatId, code, t, { store, tg }) {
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

/** amount: { amount_uah?, amount_usd?, lang?, receipt_msg? } — whatever differs from a free Ukrainian order. */
async function createOrder(m, name, code, amount, deps) {
  const { store, tg, config } = deps;
  const chatId = m.chat.id;
  const order = { chat_id: chatId, who: who(m.from), name, code, amount_uah: 0, amount_usd: 0, lang: 'uk', receipt_msg: null, ...amount, created: deps.now.toISOString() };
  const id = await store.createOrder(order);
  await store.setChat(chatId, { state: 'idle' });
  const t = client[order.lang];
  await tg.send(chatId, order.lang === 'en' ? t.acceptedUsd(id, order.amount_usd) : t.accepted(id));
  const admin = Number(config.ADMIN_ID);
  if (order.receipt_msg != null) await tg.copy(admin, chatId, order.receipt_msg);
  await tg.send(admin, owner.orderCard({ id, ...order }, config), { parse_mode: 'HTML', reply_markup: orderButtons(id) });
}

const isOwner = (from, config) => from?.id != null && String(from.id) === String(config.ADMIN_ID);

/** Owner commands and the license file; returns false to let the message go on as a customer message. */
async function onOwnerMessage(m, chat, command, deps) {
  const { store, tg, config } = deps;
  const admin = m.chat.id;
  if (command === '/stats') {
    const stats = owner.stats(await store.downloadStats(kyivDay(deps.now)), await store.orderStats());
    await tg.send(admin, stats, { parse_mode: 'HTML' });
    return true;
  }
  if (command === '/orders') {
    const orders = await store.newOrders(20);
    if (!orders.length) await tg.send(admin, owner.noNewOrders);
    for (const o of orders) await tg.send(admin, owner.orderCard(o, config), { parse_mode: 'HTML', reply_markup: orderButtons(o.id) });
    return true;
  }
  if (chat.state === 'await_message' && !command) {
    await store.setChat(admin, { state: 'idle' });
    const order = await store.getOrder(chat.order_id);
    if (!order || order.status !== 'new') {
      await tg.send(admin, owner.alreadyDone(chat.order_id));
      return true;
    }
    const header = await tg.send(order.chat_id, client[order.lang].sellerMessage(order.id));
    const copied = header?.ok ? await tg.copy(order.chat_id, admin, m.message_id) : header;
    await tg.send(admin, copied?.ok ? owner.messageSent(order.id) : owner.messageNotDelivered(order.id));
    return true;
  }
  if (!m.document || chat.state === 'ask_receipt') return false;
  if (chat.state !== 'await_license') {
    await tg.send(admin, owner.pressSendFirst);
    return true;
  }
  const order = await store.getOrder(chat.order_id);
  await store.setChat(admin, { state: 'idle' });
  if (!order || order.status !== 'new') {
    await tg.send(admin, owner.alreadyDone(chat.order_id));
    return true;
  }
  const delivered = await tg.sendDocument(order.chat_id, m.document.file_id, client[order.lang].licenseCaption);
  if (!delivered?.ok) {
    await tg.send(admin, owner.notDelivered(order.id));
    return true;
  }
  await store.setOrderStatus(order.id, 'sent', deps.now.toISOString());
  if (chat.card_msg != null) await tg.editButtons(admin, chat.card_msg, null);
  await tg.send(admin, owner.sentToClient(order.id));
  return true;
}

async function onCallback(cb, deps) {
  const { store, tg, config } = deps;
  if (!isOwner(cb.from, config)) return tg.answerCallback(cb.id, owner.unavailable);
  const match = /^(send|reject|msg):(\d+)$/.exec(cb.data ?? '');
  if (!match) return tg.answerCallback(cb.id);
  const [, action, idText] = match;
  const id = Number(idText);
  const admin = cb.from.id;
  const cardMsg = cb.message?.message_id ?? null;
  const order = await store.getOrder(id);
  if (!order) return tg.answerCallback(cb.id, owner.noSuchOrder);
  if (order.status !== 'new') {
    if (cardMsg != null) await tg.editButtons(admin, cardMsg, null);
    return tg.answerCallback(cb.id, owner.alreadyDone(id));
  }
  if (action === 'msg') {
    await store.setChat(admin, { state: 'await_message', order_id: id });
    await tg.answerCallback(cb.id);
    return tg.send(admin, owner.askMessage(order));
  }
  if (action === 'send') {
    await store.setChat(admin, { state: 'await_license', order_id: id, card_msg: cardMsg });
    await tg.answerCallback(cb.id);
    return tg.send(admin, owner.awaitLicense(order));
  }
  await store.setOrderStatus(id, 'rejected', deps.now.toISOString());
  await tg.send(order.chat_id, client[order.lang].rejected(id));
  if (cardMsg != null) await tg.editButtons(admin, cardMsg, null);
  await tg.answerCallback(cb.id);
  return tg.send(admin, owner.rejectedDone(id));
}
