# English Site and Bot Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** An English page at `/en/`, an English conversation in @WinAuditProBot with a $25 price and manual payment, owner↔client messaging through the bot for all orders, and D1 migrations applied by the deploy workflow.

**Architecture:** Static pages in `site/public/` (Ukrainian `/`, English `/en/`, shared `site.css`). The bot (`site/lib/bot.js`) gains a per-chat language, two client text sets plus one owner set, and a relay state. Schema moves from `schema.sql` to `site/migrations/`, applied by `wrangler d1 migrations apply` in CI, in tests (`d1-fake.js`) and in `e2e.mjs`.

**Tech Stack:** Cloudflare Pages + Functions + D1, Node 22 `node:test`, `node:sqlite` fake, Playwright (screenshots only), wrangler@4 via npx (no `cf` CLI).

**Spec:** `docs/superpowers/specs/2026-12-09-winaudit-english-site-bot-design.md`

## Global Constraints

- English clients: price `$25` always (`PRICE_USD`), no promo, payment manual. Ukrainian: promo until `PROMO_UNTIL`, then `PRICE_UAH` and jar, exactly as now.
- Price group = conversation language at the moment the machine code is accepted.
- Language: `/start en|uk` payload → stored `chats.lang` → `language_code` (`uk*`, `ru*` → `uk`, other → `en`, missing → `uk`).
- `/language` toggles, stores, resets an unfinished order to `idle`, answers in the new language.
- Owner-facing texts stay Ukrainian. Rejection and license caption go in the order's language (`orders.lang`).
- No Cyrillic anywhere a client in English sees, except the name they typed.
- Existing Ukrainian bot tests keep passing unchanged, except the button list assertion (new `msg:` button).
- Secrets never in repo; no `cf` CLI; no deploy from here; no merge/tag by me.
- Commits: `git -c user.name=winnerYuriy -c user.email=winnerYuriy@users.noreply.github.com commit`, trailer lines from the session; no model IDs.
- Site tests: `cd site && npm test`. Core tests: `timeout 400 dotnet test tests/WinAudit.Core.Tests -c Release`.

## Review Focus

1. `/start@WinAuditProBot en`, `/start EN` — payload read case-insensitively, after the optional `@bot` suffix (Task 3 test).
2. `language_code` `uk-UA`, `ru-RU`, `en-GB`, absent — regional variants map correctly (Task 3 test).
3. Client relays a photo or sticker, not text — copied with `copyMessage`, not dropped (Task 4 test).
4. Owner presses "Написати клієнту" on an order that was sent meanwhile — refused with "уже оброблено", no copy to the client (Task 4 test).
5. Client with a sent order and a new order writes — relay goes to the newest **new** order; with only sent/rejected orders — hint, no relay (Task 4 test).

---

### Task 1: Migrations and store

**Files:**
- Create: `site/migrations/0001_initial.sql` (exact current `schema.sql` content, header comment updated), `site/migrations/0002_english.sql`
- Delete: `site/schema.sql`
- Modify: `site/wrangler.toml` (`migrations_dir = "migrations"` in `[[d1_databases]]`), `site/test/d1-fake.js`, `site/lib/store.js`, `site/test/e2e.mjs` (local apply), `.github/workflows/deploy-site.yml`
- Test: `site/test/store.test.js`

**Interfaces:**
- Produces:
  - `0002_english.sql`: `orders.lang TEXT NOT NULL DEFAULT 'uk'`, `orders.amount_usd INTEGER NOT NULL DEFAULT 0`, `orders.receipt_msg INTEGER`, `chats.lang TEXT`.
  - `store.getChat(chatId)` also returns `lang`.
  - `store.setChat(...)` unchanged signature, never touches `lang`.
  - `store.setLang(chatId, lang)` — upsert; a new row gets `state = 'idle'`.
  - `store.createOrder({ ..., amount_usd = 0, lang = 'uk', receipt_msg = null })`.
  - `store.lastNewOrder(chatId)` — newest order with `status = 'new'` or `null`.
  - `store.orderStats()` adds `paidUsd` (sum of `amount_usd` over `sent`).

- [ ] **Step 1: Failing store tests**
  - `setLang keeps the language across setChat`: `setLang(1,'en')`, `setChat(1,{state:'ask_name'})` → `getChat(1)` has `{ state:'ask_name', lang:'en' }`.
  - `setLang on a new chat creates it idle`.
  - `createOrder stores lang, amount_usd and receipt_msg; defaults are uk, 0, null`.
  - `lastNewOrder skips sent and rejected orders and picks the newest new one`.
  - `orderStats sums dollars of sent orders separately`: sent uk 1050 грн + sent en $25 + new en $25 → `paidUah:1050, paidUsd:25`.
  - `migrations apply in order on an empty database and twice-run 0001 changes nothing` (d1-fake exec 0001 twice, no error).
- [ ] **Step 2: Run** `cd site && npm test` — Expected: the new tests FAIL (`setLang is not a function`, missing columns).
- [ ] **Step 3: Implement** — migrations files; `d1-fake.js` reads `migrations/*.sql` sorted by name and execs each; store methods above. Delete `schema.sql`.
- [ ] **Step 4: Run** `npm test` — Expected: all pass.
- [ ] **Step 5: Wrangler check** — in `site/`: `npx -y wrangler@4 d1 migrations apply winaudit --local` twice. Expected: first applies 0001 and 0002, second says nothing to apply. If wrangler rejects the Pages config, Ruling: separate `site/migrations.wrangler.toml` with only `[[d1_databases]]` and `-c` flag.
- [ ] **Step 6: e2e and workflow** — `e2e.mjs` replaces the `--file schema.sql` call with `d1 migrations apply winaudit --local`; workflow gets step "Database migrations" after unit tests, before deploy, `working-directory: site`, same `CLOUDFLARE_*` env and the same missing-token guard, running `npx -y wrangler@4 d1 migrations apply winaudit --remote`.
- [ ] **Step 7: Commit** "Site: D1 migrations, chat language and dollar amounts in the store".

### Task 2: Client texts in two languages, validation by code

**Files:**
- Modify: `site/lib/validate.js`, `site/lib/texts.js`
- Test: `site/test/validate.test.js`, Create `site/test/texts.test.js`

**Interfaces:**
- Produces:
  - `checkName(text)` → `{ ok:true, name }` or `{ ok:false, error:{ key, arg? } }`, keys `name.empty`, `name.long` (arg 60), `name.chars`.
  - `checkMachineCode(text)` → error keys `code.prefix`, `code.char` (arg = the character), `code.length`, `code.checksum`.
  - `texts.js` exports `client = { uk, en }` (same keys), `owner` (Ukrainian owner texts, incl. existing `orderCard`, `stats`), `html`, `MAX_OPEN`, `orderButtons(id)`, `langFromCode(languageCode)`.
  - Client set keys: all current client keys plus `errors` (`{ 'name.empty': fn, … }`), `languageSet`, `sellerMessage(id)` (“Повідомлення від продавця щодо заявки №N:” / “Message from the seller about order #N:”), `passedOn` (“Передано продавцю.” / “Passed on to the seller.”), `acceptedUsd(id, usd)` (en: “To pay: $25. The seller will send you payment details in this chat. Your order #N is accepted.”). `welcome(price)` for `en` always shows `Price: $25.`
  - Owner set adds: `askMessage(o)`, `messageSent(id)` “Передано клієнту, заявка №N.”, `messageNotDelivered(id)`, `clientWrites(o)` “Заявка №N (who) пише:”, `orderButtons` with `msg:<id>` (row 2: “Написати клієнту”).
  - `orderCard` sum line: `lang==='en'` → `🇬🇧 англійська · Сума: $N — надішліть клієнту реквізити`; uk with `amount_uah>0` and `receipt_msg` → `Сума: N грн — перевірте квитанцію`; uk `amount_uah>0` without receipt → `Сума: N грн — надішліть клієнту реквізити`; else `Акція: безкоштовно`.
  - `owner.stats` line `отримано: X грн · $Y`.
- [ ] **Step 1: Failing tests** — `validate.test.js` assertions switch to keys (e.g. checksum → `{ ok:false, error:{ key:'code.checksum' } }`, bad char → `{ key:'code.char', arg:'U' }`). `texts.test.js`: `client.uk and client.en have the same keys, errors included`; `no Cyrillic in any English client text` (call functions with sample args: price `{promo:false,usd:25}`, order `{id:7,name:'John',status:'new'}`); `langFromCode`: `uk`,`uk-UA`,`ru`,`ru-RU` → `uk`; `en`,`en-GB`,`pl` → `en`; `undefined`,`''` → `uk`; `orderCard sum lines for en, uk with receipt, uk without receipt, promo`.
- [ ] **Step 2: Run** `npm test` — Expected: new tests FAIL.
- [ ] **Step 3: Implement.** English texts plain, mirroring the Ukrainian ones; app labels exactly as in `src/WinAudit.Core/Texts/en.json`: `⚙ Settings`, `License`, `Copy`, `Load license file…`. `en.help` links `https://winaudit.pages.dev/en/` and lists `/language`; `uk.help` gains `/language — English`. Temporarily keep `bot.js` working (`t = client.uk` merged with `owner`) so the Ukrainian bot tests stay green.
- [ ] **Step 4: Run** `npm test` — Expected: all pass.
- [ ] **Step 5: Commit** "Bot: client texts in Ukrainian and English, validation errors by key".

### Task 3: Bot language and English orders

**Files:**
- Modify: `site/lib/bot.js`, `site/lib/pricing.js`
- Test: Create `site/test/bot-en.test.js`; `site/test/pricing.test.js`; `site/test/bot-helpers.js` (`say(from, text, { language_code })` option)

**Interfaces:**
- Consumes: Task 1 store, Task 2 texts.
- Produces: `priceAt(now, config, lang = 'uk')` — `en` → `{ promo:false, uah:0, usd:Number(PRICE_USD) }`.

- [ ] **Step 1: Failing tests** (`bot-en.test.js`, at `PROMO` time unless said):
  - `/start en → name → code: $25 order, English texts, seller sends details` — order `{ lang:'en', amount_usd:25, amount_uah:0 }`; no Cyrillic in any text to CLIENT; owner card has `🇬🇧` and `$25`.
  - `language from Telegram`: `language_code:'en-GB'` → English welcome; `'uk-UA'`, `'ru'`, absent → Ukrainian with `безкоштовно`.
  - `payload is case-insensitive and survives @bot`: `/start EN`, `/start@WinAuditProBot en` → English.
  - `stored language beats language_code`: `/start en`, then `/start` with `language_code:'uk'` → English.
  - `/language mid-order resets to idle and switches`: after name in uk → `/language` → state idle, `lang:'en'`, reply English with `/start`.
  - `English after the promo still $25 and no jar`: `AFTER` → no jar link in texts, order created at once.
  - `English duplicate and too-many refusals are English`.
  - `rejection and license caption use the order language` (order en, client switched to uk after) — reject text English; license caption contains `Load license file…`.
  - `/stats shows dollars`.
  - `pricing.test.js`: `priceAt(PROMO, config, 'en')` → `{ promo:false, uah:0, usd:25 }`.
- [ ] **Step 2: Run** — Expected: FAIL.
- [ ] **Step 3: Implement** in `bot.js`: parse `/start <payload>`; `const lang = chat.lang ?? langFromCode(m.from?.language_code)`; `setLang` on payload and `/language`; texts `client[lang]`; price by `lang`; en after code → `createOrder(..., { amount_usd, lang:'en' })` then `acceptedUsd`; uk receipt path passes `receipt_msg`; rejection/license via `client[order.lang]`.
- [ ] **Step 4: Run** `npm test` — Expected: all pass, Ukrainian tests untouched except the button list (`['send:1','reject:1','msg:1']`).
- [ ] **Step 5: Commit** "Bot: English conversation with a $25 price and /language".

### Task 4: Owner ↔ client messaging

**Files:**
- Modify: `site/lib/bot.js`
- Test: Create `site/test/bot-relay.test.js`

- [ ] **Step 1: Failing tests:**
  - `owner writes to an English client`: click `msg:1` → owner state `await_message`, prompt has `№1`; owner text → CLIENT gets `Message from the seller about order #1:` then a `copy` of the owner's message; owner gets `Передано клієнту, заявка №1.`; owner state idle.
  - `owner sends a photo to a Ukrainian client without a jar` — header Ukrainian, `copy` call.
  - `client reply reaches the owner`: client text while idle with a new order → owner gets `Заявка №1 (@ivan) пише:` with `msg:1` button, then `copy(ADMIN, CLIENT, id)`; client gets `Passed on to the seller.` / `Передано продавцю.`
  - `client sticker is relayed` (`{ sticker:{ file_id:'s' } }`).
  - `no new order → hint, no relay` (only a sent order).
  - `relay goes to the newest new order`.
  - `stranger cannot press msg:` → `answerCallback` with `Недоступно`.
  - `/cancel ends await_message`.
  - `msg on a processed order` → `уже оброблено`, no state change.
  - `client blocked the bot` (`fail:['send','copy']`) → owner gets the not-delivered text.
  - `while the client is asked for a name, text is the name, not a relay`.
- [ ] **Step 2: Run** — Expected: FAIL.
- [ ] **Step 3: Implement.** Callback `msg:<id>` → `setChat(admin,{state:'await_message', order_id:id})`. In `onOwnerMessage`, after `/stats` and `/orders`: if `chat.state==='await_message'` and not a command → relay to `order.chat_id` (send header in `order.lang`, then `tg.copy(order.chat_id, admin, m.message_id)`), state idle. Client path: at the end of `onMessage`, non-command in idle → `lastNewOrder(chatId)` → owner header with button + `copy` + `passedOn`; otherwise hint.
- [ ] **Step 4: Run** `npm test` — Expected: all pass.
- [ ] **Step 5: Commit** "Bot: owner and client talk through the bot".

### Task 5: App links English users to the English page and bot

**Files:**
- Modify: `src/WinAudit.Core/Texts/en.json` (`product.contacts` → `Telegram bot: t.me/WinAuditProBot?start=en · website: winaudit.pages.dev/en/`), `tests/WinAudit.Core.Tests/EnglishMessagesTests.cs`, `tests/WinAudit.Core.Tests/Golden/en/*` (regenerated)

- [ ] **Step 1: Failing test** — in `EnglishMessagesTests` contacts test: `Assert.Contains("winaudit.pages.dev/en/", c); Assert.Contains("?start=en", c);`.
- [ ] **Step 2: Run** the core tests — Expected: that test FAILS.
- [ ] **Step 3: Change** `en.json`; regenerate the English golden files the way the golden test does (its update switch), diff shows only the contacts line.
- [ ] **Step 4: Run** core tests — Expected: all pass, Ukrainian golden unchanged.
- [ ] **Step 5: Commit** "App: English contacts point to the English page and bot".

### Task 6: English page, shared styles, language switch

**Files:**
- Create: `site/public/site.css`, `site/public/en/index.html`, `site/public/og-en.png`, `site/test/pages.test.js`
- Modify: `site/public/index.html`

- [ ] **Step 1: Failing tests** (`pages.test.js`, reads files, regex only):
  - `both pages use site.css and have no inline style block`.
  - `both pages link uk, en and x-default alternates` (`x-default` → `https://winaudit.pages.dev/en/`).
  - `English page: lang en, canonical /en/, og:image og-en.png, no Cyrillic in the visible text`.
  - `English page: Pro is $25, no promo line, JSON-LD Pro price 25 USD without priceValidUntil`.
  - `every bot link on the English page has ?start=en` and there is at least one.
  - `Ukrainian page: switch to /en/ and the English banner markup` (`id="en-banner"` hidden by default).
- [ ] **Step 2: Run** — Expected: FAIL.
- [ ] **Step 3: Extract styles.** Save the visible text of `index.html` (tags stripped) before; move `<style>` body to `site.css`; add `<link rel="stylesheet" href="/site.css">`; compare visible text after — only the new switch/banner text differs.
- [ ] **Step 4: Ukrainian additions** — hreflang links; `UA / EN` switch in the header (`EN` → `/en/`, click stores `localStorage.lang='en'`); banner `<div id="en-banner" hidden>` “This page is also available in English →” with ✕; script shows it when no `localStorage.lang` and no `navigator.languages` entry starts with `uk`/`ru`; ✕ stores `'uk'`.
- [ ] **Step 5: English page** — full translation per the spec's “Сайт” section (finding titles from the English catalog, `CRIT`/`WARN`/`CRITICAL`, `## How to check` text from `remediations/en/` firewall guide, SmartScreen “Windows protected your PC → More info → Run anyway”, app labels as in Task 2). Switch `UA` → `/` stores `'uk'`.
- [ ] **Step 6: og-en.png** — render a 1200×630 HTML mock of `og.png` with English words through Playwright at `deviceScaleFactor: 1`, look at it.
- [ ] **Step 7: Run** `npm test` — Expected: all pass.
- [ ] **Step 8: Screenshots** of `/` and `/en/` at 1280 and 390 wide (local static server), look at them, also with a non-Ukrainian browser language to see the banner.
- [ ] **Step 9: Commit** "Site: English page, shared styles and language switch".

### Task 7: README and end-to-end check

**Files:**
- Modify: `site/README.md`, `site/test/e2e.mjs`

- [ ] **Step 1: e2e English flow** — after the Ukrainian flow: `/start en` → name → code from a second client with a second code → order card has `$25`; owner `msg:2` → text → client gets the seller header; `GET /en/` is HTML with `lang="en"`.
- [ ] **Step 2: Run** `cd site && node test/e2e.mjs` — Expected: `e2e OK`.
- [ ] **Step 3: README** — English page and switch; bot language rules and `/language`; prices table with the English row; messaging button; migrations (folder, CI step, manual `npx wrangler d1 migrations apply winaudit --remote`); commands for English users via `setMyCommands` in the browser (default English list, `language_code=uk` and `ru` Ukrainian lists, with exact URLs using `<BOT_TOKEN>` placeholders); launch order (PR 22 → app release → this PR → commands).
- [ ] **Step 4: Run** `npm test` — Expected: all pass.
- [ ] **Step 5: Commit** "Site: README and end-to-end check for the English page and bot".
