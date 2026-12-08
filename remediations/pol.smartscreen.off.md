## Що це означає

Політика вимикає SmartScreen — у Windows, у браузері Edge або фільтр шахрайських сайтів. Windows і браузер не попереджатимуть, коли ви відкриваєте невідому програму, шкідливий файл чи фішинговий сайт. Які саме значення знайдено, видно в технічних деталях цієї знахідки.

## Перед початком

- **Якщо комп'ютер належить організації з IT-адміністратором, нічого не змінюйте** — зверніться до адміністратора.
- Після ввімкнення SmartScreen іноді попереджатиме про рідкісні, але безпечні програми. Тоді натисніть **Докладніше → Усе одно запустити** — лише якщо ви впевнені, звідки програма.
- Збережіть копію політик (команда нижче). Знадобляться права адміністратора.

## Кроки у вікнах Windows

У Windows Pro можна скористатися редактором групових політик:

1. Натисніть **Win+R**, введіть `gpedit.msc` і натисніть Enter.
2. Відкрийте **Конфігурація комп'ютера → Адміністративні шаблони → Компоненти Windows → Провідник файлів** → «Налаштувати Windows Defender SmartScreen» → **«Не задано»**.
3. Якщо встановлено шаблони Edge, там само відкрийте **Microsoft Edge → Параметри SmartScreen** → «Налаштувати Microsoft Defender SmartScreen» → **«Не задано»**.

Після прибирання політик (тут або командами нижче):

1. Відкрийте **Безпека Windows → Керування програмами та браузером → Параметри захисту на основі репутації**.
2. Увімкніть **Перевірку програм і файлів**, **SmartScreen для Microsoft Edge** і **Блокування потенційно небажаних програм**.

## Команди PowerShell

Запустіть PowerShell від імені адміністратора. Збережіть копію політик на робочий стіл:

```powershell
reg export "HKLM\SOFTWARE\Policies\Microsoft\Windows\System" "$env:USERPROFILE\Desktop\windows-system-policy.reg" /y
reg export "HKLM\SOFTWARE\Policies\Microsoft\Edge" "$env:USERPROFILE\Desktop\edge-policy.reg" /y
```

Приберіть політики, що вимикають SmartScreen:

```powershell
foreach ($hive in 'HKLM:', 'HKCU:') {
  Remove-ItemProperty -Path "$hive\SOFTWARE\Policies\Microsoft\Windows\System" -Name EnableSmartScreen -ErrorAction SilentlyContinue
  Remove-ItemProperty -Path "$hive\SOFTWARE\Policies\Microsoft\Edge" -Name SmartScreenEnabled -ErrorAction SilentlyContinue
  Remove-ItemProperty -Path "$hive\SOFTWARE\Policies\Microsoft\MicrosoftEdge\PhishingFilter" -Name EnabledV9 -ErrorAction SilentlyContinue
}
gpupdate /force
```

## Як перевірити

Відкрийте в Edge адресу `edge://policy` — політики `SmartScreenEnabled` там бути не повинно. У **Безпека Windows → Керування програмами та браузером** не має бути написів «Цей параметр керується адміністратором». Запустіть WinAudit ще раз: знахідки «SmartScreen вимкнено через політику» не буде.

## Якщо щось пішло не так

- SmartScreen блокує потрібну програму, якій ви довіряєте, — натисніть **Докладніше → Усе одно запустити**. Не вимикайте SmartScreen повністю.
- Політика з'являється знову — її ставить програма чи вірус. Перевірте комп'ютер антивірусом.
- Щоб повернути попередній стан, двічі клацніть збережені файли `.reg` на робочому столі й підтвердьте імпорт.
