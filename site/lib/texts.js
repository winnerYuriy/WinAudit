// Everything the bot says. Plain words, like the site.

const KYIV_TIME = new Intl.DateTimeFormat('uk-UA', { timeZone: 'Europe/Kyiv', day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' });

export const html = (s) => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;').replace(/'/g, '&#39;');

export const MAX_OPEN = 3;

export const t = {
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
  cancelled: 'Скасовано. Щоб оформити заявку, надішліть /start.',
  noOrders: 'Заявок поки немає. Щоб оформити, надішліть /start.',
  status: (o) => `Заявка №${o.id} (${o.name}): ${({ new: 'перевіряється', sent: 'ліцензію надіслано', rejected: 'відхилена' })[o.status]}.`,
  help: [
    '/start — оформити заявку на Pro',
    '/status — стан заявки',
    '/cancel — почати спочатку',
    '',
    'Сайт програми: https://winaudit.pages.dev/',
  ].join('\n'),
  hint: 'Щоб оформити заявку на WinAudit Pro, надішліть /start. Список команд — /help.',

  rejected: (id) => `На жаль, заявку №${id} відхилено. Якщо це помилка, оформіть заявку ще раз: /start`,
  licenseCaption: [
    'Ваш файл ліцензії WinAudit Pro.',
    'У WinAudit відкрийте «⚙ Налаштування» → «Ліцензія» → «Завантажити файл ліцензії…» і виберіть цей файл.',
    'Збережіть копію файлу: вона знадобиться, якщо переставите Windows.',
  ].join('\n'),

  // Owner only.
  unavailable: 'Недоступно',
  alreadyDone: (id) => `Заявку №${id} уже оброблено.`,
  noSuchOrder: 'Такої заявки немає.',
  awaitLicense: (o) => `Надішліть файл ліцензії для заявки №${o.id} (${o.name}). Скасувати — /cancel.`,
  sentToClient: (id) => `Надіслано клієнту, заявка №${id}.`,
  notDelivered: (id) => `Не вдалося надіслати файл за заявкою №${id}: клієнт, можливо, заблокував бота. Заявка лишається новою, спробуйте пізніше (/orders).`,
  rejectedDone: (id) => `Відхилено №${id}.`,
  pressSendFirst: 'Спершу натисніть «Надіслати ліцензію» під заявкою (/orders — список нових).',
  noNewOrders: 'Нових заявок немає.',
  stats: (d, o) => [
    '<b>Завантаження</b>',
    `сьогодні: ${d.today} · 7 днів: ${d.d7} · 30 днів: ${d.d30} · усього: ${d.total}`,
    '',
    '<b>Заявки</b>',
    `нові: ${o.new} · видані: ${o.sent} · відхилені: ${o.rejected}`,
    `отримано: ${o.paidUah} грн`,
  ].join('\n'),

  orderCard: (o, config) => [
    `<b>Заявка №${o.id}</b> · ${html(o.who)} · ${html(KYIV_TIME.format(new Date(o.created)))}`,
    `Ім'я: ${html(o.name)}`,
    `Код: <code>${html(o.code)}</code>`,
    o.amount_uah > 0 ? `Сума: ${o.amount_uah} грн — перевірте квитанцію` : 'Акція: безкоштовно',
    '',
    `<code>${html(`.\\WinAudit.LicenseTool.exe issue --keys "${config.KEYS_DIR}" --name "${o.name}" --code ${o.code}`)}</code>`,
  ].join('\n'),
};

export const orderButtons = (id) => ({
  inline_keyboard: [[{ text: 'Надіслати ліцензію', callback_data: `send:${id}` }, { text: 'Відхилити', callback_data: `reject:${id}` }]],
});
