import { createStore } from './store.js';
import { kyivDay } from './pricing.js';

const FILE = '/files/WinAudit.zip';

/** Serves the program archive and counts the download; a database failure never blocks the file. */
export async function handleDownload({ request, env, waitUntil, now = new Date() }) {
  const count = (async () => createStore(env.DB).countDownload(kyivDay(now)))()
    .catch((e) => console.error('download counter failed:', e.message));
  waitUntil(count);
  const asset = await env.ASSETS.fetch(new Request(new URL(FILE, request.url)));
  const res = new Response(asset.body, asset);
  if (res.ok) res.headers.set('Content-Disposition', 'attachment; filename="WinAudit.zip"');
  res.headers.set('Cache-Control', 'no-store');
  return res;
}
