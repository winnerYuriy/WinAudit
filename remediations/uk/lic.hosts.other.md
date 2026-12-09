## Що це означає

У системному файлі `hosts` заблоковано сервери, через які програми перевіряють ліцензію (Adobe, Autodesk, Corel, JetBrains, Wondershare, антивіруси тощо). Так роблять «зламані» версії програм, щоб вони не дізналися, що ліцензії немає. Зламане ПЗ завантажують з неперевірених сайтів, і воно часто містить віруси чи майнери. Заблоковані адреси наведено в технічних деталях цієї знахідки.

## Перед початком

- За адресами визначте програму: `adobe` — Photoshop, Acrobat тощо; `autodesk` — AutoCAD; `corel` — CorelDRAW; `jetbrains` — програми для розробників; `kaspersky`, `eset`, `avast` — антивірус.
- Після очищення `hosts` зламана програма може **перестати працювати** або почати вимагати ліцензію — це очікувано. Правильне рішення — купити ліцензію або перейти на безкоштовну альтернативу (наприклад, GIMP, LibreOffice Draw, FreeCAD).
- Збережіть копію файлу `hosts` (команда нижче). Знадобляться права адміністратора.

## Кроки у вікнах Windows

1. Видаліть зламану програму: **Параметри → Програми → Встановлені програми** → програма → **Видалити**.
2. Натисніть **Пуск**, введіть `Блокнот`, клацніть правою кнопкою → **Запуск від імені адміністратора**.
3. **Файл → Відкрити**, вставте `C:\Windows\System32\drivers\etc\hosts` і натисніть **Відкрити**.
4. Видаліть рядки з адресами з технічних деталей знахідки (наприклад, `127.0.0.1 activate.adobe.com`). Рядки, що починаються з `#`, — коментарі, їх можна не чіпати.
5. Збережіть файл (**Ctrl+S**).
6. Запустіть повну перевірку антивірусом: **Win+R** → `windowsdefender:` → **Захист від вірусів і загроз → Параметри перевірки → Повна перевірка**.

## Команди PowerShell

Запустіть PowerShell від імені адміністратора. Збережіть копію і подивіться рядки, що блокують сервери ліцензій:

```powershell
$h = "$env:SystemRoot\System32\drivers\etc\hosts"
Copy-Item $h "$h.winaudit.bak" -Force
Select-String -Path $h -Pattern 'activation|licens|validation|genuine|adobe|autodesk|embarcadero|codegear|sanctuary|jetbrains|corel|wondershare|ableton|avast|kaspersky|eset' | Where-Object { $_.Line -notmatch '^\s*#' }
```

Видаліть ці рядки й очистіть кеш DNS:

```powershell
$h = "$env:SystemRoot\System32\drivers\etc\hosts"
$rx = 'activation|licens|validation|genuine|adobe|autodesk|embarcadero|codegear|sanctuary|jetbrains|corel|wondershare|ableton|avast|kaspersky|eset'
$keep = Get-Content $h | Where-Object { $_ -match '^\s*#' -or $_ -notmatch $rx }
Set-Content -Path $h -Value $keep -Encoding ASCII
ipconfig /flushdns
```

## Як перевірити

Повторіть команду `Select-String` з першого блоку — вона нічого не має вивести. Запустіть WinAudit ще раз: знахідки «Заблоковано сервери перевірки ліцензій програм» не буде.

## Якщо щось пішло не так

- Програма, яку ви купили законно, перестала працювати — увійдіть у ній в обліковий запис, з якого купували, або зверніться до підтримки виробника.
- Щоб повернути попередній файл:

```powershell
Copy-Item "$env:SystemRoot\System32\drivers\etc\hosts.winaudit.bak" "$env:SystemRoot\System32\drivers\etc\hosts" -Force
```

- Рядки з'являються знову — зламана програма або її «активатор» лишилися на комп'ютері. Знайдіть і видаліть їх, потім повторіть кроки.
