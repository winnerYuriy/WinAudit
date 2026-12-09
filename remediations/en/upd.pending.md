## What this means

Windows found updates that are not installed yet. Until they are installed, the system has holes that attackers already know about. The list of updates is in the technical details of this finding.

## Before you start

- An update may need one or more **restarts**. Save your open documents and close programs.
- Plug the laptop into power, and on a computer with a database that others connect to, update when nobody is working with it.
- Do not install third-party programs for updating Windows — the built-in Windows Update is enough.

## Steps in Windows

1. Open **Settings → Windows Update** (in Windows 10: **Settings → Update & Security → Windows Update**).
2. Click **Check for updates**, then **Download & install all** (or **Install now**).
3. Wait until it finishes and click **Restart now**.
4. After the restart, click **Check for updates** again: sometimes updates come in several waves.

## PowerShell commands

See which updates are not installed yet (the command changes nothing, it only shows the list; it may take a few minutes):

```powershell
(New-Object -ComObject Microsoft.Update.Session).CreateUpdateSearcher().Search('IsInstalled=0 and IsHidden=0').Updates | Select-Object Title
```

If installation ends with an error, check and repair the system files (PowerShell as administrator, may take 15–30 minutes):

```powershell
DISM /Online /Cleanup-Image /RestoreHealth
sfc /scannow
```

## How to check

Run the first command again: the list must have no security updates (drivers may remain). Run WinAudit again with "search for available updates" checked: the finding “Windows updates waiting to be installed: …” will be gone.

## If something goes wrong

- The update does not install — in **Settings → System → Troubleshoot → Other troubleshooters**, run the "Windows Update" troubleshooter, then try again.
- Not enough disk space — free at least 10 GB: **Settings → System → Storage → Temporary files**.
- Something stopped working after an update — the update can be uninstalled: **Settings → Windows Update → Update history → Uninstall updates**.
