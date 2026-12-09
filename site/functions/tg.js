import { handleWebhook } from '../lib/webhook.js';

export const onRequestPost = (context) => handleWebhook({ request: context.request, env: context.env });
