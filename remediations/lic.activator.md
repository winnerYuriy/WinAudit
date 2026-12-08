## Що це означає

На комп'ютері знайдено сліди програми для «безкоштовної» активації Windows чи Office (KMSAuto, KMSpico, AAct тощо): її файли, завдання в Планувальнику, службу, винятки в антивірусі або підміну системного файлу активації. Такі програми працюють з повними правами системи й часто містять віруси, а щоб вони працювали, їх самих додають у винятки антивірусу. Перелік знайдених слідів наведено в технічних деталях цієї знахідки.

## Перед початком

- **Після видалення активатора Windows або Office може показати «не активовано».** Це очікувано: для легальної роботи потрібен ключ або цифрова ліцензія. Нічого не зламається — Windows працюватиме далі й нагадуватиме про активацію.
- Якщо комп'ютер продавався з Windows (ноутбук, готовий ПК), ключ часто вшитий у материнську плату — його можна знайти командою нижче.
- Збережіть відкриті документи й створіть точку відновлення:

```powershell
Checkpoint-Computer -Description "WinAudit: перед видаленням активатора" -RestorePointType MODIFY_SETTINGS
```

- Знадобляться права адміністратора.

## Кроки у вікнах Windows

1. **Винятки антивірусу.** Натисніть **Win+R**, введіть `windowsdefender:` → **Захист від вірусів і загроз → Керування параметрами → Винятки → Додати або видалити винятки**. Видаліть усі винятки, що містять KMS, AAct, AutoPico, Activator тощо.
2. **Завдання.** **Win+R** → `taskschd.msc`. Знайдіть завдання з назвами з технічних деталей (наприклад, «AutoPico Daily Restart», «KMSAuto»), клацніть правою кнопкою → **Видалити**.
3. **Служби.** **Win+R** → `services.msc`. Знайдіть службу активатора (наприклад, «KMSELDI», «Service KMSELDI»), відкрийте її → **Зупинити**, тип запуску **«Вимкнуто»**.
4. **Повна перевірка антивірусом.** У «Безпеці Windows» → **Параметри перевірки → Повна перевірка**. Defender сам видалить більшість файлів активатора (він називає їх `HackTool:Win32/AutoKMS` тощо).
5. **Залишки файлів.** Видаліть папки й файли з технічних деталей, яких не видалив антивірус (наприклад, `C:\ProgramData\KMSAutoS`, `C:\Windows\AAct.exe`).
6. **Легальна активація.** Відкрийте **Параметри → Система → Активація** і натисніть **Змінити ключ продукту**, введіть куплений ключ або ключ із материнської плати. Якщо Windows колись була активована легально на цьому комп'ютері, натисніть **Усунення несправностей** — Windows може відновити цифрову ліцензію.

## Команди PowerShell

Запустіть PowerShell від імені адміністратора.

Винятки антивірусу, пов'язані з активатором:

```powershell
$mp = Get-MpPreference
@($mp.ExclusionPath) + @($mp.ExclusionProcess) | Where-Object { $_ -match 'KMS|AAct|Pico|Ratiborus|SECOH|Activat' }
```

Видаліть їх:

```powershell
$mp = Get-MpPreference
$mp.ExclusionPath | Where-Object { $_ -match 'KMS|AAct|Pico|Ratiborus|SECOH|Activat' } | ForEach-Object { Remove-MpPreference -ExclusionPath $_ }
$mp.ExclusionProcess | Where-Object { $_ -match 'KMS|AAct|Pico|Ratiborus|SECOH|Activat' } | ForEach-Object { Remove-MpPreference -ExclusionProcess $_ }
```

Приберіть підміну системного файлу активації (параметр `Debugger`):

```powershell
$ifeo = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options'
foreach ($exe in 'SppExtComObj.exe', 'sppsvc.exe', 'osppsvc.exe') { Remove-ItemProperty -Path "$ifeo\$exe" -Name Debugger, VerifierDlls -ErrorAction SilentlyContinue }
```

Запустіть повну перевірку антивірусом:

```powershell
Start-MpScan -ScanType FullScan
```

Ключ Windows, вшитий у материнську плату (якщо є):

```powershell
(Get-CimInstance SoftwareLicensingService).OA3xOriginalProductKey
```

Встановіть легальний ключ і активуйте Windows (замініть X на свій ключ):

```powershell
cscript //nologo "$env:SystemRoot\System32\slmgr.vbs" /ckms
cscript //nologo "$env:SystemRoot\System32\slmgr.vbs" /ipk XXXXX-XXXXX-XXXXX-XXXXX-XXXXX
cscript //nologo "$env:SystemRoot\System32\slmgr.vbs" /ato
```

## Як перевірити

```powershell
cscript //nologo "$env:SystemRoot\System32\slmgr.vbs" /dli
```

У рядку опису не має бути `VOLUME_KMSCLIENT`, а стан ліцензії — «Licensed» («Ліцензовано»). Запустіть WinAudit ще раз: знахідки «Знайдено сліди програми-активатора» не буде.

## Якщо щось пішло не так

- Windows пише «не активовано» — це очікувано, доки ви не введете легальний ключ. Ключ Windows Home чи Pro можна купити в Microsoft Store або в офіційних продавців.
- Якщо встановлена редакція Windows Enterprise або LTSC (її часто ставлять разом з активатором), ключ Home чи Pro до неї не підійде. Тоді потрібно перевстановити Windows Home/Pro (спершу збережіть дані).
- Якщо після змін щось працює неправильно, скористайтеся точкою відновлення: **Win+R** → `rstrui` → «WinAudit: перед видаленням активатора». Зверніть увагу: точка відновлення поверне й активатор.
