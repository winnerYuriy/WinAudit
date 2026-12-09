// All database access for the site and the bot (Cloudflare D1, or the node:sqlite fake in tests).

function dayMinus(day, n) {
  const d = new Date(day + 'T00:00:00Z');
  d.setUTCDate(d.getUTCDate() - n);
  return d.toISOString().slice(0, 10);
}

export function createStore(db) {
  const q = (sql, ...params) => db.prepare(sql).bind(...params);
  const sumFrom = async (from) => (await q('SELECT COALESCE(SUM(n), 0) AS n FROM downloads WHERE day >= ?', from).first('n')) ?? 0;

  return {
    async countDownload(day) {
      await q('INSERT INTO downloads (day, n) VALUES (?, 1) ON CONFLICT(day) DO UPDATE SET n = n + 1', day).run();
    },

    async downloadStats(today) {
      return {
        today: (await q('SELECT n FROM downloads WHERE day = ?', today).first('n')) ?? 0,
        d7: await sumFrom(dayMinus(today, 6)),
        d30: await sumFrom(dayMinus(today, 29)),
        total: await sumFrom(''),
      };
    },

    async markSeen(updateId) {
      const r = await q('INSERT OR IGNORE INTO seen (update_id) VALUES (?)', updateId).run();
      return r.meta.changes > 0;
    },

    async getChat(chatId) {
      return q('SELECT state, name, code, order_id, card_msg, lang FROM chats WHERE chat_id = ?', chatId).first();
    },

    async setChat(chatId, { state, name = null, code = null, order_id = null, card_msg = null }) {
      await q('INSERT INTO chats (chat_id, state, name, code, order_id, card_msg) VALUES (?, ?, ?, ?, ?, ?) '
        + 'ON CONFLICT(chat_id) DO UPDATE SET state = excluded.state, name = excluded.name, code = excluded.code, order_id = excluded.order_id, card_msg = excluded.card_msg',
      chatId, state, name, code, order_id, card_msg).run();
    },

    /** The chat's language; kept apart from setChat, which resets everything else. */
    async setLang(chatId, lang) {
      await q("INSERT INTO chats (chat_id, state, lang) VALUES (?, 'idle', ?) ON CONFLICT(chat_id) DO UPDATE SET lang = excluded.lang", chatId, lang).run();
    },

    async openOrderByCode(code) {
      return q("SELECT * FROM orders WHERE code = ? AND status IN ('new', 'sent') ORDER BY id LIMIT 1", code).first();
    },

    async openOrdersCount(chatId) {
      return (await q("SELECT COUNT(*) AS n FROM orders WHERE chat_id = ? AND status = 'new'", chatId).first('n')) ?? 0;
    },

    async createOrder({ chat_id, who, name, code, amount_uah, amount_usd = 0, lang = 'uk', receipt_msg = null, created }) {
      const r = await q("INSERT INTO orders (chat_id, who, name, code, amount_uah, amount_usd, lang, receipt_msg, status, created) VALUES (?, ?, ?, ?, ?, ?, ?, ?, 'new', ?)",
        chat_id, who, name, code, amount_uah, amount_usd, lang, receipt_msg, created).run();
      return r.meta.last_row_id;
    },

    async getOrder(id) {
      return q('SELECT * FROM orders WHERE id = ?', id).first();
    },

    async setOrderStatus(id, status, done) {
      await q('UPDATE orders SET status = ?, done = ? WHERE id = ?', status, done, id).run();
    },

    async newOrders(limit) {
      return (await q("SELECT * FROM orders WHERE status = 'new' ORDER BY id LIMIT ?", limit).all()).results;
    },

    async orderStats() {
      const rows = (await q('SELECT status, COUNT(*) AS n FROM orders GROUP BY status').all()).results;
      const by = Object.fromEntries(rows.map((r) => [r.status, r.n]));
      const paid = await q("SELECT COALESCE(SUM(amount_uah), 0) AS uah, COALESCE(SUM(amount_usd), 0) AS usd FROM orders WHERE status = 'sent'").first();
      return { new: by.new ?? 0, sent: by.sent ?? 0, rejected: by.rejected ?? 0, paidUah: paid?.uah ?? 0, paidUsd: paid?.usd ?? 0 };
    },

    async lastNewOrder(chatId) {
      return q("SELECT * FROM orders WHERE chat_id = ? AND status = 'new' ORDER BY id DESC LIMIT 1", chatId).first();
    },

    async lastOrder(chatId) {
      return q('SELECT * FROM orders WHERE chat_id = ? ORDER BY id DESC LIMIT 1', chatId).first();
    },
  };
}
