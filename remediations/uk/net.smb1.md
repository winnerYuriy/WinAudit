## Що це означає

Увімкнено застарілий протокол спільного доступу до файлів SMB 1.0. Саме через нього в 2017 році поширювався вірус-вимагач WannaCry. Microsoft не рекомендує використовувати SMB1 і в нових версіях Windows вимикає його за замовчуванням.

## Перед початком

- SMB1 іноді потрібен дуже старим пристроям: мережевим сховищам (NAS), принтерам і сканерам із функцією «сканувати в папку», роутерам із USB-диском, комп'ютерам з Windows XP. Після вимкнення вони можуть перестати бачити спільні папки.
- Краще оновити прошивку такого пристрою або ввімкнути на ньому SMB2/SMB3, ніж залишати SMB1 на всіх комп'ютерах.
- Знадобляться права адміністратора й перезавантаження.

## Кроки у вікнах Windows

1. Натисніть **Win+R**, введіть `optionalfeatures` і натисніть Enter.
2. Зніміть галочку **«Підтримка спільного доступу до файлів SMB 1.0/CIFS»** (разом з усіма вкладеними пунктами).
3. Натисніть **OK** і перезавантажте комп'ютер, коли Windows попросить.

## Команди PowerShell

Запустіть PowerShell від імені адміністратора:

```powershell
Set-SmbServerConfiguration -EnableSMB1Protocol $false -Force
Disable-WindowsOptionalFeature -Online -FeatureName SMB1Protocol -NoRestart
```

Потім перезавантажте комп'ютер:

```powershell
Restart-Computer
```

## Як перевірити

```powershell
Get-WindowsOptionalFeature -Online -FeatureName SMB1Protocol | Select-Object State
Get-SmbServerConfiguration | Select-Object EnableSMB1Protocol
```

Має бути `Disabled` і `False`. Запустіть WinAudit ще раз: знахідки «Увімкнено застарілий протокол спільного доступу SMB1» не буде.

## Якщо щось пішло не так

- Якщо старий принтер, сканер чи NAS перестав працювати, спершу пошукайте оновлення прошивки на сайті виробника пристрою.
- Тимчасово повернути SMB1 можна так (і перезавантажити комп'ютер):

```powershell
Enable-WindowsOptionalFeature -Online -FeatureName SMB1Protocol -NoRestart
```
