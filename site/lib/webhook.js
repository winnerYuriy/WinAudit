import { handleUpdate } from './bot.js';
import { createStore } from './store.js';
import { createTelegram } from './telegram.js';

function sameSecret(given, expected) {
  if (!expected || typeof given !== 'string' || given.length !== expected.length) return false;
  let diff = 0;
  for (let i = 0; i < expected.length; i++) diff |= given.charCodeAt(i) ^ expected.charCodeAt(i);
  return diff === 0;
}

/**
 * Telegram webhook: only Telegram knows the secret it sends in X-Telegram-Bot-Api-Secret-Token.
 * Always 200 once the secret matches, so a failing update is not redelivered forever.
 */
export async function handleWebhook({ request, env, now = new Date(), fetchFn = fetch, handle = handleUpdate }) {
  if (!sameSecret(request.headers.get('X-Telegram-Bot-Api-Secret-Token'), env.WEBHOOK_SECRET)) {
    return new Response('forbidden', { status: 403 });
  }
  let update;
  try { update = await request.json(); } catch { return new Response('ok'); }
  try {
    const tg = createTelegram(env.TG_API || 'https://api.telegram.org', env.BOT_TOKEN, fetchFn);
    await handle(update, { store: createStore(env.DB), tg, now, config: env });
  } catch (e) {
    console.error('bot update failed:', e?.message ?? e);
  }
  return new Response('ok');
}
