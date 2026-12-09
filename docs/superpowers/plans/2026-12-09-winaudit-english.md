# Англійська версія WinAudit — план реалізації

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Один `WinAudit.exe` з українською й англійською: мова визначається за Windows, перемикається в налаштуваннях або `/lang:`, англійською є вікна, звіти, знахідки, політики й 45 інструкцій.

**Architecture:**
- Усі рядки живуть у `src/WinAudit.Core/Texts/uk.json` і `en.json` (EmbeddedResource). Клас `Texts` видає рядок за мовою й ключем з підстановками `{0}`.
- Правила створюють знахідки з ключем тексту й аргументами, а `RulesEngine` заповнює тексти потрібною мовою.
- Інструкції лежать у `remediations/uk|en/` і пакуються в один `remediations.bin` з ключами `uk/<id>` та `en/<id>`.
- Мова в ядрі передається явно (параметр, `ReportContext.Lang`) і за замовчуванням `"uk"`, тож наявні тести не міняються.

**Tech Stack:** C# (netstandard2.0 ядро, net48 WinForms), xUnit (net8.0), наявний `Json.Parse`.

**Spec:** `docs/superpowers/specs/2026-12-09-winaudit-english-design.md`

## Global Constraints

- **Мови:** коди `uk` і `en`, налаштування `auto|uk|en`. `auto`: `uk`, якщо `CurrentUICulture.TwoLetterISOLanguageName == "uk"`, інакше `en`. `/lang:` переважає налаштування.
- **Назви файлів:**
  - uk: `Короткий-звіт.html`, `Детальний-звіт.html`, на робочому столі `Короткий-звіт_<папка>.html`;
  - en: `Summary-report.html`, `Detailed-report.html`, `Summary-report_<папка>.html`;
  - `data.json` однаковий.
- **Незмінність української:** українські тексти після переробки байт у байт ті самі (golden-тести й порівняння дампу знахідок).
- **Інструкції:** команди PowerShell в `en` ідентичні `uk`; назви меню як в англійській Windows 10/11.
- **Англійська мова** — американська, прості слова. Дата в англійських звітах `d MMM yyyy HH:mm` з `CultureInfo.InvariantCulture` (`4 Dec 2026 14:27`).
- **Без нових залежностей.** Exe лишається одним файлом. Мережевих звернень немає.
- **Ліцензія:** формат файлу й код комп'ютера не змінюються. LicenseTool лишається українським.
- **Коміти:** `git -c user.name=winnerYuriy -c user.email=winnerYuriy@users.noreply.github.com commit`, з трейлерами.
- **Тест-команда ядра:** `dotnet test tests/WinAudit.Core.Tests -c Release`. Збірка програми: `dotnet build src/WinAudit -c Release`.

## Review Focus

1. Аргумент, який сам є текстом («та ще 3», «Продукт Microsoft», назва розділу), лишився українським в англійській знахідці. Очікування: `TextRef` перекладається. Тест у Task 6 і повний тест без кирилиці в Task 10.
2. Знахідка з кількома варіантами тексту під одним id (залежно від умов). Очікування: кожен варіант має свій ключ, українська незмінна. Дамп у Task 6–9.
3. Перемикання мови в налаштуваннях при відкритому головному вікні. Очікування: підписи оновлюються без перезапуску, позначки розділів не скидаються. Task 5.
4. Англійський рядок довший і обрізається в кнопці чи мітці. Очікування: кнопки з AutoSize, підписи переносяться; скриншоти англійського вікна в CI. Task 5.
5. Звіт, зроблений українською, відкривається з англійськими інструкціями (або навпаки). Очікування: звіт і інструкції завжди однієї мови (`ctx.Lang`). Task 11.

---

## Частина 1 — Основа (PR 1)

### Task 1: Мова і тексти

**Files:**
- Create: `src/WinAudit.Core/Texts/Texts.cs`, `src/WinAudit.Core/Texts/uk.json`, `src/WinAudit.Core/Texts/en.json`, `src/WinAudit.Core/Settings/LanguageChoice.cs`, `tests/WinAudit.Core.Tests/TextsTests.cs`
- Modify:
  - `src/WinAudit.Core/WinAudit.Core.csproj` (`EmbeddedResource Include="Texts\*.json" LogicalName="Texts.%(Filename).json"`);
  - `src/WinAudit.Core/Settings/AppSettings.cs` (`public string Language = LanguageChoice.Auto;`);
  - `SettingsStore.cs` (зберігати і читати `language`);
  - `src/WinAudit.Core/Scan/CommandLine.cs` (`/lang:uk|en` → `public string Lang`, помилка для іншого значення; Usage);
  - `CommandLineTests.cs`.

**Interfaces — Produces:**
- `LanguageChoice` з константами `Auto="auto"`, `Uk="uk"`, `En="en"`:
  - `Normalize(string) -> string` — невідоме значення стає `auto`;
  - `Resolve(string choice, string uiTwoLetter) -> "uk"|"en"`.
- `Texts`:
  - `Get(string lang, string key, params object[] args) -> string` — `string.Format(CultureInfo.InvariantCulture, …)`; аргумент `TextRef` спершу перекладається тією ж мовою;
  - `Has(lang, key)`, `Keys(lang) -> IReadOnlyCollection<string>`;
  - `Texts.Strict` (bool, у тестах true): відсутній ключ кидає `KeyNotFoundException`, інакше повертає сам ключ.
- `TextRef(string key, params object[] args)` — текст, перекладений під час `Get`.

- [ ] **Step 1: Тести:**
  - `Resolve("auto","uk")=="uk"`, `Resolve("auto","ru")=="en"`, `Resolve("auto","en")=="en"`, `Resolve("en","uk")=="en"`, `Resolve("uk","de")=="uk"`;
  - `Normalize("xx")=="auto"`;
  - `Texts.Get` з `{0}` і з `TextRef` в аргументі;
  - **паритет:** `Keys("uk")` і `Keys("en")` однакові;
  - **підстановки:** для кожного ключа множина `{n}` однакова в обох мовах;
  - `en.json` без кириличних символів;
  - відсутній ключ при `Strict` → виняток;
  - settings round-trip `Language="en"`;
  - `CommandLine.Parse("/scan:all /lang:en").Lang=="en"`, `/lang:fr` → помилка.
- [ ] **Step 2:** `dotnet test …` — FAIL (немає типів).
- [ ] **Step 3:** Реалізувати. Почати `uk.json`/`en.json` з одного ключа `app.name` («WinAudit»), щоб тести паритету мали дані.
- [ ] **Step 4:** Тести — PASS, увесь набір зелений.
- [ ] **Step 5: Commit** «Texts catalog and language choice».

### Task 2: Еталони українських звітів (до переробки)

**Files:**
- Create: `tests/WinAudit.Core.Tests/GoldenReportTests.cs`, `tests/WinAudit.Core.Tests/Golden/uk/{client-lite.html,client-pro.html,tech-pro.html,data.json}`

**Що робить тест:** будує звіти для `owner-pc.json` (`RulesEngine.Evaluate(s, new DateTime(2026,12,4))`; ctx: client «Іваненко», `AppVersion "0.1.0"`; Pro з `LicensedTo "Test User"` і порожнім `RemediationPack`) і порівнює з файлами. Якщо `WINAUDIT_UPDATE_GOLDEN=1`, тест переписує файли.

- [ ] **Step 1:** Написати тест, згенерувати файли з `WINAUDIT_UPDATE_GOLDEN=1` на поточному коді. Без змінної — PASS.
- [ ] **Step 2: Commit** «Golden Ukrainian reports before localization». Далі ці файли не змінюються до кінця плану, якщо не прописано ruling.

### Task 3: Звіти й вивід через тексти

**Files:**
- Modify:
  - `Reports/Html.cs`, `ClientReportBuilder.cs`, `TechReportBuilder.cs`, `ReportContext.cs` (`public string Lang = "uk";`, `MachineLabel` — `ПК-****` / `PC-****`);
  - `Remediations/GuideMarkdown.cs` (`ToHtml(string markdown, string lang = "uk")`, кнопка «Копіювати»/«Copy»);
  - `Output/ReportWriter.cs`:
    - `ClientFileName(lang)`, `TechFileName(lang)`, `ReportsDirName(lang)` («Звіти» / «Reports»);
    - `CopyClientToDesktop(path, desktop, folder, lang = "uk")`;
    - константи лишаються для uk;
  - `Model.cs` (`ScanResult.Language`, у JSON `"language"`, `Write` додає поле, лише якщо не null — golden data.json незмінний);
  - `Scan/ScanOrchestrator.cs` (помилки таймауту і скасування — ключі; чинні константи лишаються як uk);
  - `uk.json`, `en.json`.
- Test: `tests/WinAudit.Core.Tests/EnglishReportTests.cs`

**Interfaces — Produces:** `ReportContext.Lang`, `ReportWriter.ClientFileName(string lang)`, `TechFileName(string lang)`, `ReportsDirName(string lang)`, `GuideMarkdown.ToHtml(md, lang)`.

- [ ] **Step 1: Тести англійських звітів** (`ctx.Lang = "en"`):
  - `<html lang="en">`;
  - є «Needs attention», «Looks fine», «What can happen», «What to do» (точні рядки — ключі `report.*`, тест бере їх з `Texts.Get("en", …)` і перевіряє, що вони без кирилиці й присутні);
  - дата `4 Dec 2026 14:27`;
  - `ReportWriter.ClientFileName("en")=="Summary-report.html"`, `TechFileName("en")=="Detailed-report.html"`;
  - `GuideMarkdown.ToHtml("```powershell\nx\n```","en")` містить `>Copy<`.
- [ ] **Step 2:** FAIL.
- [ ] **Step 3:** Перенести рядки обрамлення звітів (заголовки, підписи оцінки, «Що в порядку», підвал, ім'я ліцензіата, коментар, «ПК-****» тощо) у `texts` дослівно. Англійські відповідники написати.
- [ ] **Step 4:** PASS. **Golden uk без змін**, увесь набір зелений.
- [ ] **Step 5: Commit** «Reports and output files in both languages».

### Task 4: Ліцензія, продукт, командний рядок

**Files:**
- Modify:
  - `Licensing/LicenseValidator.cs` (повідомлення через `Texts`, `Validate(…, string lang = "uk")`);
  - `Licensing/LicenseHelp.cs` (`SettingsHint(bool isPro, string storedPath, string lang = "uk")`);
  - `Licensing/ProductInfo.cs` (`Contacts(string lang)`; `PurchaseContacts` лишається як `Contacts("uk")`);
  - `OsGuard.cs`, `Scan/CommandLine.cs` (Usage/помилки за `lang`);
  - відповідні тести (+ англійські варіанти).
- Без змін: `MachineCode`, `LicenseIssuer`, `LicenseJournal`, LicenseTool.

- [ ] **Step 1: Тести:**
  - `ProductInfo.Contacts("en")` містить `t.me/WinAuditProBot` і `winaudit.pages.dev`, без кирилиці;
  - `LicenseValidator` англійською: повідомлення без кирилиці (Pro, чужий ПК, підпис);
  - `LicenseHelp.SettingsHint(…, "en")` без кирилиці.
  Українські тести не змінюються.
- [ ] **Step 2:** FAIL. **Step 3:** реалізувати. **Step 4:** PASS, увесь набір.
- [ ] **Step 5: Commit** «License, product and command-line messages in both languages».

### Task 5: Вікна програми і перемикач мови

**Files:**
- Modify:
  - `src/WinAudit/AppInfo.cs` (`public static string Lang` — з налаштувань і `/lang`, змінюється з налаштувань);
  - `Program.cs`, `MainForm.cs`, `SettingsForm.cs` (комбо «Мова / Language»: «Автоматично (за Windows) / Українська / English»), `Controls.cs`, `ScanService.cs`, `PowerShellCheck.cs`, `LicenseService.cs` (мова в повідомленнях і ctx), `uk.json`, `en.json`;
  - `.github/workflows/build.yml`.

**Поведінка:**
- `MainForm.ApplyTexts()` встановлює всі підписи з `Texts.Get(AppInfo.Lang, …)`. Викликається при створенні вікна і після закриття налаштувань, якщо мова змінилась. Позначки розділів зберігаються.
- `ScanService` передає `AppInfo.Lang` у `RulesEngine.Evaluate`, `ctx.Lang`, `scan.Language`, назви файлів, копію на робочий стіл.
- Кнопки й мітки, де англійський текст довший, — `AutoSize`/перенесення.

- [ ] **Step 1:** Перенести рядки вікон у `texts` (ключі `ui.main.*`, `ui.settings.*`, `ui.msg.*`), додати англійські.
- [ ] **Step 2:** `dotnet build src/WinAudit -c Release` — без помилок і нових попереджень. `dotnet test …` — увесь набір зелений (паритет ключів).
- [ ] **Step 3: CI:**
  - smoke-тест запускається двічі: `/lang:uk` (чекає `Короткий-звіт.html`) і `/lang:en` (чекає `Summary-report.html`, `<html lang="en">`);
  - скриншоти вікна з `/lang:en`, як для світлої й темної тем (якщо крок скриншотів приймає аргументи — додати мову).
- [ ] **Step 4: Commit** «App windows in both languages, language switch in settings».
- [ ] **Step 5:** Push, PR «Англійська версія, частина 1: основа». Перевірити CI.

## Частина 2 — Знахідки, розділи, політики (PR 2)

### Task 6: Тексти знахідок через ключі

**Files:**
- Modify:
  - `Rules/IRule.cs`:
    - `R.F(string id, Severity sev, string detail, IEnumerable<object> evidence = null, params object[] args)` — текстовий ключ = id;
    - `R.FK(string id, string textKey, Severity sev, string detail, IEnumerable<object> evidence = null, params object[] args)` — для варіантів;
    - `R.Ok(id, detail, evidence, args)` і `R.OkK`;
    - `R.Join` повертає `TextRef("common.list", …)` з «та ще {n}» / «and {n} more»;
    - `FriendlyProduct` за порожнього імені повертає `TextRef("common.msProduct")`.
  - `Model.cs`: `Finding.TextKey`, `Finding.TextArgs` (не серіалізуються).
  - `RulesEngine.cs`: `Evaluate(scan, now, string lang = "uk")` після правил заповнює `Client.Title/Risk/Action` з `<textKey>.title|risk|action` (risk/action — якщо ключ є).
  - `SectionCatalog.cs`: назви й описи розділів — `section.<id>.title|desc`; `SectionInfo.Title`/`Description` стають методами `Title(lang)`/`Description(lang)` або властивостями uk + методами en. Оновити місця використання.
  - `Policies/PolicyCatalog.cs` і `PoliciesRules` — не тут (Task 9).
- Test: `tests/WinAudit.Core.Tests/RuleTextsTests.cs`

**Тимчасова перевірка незмінності (не комітиться):**
1. До переробки додати в `RulesEngine.Evaluate` запис кожної знахідки (`id|title|risk|action`) у файл зі змінної `WINAUDIT_TEXT_DUMP`. Прогнати весь набір → `dump-before.txt` (sort -u).
2. Після кожного Task 6–9 той самий хук → `dump-after.txt`.
3. `diff` має бути порожнім. Хук прибирається перед комітом.

- [ ] **Step 1: Тести:**
  - `R.Join` з 7 елементами в `en` → «…, and 2 more»;
  - знахідка з `TextRef`-аргументом в `en` без кирилиці;
  - **покриття ключів:** кожен `textKey`, використаний у знахідках з усіх наявних тестових сценаріїв, має `.title` в обох мовах.
- [ ] **Step 2:** FAIL.
- [ ] **Step 3:** Інфраструктура + `SectionCatalog`. Правила ще зі старими текстами: старий `F(id, sev, title, risk, action, detail, evidence)` тимчасово лишається як `FText`, щоб міграція йшла по файлу.
- [ ] **Step 4:** PASS, golden uk без змін.
- [ ] **Step 5: Commit** «Finding texts by key, sections in both languages».

### Task 7: Міграція правил: License, Protection, Updates, Firewall

- [ ] Для кожного файлу:
  - кожен `R.F`/`R.Ok` з українськими рядками перенести в `uk.json` дослівно (конкатенації стають шаблонами `{0}`), додати англійські;
  - `FText` у файлі більше не використовується.
- [ ] Дамп до/після — порожній diff. Golden — без змін. Увесь набір зелений.
- [ ] **Commit** «Rule texts: license, protection, updates, firewall».

### Task 8: Міграція правил: Network, Accounts, System, Autostart, Software

- [ ] Те саме, що в Task 7.
- [ ] **Commit** «Rule texts: network, accounts, system, autostart, software».

### Task 9: Політики

- [ ] Тексти `PolicyCatalog` (назви, пояснення, групи) і `PoliciesRules` → ключі `policy.*`. `R.FText` видалити.
- [ ] Дамп diff порожній, golden без змін.
- [ ] **Commit** «Policy catalog texts in both languages».

### Task 10: Перевірка англійської повністю

- [ ] **Тест:** для `owner-pc.json` і всіх сценаріїв правил з тестів англійський `client.title/risk/action` без кирилиці. Короткий звіт `en` без кирилиці, крім даних машини: ім'я ПК, назви програм з фікстури (їх тест вирізає за списком значень фікстури).
- [ ] **Golden en:** `Golden/en/*` згенерувати і закомітити (для майбутніх змін).
- [ ] **Commit** «English findings: full check and golden files». Push, PR «Англійська версія, частина 2: знахідки й політики».

## Частина 3 — Інструкції (PR 3)

### Task 11: Інструкції за мовою

**Files:**
- Move: `remediations/*.md` (крім `README.md`) → `remediations/uk/`
- Modify:
  - `Remediations/RemediationPack.cs` (`Get(string lang, string findingId)`; `Build` приймає ключі `uk/<id>`, `en/<id>`);
  - `tools/WinAudit.LicenseTool/Commands.cs` (`pack --src remediations` збирає `uk/*.md` і `en/*.md`; якщо `en` немає — тільки uk);
  - `TechReportBuilder` (`ctx.Guides.Get(ctx.Lang, id)`);
  - `remediations/README.md`, `RemediationFilesTests.cs`, `RemediationTests.cs`, `LicenseToolTests.cs`.

- [ ] **Step 1: Тести:**
  - пакування з `uk/a.md` і `en/a.md` → `Get("en","a")` англійський, `Get("uk","a")` український;
  - звіт `en` з Pro бере англійську інструкцію;
  - `RemediationFilesTests`:
    - для кожного `en/<id>.md` є `uk/<id>.md`;
    - блоки ```powershell попарно однакові (порядок і текст);
    - `RequiredBeforeStarting` має англійські фрази для кожного id (поки `en` порожня, тест пропускає відсутні — повне покриття в Task 14).
- [ ] **Step 2:** FAIL. **Step 3:** реалізувати, перенести файли. **Step 4:** PASS.
- [ ] **Step 5: Commit** «Guides by language».

### Task 12–14: Переклад 45 інструкцій (по ~15)

Правила перекладу:
- Структура (`##` заголовки, списки, блоки) та сама. Команди символ у символ.
- Назви меню й кнопок як в англійській Windows 10/11.
- Попередження «Before you start» з тим самим змістом.

- [ ] **Task 12:** `acc.*`, `auto.*`, `br.*`, `fw.*`. Тести зелені. Commit.
- [ ] **Task 13:** `lic.*`, `net.*`, `pol.*`. Тести зелені. Commit.
- [ ] **Task 14:** `prot.*`, `sw.*`, `sys.*`, `upd.*` + `AllWarningFindingsHaveGuides`/критичні — для обох мов. `RequiredBeforeStarting` — англійські фрази для всіх. Commit. Push, PR «Англійська версія, частина 3: інструкції».

## Фінал

Перегляд усієї гілки. Підсумок для власника: три PR, що перевірити в англійському вікні (скриншоти з CI), що реліз англійської версії — разом з англійським ботом і сайтом.
