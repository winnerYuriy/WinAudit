## Що це означає

У браузер Google Chrome або Microsoft Edge політикою примусово встановлено розширення. Видалити його звичайним способом неможливо, а в налаштуваннях браузера з'являється напис «Керується вашою організацією». Так роблять рекламні й шпигунські програми: розширення бачить усі сайти, які ви відкриваєте, і може красти паролі. Ідентифікатори розширень наведено в технічних деталях цієї знахідки.

## Перед початком

- **Якщо комп'ютер належить організації**, розширення міг встановити її IT-адміністратор (наприклад, менеджер паролів чи захист від фішингу) — спершу запитайте його.
- Збережіть копію політик (команда нижче), щоб за потреби повернути їх.
- Знадобляться права адміністратора.

## Кроки у вікнах Windows

1. У Chrome відкрийте адресу `chrome://policy`, в Edge — `edge://policy`. Знайдіть політику `ExtensionInstallForcelist`: її значення — ідентифікатор розширення (32 літери) і адреса оновлення.
2. Дізнайтеся, що це за розширення: відкрийте `chromewebstore.google.com/detail/<ідентифікатор>` або `microsoftedge.microsoft.com/addons/detail/<ідентифікатор>`. Якщо сторінки немає — розширення не з офіційного магазину, і це погана ознака.
3. Виконайте команди з наступного розділу, щоб прибрати політику.
4. Закрийте браузер повністю й відкрийте знову. Відкрийте `chrome://extensions` або `edge://extensions` і видаліть розширення.
5. Запустіть повну перевірку антивірусом: програма, що встановила політику, може бути досі на комп'ютері.

## Команди PowerShell

Запустіть PowerShell від імені адміністратора. Подивіться примусові розширення:

```powershell
foreach ($k in 'HKLM:\SOFTWARE\Policies\Google\Chrome\ExtensionInstallForcelist', 'HKCU:\Software\Policies\Google\Chrome\ExtensionInstallForcelist', 'HKLM:\SOFTWARE\Policies\Microsoft\Edge\ExtensionInstallForcelist', 'HKCU:\Software\Policies\Microsoft\Edge\ExtensionInstallForcelist') {
  if (Test-Path $k) { $p = Get-ItemProperty $k; $p.PSObject.Properties | Where-Object Name -notlike 'PS*' | ForEach-Object { [pscustomobject]@{ Key = $k; Value = $_.Value } } }
}
```

Збережіть копію політик браузерів на робочий стіл:

```powershell
reg export "HKLM\SOFTWARE\Policies\Google\Chrome" "$env:USERPROFILE\Desktop\chrome-policy.reg" /y
reg export "HKLM\SOFTWARE\Policies\Microsoft\Edge" "$env:USERPROFILE\Desktop\edge-policy.reg" /y
```

Приберіть примусове встановлення:

```powershell
foreach ($k in 'HKLM:\SOFTWARE\Policies\Google\Chrome\ExtensionInstallForcelist', 'HKCU:\Software\Policies\Google\Chrome\ExtensionInstallForcelist', 'HKLM:\SOFTWARE\Policies\Microsoft\Edge\ExtensionInstallForcelist', 'HKCU:\Software\Policies\Microsoft\Edge\ExtensionInstallForcelist') {
  Remove-Item -Path $k -Recurse -ErrorAction SilentlyContinue
}
```

## Як перевірити

Перезапустіть браузер і відкрийте `chrome://policy` або `edge://policy` — політики `ExtensionInstallForcelist` там бути не повинно, а розширення можна видалити. Запустіть WinAudit ще раз: знахідки «У браузер примусово встановлено розширення» не буде.

## Якщо щось пішло не так

- Політика з'являється знову — програма, що її ставить, досі на комп'ютері. Перевірте Планувальник завдань і встановлені програми, запустіть автономну перевірку Microsoft Defender.
- Потрібне розширення організації зникло — поверніть політики подвійним клацанням по збережених файлах `chrome-policy.reg` чи `edge-policy.reg` і підтвердьте імпорт.
