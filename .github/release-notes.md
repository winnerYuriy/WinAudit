## WinAudit — утиліта перевірки безпеки ОС Windows 10/11

Завантажте `WinAudit.exe` нижче й запустіть. Встановлювати нічого не треба: це один файл, його можна запускати з флешки.

Ви вибираєте розділи перевірки галочками й отримуєте HTML-звіт:

- **Короткий звіт** (WinAudit Lite, безкоштовно) — простими словами, з оцінкою «Добре / Є ризики / Критично» і порадами.
- **Детальний звіт** (WinAudit Pro) — усі знахідки з технічними деталями та покрокові інструкції «Як виправити» з командами, які можна скопіювати.
  Інструкції є для всіх критичних знахідок і попереджень.

Щоб отримати Pro, відкрийте **⚙ Налаштування → Ліцензія**, скопіюйте код комп'ютера й надішліть його Telegram-боту [@WinAuditProBot](https://t.me/WinAuditProBot). Отриманий файл ліцензії (`.key`) завантажте кнопкою «Завантажити файл ліцензії…». **До 31 грудня 2026 Pro для України — безкоштовно.**

Сайт програми: https://winaudit.pages.dev/

**Вимоги:** Windows 10 або 11, права адміністратора.

Утиліта **нічого не змінює на комп'ютері** й нічого не надсилає в інтернет. Вона лише читає налаштування й записує звіти. Ліцензія перевіряється без інтернету.

### Попередження Windows SmartScreen

Файл не підписаний сертифікатом розробника, тому під час першого запуску Windows може показати «Windows захистила ваш ПК» або «Невідомий видавець». Натисніть **Докладніше → Виконати однаково**.

Докладна інструкція — у файлі README репозиторію.

---

## WinAudit — security check for Windows 10/11 (English)

The program speaks English or Ukrainian, following the Windows language; you can switch it in **⚙ Settings**. Reports and “How to fix” guides come in the same language.

Download `WinAudit.exe` below and run it. Nothing to install: it is one file, and it can run from a USB drive.

You pick the check sections with checkboxes and get an HTML report:

- **Summary report** (WinAudit Lite, free) — in plain words, with a “Good / At risk / Critical” rating and advice.
- **Detailed report** (WinAudit Pro, $25) — all findings with technical details and step-by-step “How to fix” guides with commands you can copy. There are guides for every critical finding and warning.

To get Pro, open **⚙ Settings → License**, copy the computer code and send it to the Telegram bot [@WinAuditProBot](https://t.me/WinAuditProBot?start=en). Load the license file (`.key`) you receive with the “Load license file…” button.

Website: https://winaudit.pages.dev/en/

**Requirements:** Windows 10 or 11, administrator rights.

The program **changes nothing on the computer** and sends nothing to the internet. It only reads settings and writes reports. The license is checked offline.

### Windows SmartScreen warning

The file is not signed with a developer certificate, so on the first run Windows may show “Windows protected your PC” or “Unknown publisher”. Click **More info → Run anyway**.
