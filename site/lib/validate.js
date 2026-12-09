// The same rules as LicenseTool (name) and WinAudit.Core MachineCode/Base32 (code),
// so a request the bot accepts is one the license tool will accept too.

const NAME = /^[\p{L}\p{N}][\p{L}\p{N} .,'’ʼ()\-]*$/u;
const NAME_MAX = 60;

export function checkName(text) {
  const name = String(text ?? '').trim();
  if (!name) return { ok: false, error: "Напишіть ім'я, яке буде вказано в ліцензії." };
  if (name.length > NAME_MAX) return { ok: false, error: `Ім'я задовге: до ${NAME_MAX} символів.` };
  if (!NAME.test(name)) {
    return { ok: false, error: "Ім'я не підходить: можна лише літери, цифри, пробіли та знаки . , ' - ( ), і починатися воно має з літери чи цифри." };
  }
  return { ok: true, name };
}

const PREFIX = 'WA1';
const ALPHABET = '0123456789ABCDEFGHJKMNPQRSTVWXYZ';
const HASH_BYTES = 24;
const CHECK_BYTES = 2;

function base32Encode(bytes) {
  let out = '', buffer = 0, bits = 0;
  for (const b of bytes) {
    buffer = (buffer << 8) | b;
    bits += 8;
    while (bits >= 5) { out += ALPHABET[(buffer >> (bits - 5)) & 31]; bits -= 5; }
    buffer &= 0xff;
  }
  if (bits > 0) out += ALPHABET[(buffer << (5 - bits)) & 31];
  return out;
}

function base32Decode(text) {
  const out = [];
  let buffer = 0, bits = 0;
  for (const raw of text) {
    if (raw === '-' || /\s/.test(raw)) continue;
    let c = raw.toUpperCase();
    if (c === 'O') c = '0';
    else if (c === 'I' || c === 'L') c = '1';
    const v = ALPHABET.indexOf(c);
    if (v < 0) throw new Error('Неприпустимий символ «' + raw + '»');
    buffer = ((buffer << 5) | v) & 0xffff;
    bits += 5;
    if (bits >= 8) { out.push((buffer >> (bits - 8)) & 0xff); bits -= 8; }
  }
  return Uint8Array.from(out);
}

async function checksum(payload) {
  const digest = await crypto.subtle.digest('SHA-256', payload.slice(0, HASH_BYTES));
  return new Uint8Array(digest).slice(0, CHECK_BYTES);
}

export async function formatMachineCode(bytes24) {
  const payload = new Uint8Array(HASH_BYTES + CHECK_BYTES);
  payload.set(bytes24.slice(0, HASH_BYTES));
  payload.set(await checksum(payload), HASH_BYTES);
  const groups = base32Encode(payload).match(/.{1,5}/g);
  return PREFIX + '-' + groups.join('-');
}

export async function checkMachineCode(text) {
  const t = String(text ?? '').trim().replace(/[-\s]/g, '');
  if (t.slice(0, PREFIX.length).toUpperCase() !== PREFIX) {
    return { ok: false, error: "Код комп'ютера має починатися з " + PREFIX + '-' };
  }
  let payload;
  try { payload = base32Decode(t.slice(PREFIX.length)); }
  catch (e) { return { ok: false, error: "Код комп'ютера містить помилку: " + e.message }; }
  if (payload.length !== HASH_BYTES + CHECK_BYTES) return { ok: false, error: "Код комп'ютера неповний або задовгий" };
  const check = await checksum(payload);
  if (payload[HASH_BYTES] !== check[0] || payload[HASH_BYTES + 1] !== check[1]) {
    return { ok: false, error: "Код комп'ютера введено з помилкою (не збігається контрольна сума)" };
  }
  return { ok: true, code: await formatMachineCode(payload) };
}
