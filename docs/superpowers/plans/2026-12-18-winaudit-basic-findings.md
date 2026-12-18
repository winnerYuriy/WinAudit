# Висновки з уже зібраних даних (етап 1) — план реалізації

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Додати 11 висновків із фактів, які скрипти перевірок уже збирають, і прибрати хибне «Захист в порядку» при вимкненому захисті Defender у реальному часі.

**Architecture:** Нові правила додаються в наявні класи правил (`IRule`), скрипти збору не змінюються. Два Попередження отримують інструкції «Як виправити» (uk/en), решта — Інформація без інструкцій. Спільний хелпер `R.InDomain(scan)` читає `license.partOfDomain`.

**Tech Stack:** C# netstandard2.0, LangVersion 7.3, xUnit.

**Spec:** `docs/superpowers/specs/2026-12-18-winaudit-basic-findings-design.md`

## Global Constraints

- Скрипти `checks/*.ps1` не змінюються.
- Тексти кожного нового id: `<id>.title`, `.risk`, `.action` у `uk.json` і `en.json` (ті самі ключі). Англійські тексти без кирилиці.
- Рядок із Попередженням пишеться в одному рядку: `yield return R.F("<id>", Severity.Warning, ...`. За цим шаблоном тест знаходить Попередження, що потребують інструкцій.
- Інструкції: 6 заголовків за порядком (як у наявних), без вкладених списків, без команд завантаження з мережі.
- Коміти: `git -c user.name=winnerYuriy -c user.email=winnerYuriy@users.noreply.github.com commit`, повідомлення закінчується рядками `Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com>` і `Claude-Session: https://claude.ai/code/session_0199VjdYUB31HvZsmXwxCekG`.
- Тести: `timeout 400 dotnet test tests/WinAudit.Core.Tests -c Release`.

## Review Focus

1. **Defender у пасивному режимі** (сторонній антивірус): ні `prot.realtime.off`, ні `prot.tamper.off`. Тест: Task 1, `Defender_Passive_NoFindings`.
2. **Комп'ютер у домені:** ні `fw.inbound.allow`, ні `prot.smartscreen.off`. Тест: Task 1, `Domain_NoFirewallOrSmartScreenFinding`.
3. **Відсутні факти** (`defender` = null, `smartScreen` = null, `lastLogon` = null, розділ не виконався): жодного висновку й жодного винятку. Тести: Task 1 `MissingFacts_NoFindings`, Task 2 `MissingFacts_NoFindings`.
4. **Вимкнений профіль брандмауера з `Allow`:** `fw.inbound.allow` мовчить (цей випадок уже описує `fw.off`). Тест: Task 1, `DisabledProfileWithAllow_NoFinding`.
5. **Межа 90 днів і вимкнені облікові записи:** на 90-й день ще ні, на 91-й так; вимкнений обліковий запис ніколи. Тест: Task 2, `StaleAccounts_Boundary`.

---

### Task 1: Захист Defender, SmartScreen і вхідні підключення брандмауера

**Files:**
- Modify: `src/WinAudit.Core/Rules/IRule.cs` (хелпер `R.InDomain`), `src/WinAudit.Core/Rules/ProtectionRules.cs`, `src/WinAudit.Core/Rules/FirewallRules.cs`, `src/WinAudit.Core/Texts/uk.json`, `en.json`, `tests/WinAudit.Core.Tests/RemediationFilesTests.cs`
- Create: `remediations/uk/prot.realtime.off.md`, `remediations/en/prot.realtime.off.md`, `remediations/uk/fw.inbound.allow.md`, `remediations/en/fw.inbound.allow.md`, `tests/WinAudit.Core.Tests/RulesBasicFindingsTests.cs`

**Interfaces:**
- Produces: `internal static bool R.InDomain(ScanResult scan)` — true лише коли розділ `license` виконався і `partOfDomain == true`. Task 2 його не використовує, але лишається в `R`.
- Ids: `prot.realtime.off` (Warning), `prot.tamper.off` (Info), `prot.smartscreen.off` (Info), `fw.inbound.allow` (Warning, текстовий аргумент `{0}` = перелік назв профілів через `R.Join`).

- [ ] **Step 1: Write the failing tests** у `RulesBasicFindingsTests.cs` (помічники: `TestScan.Of("{\"section\":\"protection\",\"data\":{...}}", ...)`, `RuleScenarios.Eval(scan, new DateTime(2026,12,18))`):
  - `RealtimeOff_Warning`: `defender{mode:"Normal",realTime:false,tamperProtected:true,signatureAgeDays:0}`, AV із `enabled`/`upToDate` true → є `prot.realtime.off` (Warning), немає `prot.ok`.
  - `RealtimeOn_ProOkStays`: `realTime:true` → є `prot.ok`, немає `prot.realtime.off`.
  - `TamperOff_Info`: `mode:"Normal",realTime:true,tamperProtected:false` → `prot.tamper.off` Info.
  - `Defender_Passive_NoFindings`: `mode:"Passive",realTime:false,tamperProtected:false` → немає обох.
  - `SmartScreenOff_Info`: `smartScreen:"Off"` → `prot.smartscreen.off`; `"Warn"`, `"RequireAdmin"` → ні.
  - `FirewallDefaultAllow_Warning`: профілі `Private` (enabled, `Allow`) і `Public` (enabled, `Block`) → `fw.inbound.allow` Warning, у `Client.Title` є `Private` і немає `Public`.
  - `DisabledProfileWithAllow_NoFinding`: профіль `enabled:false, defaultInbound:"Allow"` → немає `fw.inbound.allow`.
  - `Domain_NoFirewallOrSmartScreenFinding`: розділ `license` із `partOfDomain:true` плюс умови двох висновків → їх немає; без розділу `license` вони є.
  - `MissingFacts_NoFindings`: `defender:null`, `smartScreen:null`, профілі без `defaultInbound` → жодного з чотирьох ids і без винятку.
- [ ] **Step 2: Run** `... --filter RulesBasicFindingsTests`. Expected: FAIL (відсутні висновки; частина тестів вже проходить).
- [ ] **Step 3: Implement** правила. `prot.realtime.off` і `prot.tamper.off`: `defender != null` і `mode` дорівнює `Normal` (без урахування регістру). Остання гілка `prot.ok` не виконується, якщо `prot.realtime.off` спрацював. `prot.smartscreen.off` і `fw.inbound.allow` пропускаються при `R.InDomain(scan)`. Додати тексти uk/en (приклади у специфікації: «Захист від вірусів у реальному часі вимкнений», «Брандмауер пропускає вхідні підключення: {0}»).
- [ ] **Step 4: Write the guides** `prot.realtime.off.md` і `fw.inbound.allow.md` (uk, en): у «Перед початком» — для `prot.realtime.off` попередження про сторонній антивірус (не вмикати Defender, якщо його замінив інший), для `fw.inbound.allow` — «інші комп'ютери»/«other computers». У `RemediationFilesTests.cs`: додати обидва ids у `PlannedWarningIds`, у `GuideExists`, у `RequiredBeforeStarting` (uk: `сторонній антивірус`, `інші комп'ютери`) і в `RequiredBeforeStartingEn` (`third-party antivirus`, `other computers`).
- [ ] **Step 5: Run** повний набір ядра. Expected: PASS (`AllWarningFindingsHaveGuides`, `EveryRuleKey_HasTitleInBothLanguages`, тести інструкцій). Золоті звіти не змінюються (фікстура не дає цих висновків).
- [ ] **Step 6: Commit** `feat(core): findings for Defender real-time protection, SmartScreen and firewall defaults`.

### Task 2: Інформаційні висновки (система, мережа, облікові записи)

**Files:**
- Modify: `src/WinAudit.Core/Rules/SystemRules.cs`, `NetworkRules.cs`, `AccountsRules.cs`, `src/WinAudit.Core/Texts/uk.json`, `en.json`
- Test: `tests/WinAudit.Core.Tests/RulesBasicFindingsTests.cs` (доповнити)

**Interfaces:**
- Ids (усі Info, текстовий аргумент `{0}` там, де вказано): `acc.uac.noSecureDesktop`, `sys.autorun.open`, `sys.tpm.missing`, `sys.lsa.off`, `net.smbSigning.off`, `net.remoteServices.running` (`{0}` = «WinRM», «віддалений реєстр»/`Remote Registry` через `R.Join`; назви беруться з текстового ключа мовою звіту), `acc.stale` (`{0}` = імена облікових записів через `R.Join`).

- [ ] **Step 1: Write the failing tests** (той самий файл):
  - `Info_Rules_Fire`: по одному сценарію на id: `uac.secureDesktop:0, enableLua:1`; `autorunRestricted:false`; `tpm.present:false`; `lsaPpl:false`; `smbSigningRequired:false`; `winrm:"Running / Auto"` (і окремо `remoteRegistry:"Running / Manual"`); користувач `enabled:true, lastLogon:"2026-09-01T10:00:00"` при `now` 2026-12-18 → `acc.stale`.
  - `Info_Rules_Silent_WhenFine`: протилежні значення (`secureDesktop:1`, `autorunRestricted:true`, `tpm.present:true`, `lsaPpl:true`, `smbSigningRequired:true`, `winrm:"Stopped / Manual"`, `remoteRegistry:"Stopped / Disabled"`) → жодного з 7 ids.
  - `UacOff_NoSecureDesktopFinding`: `enableLua:0` → немає `acc.uac.noSecureDesktop` (є `acc.uac.off`).
  - `StaleAccounts_Boundary`: вхід рівно 90 днів тому → ні; 91 → так; вимкнений обліковий запис із давнім входом → ні; `lastLogon: null` → ні.
  - `MissingFacts_NoFindings`: секції без відповідних полів (`tpm` відсутній, `lsaPpl` відсутній, `users` порожні) → жодного з 7 ids, без винятку.
- [ ] **Step 2: Run** `... --filter RulesBasicFindingsTests`. Expected: FAIL.
- [ ] **Step 3: Implement** правила й тексти uk/en. Для `net.remoteServices.running`: назви служб беруться з ключів `net.remoteServices.winrm` і `net.remoteServices.remoteRegistry` (uk: «WinRM», «віддалений реєстр»; en: «WinRM», «Remote Registry»).
- [ ] **Step 4: Run** повний набір. Expected: PASS. Золоті звіти можуть упасти: наступна задача.
- [ ] **Step 5: Commit** `feat(core): informational findings from system, network and account facts`.

### Task 3: Золоті звіти, README, PR-готовність

**Files:**
- Modify: `tests/WinAudit.Core.Tests/Golden/uk/*`, `Golden/en/*` (регенерація), `README.md`

- [ ] **Step 1: Run** повний набір ядра. Expected: FAIL у `GoldenReportTests` (фікстура `owner-pc.json` має `autorunRestricted:false`, тож з'являється `sys.autorun.open`).
- [ ] **Step 2: Regenerate** `WINAUDIT_UPDATE_GOLDEN=1 timeout 400 dotnet test tests/WinAudit.Core.Tests -c Release --filter GoldenReportTests`, потім `git diff --stat tests/WinAudit.Core.Tests/Golden` і прочитати різницю: змінюється лише додавання знахідки `sys.autorun.open` (uk і en) у технічному звіті та `data.json`; клієнтські звіти без змін.
- [ ] **Step 3: Update README.md**: у таблиці «Що перевіряє» доповнити рядки «Захист і антивірус», «Брандмауер», «Облікові записи», «Захист системи», «Мережа та віддалений доступ» новими перевірками (одним реченням на розділ).
- [ ] **Step 4: Run** повний набір ядра, `cd site && npm test`, `dotnet build src/WinAudit -c Release`. Expected: PASS, 0 помилок.
- [ ] **Step 5: Commit** `test,docs: golden reports and README for the new findings`.
