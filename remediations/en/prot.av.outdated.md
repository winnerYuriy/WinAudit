## What this means

The antivirus signatures have not been updated for a long time, so it does not recognize new viruses. Normally signatures update by themselves several times a day.

## Before you start

- You need an internet connection.
- Check that the date and time on the computer are correct: with the wrong time, updates do not download.
- If the report also has the findings “Automatic Windows updates are turned off” or “Microsoft license check servers are blocked”, fix them first: Microsoft Defender signatures come through the same services.

## Steps in Windows

**Microsoft Defender:**

1. Press **Win+R**, type `windowsdefender:` and press Enter.
2. Open **Virus & threat protection → Protection updates** and click **Check for updates**.
3. Wait until it finishes: the "Last update" date must become today.

**Another antivirus:**

1. Open the antivirus window (the icon next to the clock) and start an update.
2. If the antivirus says the license has expired, renew it or uninstall the antivirus in **Settings → Apps → Installed apps**. After uninstalling, the built-in Microsoft Defender turns on.

## PowerShell commands

Run PowerShell as administrator. Update the Defender signatures:

```powershell
Update-MpSignature
```

If the normal update did not work, download the signatures directly from the Microsoft server:

```powershell
& "$env:ProgramFiles\Windows Defender\MpCmdRun.exe" -SignatureUpdate -MMPC
```

## How to check

```powershell
Get-MpComputerStatus | Select-Object AntivirusSignatureLastUpdated, AntivirusSignatureAge
```

`AntivirusSignatureAge` (the age of the signatures in days) must be `0` or `1`. Run WinAudit again: the finding “Antivirus signatures are out of date” will be gone.

## If something goes wrong

- The update ends with an error — check that the internet works, that the date and time are correct, and that no proxy server is set in **Settings → Network & internet → Proxy**.
- Check that the "Windows Update" service is not disabled: **Win+R** → `services.msc` → "Windows Update" → the startup type is not "Disabled".
- If the signatures stop updating again, run a Defender offline scan: viruses sometimes block antivirus updates.
