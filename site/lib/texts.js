// Everything the bot says. Plain words, like the site.
// client.uk and client.en: what a customer reads, same keys in both. owner: what the owner reads, in Ukrainian.

const KYIV_TIME = new Intl.DateTimeFormat('uk-UA', { timeZone: 'Europe/Kyiv', day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' });

export const html = (s) => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;').replace(/'/g, '&#39;');

export const MAX_OPEN = 3;

/** Conversation language from Telegram's language_code: Ukrainian and Russian interfaces get Ukrainian, others English. */
export function langFromCode(code) {
  const c = String(code ?? '').toLowerCase();
  if (!c) return 'uk';
  return c.startsWith('uk') || c.startsWith('ru') ? 'uk' : 'en';
}

const uk = {
  welcome: (price) => [
    'Вітаю! Тут можна отримати WinAudit Pro: детальний звіт і 45 інструкцій «Як виправити».',
    'Ліцензія безстрокова, з 12 місяцями оновлень, для одного комп\'ютера. Перевіряється без інтернету.',
    price.promo
      ? '🎁 Акція для України: до 31 грудня 2026 Pro безкоштовно.'
      : `Ціна: ${price.uah} грн ($${price.usd}).`,
    '',
    'Знадобиться дві речі: ім\'я для ліцензії і код комп\'ютера.',
  ].join('\n'),
  askName: 'Напишіть ім\'я, яке буде вказано в ліцензії (наприклад, «Іван Петренко» або назва компанії).',
  needText: 'Будь ласка, напишіть це текстом.',
  askCode: 'Тепер код комп\'ютера. У WinAudit відкрийте «⚙ Налаштування» → «Ліцензія» і натисніть «Копіювати» біля коду WA1-…, потім вставте його сюди.',
  errors: {
    'name.empty': () => 'Напишіть ім\'я, яке буде вказано в ліцензії.',
    'name.long': (max) => `Ім'я задовге: до ${max} символів.`,
    'name.chars': () => 'Ім\'я не підходить: можна лише літери, цифри, пробіли та знаки . , \' - ( ), і починатися воно має з літери чи цифри.',
    'code.prefix': () => 'Код комп\'ютера має починатися з WA1-',
    'code.char': (ch) => `Код комп'ютера містить помилку: неприпустимий символ «${ch}»`,
    'code.length': () => 'Код комп\'ютера неповний або задовгий',
    'code.checksum': () => 'Код комп\'ютера введено з помилкою (не збігається контрольна сума)',
  },
  pay: (price, jarUrl) => [
    `До сплати: ${price.uah} грн ($${price.usd}).`,
    `Оплатіть на банку monobank: ${jarUrl}`,
    'Можна з будь-якої картки. Після оплати надішліть сюди квитанцію: скриншот або файл.',
  ].join('\n'),
  needReceipt: 'Надішліть, будь ласка, квитанцію про оплату: скриншот або файл. Щоб почати спочатку — /cancel.',
  sellerSendsDetails: 'Реквізити для оплати надішле продавець у цьому чаті.',
  duplicate: (id) => `На цей код комп'ютера уже є заявка №${id}. Стан можна перевірити командою /status.`,
  tooMany: `У вас уже ${MAX_OPEN} необроблені заявки. Зачекайте, поки їх перевірять, і тоді надішліть нову.`,
  accepted: (id) => `Заявку №${id} прийнято. Файл ліцензії надішлемо сюди ж, зазвичай протягом доби.`,
  acceptedUsd: (id, usd) => `До сплати: $${usd}. Реквізити для оплати надішле продавець у цьому чаті. Заявку №${id} прийнято.`,
  cancelled: 'Скасовано. Щоб оформити заявку, надішліть /start.',
  noOrders: 'Заявок поки немає. Щоб оформити, надішліть /start.',
  status: (o) => `Заявка №${o.id} (${o.name}): ${({ new: 'перевіряється', sent: 'ліцензію надіслано', rejected: 'відхилена' })[o.status]}.`,
  help: [
    '/start — оформити заявку на Pro',
    '/status — стан заявки',
    '/cancel — почати спочатку',
    '/language — English',
    '',
    'Сайт програми: https://winaudit.pages.dev/',
  ].join('\n'),
  hint: 'Щоб оформити заявку на WinAudit Pro, надішліть /start. Список команд — /help.',
  languageSet: 'Мова: українська. Щоб оформити заявку, надішліть /start.',
  sellerMessage: (id) => `Повідомлення від продавця щодо заявки №${id}:`,
  passedOn: 'Передано продавцю.',
  rejected: (id) => `На жаль, заявку №${id} відхилено. Якщо це помилка, оформіть заявку ще раз: /start`,
  licenseCaption: [
    'Ваш файл ліцензії WinAudit Pro.',
    'У WinAudit відкрийте «⚙ Налаштування» → «Ліцензія» → «Завантажити файл ліцензії…» і виберіть цей файл.',
    'Збережіть копію файлу: вона знадобиться, якщо переставите Windows.',
  ].join('\n'),
};

const en = {
  welcome: (price) => [
    'Hi! Here you can get WinAudit Pro: the detailed report and 45 “How to fix” guides.',
    'The license is perpetual, with 12 months of updates, for one computer. It is checked offline.',
    `Price: $${price.usd}.`,
    '',
    'You will need two things: a name for the license and your computer code.',
  ].join('\n'),
  askName: 'Type the name to put in the license (for example, “John Smith” or a company name).',
  needText: 'Please type it as text.',
  askCode: 'Now the computer code. In WinAudit open “⚙ Settings” → “License”, click “Copy” next to the WA1-… code, then paste it here.',
  errors: {
    'name.empty': () => 'Type the name to put in the license.',
    'name.long': (max) => `The name is too long: up to ${max} characters.`,
    'name.chars': () => 'This name will not work: use only letters, digits, spaces and . , \' - ( ), starting with a letter or a digit.',
    'code.prefix': () => 'The computer code must start with WA1-',
    'code.char': (ch) => `The computer code has a mistake: the character “${ch}” is not allowed`,
    'code.length': () => 'The computer code is incomplete or too long',
    'code.checksum': () => 'The computer code has a typo (the checksum does not match)',
  },
  pay: (price, jarUrl) => [
    `To pay: $${price.usd}.`,
    `Payment link: ${jarUrl}`,
    'After paying, send the receipt here: a screenshot or a file.',
  ].join('\n'),
  needReceipt: 'Please send the payment receipt: a screenshot or a file. To start over, send /cancel.',
  sellerSendsDetails: 'The seller will send you payment details in this chat.',
  duplicate: (id) => `There is already order #${id} for this computer code. Send /status to check it.`,
  tooMany: `You already have ${MAX_OPEN} orders waiting. Please wait until they are checked, then send a new one.`,
  accepted: (id) => `Order #${id} is accepted. We will send the license file here, usually within a day.`,
  acceptedUsd: (id, usd) => `To pay: $${usd}. The seller will send you payment details in this chat. Your order #${id} is accepted.`,
  cancelled: 'Cancelled. To place an order, send /start.',
  noOrders: 'No orders yet. To place one, send /start.',
  status: (o) => `Order #${o.id} (${o.name}): ${({ new: 'being checked', sent: 'license sent', rejected: 'rejected' })[o.status]}.`,
  help: [
    '/start — order WinAudit Pro',
    '/status — order status',
    '/cancel — start over',
    '/language — switch to Ukrainian',
    '',
    'Website: https://winaudit.pages.dev/en/',
  ].join('\n'),
  hint: 'To order WinAudit Pro, send /start. All commands: /help.',
  languageSet: 'Language: English. To place an order, send /start.',
  sellerMessage: (id) => `Message from the seller about order #${id}:`,
  passedOn: 'Passed on to the seller.',
  rejected: (id) => `Sorry, order #${id} was rejected. If this is a mistake, place the order again: /start`,
  licenseCaption: [
    'Your WinAudit Pro license file.',
    'In WinAudit open “⚙ Settings” → “License” → “Load license file…” and choose this file.',
    'Keep a copy of the file: you will need it if you reinstall Windows.',
  ].join('\n'),
};

export const client = { uk, en };

const sumLine = (o) => {
  if (o.lang === 'en') return `🇬🇧 англійська · Сума: $${o.amount_usd} — надішліть клієнту реквізити`;
  if (o.amount_uah > 0) return `Сума: ${o.amount_uah} грн — ${o.receipt_msg != null ? 'перевірте квитанцію' : 'надішліть клієнту реквізити'}`;
  return 'Акція: безкоштовно';
};

export const owner = {
  unavailable: 'Недоступно',
  alreadyDone: (id) => `Заявку №${id} уже оброблено.`,
  noSuchOrder: 'Такої заявки немає.',
  awaitLicense: (o) => `Надішліть файл ліцензії для заявки №${o.id} (${o.name}). Скасувати — /cancel.`,
  sentToClient: (id) => `Надіслано клієнту, заявка №${id}.`,
  notDelivered: (id) => `Не вдалося надіслати файл за заявкою №${id}: клієнт, можливо, заблокував бота. Заявка лишається новою, спробуйте пізніше (/orders).`,
  rejectedDone: (id) => `Відхилено №${id}.`,
  pressSendFirst: 'Спершу натисніть «Надіслати ліцензію» під заявкою (/orders — список нових).',
  noNewOrders: 'Нових заявок немає.',
  askMessage: (o) => `Напишіть повідомлення для клієнта за заявкою №${o.id}. Скасувати — /cancel.`,
  messageSent: (id) => `Передано клієнту, заявка №${id}.`,
  messageNotDelivered: (id) => `Не вдалося передати повідомлення за заявкою №${id}: клієнт, можливо, заблокував бота.`,
  clientWrites: (o) => `Заявка №${o.id} (${o.who}) пише:`,
  stats: (d, o) => [
    '<b>Завантаження</b>',
    `сьогодні: ${d.today} · 7 днів: ${d.d7} · 30 днів: ${d.d30} · усього: ${d.total}`,
    '',
    '<b>Заявки</b>',
    `нові: ${o.new} · видані: ${o.sent} · відхилені: ${o.rejected}`,
    `отримано: ${o.paidUah} грн · $${o.paidUsd}`,
  ].join('\n'),

  orderCard: (o, config) => [
    `<b>Заявка №${o.id}</b> · ${html(o.who)} · ${html(KYIV_TIME.format(new Date(o.created)))}`,
    `Ім'я: ${html(o.name)}`,
    `Код: <code>${html(o.code)}</code>`,
    sumLine(o),
    '',
    `<code>${html(`.\\WinAudit.LicenseTool.exe issue --keys "${config.KEYS_DIR}" --name "${o.name}" --code ${o.code}`)}</code>`,
  ].join('\n'),
};

export const orderButtons = (id) => ({
  inline_keyboard: [
    [{ text: 'Надіслати ліцензію', callback_data: `send:${id}` }, { text: 'Відхилити', callback_data: `reject:${id}` }],
    [{ text: 'Написати клієнту', callback_data: `msg:${id}` }],
  ],
});

/** Until the bot picks texts by language: Ukrainian client texts plus the owner's. */
export const t = { ...uk, ...owner };
