## What this means

The installed version of Microsoft Office no longer gets security updates (support for Office 2007, 2010, 2013, 2016 and 2019 has ended, and for Office 2021 in October 2026). Viruses often spread through Word and Excel documents, and nobody fixes the holes in old Office any more.

## Before you start

- Choose what to move to: Microsoft 365, Office Home 2024 or a free office suite.
- **Microsoft 365** (subscription) — always the current version.
- **Office Home 2024** — a one-time purchase, security updates until October 2029.
- Free **LibreOffice** or **OnlyOffice** open Word and Excel documents, but complex macros and some templates may work differently.
- Download only from official sites: office.com, libreoffice.org, onlyoffice.com.
- Save what matters: your own templates, macros and Outlook mail data (in Outlook: **File → Account Settings → Data Files** — it shows where the `.pst` files are).
- If Office is activated by an activator (the report has findings about pirated activation), install the new Office only after the old one and the activator are removed.

## Steps in Windows

1. Open **Settings → Apps → Installed apps** (in Windows 10: **Settings → Apps**).
2. Find the old **Microsoft Office** (the name and version are in the technical details of the finding) and click **Uninstall**.
3. Restart the computer.
4. Install the office suite you chose from its official site and sign in to your account (for Microsoft 365 / Office 2024).
5. Open a few important documents and make sure they display correctly.

## PowerShell commands

See which versions of Office are installed:

```powershell
Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*' |
  Where-Object { $_.DisplayName -match 'Microsoft Office|Microsoft 365' } | Select-Object DisplayName, DisplayVersion | Sort-Object DisplayName
```

## How to check

Run the command again: the old version must not be on the list. Run WinAudit again: the finding “Microsoft Office no longer gets security updates” will be gone.

## If something goes wrong

- The old Office does not uninstall through "Settings" — use Microsoft's official "Support and Recovery Assistant" (SaRA) tool, available at support.microsoft.com (search for "uninstall Office").
- A document looks wrong in LibreOffice or OnlyOffice — save it as `.docx` / `.xlsx` and open it in the web version of Office at office.com (free with a Microsoft account).
- Outlook mail data can be connected in the new Outlook: **File → Open & Export → Open Outlook Data File** → choose the saved `.pst`.
