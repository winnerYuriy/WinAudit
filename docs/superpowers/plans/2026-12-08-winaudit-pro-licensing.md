# WinAudit Lite/Pro Licensing Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Split WinAudit into Lite (short report) and Pro (detailed report with encrypted "Як виправити" guides), unlocked by an offline, signed, PC-bound license file issued with an owner-only tool.

**Architecture:** All licensing logic (machine code, crypto, license format, validation, guide pack, journal) lives in `WinAudit.Core` (netstandard2.0, unit-tested on Linux). The WinForms app only probes hardware via WMI and wires the result into settings, reports and CLI. A separate net8.0 console `tools/WinAudit.LicenseTool` issues licenses and encrypts the guide pack in CI.

**Tech Stack:** C# 7.3, netstandard2.0 + net48 (app) + net8.0 (tool, tests), `System.Security.Cryptography` (ECDsa P-256, Aes, HMACSHA256, SHA256), xUnit, GitHub Actions.

**Spec:** `docs/superpowers/specs/2026-12-08-winaudit-pro-licensing-design.md`

## Global Constraints

- No network access anywhere in the app or the tool; licensing works offline.
- C# 7.3 in `WinAudit.Core` and `src/WinAudit` (no `using var`, no switch expressions, no records). No new NuGet packages in Core or the app.
- Private signing key and content key never enter the repository; `.gitignore` blocks `*.key`, `signing*.json`, `licenses.csv` (except `tests/**/Fixtures`).
- Serial numbers are never stored or shown — only hashes: `SHA-256("WinAudit/hw/v1/" + name + ":" + value)`, first 8 bytes.
- License valid when ≥ 2 of 3 hardware hashes match; Pro only when app build date ≤ `updatesUntil` (inclusive).
- Re-issue allowed once per 6 months (183 days) per name; the tool warns and requires `--force` earlier.
- Default updates term: 12 months from issue date (`issued.AddYears(1)`).
- Reports: «Короткий звіт» (`Короткий-звіт.html`) in Lite and Pro; «Детальний звіт» (`Детальний-звіт.html`) and `data.json` only in Pro.
- No "клієнт" / "майстер" wording in UI or reports.
- Seller contacts are a placeholder: `ProductInfo.PurchaseContacts = "Контакти продавця буде додано згодом."`.
- User-facing text is Ukrainian; code identifiers and comments English.
- Commits: `git -c user.name=winnerYuriy -c user.email=winnerYuriy@users.noreply.github.com commit`, with the session trailer lines.

## Review Focus

1. Hardware with placeholder serials on two of three components (cheap boards): code still has 3 distinct, stable hashes via the MAC fallback; `HardwareId` test pins it.
2. License text with Windows line endings, trailing spaces or pasted inside an email (extra lines around the armor): must still parse; `LicenseValidator` test pins it.
3. Machine code typed by hand in lower case with a missing or extra dash, or `0/O`, `1/I/L` confusion: parses (Crockford base32); a real typo is rejected by the checksum; `MachineCode` tests pin it.
4. A license whose build-date check fails must still name the date and say which version to keep using; validator message test pins it.
5. Corrupted or truncated `Remediations.bin` (or wrong key): Pro detailed report still renders, with "Інструкцій для цієї знахідки ще немає" instead of crashing; `RemediationPack` test pins it.

---

### Task 1: Machine code (Core)

**Files:**
- Create: `src/WinAudit.Core/Licensing/Base32.cs`, `src/WinAudit.Core/Licensing/HardwareId.cs`, `src/WinAudit.Core/Licensing/MachineCode.cs`
- Test: `tests/WinAudit.Core.Tests/MachineCodeTests.cs`

**Interfaces:**
- Produces:
  - `public sealed class HardwareComponents { public string SmbiosUuid, BoardSerial, DiskSerial, MacAddress; }`
  - `public static class HardwareId { bool IsPlaceholder(string value); byte[][] Hashes(HardwareComponents c); }` — always 3 arrays of 8 bytes, order: uuid, board, disk; a placeholder/empty component is replaced by `mac`, and if two are missing the second replacement is `mac` hashed under name `"mac2"`; if fewer than 2 real values exist at all, throws `InvalidOperationException("Не вдалося визначити залізо цього комп'ютера")`.
  - `public static class Base32 { string Encode(byte[] data); byte[] Decode(string text); }` — Crockford alphabet `0123456789ABCDEFGHJKMNPQRSTVWXYZ`; decode maps `O→0`, `I/L→1`, ignores `-` and spaces, case-insensitive; invalid char → `FormatException`.
  - `public static class MachineCode { const string Prefix = "WA1"; string Format(byte[][] hashes); bool TryParse(string code, out byte[][] hashes, out string error); }` — payload = 24 hash bytes + 2 checksum bytes (first 2 bytes of SHA-256 of the 24); text = `WA1-` + base32 in groups of 5 joined by `-`.

- [ ] **Step 1: Write the failing tests** — `Placeholder_Values` (Theory: `"To be filled by O.E.M."`, `"Default string"`, `"None"`, `"0"`, `"   "`, `null`, `"FFFFFFFF-FFFF-FFFF-FFFF-FFFFFFFFFFFF"`, `"00000000-0000-0000-0000-000000000000"`, `"03000200-0400-0500-0006-000700080009"`, `"System Serial Number"` → true; `"4C4C4544-0051-3510-8052-B4C04F4E5A32"`, `"PF2ABCDE"` → false); `Hashes_AreStableAndCaseInsensitive` (same input with different case/whitespace → equal arrays); `Hashes_PlaceholderReplacedByMac` (board = "Default string" → result[1] equals hash of mac, result[0]/[2] unchanged, all 3 distinct); `Hashes_TwoPlaceholders_StillThreeDistinct`; `Hashes_LessThanTwoReal_Throws`; `MachineCode_RoundTrip`; `MachineCode_LowerCaseAndConfusables_Parse` (lower-case, `O` for `0`, `l` for `1`, dashes removed); `MachineCode_Typo_RejectedByChecksum` (change one char → `TryParse` false, error contains "Код"); `MachineCode_Format_MatchesPattern` (regex `^WA1(-[0-9A-HJKMNP-TV-Z]{1,5})+$`).
- [ ] **Step 2: Run** `dotnet test tests/WinAudit.Core.Tests --filter MachineCodeTests` — Expected: compile FAIL (types missing).
- [ ] **Step 3: Implement** the three files. Placeholder check: trim, upper-case; empty, any of the listed strings, a string of one repeated char (`0000`, `FFFF`, ignoring `-`), or containing `"O.E.M"`, `"SERIAL NUMBER"`, `"DEFAULT STRING"`, `"NOT APPLICABLE"`, `"NOT SPECIFIED"`. Hash input value = trimmed, upper-cased, inner whitespace removed.
- [ ] **Step 4: Run** the same filter — Expected: PASS; then full `dotnet test tests/WinAudit.Core.Tests` — PASS.
- [ ] **Step 5: Commit** `Add machine code from hardware hashes`.

### Task 2: Crypto primitives (Core)

**Files:**
- Create: `src/WinAudit.Core/Licensing/SecretBox.cs`
- Test: `tests/WinAudit.Core.Tests/SecretBoxTests.cs`

**Interfaces:**
- Produces: `public static class SecretBox { byte[] Encrypt(byte[] key32, byte[] plain); byte[] Decrypt(byte[] key32, byte[] box); byte[] DeriveKek(byte[] hashA, byte[] hashB, string licenseId); byte[] NewKey(); }`
  - Box = IV(16) ‖ AES-256-CBC-PKCS7 ciphertext ‖ HMAC-SHA256(macKey, IV ‖ ciphertext)(32). `encKey = HMACSHA256(key32, "enc")`, `macKey = HMACSHA256(key32, "mac")`. `Decrypt` returns `null` on wrong key, bad MAC, short or null input (never throws). MAC compared in constant time.
  - `DeriveKek = HMACSHA256(key: hashA ‖ hashB, data: UTF8("WinAudit/kek/v1/" + licenseId))`.

- [ ] **Step 1: Failing tests** — `RoundTrip`; `WrongKey_ReturnsNull`; `FlippedByte_ReturnsNull` (each of IV, cipher, MAC region); `Truncated_ReturnsNull` (lengths 0, 47); `Kek_DependsOnPairOrderAndId` (swap a/b → different; other id → different); `NewKey_Is32RandomBytes`.
- [ ] **Step 2: Run** `--filter SecretBoxTests` — Expected: compile FAIL.
- [ ] **Step 3: Implement** with `Aes.Create()`, `HMACSHA256`, `RandomNumberGenerator.Create()`.
- [ ] **Step 4: Run** filter, then full suite — PASS.
- [ ] **Step 5: Commit** `Add authenticated encryption for licenses and guides`.

### Task 3: License file, issuing and validation (Core)

**Files:**
- Create: `src/WinAudit.Core/Licensing/LicenseData.cs`, `src/WinAudit.Core/Licensing/LicenseIssuer.cs`, `src/WinAudit.Core/Licensing/LicenseValidator.cs`, `src/WinAudit.Core/Licensing/LicenseKeys.cs`
- Test: `tests/WinAudit.Core.Tests/LicenseTests.cs`

**Interfaces:**
- Consumes: `HardwareId`, `MachineCode`, `SecretBox` (Tasks 1–2).
- Produces:
  - `public sealed class LicenseData { public string Id, Name; public DateTime Issued, UpdatesUntil; public string[] Hw; public Dictionary<string,string> Keys; }` — JSON field names `v`(=1), `id`, `name`, `issued`, `updatesUntil` (`yyyy-MM-dd`), `hw` (3 × base64 of first 16 bytes of `SHA-256("verify" ‖ hash)`), `keys` (`"12"`,`"13"`,`"23"` → base64 `SecretBox.Encrypt(DeriveKek(h_a,h_b,id), contentKey)`; indices 1-based).
  - `public static class LicenseIssuer { string Issue(string id, string name, DateTime issued, DateTime updatesUntil, byte[][] machineHashes, byte[] contentKey, ECParameters privateKey); ECParameters NewKeyPair(); string PublicKeyText(ECParameters p); }` — text: `-----BEGIN WINAUDIT LICENSE-----`, base64 UTF-8 JSON (one line), base64 P1363 signature over the JSON bytes (SHA-256), `-----END WINAUDIT LICENSE-----`, `\r\n` line ends. `PublicKeyText` = base64(X ‖ Y).
  - `public enum LicenseStatus { Valid, NotConfigured, Malformed, BadSignature, OtherMachine, UpdatesExpired, Revoked }`
  - `public sealed class LicenseCheck { public LicenseStatus Status; public LicenseData Data; public byte[] ContentKey; public string Message; public bool IsPro { get { return Status == LicenseStatus.Valid; } } }`
  - `public static class LicenseValidator { LicenseCheck Validate(string text, byte[][] currentHashes, DateTime buildDate, string publicKeyText, ICollection<string> revoked); }` — order: empty key → NotConfigured; armor/base64/JSON fail → Malformed; signature → BadSignature; revoked id → Revoked; < 2 verifiers match → OtherMachine; unwrap content key with the first matching pair (null → OtherMachine); `buildDate.Date > UpdatesUntil.Date` → UpdatesExpired (Data filled, ContentKey null).
  - `public static class LicenseKeys { public const string PublicKey = ""; public static readonly string[] Revoked = new string[0]; }` — filled after the owner's `keygen`.
  - Messages (exact): Valid → `"WinAudit Pro — {name}, оновлення до {dd.MM.yyyy}"`; NotConfigured → `"Ліцензування в цій версії ще не налаштовано."`; Malformed → `"Файл пошкоджений або це не ліцензія WinAudit."`; BadSignature → `"Ліцензія недійсна: файл змінено."`; OtherMachine → `"Ліцензія видана для іншого комп'ютера."`; UpdatesExpired → `"Ця версія вийшла після закінчення оновлень (до {dd.MM.yyyy}). Продовжіть оновлення або використовуйте версію, випущену до цієї дати."`; Revoked → `"Ліцензію відкликано."`.

- [ ] **Step 1: Failing tests** (generate a key pair and content key in the test; hashes from a fixed `HardwareComponents`): `Valid_ReturnsProAndContentKey`; `Message_Valid_NamesUserAndDate`; `TamperedName_BadSignature` (edit JSON, keep signature); `OtherSignerKey_BadSignature`; `TwoOfThreeMatch_Valid` (disk changed); `OneOfThreeMatch_OtherMachine`; `BuildAfterUpdates_UpdatesExpired_MessageHasDate`; `BuildOnLastDay_Valid`; `Revoked`; `Garbage_Malformed` (`""`, `"hello"`, armor with bad base64); `EmptyPublicKey_NotConfigured`; `CrLfAndSurroundingText_Parses` (license embedded between email lines, `\n` endings, trailing spaces); `LicenseFile_DoesNotContainRawHashes` (base64 of each 8-byte hash absent from text).
- [ ] **Step 2: Run** `--filter LicenseTests` — Expected: compile FAIL.
- [ ] **Step 3: Implement.** `ECDsa.Create(ECCurve.NamedCurves.nistP256)` + `ImportParameters`; `SignData/VerifyData(..., HashAlgorithmName.SHA256)`. JSON via existing `Json.Serialize/Parse`.
- [ ] **Step 4: Run** filter, full suite — PASS.
- [ ] **Step 5: Commit** `Add signed PC-bound license file and validator`.

### Task 4: License storage and issue journal (Core)

**Files:**
- Create: `src/WinAudit.Core/Licensing/LicenseStore.cs`, `src/WinAudit.Core/Licensing/LicenseJournal.cs`, `src/WinAudit.Core/Licensing/ProductInfo.cs`
- Test: `tests/WinAudit.Core.Tests/LicenseStoreTests.cs`

**Interfaces:**
- Produces:
  - `public static class LicenseStore { const string FileName = "license.key"; string Load(string appDataDir, string exeDir); string Install(string sourcePath, string appDataDir); }` — Load reads `appData\WinAudit\license.key`, else `exeDir\license.key`, else null (IO errors → null). Install copies to `appData\WinAudit\license.key` (creates folder), returns target path.
  - `public sealed class JournalEntry { public string Id, Name, MachineCode; public DateTime Issued, UpdatesUntil; }`
  - `public static class LicenseJournal { List<JournalEntry> Read(string csvPath); void Append(string csvPath, JournalEntry e); string NextId(IEnumerable<JournalEntry> entries); JournalEntry RecentIssue(IEnumerable<JournalEntry> entries, string name, DateTime today); }` — CSV UTF-8 with header `id;name;machineCode;issued;updatesUntil`, `;` separated, `"` quoting for fields containing `;` or `"`. `NextId` → `WA-000001`, then max+1. `RecentIssue` → latest entry with the same name (case-insensitive, trimmed) issued < 183 days before `today`, else null.
  - `public static class ProductInfo { public const string ProName = "WinAudit Pro"; public const string PurchaseContacts = "Контакти продавця буде додано згодом."; }`

- [ ] **Step 1: Failing tests** — `Load_PrefersAppData`, `Load_FallsBackToExeDir`, `Load_NoneReturnsNull`, `Install_CopiesToAppData`; `Journal_RoundTrip_WithSemicolonInName`; `NextId_Sequence`; `RecentIssue_Within183Days`, `RecentIssue_After183Days_Null`, `RecentIssue_NameCaseInsensitive`.
- [ ] **Step 2: Run** filter — compile FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** filter, full suite — PASS.
- [ ] **Step 5: Commit** `Add license storage and issue journal`.

### Task 5: Remediation guide pack and renderer (Core)

**Files:**
- Create: `src/WinAudit.Core/Remediations/RemediationPack.cs`, `src/WinAudit.Core/Remediations/GuideMarkdown.cs`
- Test: `tests/WinAudit.Core.Tests/RemediationTests.cs`

**Interfaces:**
- Consumes: `SecretBox`.
- Produces:
  - `public sealed class RemediationPack { static RemediationPack Empty; static byte[] Build(IDictionary<string,string> guidesById, byte[] contentKey); static RemediationPack Open(byte[] box, byte[] contentKey); string Get(string findingId); int Count; }` — plain = UTF-8 JSON object `{ "<id>": "<markdown>" }`; `Open` returns `Empty` for null box/key, bad MAC or bad JSON (never throws). `Get` → markdown or null.
  - `public static class GuideMarkdown { string ToHtml(string markdown); }` — subset: `## h` → `<h4>`; lines `1. ` → `<ol><li>`; `- ` → `<ul><li>`; fenced ```` ```powershell ```` … ```` ``` ```` → `<div class="cmd"><button type="button" class="copy" onclick="copyCmd(this)">Копіювати</button><pre>…</pre></div>`; `**b**` → `<b>`; `` `c` `` → `<code>`; blank line separates `<p>`. Everything HTML-encoded first (`Html.Encode`).

- [ ] **Step 1: Failing tests** — `Pack_RoundTrip`; `Pack_WrongKey_Empty`; `Pack_Truncated_Empty`; `Pack_Null_Empty`; `Get_Unknown_Null`; `Markdown_HeadingsListsCode` (asserts `<h4>Перед початком</h4>`, `<ol><li>`, `class="cmd"`, `Копіювати`); `Markdown_EncodesHtml` (`<script>` → `&lt;script&gt;`); `Markdown_CodeKeepsDollarAndQuotes` (`$x = "a"` inside pre unchanged apart from encoding).
- [ ] **Step 2: Run** filter — compile FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** filter, full suite — PASS.
- [ ] **Step 5: Commit** `Add encrypted remediation guide pack and renderer`.

### Task 6: License tool

**Files:**
- Create: `tools/WinAudit.LicenseTool/WinAudit.LicenseTool.csproj` (net8.0 Exe, `ProjectReference` to `src/WinAudit.Core/WinAudit.Core.csproj`), `tools/WinAudit.LicenseTool/Program.cs`, `tools/WinAudit.LicenseTool/Commands.cs`
- Modify: `WinAudit.sln` (add project), `tests/WinAudit.Core.Tests/WinAudit.Core.Tests.csproj` (add `ProjectReference` to the tool), `.gitignore`
- Test: `tests/WinAudit.Core.Tests/LicenseToolTests.cs`

**Interfaces:**
- Consumes: Tasks 1–5.
- Produces: `public static class Commands { int Run(string[] args, TextWriter output, DateTime today); }` (Program.Main = `Commands.Run(args, Console.Out, DateTime.Today)`), commands:
  - `keygen --keys <dir>`: refuses if `signing.json` exists; writes `signing.json` (`{"d","x","y"}` base64), `content.key` (base64 32 bytes), `public.txt`; prints the public key line and the reminder `"Зробіть резервну копію папки <dir>. Без неї нові ліцензії не прийме жодна випущена версія."`.
  - `issue --keys <dir> --name "<ім'я>" --code <WA1-…> [--updates-until yyyy-MM-dd] [--out <file>] [--force]`: invalid code → exit 2 with the parse error; `RecentIssue` hit without `--force` → exit 3 with `"Цьому користувачу вже видано ліцензію <id> <dd.MM.yyyy>. Перевидача — раз на 6 місяців. Додайте --force, щоб видати все одно."`; else writes license (default `license-<id>.key` in current dir), appends journal `<dir>\licenses.csv`, prints id and path.
  - `verify --keys <dir> <file> [--code <WA1-…>]`: prints name, id, dates and, with `--code`, the validator status message (build date = today).
  - `pack --src <dir> --out <file>`: content key from env `WINAUDIT_CONTENT_KEY` (base64) or `--keys <dir>`; collects `<dir>/*.md` (id = file name without extension; `README.md` skipped); no key → prints `"Ключ вмісту не задано — пакет інструкцій не створено."`, exit 0, no file.
  - Default keys dir when `--keys` omitted: `%USERPROFILE%\WinAudit-keys` (`Environment.SpecialFolder.UserProfile`).
- `.gitignore` adds: `*.key`, `signing.json`, `licenses.csv`, `WinAudit-keys/`.

- [ ] **Step 1: Failing tests** (temp dirs): `Keygen_WritesFiles_RefusesSecondRun`; `Issue_ProducesLicenseValidatorAccepts` (validate with `public.txt`, matching hashes from a code built by `MachineCode.Format`); `Issue_DefaultUpdatesOneYear`; `Issue_SecondWithin6Months_Exit3_ForceWorks`; `Issue_BadCode_Exit2`; `Pack_ThenOpen_ReturnsGuide`; `Pack_NoKey_NoFile_Exit0`.
- [ ] **Step 2: Run** `--filter LicenseToolTests` — compile FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** filter, full suite — PASS; `dotnet build tools/WinAudit.LicenseTool` — 0 errors.
- [ ] **Step 5: Commit** `Add license tool: keygen, issue, verify, pack`.

### Task 7: Reports — Short/Detailed, Lite/Pro content

**Files:**
- Modify: `src/WinAudit.Core/Reports/ReportContext.cs`, `ClientReportBuilder.cs`, `TechReportBuilder.cs`, `Html.cs` (CSS for `.fix`, `.cmd`, `.copy`, `.pro`; `copyCmd` script in head), `src/WinAudit.Core/Output/ReportWriter.cs`
- Test: `tests/WinAudit.Core.Tests/ReportTests.cs`, `tests/WinAudit.Core.Tests/SettingsAndWriterTests.cs` (update file-name expectations)

**Interfaces:**
- Consumes: `RemediationPack`, `GuideMarkdown`, `ProductInfo`.
- Produces: `ReportContext` gains `public bool IsPro; public string LicensedTo; public RemediationPack Guides = RemediationPack.Empty;`; loses `ClientName`/`TechComment` usage in output. `ReportWriter.ClientFile = "Короткий-звіт.html"`, `TechFile = "Детальний-звіт.html"`, `CopyClientToDesktop` target `"Короткий-звіт_" + folderName + ".html"`. Class names stay `ClientReportBuilder`/`TechReportBuilder` (ruling: avoids churn; titles change).
- Copy (exact): short title `"Короткий звіт про безпеку комп'ютера"`; detailed title `"Детальний звіт про безпеку комп'ютера"`; Lite teaser heading `"Як виправити ці проблеми?"`, text `"У WinAudit Pro — детальний звіт з покроковими інструкціями до кожної проблеми."` + `ProductInfo.PurchaseContacts`; Pro short note `"Покрокові інструкції «Як виправити» — у детальному звіті."`; detailed fix block `<details class="fix" open><summary>Як виправити</summary>…</details>`; missing guide `"Інструкцій для цієї знахідки ще немає."`; footer in detailed when `LicensedTo` set: `"Ліцензія: {LicensedTo}"`. Footer drops technician/phone/email/site lines and "Коментар майстра" block.

- [ ] **Step 1: Failing tests** — `Short_Title`; `Short_Lite_HasTeaserWithContacts` (owner scan has problems); `Short_Lite_NoProblems_NoTeaser`; `Short_Pro_HasNoteNotTeaser`; `Detailed_Title`; `Detailed_GuideRenderedUnderFinding` (pack with `net.smb1` guide → `class="fix"` after the `net.smb1` card and before the next card); `Detailed_NoGuide_ShowsMissingNote`; `Detailed_Footer_Licensee`; `Reports_NoClientOrMasterWording` (`"клієнт"`, `"майстр"` absent, case-insensitive, both reports); `Writer_NewFileNames`.
- [ ] **Step 2: Run** `--filter ReportTests|SettingsAndWriterTests` — Expected: new tests FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** filter, full suite — PASS.
- [ ] **Step 5: Commit** `Rename reports to short and detailed; add Pro guides and Lite teaser`.

### Task 8: Command line

**Files:**
- Modify: `src/WinAudit.Core/Scan/CommandLine.cs`
- Test: `tests/WinAudit.Core.Tests/CommandLineTests.cs`

**Interfaces:**
- Produces: `CliArgs` fields renamed to `ShortReport`, `DetailedReport` (+ `public bool ReportGiven; public bool PrintMachineCode;`). `/report:` accepts `short`, `full` and aliases `client`→short, `tech`→full. `/machinecode` sets `PrintMachineCode` (no other args required). `Usage = "WinAudit.exe /scan:all|quick|<id>,<id> /report:short,full /out:<папка> [/updates:search] | /machinecode"`. Defaults without `/report:`: `ShortReport = true`, `DetailedReport = true`, `ReportGiven = false` (the app drops Detailed in Lite only when not given; given + Lite → error, Task 9).

- [ ] **Step 1: Failing tests** — `Report_ShortFull`; `Report_ClientTechAliases`; `Report_NotGiven_FlagFalse`; `MachineCode_Flag`; update existing tests to new field names.
- [ ] **Step 2: Run** `--filter CommandLineTests` — FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** filter, full suite — PASS.
- [ ] **Step 5: Commit** `Add short/full reports and /machinecode to the command line`.

### Task 9: App wiring (WinForms)

**Files:**
- Create: `src/WinAudit/HardwareProbe.cs`, `src/WinAudit/LicenseService.cs`
- Modify: `src/WinAudit/AppInfo.cs`, `src/WinAudit/WinAudit.csproj`, `src/WinAudit/ScanService.cs`, `src/WinAudit/Program.cs`, `src/WinAudit/MainForm.cs`, `src/WinAudit/SettingsForm.cs`

**Interfaces:**
- Consumes: Tasks 1–8.
- Produces:
  - `HardwareProbe.Read() -> HardwareComponents` via `System.Management`: `Win32_ComputerSystemProduct.UUID`; `Win32_BaseBoard.SerialNumber`; system disk = `Win32_LogicalDisk` `%SystemDrive%` → `ASSOCIATORS OF … WHERE AssocClass=Win32_LogicalDiskToPartition` → `… Win32_DiskDriveToDiskPartition` → `Win32_DiskDrive.SerialNumber`; MAC = first `Win32_NetworkAdapter WHERE PhysicalAdapter=TRUE AND PNPDeviceID LIKE 'PCI%'` ordered by `Index`, `MACAddress`. Each query in its own try/catch → null.
  - `LicenseService`: `static LicenseCheck Current` (lazy), `static string MachineCodeText` (or error text when hardware unknown), `static void Reload()`, `static RemediationPack Guides()` (opens embedded resource `Remediations.bin` with `Current.ContentKey`; Empty when absent).
  - `AppInfo.BuildDate` from `AssemblyMetadata("BuildDate", "yyyy-MM-dd")` set in csproj via `$([System.DateTime]::UtcNow.ToString('yyyy-MM-dd'))`; csproj embeds `..\..\artifacts\remediations.bin` as `Remediations.bin` when it exists.
  - `ScanService.Run(...)` signature: `(ScanOptions o, bool shortReport, bool detailedReport, string outDirOverride, bool copyShortToDesktop, IProgress<ScanProgress> p, CancellationToken ct)`; detailed and `data.json` written only when `LicenseService.Current.IsPro`; ctx gets `IsPro`, `LicensedTo`, `Guides`. `Regenerate` removed (no comment box any more).
  - Program: `/machinecode` prints the code and exits 0; Lite + `ReportGiven` + `DetailedReport` → stderr `"Детальний звіт доступний у WinAudit Pro."` exit 2; Lite + not given → short only.
  - MainForm: checkboxes `"Короткий"`, `"Детальний 🔒 Pro"` (disabled in Lite; tooltip `"Детальний звіт з інструкціями «Як виправити» — у WinAudit Pro. Ліцензія: ⚙ Налаштування."`; in Pro text `"Детальний"`), `"Зберегти короткий звіт на робочий стіл"`, buttons `"Відкрити короткий звіт"`, `"Відкрити детальний звіт"`. Title appends `" Pro"` after `WinAudit` when Pro.
  - SettingsForm: group «Ліцензія»: status label (`Current.Message`, or `"WinAudit Lite (безкоштовна версія)"` when no file), read-only machine code box + `"Копіювати"`, `"Завантажити файл ліцензії…"` (OpenFileDialog `*.key`) → `LicenseStore.Install` → `Reload` → MessageBox with the new message; MainForm refreshes report checkboxes after the dialog closes.

- [ ] **Step 1: Build** `dotnet build src/WinAudit -c Release` — Expected: 0 errors.
- [ ] **Step 2: Full suite** `dotnet test tests/WinAudit.Core.Tests` — PASS.
- [ ] **Step 3: Commit** `Wire licensing into the app: settings, reports, command line`.

### Task 10: CI, sample guide, docs

**Files:**
- Modify: `.github/workflows/build.yml`, `.github/workflows/release.yml`, `README.md`, `.github/release-notes.md`
- Create: `remediations/README.md` (template + rules), `remediations/net.db.exposed.md`, `docs/licensing.md` (owner guide, Ukrainian)
- Test: `tests/WinAudit.Core.Tests/RemediationFilesTests.cs`

**Interfaces:**
- Workflows (both, before "Build WinAudit.exe"): step `Pack remediation guides` → `dotnet run --project tools/WinAudit.LicenseTool -c Release -- pack --src remediations --out artifacts/remediations.bin` with `env: WINAUDIT_CONTENT_KEY: ${{ secrets.WINAUDIT_CONTENT_KEY }}`. Smoke step: `/report:short` (Lite in CI), expects `Короткий-звіт.html`, asserts `Детальний-звіт.html` and `data.json` absent; extra step runs `WinAudit.exe /machinecode` and checks `^WA1(-[0-9A-HJKMNP-TV-Z]{1,5})+$`. build.yml windows job: `dotnet publish tools/WinAudit.LicenseTool -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o licensetool` + `actions/upload-artifact@v4` name `WinAudit.LicenseTool`. Screenshot step: keep; button glyph lookups unchanged.
- `RemediationFilesTests`: every `remediations/*.md` (except README) has the six headings `## Що це означає`, `## Перед початком`, `## Кроки у вікнах Windows`, `## Команди PowerShell`, `## Як перевірити`, `## Якщо щось пішло не так`, and its file name is a known finding id (list in the test); located via `AppContext.BaseDirectory` up to the repo root.
- `net.db.exposed.md`: PostgreSQL (port 5432, `listen_addresses`, `pg_hba.conf`), Firebird (port 3050, `RemoteBindAddress`), MySQL/MSSQL short notes; "Перед початком" warns: other office PCs may use the database — then restrict to `LocalSubnet` instead of closing.
- README: section «Lite і Pro» (what each has, how to activate, machine code, re-issue rule, terms), CLI update, files table update. `docs/licensing.md`: keygen, backup, adding `WINAUDIT_CONTENT_KEY` secret (Settings → Secrets and variables → Actions), sending the public key to embed in `LicenseKeys.PublicKey`, issuing, re-issue, extending updates, revoking.

- [ ] **Step 1: Failing test** `RemediationFilesTests` (fails: folder missing).
- [ ] **Step 2: Write** `remediations/README.md`, `remediations/net.db.exposed.md` — test PASS.
- [ ] **Step 3: Update** workflows, README, docs, release notes.
- [ ] **Step 4: Full suite** — PASS; push branch; CI green (build, Pester, smoke with `/report:short` and `/machinecode`).
- [ ] **Step 5: Commit** `CI packs guides; docs for Lite/Pro and license issuing`.

### Task 11: Guides for all Critical findings

**Files:**
- Create: `remediations/<id>.md` for: `acc.plaintextPassword`, `acc.uac.off`, `auto.disguisedTask`, `lic.activator`, `lic.hosts.ms`, `lic.kms.home`, `lic.kms.local`, `lic.kms38`, `net.rdp.noNla`, `net.smb1`, `prot.av.none`, `prot.av.outdated`, `prot.threats.active`, `sw.office.unsupported`, `upd.disabled`, `pol.tools.blocked`, `pol.installer.elevated` (plus `net.db.exposed` from Task 10 = 18)
- Modify: `tests/WinAudit.Core.Tests/RemediationFilesTests.cs`

- [ ] **Step 1: Failing test** `AllCriticalFindingsHaveGuides` — the 18 ids above each have a file.
- [ ] **Step 2: Write** the guides for a non-expert: restore point first, when not to act, GUI steps, PowerShell, verify, rollback. Commands only read-safe or reversible; no third-party downloads except official vendor pages.
- [ ] **Step 3: Full suite** — PASS.
- [ ] **Step 4: Commit** `Add remediation guides for all critical findings`.

Warnings (27 ids) follow in a separate plan after the owner reviews these guides.
