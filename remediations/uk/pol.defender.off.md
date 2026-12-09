## Що це означає

У реєстрі встановлено політики, що вимикають або послаблюють Microsoft Defender: антивірус, захист у реальному часі, хмарний захист, або приховано розділ «Захист від вірусів і загроз». Такі політики ставлять активатори, «оптимізатори» Windows і віруси. Поки політики діють, увімкнути захист через «Параметри» не вийде. Які саме значення знайдено, видно в технічних деталях цієї знахідки.

## Перед початком

- **Якщо комп'ютер належить організації з IT-адміністратором, нічого не змінюйте** — зверніться до адміністратора: можливо, захист налаштовано централізовано.
- Якщо встановлено інший антивірус (Kaspersky, ESET, Avast тощо), Defender вимикається сам, без політик. Ця знахідка — саме про політики, тож її варто виправити й тоді.
- Збережіть копію політик (команда нижче). Знадобляться права адміністратора.

## Кроки у вікнах Windows

У Windows Pro можна скористатися редактором групових політик:

1. Натисніть **Win+R**, введіть `gpedit.msc` і натисніть Enter.
2. Відкрийте **Конфігурація комп'ютера → Адміністративні шаблони → Компоненти Windows → Антивірусна програма Microsoft Defender**.
3. Для кожної політики зі станом «Увімкнено» чи «Вимкнено» в цій папці та її підпапках **Захист у реальному часі** і **MAPS** встановіть **«Не задано»**.
4. Відкрийте **Компоненти Windows → Безпека Windows → Захист від вірусів і загроз** → «Приховати область захисту від вірусів і загроз» → **«Не задано»**.

У Windows Home редактора політик немає — скористайтеся командами нижче. Після прибирання політик:

1. Відкрийте **Безпека Windows → Захист від вірусів і загроз → Керування параметрами** і ввімкніть **Захист у реальному часі**, **Хмарний захист** і **Захист від втручання** — останній не дає програмам знову вимкнути Defender.
2. Оновіть бази: **Оновлення захисту від вірусів і загроз → Перевірити наявність оновлень**.
3. Запустіть **Параметри перевірки → Повна перевірка**.

## Команди PowerShell

Запустіть PowerShell від імені адміністратора. Збережіть копію політик на робочий стіл:

```powershell
reg export "HKLM\SOFTWARE\Policies\Microsoft\Windows Defender" "$env:USERPROFILE\Desktop\defender-policy.reg" /y
reg export "HKLM\SOFTWARE\Policies\Microsoft\Windows Defender Security Center" "$env:USERPROFILE\Desktop\defender-center-policy.reg" /y
```

Приберіть політики, що вимикають захист:

```powershell
foreach ($hive in 'HKLM:', 'HKCU:') {
  $d = "$hive\SOFTWARE\Policies\Microsoft\Windows Defender"
  Remove-ItemProperty -Path $d -Name DisableAntiSpyware, DisableAntiVirus, DisableRoutinelyTakingAction -ErrorAction SilentlyContinue
  Remove-ItemProperty -Path "$d\Real-Time Protection" -Name DisableRealtimeMonitoring, DisableBehaviorMonitoring, DisableOnAccessProtection, DisableIOAVProtection, DisableScanOnRealtimeEnable -ErrorAction SilentlyContinue
  Remove-ItemProperty -Path "$d\Spynet" -Name SpynetReporting -ErrorAction SilentlyContinue
  Remove-ItemProperty -Path "$hive\SOFTWARE\Policies\Microsoft\Windows Defender Security Center\Virus and threat protection" -Name UILockdown -ErrorAction SilentlyContinue
}
gpupdate /force
```

Оновіть бази й запустіть повну перевірку:

```powershell
Update-MpSignature
Start-MpScan -ScanType FullScan
```

## Як перевірити

```powershell
Get-MpComputerStatus | Select-Object AntivirusEnabled, RealTimeProtectionEnabled, IsTamperProtected
```

Усі три значення мають бути `True`. Запустіть WinAudit ще раз: знахідки «Захист Microsoft Defender вимкнено або послаблено через політику» не буде.

## Якщо щось пішло не так

- Політики з'являються знову — програма, що їх ставить, досі на комп'ютері. Видаліть «оптимізатори» й активатори, запустіть автономну перевірку: **Безпека Windows → Захист від вірусів і загроз → Параметри перевірки → Автономна перевірка Microsoft Defender**.
- Defender не вмикається, бо встановлено інший антивірус — це нормально, якщо той антивірус працює й оновлюється.
- Щоб повернути попередній стан (лише якщо ці політики свідомо налаштував адміністратор), двічі клацніть збережені файли `.reg` на робочому столі й підтвердьте імпорт.
