## What this means

A third-party antivirus is running on the computer: its service is started and its file is signed by the vendor. But Windows Security Center does not know about it, so Windows thinks there is no antivirus and shows only Microsoft Defender, turned off, in Windows Security. The antivirus itself most likely protects the computer, but Windows will not warn you if it stops working.

## Before you start

- Do not turn on Microsoft Defender alongside a third-party antivirus: they get in each other's way.
- Before reinstalling, make sure you have the license key or the vendor account the license is tied to.
- If the computer belongs to an organization, its administrator may manage the antivirus: ask them first.

## Steps in Windows

1. Restart the computer: after an update, an antivirus sometimes registers with Windows again only after a restart.
2. Press **Win+R**, type `windowsdefender:` and press Enter. Open **Virus & threat protection**. If it names your antivirus, all is well.
3. If not, open the antivirus itself, look for error messages in it, and update the program to the latest version.
4. If that does not help: **Settings → Apps → Installed apps** → the antivirus → **Modify** and choose repair if the setup wizard offers it.
5. If there is no repair option or it does not help, download the installer from the vendor's official site and reinstall the antivirus.

## PowerShell commands

Run PowerShell as administrator. See which antiviruses Windows Security Center knows:

```powershell
Get-CimInstance -Namespace root/SecurityCenter2 -ClassName AntiVirusProduct | Select-Object displayName, productState
```

After the fix, the list must contain your antivirus, not only Windows Defender.

## How to check

Windows Security → **Virus & threat protection** names your antivirus. Run WinAudit again: instead of this finding, the report says the antivirus is working and its signatures are up to date.

## If something goes wrong

- The antivirus disappears from Windows Security again after a restart: contact the antivirus vendor's support.
- While you reinstall, Defender turns on by itself for a while. Do not open unfamiliar files until the new antivirus is installed.
