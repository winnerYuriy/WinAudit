# Сайт, Telegram-бот заявок і лічильник завантажень — план реалізації

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Українська версія сайту з акцією «Pro безкоштовно до 31.12.2026», Telegram-бот @WinAuditProBot для заявок і лічильник завантажень — усе в проєкті Cloudflare Pages `winaudit`.

**Architecture:** Папка `site/` стає проєктом Pages:
- `public/` — статичні файли;
- `functions/` — тонкі обгортки Cloudflare (`/download`, `/tg`);
- `lib/` — уся логіка як чисті ES-модулі з переданими залежностями (`db`, `tg`, `now`, `config`), щоб тестувати її в Node без Cloudflare.

База — D1. У тестах її замінює фейк на `node:sqlite` з тим самим API (`prepare().bind().run/first/all`).

**Tech Stack:** Cloudflare Pages Functions (ES modules), D1, Telegram Bot API (webhook), Node 22 `node:test` + `node:sqlite` (без npm-залежностей), wrangler 4 (через npx).

**Spec:** `docs/superpowers/specs/2026-12-09-winaudit-site-bot-design.md`

## Global Constraints

- Мова сайту й бота — українська. Англійської версії немає.
- `PROMO_UNTIL = "2026-12-31T22:00:00Z"`. Раніше цього моменту ціна 0. З нього — `PRICE_UAH = "1050"` у боті, `PRICE_USD = "25"` на сайті.
- `ADMIN_ID = "7802956500"`, `BOT_USERNAME = "WinAuditProBot"`, `KEYS_DIR = "D:\\.my\\WinAudit-keys"`, `JAR_URL = ""` (до 1 січня дасть власник), `TG_API = "https://api.telegram.org"`.
- Секрети `BOT_TOKEN` і `WEBHOOK_SECRET` — тільки в Cloudflare. Ні в репозиторії, ні в тестах, ні в логах їх немає.
- Правило імені точно як у LicenseTool: `^[\p{L}\p{N}][\p{L}\p{N} .,'’ʼ()\-]*$` після `trim()`, плюс довжина ≤ 60.
- Код комп'ютера перевіряється як `MachineCode.TryParse`:
  - видалити `-` і пробіли, префікс `WA1` без урахування регістру;
  - Crockford base32 `0123456789ABCDEFGHJKMNPQRSTVWXYZ` (O→0, I/L→1);
  - 26 байт;
  - байти 24–25 = перші 2 байти SHA-256(байти 0–23).
  - Тексти помилок ті самі, що в C#.
- Дані відвідувачів не зберігаються. У `downloads` — лише `day` і `n`.
- Без npm-залежностей у `site/`. `package.json` лише зі скриптом `test`.
- Коміти: `git -c user.name=winnerYuriy -c user.email=winnerYuriy@users.noreply.github.com commit` з трейлерами Co-Authored-By / Claude-Session.

## Review Focus

1. Хтось, крім `ADMIN_ID`, натискає кнопку заявки, пересилає старе повідомлення власника чи шле `/stats`. Очікування: нічого не відбувається, відповідь «недоступно». Тест у Task 5.
2. Власник натиснув «Надіслати ліцензію» для №1, потім для №2, і надіслав файл. Очікування: файл іде клієнту №2 (остання натиснута), №1 лишається «новою». Тест у Task 5.
3. Клієнт надсилає текст, стікер чи фото на кроці, де чекають ім'я або код. Очікування: пояснення й те саме питання, без падіння. Тест у Task 4.
4. Telegram повторно доставляє той самий update (ретрай вебхука). Очікування: друга заявка не створюється (`update_id` запам'ятовується). Тест у Task 4.
5. D1 недоступна під час `/download`. Очікування: файл однаково віддається. Тест у Task 3.

---

### Task 1: Каркас проєкту Pages, перевірка імені й коду

**Files:**
- Move: `site/index.html`, `site/favicon.svg`, `site/og.png` → `site/public/`
- Modify: `.gitignore` (`site/WinAudit.zip` → `site/public/files/`, плюс `site/.wrangler/`, `site/.dev.vars`)
- Create: `site/package.json`, `site/lib/validate.js`, `site/test/validate.test.js`, `site/test/fixtures.js`
- Modify: `.github/workflows/build.yml` — job `site`: ubuntu-latest, `actions/setup-node@v4` з `node-version: '22'`, `cd site && node --test`

**Interfaces:**
- Produces:
  - `checkName(text: string) -> {ok: true, name: string} | {ok: false, error: string}`
  - `checkMachineCode(text: string) -> Promise<{ok: true, code: string} | {ok: false, error: string}>`, де `code` — канонічний вигляд як `MachineCode.Format`: `WA1-` + групи по 5;
  - `formatMachineCode(bytes24: Uint8Array) -> Promise<string>` — для тестів.
  - SHA-256 через `crypto.subtle` (є і в Node, і в Workers).

- [ ] **Step 1: Еталонний код з C#.** Тимчасовою консоллю (не в репозиторії) на `WinAudit.Core` отримати `MachineCode.Format` для хешів з байтів `1..24` (по 8). Записати результат у `site/test/fixtures.js` як `export const REF_CODE = "<результат>"`.
- [ ] **Step 2: Тести** `site/test/validate.test.js`:
  - `formatMachineCode(bytes 1..24) === REF_CODE`;
  - `checkMachineCode(REF_CODE)` → ok, той самий code;
  - нижній регістр, без дефісів, з пробілами, з O замість 0 → ok, канонічний REF_CODE;
  - заміна одного символу → `{ok:false, error:"Код комп'ютера введено з помилкою (не збігається контрольна сума)"}`;
  - `"XYZ-12345"` → `"Код комп'ютера має починатися з WA1-"`;
  - `"WA1-ZZZZZ"` → `"Код комп'ютера неповний або задовгий"`;
  - `"WA1-ABCDU"` → починається з `"Код комп'ютера містить помилку: Неприпустимий символ «U»"`;
  - `checkName("  Yuri Marchenko ")` → ok `"Yuri Marchenko"`;
  - `"О'Коннор Іван"` і `"Іван Петренко-Мельник (ФОП)"` → ok;
  - `"<b>x</b>"`, `"-x"`, `""`, `"a".repeat(61)` → `ok:false`.
- [ ] **Step 3:** `cd site && node --test` — FAIL (модуля немає).
- [ ] **Step 4:** Реалізувати `site/lib/validate.js`. Перенести файли в `public/`, оновити `.gitignore`, `package.json` (`"type":"module"`, `"scripts":{"test":"node --test"}`), CI job.
- [ ] **Step 5:** `cd site && node --test` — PASS.
- [ ] **Step 6: Commit** «Site: Pages project layout, name and machine code validation».

### Task 2: Ціни за датою і ціна на сторінці

**Files:**
- Create: `site/lib/pricing.js`, `site/test/pricing.test.js`
- Modify: `site/public/index.html` (блок Pro, скрипт перемикання, JSON-LD)

**Interfaces:**
- Produces:
  - `priceAt(now: Date, config) -> {promo: boolean, uah: number, usd: number}`. `config` має `PROMO_UNTIL`, `PRICE_UAH`, `PRICE_USD` (рядки). Під час акції `uah` і `usd` дорівнюють 0.
  - `kyivDay(now: Date) -> "YYYY-MM-DD"` — дата за `Europe/Kyiv` (`Intl.DateTimeFormat('en-CA', {timeZone:'Europe/Kyiv'})`).

- [ ] **Step 1: Тести:**
  - `priceAt(2026-12-31T21:59:59Z)` → `{promo:true, uah:0, usd:0}`;
  - `priceAt(2026-12-31T22:00:00Z)` → `{promo:false, uah:1050, usd:25}`;
  - `kyivDay(2026-12-31T22:30:00Z) === "2027-01-01"`;
  - `kyivDay(2026-07-01T21:30:00Z) === "2026-07-02"` (літній час, UTC+3).
- [ ] **Step 2:** `node --test` — FAIL.
- [ ] **Step 3:** Реалізувати `pricing.js`.
- [ ] **Step 4: Сторінка:**
  - блок Pro: `<s class="old">$25</s> безкоштовно`;
  - промо-рядок: «акція для України до 31 грудня 2026 · з 1 січня — $25»;
  - скрипт після межі ставить `$25` і прибирає рядок (як зараз);
  - JSON-LD Pro: `"price":"0"`, `"priceValidUntil":"2026-12-31"`.
- [ ] **Step 5:** `node --test` — PASS. Playwright-скриншот секції `#pro` з `clock.setFixedTime` на 2026-12-09 і 2027-01-01: «безкоштовно» / «$25», помилок у консолі немає.
- [ ] **Step 6: Commit** «Site: Pro free for Ukraine until New Year, price by date».

### Task 3: Схема D1, сховище і лічильник `/download`

**Files:**
- Create:
  - `site/schema.sql`;
  - `site/lib/store.js`;
  - `site/functions/download.js`;
  - `site/public/_routes.json` (`{"version":1,"include":["/download","/tg"],"exclude":[]}`);
  - `site/test/d1-fake.js`, `site/test/store.test.js`, `site/test/download.test.js`.

**Interfaces:**
- Produces:
  - **Схема:**
    - `downloads(day TEXT PRIMARY KEY, n INTEGER NOT NULL)`;
    - `orders(id INTEGER PRIMARY KEY AUTOINCREMENT, chat_id INTEGER NOT NULL, who TEXT NOT NULL, name TEXT NOT NULL, code TEXT NOT NULL, amount_uah INTEGER NOT NULL, status TEXT NOT NULL CHECK(status IN ('new','sent','rejected')), created TEXT NOT NULL, done TEXT)`;
    - `chats(chat_id INTEGER PRIMARY KEY, state TEXT NOT NULL, name TEXT, code TEXT, order_id INTEGER)`;
    - `seen(update_id INTEGER PRIMARY KEY)`.
  - **Store** `createStore(db)` повертає:
    - `countDownload(day)`;
    - `downloadStats(today) -> {today, d7, d30, total}`;
    - `getChat(chatId) -> {state, name, code, order_id} | null`;
    - `setChat(chatId, {state, name?, code?, order_id?})`;
    - `markSeen(updateId) -> boolean` (true, якщо новий);
    - `openOrderByCode(code) -> order | null` (стан `new` або `sent`);
    - `openOrdersCount(chatId) -> number` (стан `new`);
    - `createOrder({chat_id, who, name, code, amount_uah, created}) -> id`;
    - `getOrder(id)`;
    - `setOrderStatus(id, status, done)`;
    - `newOrders(limit) -> order[]`;
    - `orderStats() -> {new, sent, rejected, paidUah}`;
    - `lastOrder(chatId)`.
  - **Download:** `onRequestGet(context)` у `functions/download.js`, з логікою в `site/lib/download.js` як `handleDownload({request, env, waitUntil, now}) -> Response`.
  - **Фейк:** `makeD1()` з `test/d1-fake.js` — `node:sqlite` у пам'яті зі схемою з `schema.sql`, API як у D1: `prepare(sql).bind(...).run()/first()/all() -> {results}`.

- [ ] **Step 1: Тести store:**
  - два `countDownload` за день → `today === 2`;
  - дні в межах 7/30 рахуються правильно;
  - `markSeen(5)` → true, удруге → false;
  - `openOrderByCode` бачить `new` і `sent`, не бачить `rejected`;
  - `orderStats().paidUah` = сума `amount_uah` виданих.
- [ ] **Step 2: Тести download:**
  - відповідь 200 з тілом від фейкового `env.ASSETS.fetch` для `/files/WinAudit.zip` і заголовком `Content-Disposition: attachment; filename="WinAudit.zip"`;
  - лічильник +1 за київським днем;
  - `env.DB.prepare`, що кидає помилку, → однаково 200 з тілом *(Review Focus 5)*.
- [ ] **Step 3:** `node --test` — FAIL.
- [ ] **Step 4:** Реалізувати. Лічильник: `INSERT INTO downloads(day,n) VALUES(?,1) ON CONFLICT(day) DO UPDATE SET n=n+1` у `waitUntil`, помилки ловляться й ігноруються.
- [ ] **Step 5:** `node --test` — PASS.
- [ ] **Step 6: Commit** «Site: D1 schema, store and counted /download».

### Task 4: Бот — шлях клієнта

**Files:**
- Create: `site/lib/telegram.js`, `site/lib/texts.js`, `site/lib/bot.js`, `site/test/tg-fake.js`, `site/test/bot-client.test.js`

**Interfaces:**
- Consumes: `checkName`, `checkMachineCode` (Task 1), `priceAt`, `kyivDay` (Task 2), `createStore` (Task 3).
- Produces:
  - `createTelegram(apiBase, token, fetchFn) -> {send(chatId, text, extra?), copy(toChatId, fromChatId, messageId), sendDocument(chatId, fileId, caption), answerCallback(id, text?), editButtons(chatId, messageId, markup|null)}` — POST JSON на `${apiBase}/bot${token}/${method}`.
  - `handleUpdate(update, {store, tg, now: Date, config}) -> Promise<void>` — точка входу бота.
  - `makeTg()` у фейку записує виклики в `calls: [{method, args}]`.
  - Стани `chats.state`: `idle`, `ask_name`, `ask_code`, `ask_receipt`; для власника `await_license` (з `order_id`).

**Поведінка** (тексти в `texts.js`, прості слова):
1. На `/start` бот пише вітання: що дає Pro, умови (безстроково, 12 місяців оновлень, 1 ПК). Під час акції додає рядок акції, після — суму. Потім питає ім'я і ставить стан `ask_name`.
2. На кроці `ask_name`, якщо ім'я проходить `checkName`, бот зберігає його, питає код (де його взяти: «⚙ Налаштування» → «Ліцензія» → «Копіювати») і ставить `ask_code`. Якщо не проходить — показує помилку правила імені й питає знову.
3. На кроці `ask_code` код перевіряється `checkMachineCode`. Помилка — текст помилки й те саме питання. Далі:
   - є `openOrderByCode` → «На цей код уже є заявка №N», стан `idle`;
   - `openOrdersCount ≥ 3` → відмова, стан `idle`;
   - акція → створити заявку (`amount_uah` 0);
   - після акції → сума, `JAR_URL` (або «реквізити надішле продавець», якщо порожній), стан `ask_receipt`.
4. На кроці `ask_receipt` фото чи документ створюють заявку з `amount_uah = PRICE_UAH` і копіюють квитанцію власнику. Інше повідомлення — нагадування.
5. **Створення заявки:**
   - клієнт отримує «Заявку №N прийнято…», стан `idle`;
   - власник отримує картку заявки: №, ім'я, код, `who` (`@username` або ім'я), дата, сума або «акція»;
   - у картці рядок `.\WinAudit.LicenseTool.exe issue --keys "<KEYS_DIR>" --name "<ім'я>" --code <код>` у `<code>`, з HTML-екрануванням (`parse_mode: "HTML"`);
   - кнопки `inline_keyboard`: `send:<id>` «Надіслати ліцензію», `reject:<id>` «Відхилити».
6. `/status` — стан `lastOrder` або «заявок немає». `/cancel` — стан `idle`, «скасовано». `/help` — список команд.
7. Будь-що інше в стані `idle` → коротка підказка `/start`.
8. Кожен update спершу `markSeen(update_id)`. Повтор ігнорується *(Review Focus 4)*.

- [ ] **Step 1: Тести** (фейки tg і D1, `now` до й після акції):
  - **повний шлях під час акції:**
    - `/start` → ім'я → код → заявка №1 `new` з `amount_uah` 0;
    - клієнт отримав «№1»;
    - власник отримав картку з `--code REF_CODE` і кнопками `send:1`, `reject:1`;
  - **після акції:**
    - після коду — сума 1050 і `JAR_URL`, заявки ще немає;
    - текст на `ask_receipt` → нагадування;
    - фото → заявка з `amount_uah` 1050 плюс `copyMessage` власнику;
  - **неправильні відповіді:**
    - ім'я `<b>` → помилка, стан той самий;
    - стікер на `ask_name` і `ask_code` → пояснення, без винятку *(Review Focus 3)*;
    - код з помилкою → текст контрольної суми;
  - **обмеження:**
    - той самий код удруге → «уже є заявка №1»;
    - 4-та відкрита заявка → відмова;
  - **ретрай:** той самий `update_id` двічі → одна заявка *(Review Focus 4)*;
  - **екранування:** ім'я `О'Коннор` у картці як `О&#39;Коннор` або без змін, але не ламає HTML.
- [ ] **Step 2:** `node --test` — FAIL.
- [ ] **Step 3:** Реалізувати `telegram.js`, `texts.js`, `bot.js` (клієнтська частина).
- [ ] **Step 4:** `node --test` — PASS.
- [ ] **Step 5: Commit** «Bot: customer flow for Pro requests».

### Task 5: Бот — дії власника, `/orders`, `/stats`

**Files:**
- Modify: `site/lib/bot.js`, `site/lib/texts.js`
- Create: `site/test/bot-admin.test.js`

**Interfaces:**
- Consumes: `handleUpdate` і store з Tasks 3–4.
- Власник — `String(from.id) === config.ADMIN_ID`.

**Поведінка:**
- **Callback `send:<id>`** від власника, заявка `new`:
  - бот ставить `chats[ADMIN].state = await_license`, `order_id = id`;
  - пише «Надішліть файл ліцензії для заявки №N (ім'я)», відповідає `answerCallback`.
  - Якщо заявка не `new` — «Заявку №N уже оброблено».
- **Документ від власника** в `await_license`:
  - `sendDocument(order.chat_id, file_id, caption)`, де caption — інструкція: «⚙ Налаштування» → «Ліцензія» → «Завантажити файл ліцензії…», збережіть копію;
  - заявка стає `sent` з датою `done`, власник отримує «Надіслано клієнту №N», стан `idle`.
- **Документ від власника** в стані `idle` → «Спершу натисніть «Надіслати ліцензію» під заявкою».
- **`reject:<id>`** → `rejected`, клієнт отримує ввічливе повідомлення з `/start`, власник отримує «Відхилено №N». Кнопки на картці прибираються (`editButtons(…, null)`) і для `send`, і для `reject`.
- **`/orders`** → до 20 заявок `new`, кожна окремою карткою з кнопками, або «Нових заявок немає».
- **`/stats`** →
  - завантаження: сьогодні / 7 / 30 днів / усього;
  - заявки: нові / видані / відхилені;
  - отримано: `paidUah` грн.
- **`/cancel` власника** скидає `await_license`.
- **Не власник:** callback → `answerCallback(id, "Недоступно")` і нічого більше. `/stats` і `/orders` → звичайна підказка клієнта *(Review Focus 1)*.

- [ ] **Step 1: Тести:**
  - `send:1` → документ → клієнту `sendDocument` з `file_id`, заявка `sent`;
  - `send:1`, потім `send:2`, документ → отримує клієнт №2, №1 лишається `new` *(Review Focus 2)*;
  - `reject:1` → клієнт отримав повідомлення, `rejected`, кнопки прибрано;
  - повторний `send:1` після `sent` → «уже оброблено»;
  - чужий callback `send:1` → тільки `answerCallback` «Недоступно», стан заявки той самий;
  - чужий `/stats` → немає статистики у відповіді;
  - `/stats` власника містить числа завантажень і заявок;
  - документ власника без `await_license` → підказка.
- [ ] **Step 2:** `node --test` — FAIL.
- [ ] **Step 3:** Реалізувати.
- [ ] **Step 4:** `node --test` — PASS.
- [ ] **Step 5: Commit** «Bot: owner actions, /orders and /stats».

### Task 6: Вебхук `/tg`, `wrangler.toml`, наскрізна перевірка

**Files:**
- Create: `site/functions/tg.js`, `site/lib/webhook.js`, `site/test/webhook.test.js`, `site/wrangler.toml`, `site/test/e2e.sh` (локальна перевірка, не в CI)

**Interfaces:**
- Produces:
  - `handleWebhook({request, env, waitUntil, now}) -> Response`:
    - перевіряє заголовок `X-Telegram-Bot-Api-Secret-Token === env.WEBHOOK_SECRET` (і секрет не порожній), інакше 403;
    - JSON → `handleUpdate`;
    - завжди 200, щоб Telegram не ретраїв без кінця. Помилки — `console.error` без тексту update.
  - `wrangler.toml`:
    - `name = "winaudit"`, `pages_build_output_dir = "./public"`, `compatibility_date = "2026-12-01"`;
    - `[[d1_databases]] binding = "DB", database_name = "winaudit", database_id = <створюється в Task 8>`;
    - `[vars]` з Global Constraints.

- [ ] **Step 1: Тести:**
  - без заголовка → 403;
  - неправильний → 403;
  - `WEBHOOK_SECRET` порожній → 403;
  - правильний з `/start` → 200 і фейковий tg отримав `sendMessage`;
  - `handleUpdate`, що кидає помилку, → 200.
- [ ] **Step 2:** `node --test` — FAIL.
- [ ] **Step 3:** Реалізувати `webhook.js`, `functions/tg.js`, `wrangler.toml` (тимчасовий `database_id = "local"`).
- [ ] **Step 4:** `node --test` — PASS.
- [ ] **Step 5: Наскрізна перевірка `e2e.sh`:**
  - локальний фейковий Telegram (Node http, пише виклики в файл);
  - `npx wrangler d1 execute winaudit --local --file schema.sql`;
  - `npx wrangler pages dev public --binding TG_API=http://127.0.0.1:<порт> --binding WEBHOOK_SECRET=test --binding BOT_TOKEN=test`;
  - curl: `/tg` без секрету → 403; `/start` → ім'я → код → у фейку є картка власнику; `/download` → zip-заглушка і лічильник у локальній D1 = 1.
  Очікування: усі перевірки скрипта OK.
- [ ] **Step 6: Commit** «Bot: Telegram webhook with secret check, Pages config».

### Task 7: Тексти сайту, README, контакти в програмі

**Files:**
- Modify:
  - `site/public/index.html`;
  - `site/README.md`;
  - `src/WinAudit.Core/Licensing/ProductInfo.cs`;
  - тест у `tests/WinAudit.Core.Tests/LicenseStoreTests.cs` (або новий `ProductInfoTests.cs`).

- [ ] **Step 1: Тест C#:** `ProductInfo.PurchaseContacts` містить `t.me/WinAuditProBot` і `winaudit.pages.dev`. `dotnet test tests/WinAudit.Core.Tests` — FAIL.
- [ ] **Step 2: Програма:** `PurchaseContacts = "Telegram-бот: t.me/WinAuditProBot · сайт: winaudit.pages.dev"`. Тест — PASS, увесь набір зелений.
- [ ] **Step 3: Сайт:**
  - `[КОНТАКТИ ПРОДАВЦЯ]` → посилання `https://t.me/WinAuditProBot` і кнопка «оформити заявку в Telegram»;
  - крок 3: «Надішліть код боту»;
  - кнопки завантаження → `/download`;
  - FAQ: «Які дані зберігає бот?» — ім'я, код комп'ютера і ваш Telegram, лише щоб видати ліцензію; «Файл ліцензії зник» → «напишіть боту».
  - Перевірити, що заглушок не лишилось (`grep '\['`).
- [ ] **Step 4: README** (`site/README.md`):
  - структура папки;
  - ціни й межа акції, що змінити в січні (`JAR_URL`, JSON-LD);
  - налаштування власника: D1 Edit у токені, секрети `BOT_TOKEN`/`WEBHOOK_SECRET` у Cloudflare, `setWebhook` з браузера;
  - команди бота;
  - викладання: zip → `public/files/`, `npx wrangler pages deploy` з `site/`;
  - тести: `node --test`.
- [ ] **Step 5:** Скриншот сторінки (Playwright) — розділ «Як отримати Pro» і FAQ виглядають рівно. `cd site && node --test` — PASS.
- [ ] **Step 6: Commit** «Site and app: contacts point to @WinAuditProBot».

### Task 8: Ресурси Cloudflare (без публікації)

- [ ] **Step 1:** Перевірити токен на D1: `GET /accounts/<id>/d1/database`. Якщо 403 — попросити власника додати D1 Edit і чекати. Решту завдань це не блокує.
- [ ] **Step 2:** `npx wrangler d1 create winaudit`, вписати `database_id` у `wrangler.toml`, `npx wrangler d1 execute winaudit --remote --file schema.sql`. Commit «Site: D1 database id».
- [ ] **Step 3:** Викладання — тільки після злиття PR і дозволу власника (окреме повідомлення).

## Фінал

Перевірка всієї гілки. Підсумок для власника: PR, кроки налаштування (секрети, setWebhook), що зробити до 1 січня (`JAR_URL`).
