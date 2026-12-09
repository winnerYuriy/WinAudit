## What this means

Windows or Office is not activated. Unactivated Windows keeps reminding you about activation, does not let you change personalization, and some features may be limited. Unactivated Office eventually switches to a view-only mode for documents.

## Before you start

- This does not break anything: you only enter a key or sign in to an account.
- If the computer was sold with Windows (a laptop, a ready-made PC), the key is often built into the motherboard — you can find it with the command below.
- If the report has findings about pirated activation or an activator, follow their guides first.

## Steps in Windows

**Windows:**

1. Open **Settings → System → Activation** (in Windows 10: **Update & Security → Activation**).
2. If Windows was once activated on this computer, click **Troubleshoot** — Windows may restore the digital license, especially if it is linked to your Microsoft account.
3. Otherwise click **Change product key** and enter a purchased key.

**Office:**

1. Open Word or Excel → **File → Account**.
2. Sign in with the Microsoft account you bought Office or Microsoft 365 with, and click **Activate**.

## PowerShell commands

Run PowerShell as administrator. View the Windows activation status:

```powershell
cscript //nologo "$env:SystemRoot\System32\slmgr.vbs" /dli
```

The key built into the motherboard (empty means there is none):

```powershell
(Get-CimInstance SoftwareLicensingService).OA3xOriginalProductKey
```

Install a key and activate Windows (replace the X's with your key):

```powershell
cscript //nologo "$env:SystemRoot\System32\slmgr.vbs" /ipk XXXXX-XXXXX-XXXXX-XXXXX-XXXXX
cscript //nologo "$env:SystemRoot\System32\slmgr.vbs" /ato
```

Office license status (if Office is installed):

```powershell
Get-ChildItem "$env:ProgramFiles\Microsoft Office", "${env:ProgramFiles(x86)}\Microsoft Office" -Recurse -Filter OSPP.VBS -ErrorAction SilentlyContinue | ForEach-Object { cscript //nologo $_.FullName /dstatus }
```

## How to check

The `slmgr.vbs /dli` command shows the status "Licensed". For Office, **File → Account** says "Product Activated". Run WinAudit again: the finding “… is not activated” will be gone.

## If something goes wrong

- The key is not accepted — check that it is for the same edition (Home or Pro). The edition is shown in **Settings → System → About**.
- Activation over the internet fails — check the connection and make sure the report does not have the finding “Microsoft license check servers are blocked”.
- You have no key — buy a license in the Microsoft Store or from official sellers. For Office there are free alternatives: LibreOffice, OnlyOffice or the web version of Office at office.com.
