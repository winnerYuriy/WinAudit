## What this means

The browser has not been updated for more than a month after a new version came out. Holes are found in browsers every month, and attackers use them through ordinary websites and ads. A browser usually updates itself, so the delay means updates are turned off or the browser has not been restarted for a long time.

## Before you start

- Save your open tabs or make sure the browser restores them after a restart.
- Update the browser only through its own menu or from its official website (google.com/chrome, mozilla.org, microsoft.com/edge).
- If the computer belongs to an organization and updates are blocked by a policy, contact its administrator.

## Steps in Windows

1. Open the browser.
2. Chrome and Brave: **⋮ → Help → About Google Chrome** (in Brave: **About Brave**). Edge: **… → Help and feedback → About Microsoft Edge**. Firefox: **☰ → Help → About Firefox**. Opera: **Menu → Update & Recovery**.
3. Wait until the browser downloads the update.
4. Click **Relaunch**.
5. If the browser is installed in several Windows accounts, update it in each of them.

## PowerShell commands

See the installed browser versions:

```powershell
Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*' |
  Where-Object { $_.DisplayName -match 'Chrome|Edge|Firefox|Opera|Brave' } | Select-Object DisplayName, DisplayVersion
```

## How to check

The About page must say that the browser is up to date. Run WinAudit again: the finding “The browser has not been updated for a long time…” will be gone.

## If something goes wrong

- The About page shows an update error — download the installer from the browser's official website and install it over the old version.
- It says "Your browser is managed by your organization" — updates are turned off by a policy, contact the administrator.
- The browser does not start after the update — restart the computer; if that does not help, reinstall the browser from its official website (bookmarks and passwords are kept if sync is on).
