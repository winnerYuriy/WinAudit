## What this means

The vendor has stopped supporting the program: there will be no more security updates, and every new hole in it stays open for good. For example, Microsoft shut down Skype in May 2025. The program name and the end-of-support date are in the technical details of the finding.

## Before you start

- Save what matters in the program: chat history, contacts, files.
- Choose a supported replacement (for Skype — Microsoft Teams or another messenger) and install it only from the official website.
- Tell the people you talk to through this program about the new way to reach you.

## Steps in Windows

1. Open **Settings → Apps → Installed apps** (on Windows 10: **Settings → Apps**).
2. Find the program from the technical details of the finding.
3. Click **Uninstall** and follow the instructions.
4. Restart the computer.
5. Install the chosen replacement from its official website.

## PowerShell commands

See whether the program is still installed (replace `Skype` with the name of your program):

```powershell
Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*' |
  Where-Object { $_.DisplayName -match 'Skype' } | Select-Object DisplayName, DisplayVersion
```

## How to check

Run the command again: the program must not be listed. Run WinAudit again: the finding “Programs that are no longer supported” will be gone.

## If something goes wrong

- The program is not in Settings but the command lists it — it is installed in another Windows account: sign in to that account and remove it there.
- The program does not uninstall — check that it is not running (icon next to the clock), close it and try again.
