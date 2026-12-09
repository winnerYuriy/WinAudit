## What this means

The computer has unofficial ("cracked") builds of programs installed — so-called RePacks by third-party authors. They are downloaded from torrents and unverified sites and often contain viruses, miners or password-stealing programs. The program names are listed in the technical details of this finding.

## Before you start

- Before uninstalling, **save** the documents, projects and settings of these programs (for example, export the settings or copy the projects folder).
- Prepare a replacement: the official version from the vendor's site (often there is a free or trial one) or a free alternative.
- You will need administrator rights.

## Steps in Windows

1. Open **Settings → Apps → Installed apps**.
2. Find each program from the technical details of the finding and click **Uninstall**.
3. Run a full antivirus scan: **Win+R** → `windowsdefender:` → **Virus & threat protection → Scan options → Full scan**.
4. Install the official version of the program from its vendor's site or a free alternative.

## PowerShell commands

View installed programs that look like unofficial builds:

```powershell
$rx = '(?i)\bRe-?Packs?\b|\b(Andreyonohov|KpoJIuK|Dodakaedr|elchupacabra|Diakov|xetrin|Xabib|conservator|TryRooM|ivandubskoj|BELOFF|SanLex|LRepacks|ZVSRus|Lsuper)\b|\bCrack(ed)?\b|\bActivator\b|\bKMSAuto\b|\bKMSpico\b'
Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*' -ErrorAction SilentlyContinue |
  Where-Object { "$($_.DisplayName) $($_.Publisher)" -match $rx } | Select-Object DisplayName, Publisher, DisplayVersion
```

After uninstalling, run a full antivirus scan (PowerShell as administrator):

```powershell
Start-MpScan -ScanType FullScan
```

## How to check

Run the first command again — it must print nothing. Run WinAudit again: the finding “Unofficial (cracked) builds of programs installed: …” will be gone.

## If something goes wrong

- The program does not uninstall through "Settings" — run its uninstaller from the program folder (the `unins000.exe` or `uninstall.exe` file) or restart the computer first.
- The antivirus found threats — follow the guide for the finding “The antivirus found threats that are not removed yet” and change your email and bank passwords from another device.
- You cannot do without this program and cannot buy it now — look on the vendor's site for a free edition for home or non-commercial use.
