// Records every Telegram call the bot makes, in the shape of lib/telegram.js.
export function makeTg({ fail = [] } = {}) {
  const calls = [];
  const rec = (method) => async (...args) => {
    calls.push({ method, args });
    return fail.includes(method) ? { ok: false, description: 'Forbidden: bot was blocked by the user' } : { ok: true, result: { message_id: calls.length } };
  };
  return {
    calls, fail,
    send: rec('send'), copy: rec('copy'), sendDocument: rec('sendDocument'), answerCallback: rec('answerCallback'), editButtons: rec('editButtons'),
    to: (chatId) => calls.filter((c) => c.args[0] === chatId),
    textsTo: (chatId) => calls.filter((c) => c.method === 'send' && c.args[0] === chatId).map((c) => c.args[1]),
    clear: () => { calls.length = 0; },
  };
}
