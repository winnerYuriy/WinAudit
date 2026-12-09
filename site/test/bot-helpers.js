import { makeD1 } from './d1-fake.js';
import { makeTg } from './tg-fake.js';
import { createStore } from '../lib/store.js';
import { handleUpdate } from '../lib/bot.js';

export const ADMIN = 7802956500;
export const CLIENT = 1001;
export const PROMO = new Date('2026-12-09T10:00:00Z');
export const AFTER = new Date('2027-01-02T10:00:00Z');
export const config = {
  ADMIN_ID: String(ADMIN), KEYS_DIR: 'D:\\.my\\WinAudit-keys', JAR_URL: 'https://send.monobank.ua/jar/TEST',
  PROMO_UNTIL: '2026-12-31T22:00:00Z', PRICE_UAH: '1050', PRICE_USD: '25',
};

export function makeBot({ now = PROMO, cfg = config, fail = [] } = {}) {
  const db = makeD1();
  const store = createStore(db);
  const tg = makeTg({ fail });
  let updateId = 1;
  const deps = { store, tg, now, config: cfg };
  const user = (id, opts = {}) => ({ id, is_bot: false, first_name: 'Іван', username: id === ADMIN ? 'owner' : 'ivan', ...opts });
  const message = (from, extra, opts) => ({ update_id: updateId++, message: { message_id: updateId, from: user(from, opts), chat: { id: from, type: 'private' }, date: 0, ...extra } });
  return {
    store, tg, deps,
    say: (from, text, opts) => handleUpdate(message(from, { text }, opts), deps),
    sendRaw: (from, extra, opts) => handleUpdate(message(from, extra, opts), deps),
    update: (u) => handleUpdate(u, deps),
    click: (from, data, messageId = 50) => handleUpdate({ update_id: updateId++, callback_query: { id: 'cb' + updateId, from: user(from), data, message: { message_id: messageId, chat: { id: from, type: 'private' } } } }, deps),
    setNow: (d) => { deps.now = d; },
  };
}
