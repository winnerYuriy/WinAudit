## What this means

A version of a program with a hole that attackers already use is installed on the computer. The hole number (CVE) and a short explanation are in the technical details of the finding. Most often these are archivers (WinRAR, 7-Zip) and PDF readers: opening a crafted archive or a file from an email is enough to let malware in.

## Before you start

- Download the new version only from the vendor's official website (for example, win-rar.com, 7-zip.org, get.adobe.com) or through the program's built-in updater.
- Do not download "updates" from links in emails or messengers.
- Close the program before updating it.
- If the program is not needed, removing it is easier than updating it.

## Steps in Windows

1. Open **Settings → Apps → Installed apps** (on Windows 10: **Settings → Apps**).
2. Find the program from the technical details of the finding and note its version.
3. If the program is not needed, click **Uninstall** and go to the check.
4. Download the latest version from the vendor's official website and install it over the old one: settings are usually kept.
5. If the program is installed in several Windows accounts, update it in each of them.

## PowerShell commands

See the installed versions (replace `WinRAR` with the name of your program):

```powershell
Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*' |
  Where-Object { $_.DisplayName -match 'WinRAR' } | Select-Object DisplayName, DisplayVersion
```

## How to check

Run the command again: the version must not be lower than the minimum safe version from the technical details. Run WinAudit again: the finding “Program versions with a hole attackers already use” will be gone.

## If something goes wrong

- The new version does not install over the old one — remove the old one in Settings and install the new one from scratch.
- Two versions are listed after the update — remove the older one.
- The program is paid and the new version needs a new license — switch to a free replacement (for example, 7-Zip instead of WinRAR).
