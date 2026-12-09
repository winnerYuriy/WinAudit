## Що це означає

Windows або Office «активується» через сервер ліцензій, що працює на цьому самому комп'ютері (адреса `127.0.0.1` чи `localhost`). Справжні сервери ліцензій так не працюють — це підроблений сервер, який встановив активатор. Він постійно працює у фоні з правами системи.

## Перед початком

- Після видалення підробленого сервера Windows або Office може показати «не активовано». Для легальної роботи потрібен ключ або цифрова ліцензія.
- Створіть точку відновлення:

```powershell
Checkpoint-Computer -Description "WinAudit: перед видаленням KMS-сервера" -RestorePointType MODIFY_SETTINGS
```

- Знадобляться права адміністратора.

## Кроки у вікнах Windows

1. Виконайте інструкцію до знахідки «Знайдено сліди програми-активатора», якщо вона є у звіті: там описано, як прибрати службу, завдання, файли й винятки антивірусу.
2. Якщо такої знахідки немає, відкрийте **Win+R** → `services.msc` і знайдіть службу з «KMS» у назві (наприклад, «KMSELDI»). Відкрийте її → **Зупинити**, тип запуску **«Вимкнуто»**.
3. Запустіть повну перевірку в «Безпеці Windows» (**Win+R** → `windowsdefender:` → **Захист від вірусів і загроз → Параметри перевірки → Повна перевірка**).
4. Введіть легальний ключ: **Параметри → Система → Активація → Змінити ключ продукту**.

## Команди PowerShell

Запустіть PowerShell від імені адміністратора. Знайдіть програму, яка працює як сервер ліцензій (порт 1688):

```powershell
Get-NetTCPConnection -State Listen -LocalPort 1688 -ErrorAction SilentlyContinue | ForEach-Object { Get-Process -Id $_.OwningProcess | Select-Object Id, ProcessName, Path }
Get-CimInstance Win32_Service | Where-Object { "$($_.Name) $($_.DisplayName) $($_.PathName)" -match 'KMS' } | Select-Object Name, State, PathName
```

Зупиніть і вимкніть знайдену службу (підставте її назву):

```powershell
Stop-Service -Name 'НазваСлужби' -Force
Set-Service -Name 'НазваСлужби' -StartupType Disabled
```

Приберіть адресу підробленого сервера з налаштувань Windows і, якщо є, Office:

```powershell
cscript //nologo "$env:SystemRoot\System32\slmgr.vbs" /ckms
Get-ChildItem "$env:ProgramFiles\Microsoft Office", "${env:ProgramFiles(x86)}\Microsoft Office" -Recurse -Filter OSPP.VBS -ErrorAction SilentlyContinue | ForEach-Object { cscript //nologo $_.FullName /remhst }
```

Встановіть легальний ключ і активуйте Windows (замініть X на свій ключ):

```powershell
cscript //nologo "$env:SystemRoot\System32\slmgr.vbs" /ipk XXXXX-XXXXX-XXXXX-XXXXX-XXXXX
cscript //nologo "$env:SystemRoot\System32\slmgr.vbs" /ato
```

## Як перевірити

Повторіть першу команду: на порту 1688 нічого не має працювати. Команда `cscript //nologo "$env:SystemRoot\System32\slmgr.vbs" /dli` не показує `127.0.0.1` в адресі сервера KMS. Запустіть WinAudit ще раз: знахідки «… на комп'ютері працює підроблений сервер активації» не буде.

## Якщо щось пішло не так

- Windows пише «не активовано» — це очікувано, доки ви не введете легальний ключ; система працюватиме далі.
- Служба з'являється знову — на комп'ютері лишилися файли або завдання активатора. Виконайте інструкцію до знахідки «Знайдено сліди програми-активатора» й автономну перевірку Defender.
- Повернути все, як було, можна точкою відновлення: **Win+R** → `rstrui` (але разом із нею повернеться й активатор).
