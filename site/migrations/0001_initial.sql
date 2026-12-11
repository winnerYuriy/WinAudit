-- WinAudit site database (Cloudflare D1), first migration: the schema as it was before the English bot.
-- Applied by the deploy-site workflow: npx wrangler d1 migrations apply winaudit --remote
CREATE TABLE IF NOT EXISTS downloads (
  day TEXT PRIMARY KEY,          -- Kyiv date YYYY-MM-DD
  n   INTEGER NOT NULL           -- downloads that day; nothing else about visitors is kept
);
CREATE TABLE IF NOT EXISTS orders (
  id         INTEGER PRIMARY KEY AUTOINCREMENT,
  chat_id    INTEGER NOT NULL,
  who        TEXT NOT NULL,      -- @username or Telegram name, for the owner
  name       TEXT NOT NULL,      -- name in the license
  code       TEXT NOT NULL,      -- machine code, canonical form
  amount_uah INTEGER NOT NULL,   -- 0 during the promo
  status     TEXT NOT NULL CHECK (status IN ('new', 'sent', 'rejected')),
  created    TEXT NOT NULL,
  done       TEXT
);
CREATE INDEX IF NOT EXISTS orders_code ON orders (code);
CREATE INDEX IF NOT EXISTS orders_chat ON orders (chat_id);
CREATE TABLE IF NOT EXISTS chats (
  chat_id  INTEGER PRIMARY KEY,
  state    TEXT NOT NULL,
  name     TEXT,
  code     TEXT,
  order_id INTEGER,              -- owner: the order waiting for a license file
  card_msg INTEGER               -- owner: the order card whose buttons to remove
);
CREATE TABLE IF NOT EXISTS seen (
  update_id INTEGER PRIMARY KEY
);
