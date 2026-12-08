# Інструкції «Як виправити» для попереджень — план виконання

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Кожна знахідка рівня «Попередження» (27 ідентифікаторів) отримує покрокову інструкцію «Як виправити» в детальному звіті WinAudit Pro.

**Architecture:** Інструкції — Markdown-файли `remediations/<id>.md`. CI шифрує їх командою `pack` у `artifacts/remediations.bin` і вбудовує в exe; код програми не змінюється. Нові тести в `RemediationFilesTests` перевіряють, що інструкції безпечні (без завантаження чужого коду, з попередженнями перед ризикованими кроками, з правильними посиланнями на інші знахідки) і що жодне попередження не лишилося без інструкції.

**Tech Stack:** Markdown (підмножина `GuideMarkdown`), xUnit (net8.0), PowerShell 5.1 у командах інструкцій.

**Spec:** `docs/superpowers/specs/2026-12-08-winaudit-pro-licensing-design.md` (етап 4 «Попередження», розділ 3 «Інструкції „Як виправити"», «Що вважатиметься провалом»). Правила оформлення: `remediations/README.md`. Зразки: 18 наявних інструкцій у `remediations/`.

## Global Constraints

- Файл називається ідентифікатором знахідки; шість заголовків у такому порядку: `## Що це означає`, `## Перед початком`, `## Кроки у вікнах Windows`, `## Команди PowerShell`, `## Як перевірити`, `## Якщо щось пішло не так`.
- Щонайменше один блок ```` ```powershell ```` (у звіті — кнопка «Копіювати»); кожна команда безпечна для повторного запуску.
- Лише підмножина `GuideMarkdown`: `## `, списки `1. ` і `- ` **без вкладеності**, `**жирний**`, `` `код` ``, абзаци.
- Мова — українська, простими словами для власника ПК, кожен крок — одна дія. Назви вікон Windows — українською, плюс команда для **Win+R** (вона не залежить від мови системи).
- Жодного завантаження чи запуску коду з інтернету в командах; сторонні програми не радимо. Посилання — лише на офіційні сайти виробників (microsoft.com, support.microsoft.com, сайт виробника програми чи материнської плати).
- «Перед початком» попереджає, що може зламатися, і радить точку відновлення (`Checkpoint-Computer`) або резервну копію (`reg export`, `Export-ScheduledTask`) перед серйозною зміною. Провал за специфікацією: «Користувач, виконавши інструкцію, ламає собі роботу … без попередження».
- Для всіх `pol.*` і для знахідок, які на ПК організації можуть бути налаштовані свідомо, «Перед початком» каже: на комп'ютері організації спершу запитати її IT-адміністратора.
- Політики читаються з HKLM і HKCU; заборони в HKCU прибираються під тим користувачем, у якого вони діють (як у `pol.tools.blocked.md`).
- Програма лишається такою, що тільки читає: інструкції виконує користувач сам.

## Review Focus

1. Інструкція вимикає те, через що користувач зараз підключений (віддалений робочий стіл, AnyDesk/TeamViewer), — і він втрачає доступ. Очікування: попередження в «Перед початком». Тест `RiskyGuidesWarnBeforeStarting`.
2. Увімкнення BitLocker без збереженого ключа відновлення або Secure Boot на диску MBR / в режимі Legacy — комп'ютер не завантажується. Очікування: явне попередження. Той самий тест.
3. Закриття спільної папки чи ввімкнення брандмауера відрізає інші комп'ютери офісу (принтер, сканер, бухгалтерська база). Очікування: попередження. Той самий тест.
4. Команда з інструкції завантажує й запускає код з інтернету (`iwr … | iex`, сторонній модуль PSWindowsUpdate). Очікування: такого немає в жодній інструкції. Тест `NoGuideDownloadsOrRunsRemoteCode`.
5. Посилання «виконайте інструкцію до знахідки «…»» на неіснуючу назву, або вкладений список, що у звіті злипається в один. Тести `GuideCrossReferencesNameRealFindings`, `NoGuideUsesNestedLists`.

---

### Task 1: Запобіжники для всіх інструкцій

**Files:**
- Modify: `tests/WinAudit.Core.Tests/RemediationFilesTests.cs`
- Modify: `remediations/sw.office.unsupported.md` (прибрати вкладений список)

**Interfaces:**
- Consumes: наявні `RemediationFilesTests.GuideFiles()`, `GuidesDir()`, `RepoRoot()`, `KnownIds()`, `CriticalIds()`.
- Produces:
  - `internal static HashSet<string> WarningIds()` — ідентифікатори, що можуть бути `Severity.Warning`: regex `R\.F\("([^"]+)",[^,\n]*Severity\.Warning` у `Rules/*.cs` плюс `Id = "([^"]+)", Severity = Severity\.Warning` у `PolicyCatalog.cs`, **мінус** ті, що вже є в `CriticalIds()` (`net.db.exposed` буває обома).
  - `public static readonly string[] PlannedWarningIds` — 27 ідентифікаторів із Tasks 2–6.
  - `static string Section(string guideText, string heading)` — текст між заголовком і наступним `## `.
  - `public static readonly Dictionary<string, string> RequiredBeforeStarting` — id → фраза, обов'язкова (без урахування регістру) в розділі «Перед початком»; Tasks 2–6 додають рядки для своїх ризикованих інструкцій.
  - `[Theory] GuideExists(string id)` — `File.Exists(<GuidesDir>/<id>.md)`; Tasks 2–6 додають `[InlineData]` для своїх ідентифікаторів.

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void WarningIdsAreReadFromRuleSources() =>
    Assert.Equal(PlannedWarningIds.OrderBy(x => x), WarningIds().OrderBy(x => x));

[Fact] public void NoGuideUsesNestedLists()      // indented "- " or "1. " renders flat in GuideMarkdown
{ foreach (var f in GuideFiles()) Assert.DoesNotMatch(new Regex(@"^[ \t]+(-|\d+\.)\s", RegexOptions.Multiline), File.ReadAllText(f)); }

[Fact] public void NoGuideDownloadsOrRunsRemoteCode()
{ var bad = new Regex(@"(?i)\b(Invoke-WebRequest|iwr|Invoke-RestMethod|irm|Invoke-Expression|iex|curl|wget|Start-BitsTransfer|DownloadString|DownloadFile|Install-Module|PSWindowsUpdate)\b");
  foreach (var f in GuideFiles()) Assert.False(bad.IsMatch(File.ReadAllText(f)), Path.GetFileName(f)); }

[Fact] public void GuideCrossReferencesNameRealFindings()
{ // «знахідк… «Назва»» — назва (без початкового "… ") має бути підрядком рядкового літерала в Rules/*.cs або PolicyCatalog.cs
}

[Fact] public void PolicyGuidesSendOrganisationsToTheirAdmin()
{ foreach (var f in GuideFiles().Where(f => Path.GetFileName(f).StartsWith("pol.")))
    Assert.Contains("адміністратор", Section(File.ReadAllText(f), "## Перед початком"), StringComparison.OrdinalIgnoreCase); }

[Fact] public void RiskyGuidesWarnBeforeStarting()
{ foreach (var kv in RequiredBeforeStarting) {
    var path = Path.Combine(GuidesDir(), kv.Key + ".md");
    Assert.True(File.Exists(path), kv.Key);
    Assert.Contains(kv.Value, Section(File.ReadAllText(path), "## Перед початком"), StringComparison.OrdinalIgnoreCase); } }
```

`GuideCrossReferencesNameRealFindings`: склейте сирий текст файлів `src/WinAudit.Core/Rules/*.cs` і `Policies/PolicyCatalog.cs` (без виділення рядкових літералів — у verbatim-рядках `@"…\"` regex літералів збивається); для кожного збігу `знахід\w*\s+«([^»]+)»` в інструкції розбийте назву за `…`, обріжте пробіли й крапки — кожна непорожня частина має бути підрядком цього тексту (назви бувають динамічними: «База даних … доступна з мережі»). На наявних 18 інструкціях перевірено: проходить. `RequiredBeforeStarting` поки порожній; `GuideExists` поки без `InlineData` (xUnit вимагає хоча б один — додайте `[InlineData("net.db.exposed")]`).

- [ ] **Step 2: Run, see them fail**

Run: `dotnet test tests/WinAudit.Core.Tests --filter RemediationFilesTests`
Expected: FAIL — `NoGuideUsesNestedLists` (`sw.office.unsupported.md`), `WarningIdsAreReadFromRuleSources` (до появи `PlannedWarningIds`). Решта нових тестів на наявних інструкціях проходить; якщо ні — виправте інструкцію, не тест.

- [ ] **Step 3: Fill `PlannedWarningIds`, flatten the list in `sw.office.unsupported.md`** (три варіанти стають окремими пунктами `- ` верхнього рівня, вступне речення — абзацом).

- [ ] **Step 4: Run the full suite** — `dotnet test tests/WinAudit.Core.Tests` → PASS.

- [ ] **Step 5: Commit** `Guard remediation guides: no nested lists, no remote code, real cross-references`

---

### Tasks 2–6: інструкції за групами

Кожне завдання має однакові кроки:

- [ ] **Step 1:** додати `[InlineData("<id>")]` до `GuideExists` для кожного ідентифікатора групи і рядки групи в `RequiredBeforeStarting`.
- [ ] **Step 2:** `dotnet test tests/WinAudit.Core.Tests --filter RemediationFilesTests` → FAIL (`GuideExists` для кожного id групи; `RiskyGuidesWarnBeforeStarting`).
- [ ] **Step 3:** написати інструкції за таблицею групи та Global Constraints. Факти в таблиці — обов'язкові; формулювання — ваші, у стилі наявних інструкцій.
- [ ] **Step 4:** `dotnet test tests/WinAudit.Core.Tests` → PASS.
- [ ] **Step 5:** коміт `Add remediation guides: <група>`.

Колонка «Фраза» — значення для `RequiredBeforeStarting` (порожньо — рядка не додавати).

### Task 2: Облікові записи й система

| id | Що спрацьовує | Обов'язкові факти | Фраза |
|---|---|---|---|
| `acc.autologon` | `Winlogon\AutoAdminLogon = 1` (HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon) | `netplwiz` → галочка «Користувачі повинні вводити ім'я користувача та пароль»; якщо її немає — вимкнути «вхід лише через Windows Hello» у Параметри → Облікові записи → Параметри входу. PS: `AutoAdminLogon = '0'`, видалити `DefaultPassword`. Після змін під час увімкнення треба вводити пароль/PIN. | `пароль` |
| `acc.uac.silent` | `ConsentPromptBehaviorAdmin = 0` | `UserAccountControlSettings` → третя позиція згори. PS: `ConsentPromptBehaviorAdmin = 5`, `PromptOnSecureDesktop = 1` (HKLM\…\Policies\System); перезавантаження не потрібне. | |
| `sys.bitlocker.off` | захист системного диска не `On` (зокрема «призупинено») | Спершу `Get-BitLockerVolume -MountPoint $env:SystemDrive`: якщо диск уже зашифровано, але захист призупинено — лише `Resume-BitLocker`. Windows Home: «Шифрування пристрою» (Параметри → Конфіденційність і захист), є не на всіх ПК; Pro: `control /name Microsoft.BitLockerDriveEncryption`. PS: `Add-BitLockerKeyProtector -RecoveryPasswordProtector`, потім `Enable-BitLocker -TpmProtector -UsedSpaceOnly`; показати ключ: `(Get-BitLockerVolume C:).KeyProtector`. Ключ відновлення зберегти **не на цьому диску** (обліковий запис Microsoft, роздруківка, флешка). Скасування: `Disable-BitLocker`. | `ключ відновлення` |
| `sys.secureBoot.off` | `Confirm-SecureBootUEFI = False` | `msinfo32` → «Режим BIOS» і «Стан безпечного завантаження». UEFI: Параметри → Система → Відновлення → Розширений запуск → Усунення несправностей → Додаткові параметри → Параметри вбудованого ПЗ UEFI → Secure Boot → Enabled (іноді потрібно «Restore Factory Keys»). Legacy + диск MBR (`Get-Disk \| Select Number, PartitionStyle`): спершу резервна копія, `mbr2gpt /validate /allowFullOS`, потім `/convert`, і лише тоді UEFI + Secure Boot — інакше Windows не завантажиться. Можуть перестати працювати Linux поруч із Windows і старі непідписані драйвери. Скасування — вимкнути Secure Boot у тому самому меню. | `MBR` |

### Task 3: Мережа й захист

| id | Що спрацьовує | Обов'язкові факти | Фраза |
|---|---|---|---|
| `fw.off` | профіль брандмауера Windows вимкнено, іншого брандмауера немає | `windowsdefender:` → Брандмауер і захист мережі → увімкнути для всіх мереж; PS `Set-NetFirewallProfile -Profile Domain,Private,Public -Enabled True`. Програми, до яких підключаються інші ПК (база даних, спільний принтер, сервер 1С/M.E.Doc), можуть потребувати дозволу — Windows запитає під час першого запуску. Якщо вимкнено політикою — див. знахідку «Брандмауер вимкнено через політику». | `інші комп'ютери` |
| `net.rdp.enabled` | RDP увімкнено, NLA увімкнено | Не потрібен — `SystemPropertiesRemote` → «Не дозволяти…» / `fDenyTSConnections = 1`. Потрібен — надійний пароль, блокування після невдалих спроб (`net accounts /lockoutthreshold:10`), без переадресації 3389 на роутері, доступ через VPN, правила лише для локальної мережі: `Get-NetFirewallRule -Group '@FirewallAPI.dll,-28752' \| Set-NetFirewallRule -RemoteAddress LocalSubnet` (група не залежить від мови Windows). | `віддалено` |
| `net.remoteTool` | AnyDesk, TeamViewer, RustDesk, Ammyy, LiteManager тощо встановлено як службу з автозапуском | Не потрібна — видалити (Параметри → Програми). Потрібна зрідка — служба `Manual` (`Set-Service -StartupType Manual`), вимкнути «доступ без підтвердження» в самій програмі, надійний пароль і двоетапна перевірка. Нікому не повідомляти ID/пароль на прохання «банку», «поліції», «служби підтримки». | `віддалено` |
| `net.share.everyone` | спільна папка (не `X$`) дає доступ групі «Усі» | `fsmgmt.msc` → Спільні ресурси → Властивості → Дозволи. PS: локалізована назва групи — `(New-Object Security.Principal.SecurityIdentifier 'S-1-1-0').Translate([Security.Principal.NTAccount]).Value`; спершу `Grant-SmbShareAccess` конкретним користувачам, потім `Revoke-SmbShareAccess` для «Усі». Сканери, принтери, телевізори й інші ПК, що пишуть у папку, отримують окремий обліковий запис до закриття. Скасування — `Grant-SmbShareAccess` для «Усі». | `інші комп'ютери` |
| `prot.exclusions` | виключення Defender (шляхи, процеси, розширення) | `windowsdefender:` → Керування параметрами → Винятки. PS `Get-MpPreference`, `Remove-MpPreference`. Виключення для папок бази даних (M.E.Doc, 1С, SQL Server) часто додають свідомо — їх лишити; прибрати цілі диски, `Temp`, `Downloads`, `AppData`, невідомі. Виключення, задані політикою (`HKLM\SOFTWARE\Policies\Microsoft\Windows Defender\Exclusions`), прибираються лише в реєстрі (з `reg export` перед тим). | `бази даних` |

### Task 4: Оновлення Windows

| id | Що спрацьовує | Обов'язкові факти | Фраза |
|---|---|---|---|
| `upd.notifyOnly` | політика `WindowsUpdate\AU\AUOptions = 2` | Прибрати `AUOptions` (gpedit: Конфігурація комп'ютера → Адміністративні шаблони → Компоненти Windows → Windows Update → «Налаштування автоматичного оновлення» → «Не задано»). На ПК організації — до адміністратора. | `адміністратор` |
| `upd.pending` | є невстановлені оновлення (крім драйверів) | Параметри → Windows Update → «Завантажити й установити все» → перезавантажити. Перелік (лише читання): `(New-Object -ComObject Microsoft.Update.Session).CreateUpdateSearcher().Search('IsInstalled=0 and IsHidden=0').Updates \| Select-Object Title`. Не радити PSWindowsUpdate. Збережіть документи, ноутбук — до живлення. Помилки — засіб усунення несправностей, `DISM /Online /Cleanup-Image /RestoreHealth`, `sfc /scannow`. | `перезавантаж` |
| `upd.stale` | останнє оновлення безпеки понад 60 днів тому або не знайдене | Windows Update; перевірити службу, політики (знахідки «Оновлення Windows вимкнено через політику», «Автоматичні оновлення Windows вимкнені»), вільне місце (`Get-PSDrive C`), дату й час; DISM/SFC; крайній захід — зупинити `wuauserv`/`bits`, перейменувати `C:\Windows\SoftwareDistribution` на `.old`, запустити служби. Перевірка: `Get-HotFix \| Sort-Object InstalledOn -Descending \| Select-Object -First 5`. | |
| `upd.win10` | встановлено Windows 10 | Підтримка закінчилася 14.10.2025; безкоштовна програма ESU для домашніх користувачів діяла до 13.10.2026 і вже завершилася; організації можуть купити платні ESU (до жовтня 2028) через корпоративне ліцензування. Перевірити сумісність із Windows 11 програмою «Перевірка працездатності ПК» з сайту microsoft.com; PS: `Get-Tpm`, `Confirm-SecureBootUEFI`, `Get-CimInstance Win32_Processor \| Select Name`. Оновлення безкоштовне через Windows Update. Повернутися можна протягом 10 днів: Параметри → Система → Відновлення → «Повернутися». Несумісний ПК — новий ПК або заміна; не ставити Windows 11 в обхід вимог. | `резервн` |

### Task 5: Ліцензії, програми, автозапуск, браузери

| id | Що спрацьовує | Обов'язкові факти | Фраза |
|---|---|---|---|
| `lic.hosts.other` | `hosts` блокує сервери ліцензій інших програм (Adobe, Autodesk, Corel, JetBrains, антивіруси тощо) | За заблокованими адресами визначити програму; видалити зламану програму, купити ліцензію або взяти безкоштовну альтернативу; почистити `hosts` (як у `lic.hosts.ms.md`: копія `hosts.winaudit.bak`, фільтр за адресами з технічних деталей, `ipconfig /flushdns`). Зламана програма після цього може перестати працювати — це очікувано. | `перестати працювати` |
| `lic.notActivated` | стан продукту не «Licensed» | Windows: Параметри → Система → Активація → «Усунення несправностей» / «Змінити ключ продукту»; `slmgr.vbs /dli`, `/ato` через `cscript //nologo`; ключ із материнської плати `OA3xOriginalProductKey`. Office: увійти в обліковий запис, з якого купували; `OSPP.VBS /dstatus`. Нічого не ламає. | |
| `lic.repack` | програми з «RePack»/crack у назві чи видавці | Список у технічних деталях; зберегти налаштування й документи програми; видалити (Параметри → Програми); повна перевірка Defender; встановити офіційну версію з сайту виробника або безкоштовну альтернативу. PS-перелік: шаблон видавців скопіювати з `Test-RepackEntry` у `checks/_common.ps1`. | `збереж` |
| `auto.suspiciousTasks` | завдання з ознаками: непідписаний файл, запуск із папки, куди може писати користувач, скрипт в обхід захисту | Пояснити кожну ознаку простими словами. Порядок як у `auto.disguisedTask.md`: подивитися дію → `Export-ScheduledTask` → `Disable-ScheduledTask` → перевірити антивірусом → лише потім `Unregister-ScheduledTask`. Програми оновлення Zoom, Teams, Google з підписом виробника — не загроза. | `вимкніть` |
| `auto.unsigned` | непідписані програми в автозавантаженні або службах | Диспетчер завдань (**Ctrl+Shift+Esc**) → Автозавантаження → Вимкнути; служби — `services.msc` → тип запуску «Вручну». PS: `Get-CimInstance Win32_StartupCommand`, `Get-AuthenticodeSignature`, `Start-MpScan -ScanType CustomScan -ScanPath`. virustotal.com дозволено, але не завантажувати туди особисті документи. Скасування — увімкнути знову. | |
| `br.forcedExtensions` | `ExtensionInstallForcelist` у політиках Chrome/Edge (HKLM/HKCU\SOFTWARE\Policies\…) | Подивитися `chrome://policy` / `edge://policy`; ID розширення знайти в магазині (`chromewebstore.google.com/detail/<id>`, `microsoftedge.microsoft.com/addons/detail/<id>`); `reg export` → видалити ключ `ExtensionInstallForcelist` → перезапустити браузер → видалити розширення → повна перевірка антивірусом. | `адміністратор` |

### Task 6: Політики реєстру

Значення й шляхи — у `src/WinAudit.Core/Policies/PolicyCatalog.cs` (метод `Build()`); інструкція перелічує саме ті значення, що належать її групі. Схема для всіх: `reg export` відповідних ключів на робочий стіл → `Remove-ItemProperty` для HKLM і HKCU → `gpupdate /force` → перевірка → скасування подвійним клацанням по `.reg`. Тест `PolicyGuidesSendOrganisationsToTheirAdmin` уже вимагає слово «адміністратор».

| id | Обов'язкові факти | Фраза |
|---|---|---|
| `pol.defender.off` | Значення `Windows Defender` та `…\Real-Time Protection`, `Spynet\SpynetReporting = 0`, `UILockdown`. Після прибирання — увімкнути «Захист від втручання», оновити бази, повна перевірка. Такі політики ставлять «оптимізатори» й активатори. | |
| `pol.firewall.off` | `WindowsFirewall\{DomainProfile,StandardProfile,PublicProfile}\EnableFirewall = 0`; потім `Set-NetFirewallProfile -Enabled True`. Попередження про програми, до яких підключаються інші ПК, як у `fw.off`. | `інші комп'ютери` |
| `pol.remote.weak` | `Terminal Services\UserAuthentication = 0` (вимкнено NLA) і `LocalAccountTokenFilterPolicy = 1`. Друге іноді вмикають для програм віддаленого керування й резервного копіювання по мережі — після прибирання вони можуть просити інший обліковий запис. | `резервного копіювання` |
| `pol.restore.off` | `Windows NT\SystemRestore\DisableSR`, `DisableConfig`; потім `Enable-ComputerRestore -Drive "$env:SystemDrive\"`, `Checkpoint-Computer`; перевірка `Get-ComputerRestorePoint`, `SystemPropertiesProtection`. | |
| `pol.smartscreen.off` | `Windows\System\EnableSmartScreen = 0`, `Edge\SmartScreenEnabled = 0`, `MicrosoftEdge\PhishingFilter\EnabledV9 = 0`; увімкнути в «Безпека Windows» → Керування програмами та браузером → Захист на основі репутації. | |
| `pol.updates.off` | `AU\NoAutoUpdate`, `DisableWindowsUpdateAccess`, `DoNotConnectToWindowsUpdateInternetLocations`, `SetDisableUXWUAccess`; програми-блокувальники оновлень видалити, інакше повернуть. | |
| `pol.updates.wsus` | `WindowsUpdate\WUServer`, `WUStatusServer`, `AU\UseWUServer`; після прибирання `Restart-Service wuauserv`. Для ПК у домені організації це норма — нічого не змінювати. | `домен` |
| `pol.user.restricted` | `Explorer\NoControlPanel`, `NoRun`, `DisallowRun` (і підключ `DisallowRun` зі списком програм), `System\DisableChangePassword`, `DisableLockWorkstation` та інші значення групи з каталогу; після прибирання — вийти з облікового запису й увійти знову. | |

---

### Task 7: Повнота й документація

**Files:**
- Modify: `tests/WinAudit.Core.Tests/RemediationFilesTests.cs`, `remediations/README.md`, `.github/release-notes.md`

- [ ] **Step 1: Test** `AllWarningFindingsHaveGuides` — для кожного id з `WarningIds()` є файл (як `AllCriticalFindingsHaveGuides`). Він пройде одразу: червоні стани групи вже бачили в Tasks 2–6; цей тест — запобіжник, щоб нове попередження в правилах не лишилося без інструкції.
- [ ] **Step 2:** у `remediations/README.md` додати правила з Global Constraints, яких там ще немає: без вкладених списків, без завантаження коду з інтернету, посилання на інші знахідки — точною назвою знахідки, попередження для ПК організацій. У `.github/release-notes.md` — один рядок: інструкції «Як виправити» є для всіх критичних знахідок і попереджень.
- [ ] **Step 3:** повний набір тестів → PASS; `dotnet run --project tools/WinAudit.LicenseTool -c Release -- pack --src remediations --out <scratch>/r.bin` з тимчасовим ключем (`WINAUDIT_CONTENT_KEY` = base64 32 випадкових байтів) → «Пакет інструкцій: 45 шт.».
- [ ] **Step 4: Commit** `Require guides for every warning; document guide rules`. Push гілки, CI зелений, PR до `main` (зливає власник).
