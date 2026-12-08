## Що це означає

У системному файлі `hosts` заблоковано сервери Microsoft, які перевіряють ліцензію й активацію. Так роблять активатори, щоб приховати піратську активацію. Заодно можуть перестати працювати оновлення Windows, Office і антивірусу. Заблоковані адреси наведено в технічних деталях цієї знахідки.

## Перед початком

- Якщо Windows чи Office активовано піратським способом, після очищення `hosts` вони можуть показати «не активовано». Тоді виконайте також інструкцію до знахідок про активатор.
- Перед зміною збережіть копію файлу `hosts` (команда нижче).
- Знадобляться права адміністратора.

## Кроки у вікнах Windows

1. Натисніть **Пуск**, введіть `Блокнот`, клацніть правою кнопкою → **Запуск від імені адміністратора**.
2. **Файл → Відкрити**, у полі імені файлу вставте `C:\Windows\System32\drivers\etc\hosts` і натисніть **Відкрити**.
3. Видаліть рядки з адресами Microsoft та словами `activation`, `licensing`, `validation`, `genuine` (наприклад, `0.0.0.0 activation.sls.microsoft.com`). Рядки, що починаються з `#`, — це коментарі, їх можна не чіпати.
4. Збережіть файл (**Ctrl+S**).

## Команди PowerShell

Запустіть PowerShell від імені адміністратора. Збережіть копію і подивіться, які рядки блокують Microsoft:

```powershell
$h = "$env:SystemRoot\System32\drivers\etc\hosts"
Copy-Item $h "$h.winaudit.bak" -Force
Select-String -Path $h -Pattern 'microsoft|activation|licens|validation|genuine' | Where-Object { $_.Line -notmatch '^\s*#' }
```

Видаліть ці рядки й очистіть кеш DNS:

```powershell
$h = "$env:SystemRoot\System32\drivers\etc\hosts"
$keep = Get-Content $h | Where-Object { $_ -match '^\s*#' -or $_ -notmatch 'microsoft|activation|licens|validation|genuine' }
Set-Content -Path $h -Value $keep -Encoding ASCII
ipconfig /flushdns
```

## Як перевірити

Повторіть команду `Select-String` з першого блоку — вона нічого не має вивести. Запустіть WinAudit ще раз: знахідки «Заблоковано сервери перевірки ліцензій Microsoft» не буде.

## Якщо щось пішло не так

- Антивірус або Windows не дає зберегти файл — переконайтеся, що Блокнот або PowerShell запущено від імені адміністратора.
- Щоб повернути попередній файл:

```powershell
Copy-Item "$env:SystemRoot\System32\drivers\etc\hosts.winaudit.bak" "$env:SystemRoot\System32\drivers\etc\hosts" -Force
```

- Якщо рядки з'являються знову, на комп'ютері лишився активатор, який їх дописує. Виконайте інструкцію до знахідки «Знайдено сліди програми-активатора».
