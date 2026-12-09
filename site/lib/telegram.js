// Thin Telegram Bot API client. The token only ever travels in the request URL to Telegram.
export function createTelegram(apiBase, token, fetchFn = fetch) {
  async function call(method, payload) {
    const res = await fetchFn(`${apiBase}/bot${token}/${method}`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload),
    });
    const data = await res.json().catch(() => ({ ok: false }));
    if (!data.ok) console.error(`telegram ${method} failed:`, res.status, data.description ?? '');
    return data;
  }
  return {
    send: (chatId, text, extra = {}) => call('sendMessage', { chat_id: chatId, text, link_preview_options: { is_disabled: true }, ...extra }),
    copy: (toChatId, fromChatId, messageId) => call('copyMessage', { chat_id: toChatId, from_chat_id: fromChatId, message_id: messageId }),
    sendDocument: (chatId, fileId, caption) => call('sendDocument', { chat_id: chatId, document: fileId, caption }),
    answerCallback: (id, text) => call('answerCallbackQuery', text ? { callback_query_id: id, text } : { callback_query_id: id }),
    editButtons: (chatId, messageId, markup) => call('editMessageReplyMarkup', { chat_id: chatId, message_id: messageId, reply_markup: markup ?? { inline_keyboard: [] } }),
  };
}
