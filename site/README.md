# Сайт WinAudit і бот заявок

Тут три частини, і всі вони працюють у проєкті Cloudflare Pages `winaudit`:

- **сайт** `https://winaudit.pages.dev/` — рекламна сторінка;
- **лічильник завантажень** `/download` — віддає `WinAudit.zip` і рахує, скільки разів його скачали;
- **Telegram-бот @WinAuditProBot** (`/tg`) — приймає заявки на Pro.

Усе безкоштовно, у межах безкоштовних лімітів Cloudflare.

```
site/
  public/        сторінка: index.html, favicon.svg, og.png, _routes.json
  public/files/  WinAudit.zip — збирається перед викладанням, у git не потрапляє
  functions/     download.js (/download), tg.js (/tg) — тонкі обгортки
  lib/           логіка: перевірка імені й коду, ціни, база, бот, тексти бота (texts.js)
  test/          тести (npm test) і наскрізна перевірка (node test/e2e.mjs)
  schema.sql     таблиці бази D1
  wrangler.toml  налаштування проєкту: база, ціни, ваш Telegram ID
```

Зовнішні запити сторінки — лише шрифти Google Fonts. Якщо вони недоступні, сторінка показується системними шрифтами. Даних про відвідувачів сайт не збирає: у базі лише число завантажень за день.

## Ціни

| Період | Сайт | Бот |
|---|---|---|
| до 31.12.2026 включно | ~~$25~~ безкоштовно, «акція для України» | оплату не просить |
| з 01.01.2027 (опівночі за Києвом) | $25 | 1050 грн, посилання на банку, квитанція |

Сторінка і бот перемикаються самі, перевикладати нічого не треба.

**До 1 січня** впишіть посилання на банку monobank у `wrangler.toml` (`JAR_URL = "https://send.monobank.ua/jar/…"`) і перевикладіть. Без посилання бот однаково прийме заявку і напише клієнту, що реквізити надішле продавець.

**У січні** оновіть опис для Google: блок `application/ld+json` в `public/index.html`, у пропозиції Pro `"price":"25"`, і приберіть `"priceValidUntil"`.

Ціни, межа акції та інше задаються в `[vars]` у `wrangler.toml`: `PROMO_UNTIL`, `PRICE_UAH`, `PRICE_USD`. Ціну на сторінці міняйте в `public/index.html`: блок `pro-price` і скрипт унизу.

## Як працює бот

**Клієнт:**
1. `/start`.
2. Ім'я для ліцензії. Бот перевіряє його так само, як LicenseTool.
3. Код комп'ютера. Бот перевіряє контрольну суму, як програма, тож описок не буде.
4. Після акції — оплата на банку і квитанція.

На один код комп'ютера можна подати лише одну заявку. З одного акаунта — не більше 3 необроблених.

**Ви** (`ADMIN_ID` у `wrangler.toml`) отримуєте картку заявки з готовою командою:

```powershell
.\WinAudit.LicenseTool.exe issue --keys "D:\.my\WinAudit-keys" --name "Ім'я" --code WA1-…
```

Щоб відправити ліцензію:
1. Запустіть команду в папці з LicenseTool.
2. У боті натисніть під заявкою **«Надіслати ліцензію»**.
3. Надішліть боту створений файл `license-N.key`.

Бот перешле файл клієнту з інструкцією. **«Відхилити»** — клієнт отримає ввічливе повідомлення.

Команди для вас:
- `/orders` — необроблені заявки з кнопками;
- `/stats` — завантаження (сьогодні, 7 і 30 днів, усього) і заявки;
- `/cancel` — скасувати очікування файлу.

Ці команди й кнопки працюють лише з вашого акаунта.

Тексти бота лежать у `lib/texts.js`.

## Перше налаштування (один раз)

1. **Токен Cloudflare.** Для викладання потрібен API-токен з дозволами **Pages Edit** і **D1 Edit** (шаблон «Edit Cloudflare Workers» плюс D1).
2. **База** (уже створена, крок для довідки). Створіть її й впишіть отриманий `database_id` у `wrangler.toml`:

   ```bash
   npx wrangler d1 create winaudit
   npx wrangler d1 execute winaudit --remote --file schema.sql
   ```

3. **Секрети бота** в Cloudflare: Workers & Pages → `winaudit` → Settings → Variables and Secrets → Add, тип **Secret**, середовище Production:
   - `BOT_TOKEN` — токен від @BotFather;
   - `WEBHOOK_SECRET` — довгий випадковий рядок з латинських літер і цифр. Його дає PowerShell:

     ```powershell
     [guid]::NewGuid().ToString('N') + [guid]::NewGuid().ToString('N')
     ```

   Секрети не пишіть ні в цей репозиторій, ні в чат.
4. **Вебхук.** Після першого викладання відкрийте в браузері адресу, підставивши свої значення:

   ```
   https://api.telegram.org/bot<BOT_TOKEN>/setWebhook?url=https://winaudit.pages.dev/tg&secret_token=<WEBHOOK_SECRET>&allowed_updates=["message","callback_query"]
   ```

   Telegram відповість `"ok":true`. Перевірити: `https://api.telegram.org/bot<BOT_TOKEN>/getWebhookInfo`.
5. **@BotFather** → `/setcommands` → ваш бот:

   ```
   start - оформити заявку на Pro
   status - стан заявки
   cancel - почати спочатку
   help - допомога
   ```

## Як викласти

Сайт викладає GitHub Actions (workflow `deploy-site`) сам:
- після кожного злиття змін у `site/` в `main`;
- після кожного нового релізу програми. Архів `WinAudit.zip` збирається з `WinAudit.exe` останнього релізу.

Запустити вручну: GitHub → Actions → **deploy-site** → **Run workflow**.

Для цього в репозиторії потрібен секрет **`CLOUDFLARE_API_TOKEN`**: Settings → Secrets and variables → Actions → New repository secret. Це API-токен Cloudflare з дозволами **Pages Edit** і **D1 Edit**.

Викласти з власного комп'ютера (потрібен Node.js) теж можна. У папці `site/`, після того як `WinAudit.zip` покладено в `public\files\`:

```powershell
$env:CLOUDFLARE_API_TOKEN = "<токен Cloudflare>"
npx wrangler pages deploy --branch main
```

`wrangler.toml` підказує wrangler, що викладати `public/` разом з `functions/` і базою.

## Перевірка

```bash
npm test               # тести логіки (Node 22+, без залежностей)
node test/e2e.mjs      # наскрізна перевірка на локальному wrangler pages dev з підробленим Telegram
```

`e2e.mjs` створює `.dev.vars` з тестовими значеннями і заглушку `public/files/WinAudit.zip`. Обидва файли в `.gitignore`.

## Картка в месенджерах і пошук

- `og.png` (1200×630) — картинка, яку показують Telegram, Viber, Facebook, LinkedIn, коли хтось ділиться посиланням. Месенджер бере її за повною адресою з `og:image`.
- Перевірити картку: developers.facebook.com/tools/debug. Telegram кешує картки; щоб оновити після змін, надішліть посилання боту @WebpageBot.
- Щоб сайт з'явився в Google, додайте його в Google Search Console і надішліть головну сторінку на індексацію.
