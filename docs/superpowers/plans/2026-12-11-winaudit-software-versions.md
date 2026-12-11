# Застарілі та вразливі версії програм — план реалізації

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Розділ «Програми» знаходить вразливі, застарілі й непідтримувані версії поширених програм за підписаною таблицею версій: вбудованою в `.exe` або (Pro, за галочкою) завантаженою з `winaudit.pages.dev/versions.json`.

**Architecture:**
- Скрипт Node `site/tools/versions.mjs` зводить каталог (`site/versions/catalog.json`) з останніми версіями з winget і API браузерів, після чого підписує результат ECDSA P-256. Його запускають `deploy-site` (щодня) і `release` (вшиває файл у `.exe`).
- Ядро (`WinAudit.Core/Versions`) перевіряє підпис, вибирає таблицю (онлайн чи вбудовану) і порівнює версії; правила й звіти читають вибір із `ScanResult.Versions`.
- Застосунок лише завантажує файл (`VersionDownloader`) і передає його ядру.

**Tech Stack:**
- C# netstandard2.0 / net48, LangVersion 7.3, xUnit;
- Node 22 (`node:test`, `node:crypto`, без залежностей);
- PowerShell 5.1, Pester 5;
- GitHub Actions, Cloudflare Pages.

**Spec:** `docs/superpowers/specs/2026-12-11-winaudit-software-versions-design.md`

## Global Constraints

- Програма за замовчуванням нічого не надсилає. Мережевий запит лише коли водночас: Pro, `AppSettings.OnlineVersionCheck == true` і вибрано розділ `software`.
- Запит: `https://winaudit.pages.dev/versions.json`, без параметрів, TLS 1.2, системний проксі з обліковими даними за замовчуванням, тайм-аут 5 с, не більше 1 МБ.
- Формат файла: `{"payload":"<base64 байтів JSON>","signature":"<base64 r||s>"}`. ECDSA P-256 / SHA-256, підпис IEEE P1363 (у Node `dsaEncoding: 'ieee-p1363'`).
- Публічний ключ таблиці — `VersionKeys.PublicKey`, base64(X‖Y) 64 байти (формат як у `LicenseKeys.PublicKey`). Секрет GitHub `VERSIONS_SIGNING_KEY` = base64(d‖X‖Y) 96 байт. Ключ ліцензій не використовується.
- Онлайн-таблиця приймається лише якщо: підпис правильний, `generated` ≥ `generated` вбудованої таблиці, `generated` ≤ зараз + 1 доба.
- Висновки:
  - `sw.vulnerable` — Warning (версія < minSafe);
  - `sw.endOfLife` — Warning (дата endOfLife минула);
  - `sw.outdated.browser` — Warning (браузер, версія < latest, минуло > `outdatedAfterDays`, за замовчуванням 30);
  - `sw.outdated` — Info (решта, за замовчуванням 14 днів);
  - `sw.versions.stale` — Info (таблиці > 60 днів).
- Одна програма — не більше одного висновку, найважчого. Нерозбірна версія не дає висновку.
- `minSafe` лише для дірок із CISA KEV. Початкові значення: WinRAR 7.13 (CVE-2025-8088), 7-Zip 24.09 (CVE-2025-0411).
- Skype має `endOfLife` 2025-05-05.
- iFOBS, засоби ІІТ, 1С/BAS не додаються.
- Тексти uk/en з однаковими ключами. Англійські тексти без кирилиці.
- Коміти: `git -c user.name=winnerYuriy -c user.email=winnerYuriy@users.noreply.github.com commit`, повідомлення закінчується рядками `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>` і `Claude-Session: https://claude.ai/code/session_0199VjdYUB31HvZsmXwxCekG`.
- Приватні ключі (крім тестового ключа в тестах) не потрапляють у репозиторій.

## Review Focus

1. **Помилковий або «важкий» шаблон розпізнавання в підписаному файлі.** Програма пропускає такий запис і не падає (regex з тайм-аутом). Тест: Task 3, `Evaluate_BadPattern_SkipsEntry`.
2. **Одна програма встановлена кілька разів** (32 і 64 біти, кілька профілів). Програма дає один статус, найгірший. Тест: Task 3, `Evaluate_DuplicateInstalls_WorstWins`.
3. **Правильний підпис, але зламаний вміст** (немає `programs`, погана дата). `Load` повертає помилку `format`, без винятку. Тест: Task 1, `Load_SignedButMalformed_FormatError`.
4. **Замість файла прийшла HTML-сторінка** (Wi-Fi з авторизацією, проксі). Програма бере вбудовану таблицю з причиною `format`. Тест: Task 2, `Choose_HtmlInsteadOfJson_FallsBack`.
5. **Годинник ПК відстає** (дата раніше за `latestSince`). Висновку «застаріла» немає, і програма не падає. Тест: Task 3, `Evaluate_ClockBeforeLatestSince_NoOutdated`.

---

### Task 1: Версії та підписана таблиця в ядрі

**Files:**
- Create: `src/WinAudit.Core/Versions/VersionNumber.cs`, `src/WinAudit.Core/Versions/VersionTable.cs`, `src/WinAudit.Core/Versions/VersionKeys.cs`
- Test: `tests/WinAudit.Core.Tests/VersionTableTests.cs`

**Interfaces:**
- Produces:
  - `public static class VersionNumber { static int[] Parse(string s); static int? Compare(string a, string b, int parts = 0); }`
    - `Parse` відкидає усе від першого `(` або пробілу після цифр і провідне `v`;
    - повертає null, якщо лишилось не `\d+(\.\d+)*`;
    - `parts > 0` порівнює лише перші N частин; відсутні частини — 0;
    - null, якщо будь-яка версія нерозбірна.
  - `public sealed class VersionProgram`:
    - поля `Id, Name, Match, Publisher, Category, Latest, MinSafe, MinSafeCve`;
    - `Dictionary<string,string> MinSafeNote` (lang → текст);
    - `DateTime? LatestSince, EndOfLife`;
    - `int OutdatedAfterDays`;
    - `Severity OutdatedSeverity`;
    - `int Parts`.
  - `public sealed class VersionTable { DateTime Generated; List<VersionProgram> Programs; static VersionTableLoad Load(string fileText, string publicKey); }`
  - `public sealed class VersionTableLoad { VersionTable Table; string Error; }`. `Error` ∈ `notConfigured` (порожній ключ), `format`, `signature`.
  - `public static class VersionKeys { const string PublicKey = ""; const string Url = "https://winaudit.pages.dev/versions.json"; }`
  - Поля payload (JSON):
    - `generated` (ISO UTC);
    - `programs[]`: `id, name, match, publisher, category, latest, latestSince` (yyyy-MM-dd), `minSafe{version,cve,note{uk,en}}`, `endOfLife` (yyyy-MM-dd), `outdatedAfterDays`, `outdatedSeverity` (`warning`|`info`), `parts`.
  - Значення за замовчуванням: `outdatedAfterDays` 14; `outdatedSeverity` warning для `category == "browser"`, інакше info.

- [ ] **Step 1: Write the failing tests** у `VersionTableTests.cs`. Тестовий ключ — пара P-256, згенерована в тесті через `LicenseIssuer.NewKeyPair()`; підпис через `ECDsa.SignData(bytes, SHA256)`. Окремий хелпер `Sign(payloadJson, ECParameters)` → текст файла.
  - `Parse_StripsSuffixes`: `Parse("6.2.11 (52286)")` == {6,2,11}; `Parse("v1.2")` == {1,2}; `Parse("abc")` == null.
  - `Compare_PadsZeros`: `Compare("24.09","24.9.0") == 0`; `Compare("7.13","7.2") > 0`; `Compare("6.3.11.60501","6.3.11 (60501)",3) == 0`; `Compare("x","1") == null`.
  - `Load_ValidFile_ReadsPrograms`: generated, 1 програма з усіма полями, `MinSafeNote["en"]`, `OutdatedSeverity` за замовчуванням для браузера — Warning.
  - `Load_TamperedPayload_SignatureError`: змінити 1 байт у payload → `Error == "signature"`. Те саме для чужого ключа.
  - `Load_BrokenBase64OrEmpty_FormatError`: `""`, `"<html>"`, `{"payload":"!!"}` → `format`.
  - `Load_SignedButMalformed_FormatError`: правильний підпис над `{"programs":5}` і над `{"generated":"bad","programs":[]}` → `format`.
  - `Load_EmptyKey_NotConfigured`.
- [ ] **Step 2: Run** `timeout 400 dotnet test tests/WinAudit.Core.Tests -c Release --filter VersionTableTests`. Expected: build FAIL (типи відсутні).
- [ ] **Step 3: Implement** три файли. Перевірка — `LicenseFormat.PublicKey(text)` + `VerifyData(bytes, sig, SHA256)`; JSON через наявний `Json.Parse` і `Facts`. Будь-який виняток розбору → `format`.
- [ ] **Step 4: Run** той самий фільтр. Expected: PASS.
- [ ] **Step 5: Commit** `feat(core): signed software version table`.

### Task 2: Вибір таблиці та правило «коли можна в мережу»

**Files:**
- Create: `src/WinAudit.Core/Versions/VersionTableChooser.cs`
- Modify: `src/WinAudit.Core/Model.cs` (`ScanResult.Versions` і запис у JSON)
- Test: `tests/WinAudit.Core.Tests/VersionChooserTests.cs`

**Interfaces:**
- Consumes: `VersionTable.Load`.
- Produces:
  - `public sealed class VersionTableChoice : IJsonWritable { VersionTable Table; string Source; DateTime? Generated; string Reason; }`
    - `Source` ∈ `online|embedded|none`;
    - `Reason` ∈ null|`network|format|signature|older|future|notConfigured`;
    - JSON: `{"source","generated","reason"}`, без самої таблиці.
  - `public static class VersionTableChooser { static VersionTableChoice Choose(string embeddedText, Func<string> fetchOnline, string publicKey, DateTime nowUtc); }`
    - `fetchOnline == null` означає, що мережа заборонена;
    - виняток із `fetchOnline` → `network`.
  - `public static class OnlineVersionPolicy { static bool Allowed(bool isPro, bool setting, ICollection<string> sections); }`
  - `ScanResult.Versions` (VersionTableChoice, може бути null). `ScanResult.Write` додає `"versionTable"` лише коли не null.

- [ ] **Step 1: Write the failing tests:**
  - `Policy_LiteNeverAllowed` — `Allowed(false,true,{"software"})` == false.
  - `Policy_ProWithoutSetting_NotAllowed`, `Policy_ProWithoutSoftwareSection_NotAllowed`, `Policy_ProSettingSoftware_Allowed`.
  - `Choose_NoFetch_UsesEmbedded` — лічильник викликів fetch == 0, `Source == "embedded"`, `Reason == null`.
  - `Choose_ValidNewerOnline_UsesOnline` — fetch викликано рівно 1 раз.
  - `Choose_OnlineOlder_FallsBack` — `Reason == "older"`.
  - `Choose_OnlineFuture_FallsBack` — generated = now + 2 доби → `future`; now + 12 год приймається.
  - `Choose_FetchThrows_FallsBack` — `network`.
  - `Choose_HtmlInsteadOfJson_FallsBack` — `format`.
  - `Choose_NoEmbeddedAndNoOnline_None` — `Source == "none"`.
  - `Choose_EmptyKey_NoneNotConfigured`.
  - `ScanJson_HasVersionTable` — серіалізований ScanResult містить `"versionTable"` з `"source":"online"`; без Versions цього ключа немає.
- [ ] **Step 2: Run** `--filter VersionChooserTests`. Expected: build FAIL.
- [ ] **Step 3: Implement.** Невалідна вбудована таблиця, але валідна онлайн → online. Вбудованої немає (null/порожній текст) → онлайн-таблиця без перевірки «older».
- [ ] **Step 4: Run.** Expected: PASS.
- [ ] **Step 5: Commit** `feat(core): choose embedded or online version table`.

### Task 3: Порівняння програм, висновки, тексти й інструкції

**Files:**
- Create: `src/WinAudit.Core/Versions/SoftwareVersions.cs`, `src/WinAudit.Core/Rules/VersionRules.cs`
- Modify: `src/WinAudit.Core/Rules/RulesEngine.cs` (реєстрація `VersionRules` після `SoftwareRules`); `src/WinAudit.Core/Texts/uk.json`, `en.json`
- Create: `remediations/uk|en/sw.vulnerable.md`, `sw.endOfLife.md`, `sw.outdated.browser.md`
- Test: `tests/WinAudit.Core.Tests/VersionRulesTests.cs`

**Interfaces:**
- Consumes: `ScanResult.Versions`, `VersionNumber.Compare`, дані `software.programs[]` (`name, version, publisher, scope`).
- Produces:
  - `public sealed class ProgramStatus { VersionProgram Program; string Installed; string Scope; string Status; }`. `Status` ∈ `vulnerable|endOfLife|outdated|current|unknown`.
  - `public static class SoftwareVersions { static List<ProgramStatus> Evaluate(ScanResult scan, DateTime now); }`
    - матчинг `Regex.IsMatch(name, Match, IgnoreCase, 200 мс)` і (якщо задано) `Publisher`;
    - кілька збігів одного `Id` → найгірший статус: `vulnerable > endOfLife > outdated > unknown > current`.
  - Висновки (ids — як у Global Constraints). Аргументи текстів: `{0}` — список «Назва версія» через `R.Join`. Для `sw.vulnerable` у Tech.Detail додаються CVE і примітка мовою звіту.
  - `sw.versions.stale`: `{0}` = дата таблиці `dd.MM.yyyy`.
  - Ключі текстів (uk/en): `<id>.title/.risk/.action` для 5 ids; `report.versions.online`, `report.versions.embedded`, `report.versions.none` (з `{0}` = дата); `report.versions.table.*` (Task 4); `section.software.desc` оновити (згадка перевірки версій).

- [ ] **Step 1: Write the failing tests.** Хелпер будує ScanResult із секцією `software` і `Versions` (таблиця в коді, без підпису). Тести:
  - `Evaluate_VulnerableWinRar` — WinRAR 7.01, minSafe 7.13 → `sw.vulnerable` Warning.
  - `Evaluate_EndOfLifeSkype` — EndOfLife 2025-05-05, now 2026-12-11 → `sw.endOfLife`.
  - `Evaluate_BrowserOutdatedAfter30Days` — LatestSince = now−30 → немає висновку; now−31 → `sw.outdated.browser` Warning.
  - `Evaluate_OtherOutdatedIsInfo` — 7-Zip 26.05 < latest 26.06, LatestSince now−15 → `sw.outdated` Info.
  - `Evaluate_WorstFindingPerProgram` — версія < minSafe і < latest → тільки `sw.vulnerable`.
  - `Evaluate_DuplicateInstalls_WorstWins` — Chrome у HKLM актуальний + у профілі старий → один статус `outdated`.
  - `Evaluate_UnparsableVersion_NoFinding` — версія `"dev"` → статус `unknown`, висновків 0.
  - `Evaluate_BadPattern_SkipsEntry` — `Match = "("` поряд із нормальним записом → нормальний працює, виняток не летить.
  - `Evaluate_ClockBeforeLatestSince_NoOutdated` — now раніше за LatestSince → без `sw.outdated*`.
  - `Evaluate_StaleTable` — Generated = now−61 → `sw.versions.stale` Info; now−60 → немає.
  - `Evaluate_NoVersions_Silent` — `scan.Versions == null` → 0 висновків `sw.*` від VersionRules.
  - `Evaluate_VulnerableEnglishHasNoCyrillic`.
- [ ] **Step 2: Run** `--filter VersionRulesTests`. Expected: build FAIL.
- [ ] **Step 3: Implement** `SoftwareVersions` і `VersionRules`, тексти uk/en, шість інструкцій. У кожній інструкції шість заголовків і PowerShell-блок лише з читанням (наприклад, пошук версії в `Uninstall`). Без завантажень і без прямих посилань на інсталятори, лише назви офіційних сайтів.
- [ ] **Step 4: Run** повний `timeout 400 dotnet test tests/WinAudit.Core.Tests -c Release`. Expected: усі PASS, зокрема `AllWarningFindingsHaveGuides`, `EveryRuleKey_HasTitleInBothLanguages` і золоті звіти (без `Versions` вони не змінюються).
- [ ] **Step 5: Commit** `feat(core): findings for vulnerable, outdated and unsupported programs`.

### Task 4: Звіти

**Files:**
- Modify: `src/WinAudit.Core/Reports/ClientReportBuilder.cs`, `src/WinAudit.Core/Reports/TechReportBuilder.cs`, тексти uk/en
- Test: `tests/WinAudit.Core.Tests/VersionReportTests.cs`

**Interfaces:**
- Consumes: `ScanResult.Versions`, `SoftwareVersions.Evaluate`.
- Produces: рядок `<p class="muted">` перед footer короткого звіту і розділ-таблиця в детальному звіті (`report.versions.table.title`, колонки `program/installed/latest/minSafe/status`, статуси `report.versions.status.<status>`).

- [ ] **Step 1: Write the failing tests:**
  - `Client_ShowsOnlineSourceAndDate` — містить «Таблиця версій програм від 11.12.2026 (онлайн)».
  - `Client_English_ShowsEmbedded` — містить «(built into the program)».
  - `Client_NoVersions_NoLine` — без `Versions` рядка немає.
  - `Tech_ListsRecognizedPrograms` — рядок «7-Zip» з установленою, останньою і мінімальною версією та статусом.
- [ ] **Step 2: Run** `--filter VersionReportTests`. Expected: FAIL.
- [ ] **Step 3: Implement.** Для `Source == "none"` короткий звіт пише `report.versions.none` («Таблиця версій недоступна — версії програм не перевірялись»). Рядок і таблиця з'являються лише коли розділ `software` виконано.
- [ ] **Step 4: Run** повний набір ядра. Expected: PASS, золоті без змін.
- [ ] **Step 5: Commit** `feat(reports): version table source and program versions`.

### Task 5: Налаштування, завантаження і хід перевірки в застосунку

**Files:**
- Modify: `src/WinAudit.Core/Settings/AppSettings.cs`, `SettingsStore.cs`, `src/WinAudit/SettingsForm.cs`, `src/WinAudit/ScanService.cs`, `src/WinAudit/WinAudit.csproj`, тексти uk/en
- Create: `src/WinAudit/VersionDownloader.cs`
- Test: `tests/WinAudit.Core.Tests/SettingsAndWriterTests.cs` (доповнити)

**Interfaces:**
- Consumes: `OnlineVersionPolicy.Allowed`, `VersionTableChooser.Choose`, `VersionKeys`.
- Produces:
  - `AppSettings.OnlineVersionCheck` (bool, false); у `settings.json` ключ `onlineVersionCheck`;
  - `VersionDownloader.Download() -> string`, кидає виняток при будь-якій помилці або розмірі > 1 МБ;
  - ресурс `Versions.json` з `..\..\artifacts\versions.json` (`Condition="Exists(...)"`).

- [ ] **Step 1: Write the failing tests:**
  - `Settings_OnlineVersionCheckDefaultsFalse`;
  - `Settings_OnlineVersionCheckRoundTrips`;
  - `Settings_OldFileWithoutFieldLoads`.
- [ ] **Step 2: Run** `--filter SettingsAndWriterTests`. Expected: FAIL.
- [ ] **Step 3: Implement:**
  - поле і збереження;
  - **SettingsForm:** галочка `settings.onlineVersions` з підказкою `settings.onlineVersions.tip`; у Lite `Enabled = false` і текст `settings.onlineVersions.proOnly`;
  - **VersionDownloader:** `HttpWebRequest`, `ServicePointManager.SecurityProtocol |= Tls12`, `Proxy = WebRequest.GetSystemWebProxy()` з `DefaultCredentials`, `Timeout = ReadWriteTimeout = 5000`;
  - **ScanService:** ліцензія читається до перевірки; `Task.Run(() => VersionTableChooser.Choose(embedded, allowed ? VersionDownloader.Download : null, VersionKeys.PublicKey, DateTime.UtcNow))` стартує до `ScanOrchestrator.Run`; результат кладеться в `scan.Versions` до `RulesEngine.Evaluate`.
- [ ] **Step 4: Run** тести ядра і `timeout 400 dotnet build src/WinAudit -c Release`. Expected: PASS, 0 помилок.
- [ ] **Step 5: Commit** `feat(app): online version check setting and download`.

### Task 6: Збір програм із профілів користувачів (PowerShell)

**Files:**
- Modify: `checks/software.ps1`, `tests/checks/Checks.Tests.ps1`

**Interfaces:**
- Produces: кожен елемент `programs[]` має `scope`: `HKLM`, `HKCU` або `HKU:<SID>`. Ключі HKU — лише завантажені профілі `S-1-5-21-*` без `_Classes`, крім SID поточного користувача (його дає HKCU). Без дублів (за `name+version+scope`).

- [ ] **Step 1: Write the failing Pester test** `It 'software programs carry a scope'`. Кожен елемент `programs` має непорожнє `scope`, що відповідає `^(HKLM|HKCU|HKU:S-1-5-21-[\d-]+)$`.
- [ ] **Step 2:** Pester тут не запускається (немає Windows): перевірка RED — у CI. Записати це в журнал.
- [ ] **Step 3: Implement** у `software.ps1` (лише читання, `Registry::HKEY_USERS\<SID>\Software\Microsoft\Windows\CurrentVersion\Uninstall\*`).
- [ ] **Step 4:** `pwsh` недоступний — перевірити синтаксис очима і через Pester у CI релізу.
- [ ] **Step 5: Commit** `feat(checks): programs from loaded user profiles`.

### Task 7: Каталог і скрипти Node (збирання, підпис, ключі)

**Files:**
- Create: `site/versions/catalog.json`, `site/tools/versions-lib.mjs`, `site/tools/versions.mjs`, `site/tools/versions-keygen.mjs`, `site/test/versions.test.js`
- Create: `tests/WinAudit.Core.Tests/Fixtures/versions-node.json` (підписаний тестовим ключем Node), тест у `VersionTableTests.cs` `Load_NodeSignedFixture_Verifies`

**Interfaces:**
- Produces (`versions-lib.mjs`):
  - `compareVersions(a, b)`, ті самі правила, що `VersionNumber`;
  - `latestFromDirs(names)` — максимальна версія серед імен тек winget, нерозбірні відкидаються;
  - `buildPayload({catalog, previous, fetched, now})` → об'єкт payload. `fetched[id] = {version}` або `{error}`; при помилці береться `latest`/`latestSince` з previous; `latestSince` переноситься, доки версія не змінилась; `latestChecked` = now лише при успіху;
  - `staleSources(payload, now)` → ids з `latestChecked` старшим за 3 доби;
  - `parseSecret(b64)` → `{privateKey, publicKeyB64}`;
  - `signFile(payloadObj, secret)` → текст файла;
  - `verifyFile(text, publicKeyB64)` → payload або throw.
- **CLI `versions.mjs`:**
  - аргументи `--out <file> [--previous <url>]`, env `VERSIONS_SIGNING_KEY`, `GITHUB_TOKEN` (необов'язковий);
  - без секрету — exit 2 з повідомленням;
  - на кожне непрацююче джерело — `::warning::`, на `staleSources` — `::error::`; exit 0.
- **Джерела:**
  - `winget:<Id>` — `api.github.com/repos/microsoft/winget-pkgs/contents/manifests/<l>/<Id з / замість .>`;
  - `chrome` — `versionhistory.googleapis.com/v1/chrome/platforms/win64/channels/stable/versions?pageSize=1`;
  - `edge` — `edgeupdates.microsoft.com/api/products` (Stable, Windows x64);
  - `firefox` — `product-details.mozilla.org/1.0/firefox_versions.json` (`LATEST_FIREFOX_VERSION`);
  - `manual` — значення `latest` з каталогу.
- **`versions-keygen.mjs --out <file>`:** пише секрет у файл (поза репозиторієм; відмовляє, якщо шлях усередині репозиторію) і друкує публічний ключ.
- **Каталог:** 24 програми зі специфікації. M.E.Doc — `source: "manual"` без `latest` (рішення: medoc.ua недоступний для перевірки звідси). Skype — `endOfLife: "2025-05-05"`. `minSafe`: WinRAR 7.13 CVE-2025-8088, 7-Zip 24.09 CVE-2025-0411, з примітками uk/en.

- [ ] **Step 1: Write the failing tests** (`node:test`, без мережі):
  - `compareVersions` збігається з кейсами Task 1;
  - `latestFromDirs(['26.05','26.06','EXE','VDI'])` == '26.06';
  - `buildPayload` бере нову версію і ставить `latestSince` = сьогодні;
  - відмова джерела зберігає попередні `latest`/`latestSince`/`latestChecked`;
  - незмінна версія зберігає `latestSince`;
  - `staleSources` на межі 3 діб;
  - `signFile` → `verifyFile` з публічним ключем із `parseSecret`; змінений байт → throw;
  - фікстура `tests/WinAudit.Core.Tests/Fixtures/versions-node.json` перевіряється тестовим публічним ключем;
  - каталог: 24 записи, унікальні id, кожен `match` компілюється як RegExp, без iFOBS/ІІТ/1С/BAS;
  - CLI без `VERSIONS_SIGNING_KEY` завершується кодом 2.
- [ ] **Step 2: Run** `cd site && node --test test/versions.test.js`. Expected: FAIL (модуля немає).
- [ ] **Step 3: Implement.** Згенерувати фікстуру одноразовим викликом `signFile` тестовим ключем (ключ — константа в тесті), додати C#-тест `Load_NodeSignedFixture_Verifies` з тестовим публічним ключем.
- [ ] **Step 4: Run** `cd site && npm test` і тести ядра. Expected: PASS. Вручну один прогін `versions.mjs` із тимчасовим ключем у scratchpad: які джерела відповідають із цього середовища — записати в журнал (не є умовою проходження).
- [ ] **Step 5: Commit** `feat(site): software version table builder and signing`.

### Task 8: Workflow, сайт, README

**Files:**
- Modify: `.github/workflows/deploy-site.yml`, `.github/workflows/release.yml`, `site/public/index.html`, `site/public/en/index.html`, `README.md`, `site/README.md`
- Test: `site/test/pages.test.js` (доповнити)

- [ ] **Step 1: Write the failing page test** `FAQ mentions optional online version table`:
  - uk містить «таблиці свіжих версій програм» і «За замовчуванням вимкнено»;
  - en містить «table of current program versions» і «Off by default».
- [ ] **Step 2: Run** `cd site && npm test`. Expected: FAIL.
- [ ] **Step 3: Implement:**
  - FAQ uk/en за текстом специфікації;
  - **deploy-site:** `schedule: cron '17 3 * * *'`; крок «Software versions table» перед деплоєм. Без секрету — `::error::` і `curl -fsS https://winaudit.pages.dev/versions.json -o public/versions.json || true`; при збої скрипта — те саме, щоб не прибрати файл із сайту;
  - **release:** `actions/setup-node@v4` (22) і крок `node site/tools/versions.mjs --out artifacts/versions.json --previous https://winaudit.pages.dev/versions.json` до збирання `.exe`; без секрету — throw з поясненням; після кроку — перевірка, що `artifacts/versions.json` існує і не порожній;
  - **README:** абзац про онлайн-перевірку; розділ для власника — `versions-keygen`, секрет `VERSIONS_SIGNING_KEY`, вставити публічний ключ у `VersionKeys.PublicKey`, щоденна задача та 60-денне обмеження розкладу GitHub, як додати програму і `minSafe` (лише CISA KEV), M.E.Doc — ручне `latest`;
  - **site/README:** крок таблиці версій.
- [ ] **Step 4: Run** `cd site && npm test`, тести ядра. Expected: PASS. YAML перевірити: `python3 -c "import yaml,sys;yaml.safe_load(open(sys.argv[1]))" <file>` для обох workflow.
- [ ] **Step 5: Commit** `feat(ci): publish and embed the software version table; docs`.
