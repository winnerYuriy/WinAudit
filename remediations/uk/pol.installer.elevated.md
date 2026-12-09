## Що це означає

Увімкнено політику «Завжди встановлювати з підвищеними привілеями» (`AlwaysInstallElevated`). Через неї кожен інсталятор `.msi` отримує повні права системи без запиту UAC. Цим користуються віруси, щоб захопити комп'ютер.

## Перед початком

- Деякі організації вмикають цю політику, щоб співробітники могли самі встановлювати програми. На комп'ютері організації спершу запитайте IT-адміністратора.
- Після вимкнення встановлення програм знову проситиме пароль або підтвердження адміністратора — так і має бути.
- Знадобляться права адміністратора.

## Кроки у вікнах Windows

У Windows Pro:

1. Натисніть **Win+R**, введіть `gpedit.msc` і натисніть Enter.
2. Відкрийте **Конфігурація комп'ютера → Адміністративні шаблони → Компоненти Windows → Інсталятор Windows**.
3. Двічі клацніть **«Завжди встановлювати з підвищеними привілеями»**, виберіть **«Не задано»** і натисніть **OK**.
4. Повторіть те саме в розділі **Конфігурація користувача → Адміністративні шаблони → Компоненти Windows → Інсталятор Windows**.

У Windows Home редактора політик немає — скористайтеся командами нижче.

## Команди PowerShell

Запустіть PowerShell від імені адміністратора. Збережіть резервну копію:

```powershell
reg export "HKLM\SOFTWARE\Policies\Microsoft\Windows\Installer" "$env:USERPROFILE\Desktop\installer-policy.reg" /y
```

Вимкніть політику для комп'ютера й поточного користувача:

```powershell
Remove-ItemProperty -Path 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\Installer', 'HKCU:\Software\Policies\Microsoft\Windows\Installer' -Name AlwaysInstallElevated -ErrorAction SilentlyContinue
gpupdate /force
```

## Як перевірити

```powershell
Get-ItemProperty 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\Installer', 'HKCU:\Software\Policies\Microsoft\Windows\Installer' -ErrorAction SilentlyContinue | Select-Object PSPath, AlwaysInstallElevated
```

У колонці `AlwaysInstallElevated` не має бути `1`. Запустіть WinAudit ще раз: знахідки «Будь-яка програма встановлюється з правами адміністратора» не буде.

## Якщо щось пішло не так

- Якщо політика з'являється знову, її задає групова політика організації або шкідлива програма. На домашньому комп'ютері перевірте його антивірусом.
- Щоб повернути попередній стан, двічі клацніть збережений файл `installer-policy.reg` на робочому столі й підтвердьте імпорт.
