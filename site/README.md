# Сайт WinAudit

Рекламна сторінка програми. Це звичайний статичний сайт: `index.html` і `favicon.svg`, без збирання й без сторонніх скриптів. Зовнішні запити — лише шрифти Google Fonts; якщо вони недоступні, сторінка показується системними шрифтами.

## Адреса, ціна, завантаження

- Адреса сайту: `https://winaudit.pages.dev/` (проєкт `winaudit` у Cloudflare Pages). Вона вписана в `<head>` у трьох місцях: `canonical`, `og:url`, `og:image`. Якщо підключите свій домен, замініть її там.
- Ціна Pro: акційна **$10 до 31 грудня 2026**, з 1 січня 2027 — **$25**. Після опівночі за київським часом сторінка сама показує $25, перевикладати її не треба. Але в січні оновіть опис для Google (блок `application/ld+json` у `<head>`): `"price":"25"` і приберіть `"priceValidUntil"`.
- Кнопки завантаження ведуть на `WinAudit.zip` поруч зі сторінкою. Архіву в репозиторії немає (`.gitignore`): його збирають з `WinAudit.exe` останнього релізу перед кожним викладанням.

## Перед публікацією замініть заглушку

| Заглушка | Що підставити |
|---|---|
| `[КОНТАКТИ ПРОДАВЦЯ]` | Як надіслати код комп'ютера: Telegram-бот, e-mail, телефон. |

Перевірити, що нічого не лишилося:

```powershell
Select-String -Path site\index.html -Pattern '\[ЦІНА\]|\[ПОСИЛАННЯ|\[КОНТАКТИ|\[АДРЕСА'
```

## Як викласти

Сайт викладається в Cloudflare Pages, проєкт `winaudit`. Потрібен API-токен Cloudflare з дозволом **Pages: Write** (шаблон «Edit Cloudflare Workers» його містить).

1. Покладіть `WinAudit.exe` з останнього релізу в архів `site/WinAudit.zip`:

   ```powershell
   Compress-Archive -Path WinAudit.exe -DestinationPath site\WinAudit.zip -Force
   ```

2. Викладіть папку:

   ```powershell
   $env:CLOUDFLARE_API_TOKEN = "<токен>"
   npx wrangler pages deploy site --project-name winaudit --branch main
   ```

Викладайте всю папку разом: `index.html`, `favicon.svg`, `og.png`, `WinAudit.zip`. Файл `README.md` на сайті не заважає, але й не потрібен.

## Карточка в месенджерах і пошук

- `og.png` (1200×630) — картинка, яку показують Telegram, Viber, Facebook, LinkedIn, коли хтось ділиться посиланням. Месенджер бере її за повною адресою з `og:image`.
- Перевірити карточку: developers.facebook.com/tools/debug. Telegram кешує карточки; щоб оновити після змін, надішліть посилання боту @WebpageBot.
- Щоб сайт з'явився в Google, додайте його в Google Search Console і надішліть головну сторінку на індексацію.
- Картинку можна перемалювати: відкрийте будь-який редактор, розмір 1200×630, файл до 1 МБ, PNG або JPG з тією самою назвою.
