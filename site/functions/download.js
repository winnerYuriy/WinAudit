import { handleDownload } from '../lib/download.js';

export const onRequestGet = (context) => handleDownload({ request: context.request, env: context.env, waitUntil: context.waitUntil });
