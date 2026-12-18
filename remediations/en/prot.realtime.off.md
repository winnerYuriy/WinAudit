## What this means

Microsoft Defender is the antivirus here, but real-time protection is turned off: files are not scanned when they are opened or run. A malicious program from an email or a flash drive can start unnoticed, and Defender will only see it during a manual scan.

## Before you start

- If the computer has a **third-party antivirus**, Defender normally switches itself to passive mode and this finding does not appear. If it does appear, and the third-party antivirus is really running and you are happy with it, do not turn Defender on at the same time: two antivirus programs get in each other's way. It is better to remove the extra one.
- Real-time protection is often switched off on purpose to run a “cracked” program or an activator. Think about whether that happened, and if it did, check the computer after turning protection back on.
- You will need administrator rights.

## Steps in Windows

1. Press **Win+R**, type `windowsdefender:` and press Enter — “Windows Security” opens.
2. Open **Virus & threat protection**.
3. Under **Virus & threat protection settings** click **Manage settings**.
4. Turn on **Real-time protection**.
5. Go back and run a **Quick scan**.

## PowerShell commands

Run PowerShell as administrator:

```powershell
Set-MpPreference -DisableRealtimeMonitoring $false
```

## How to check

```powershell
Get-MpComputerStatus | Select-Object AMRunningMode, RealTimeProtectionEnabled
```

`RealTimeProtectionEnabled` must be `True`. Run WinAudit again: the finding “Real-time virus protection is turned off” will be gone.

## If something goes wrong

- The switch does not turn on or turns itself off — the protection is locked by a policy (the finding “Microsoft Defender protection is turned off or weakened by a policy”) or another program switches it off. Follow the guide for that finding.
- There is no switch and another antivirus is installed — Defender has handed control to it; check that this antivirus is turned on and up to date.
- Defender found threats after you turned it on — do not ignore them: open **Protection history**, remove what was found and run a **Full scan**.
- A program you trust started to be “treated” — do not turn protection off, add an exclusion for that program only.
