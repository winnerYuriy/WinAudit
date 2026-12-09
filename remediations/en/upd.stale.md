## What this means

Windows security updates have not been installed for over two months (or none could be found at all). Microsoft releases them every month, so the computer most likely still has known holes. Usually this means updates are blocked by something or keep ending with an error.

## Before you start

- If the report has the findings “Automatic Windows updates are turned off”, “Windows updates are turned off by a policy” or “Updates do not come from Microsoft servers”, follow their guides first.
- An update after a long break may take a long time to download and need several restarts. Save your documents and plug the laptop into power.
- You will need administrator rights.

## Steps in Windows

1. Check that the date and time on the computer are correct (**Settings → Time & language**).
2. Check the free space on drive C: — at least 10 GB is needed. To free it: **Settings → System → Storage → Temporary files**.
3. Open **Settings → Windows Update** and click **Check for updates**, then install everything and restart the computer.
4. If an error appears, run **Settings → System → Troubleshoot → Other troubleshooters → Windows Update**.

## PowerShell commands

Run PowerShell as administrator. View the latest installed updates, the service state and the free space:

```powershell
Get-HotFix | Sort-Object InstalledOn -Descending | Select-Object -First 5 HotFixID, Description, InstalledOn
Get-Service wuauserv, bits | Select-Object Name, Status, StartType
Get-PSDrive C | Select-Object @{ n = 'FreeGB'; e = { [math]::Round($_.Free / 1GB, 1) } }
```

Repair the system files (15–30 minutes):

```powershell
DISM /Online /Cleanup-Image /RestoreHealth
sfc /scannow
```

A last resort if updates still do not install: clear the update cache. The old folder is renamed, not deleted:

```powershell
Stop-Service wuauserv, bits -Force
Rename-Item "$env:SystemRoot\SoftwareDistribution" "SoftwareDistribution.old" -ErrorAction SilentlyContinue
Start-Service bits, wuauserv
```

After that, check for updates again in **Settings → Windows Update**.

## How to check

Run the first command again: the newest update must be from this month. Run WinAudit again: the finding “No security updates installed for over 2 months” will be gone.

## If something goes wrong

- Updates work normally after the cache was cleared — the `C:\Windows\SoftwareDistribution.old` folder can be deleted after a week.
- If updates do not install even after all the steps, write down the error code from **Settings → Windows Update** and contact a specialist, or look the code up at support.microsoft.com.
