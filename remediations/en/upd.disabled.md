## What this means

Automatic Windows updates are turned off: either the "Windows Update" service is disabled, or a policy blocks automatic updating. Without updates, the system keeps known holes that viruses use.

## Before you start

- If the computer belongs to an organization, its administrator may manage updates — ask them first.
- Updates are often turned off by special programs ("Windows Update Blocker", "StopUpdates10", "Win Update Stop" and the like). If such a program is installed, uninstall it in **Settings → Apps → Installed apps**, otherwise it will turn updates off again.
- The first update after a long break may take a long time to download and need several restarts. Plug the laptop into power.

## Steps in Windows

1. Press **Win+R**, type `services.msc` and press Enter.
2. Double-click the **"Windows Update"** service.
3. Choose the startup type **"Manual"** (the Windows default) and click **Start**, then **OK**.
4. Open **Settings → Windows Update** (in Windows 10: **Settings → Update & Security**) and click **Check for updates**.
5. If it says "Some of these settings are managed by your organization", run the commands in the next section to remove the policy.

## PowerShell commands

Run PowerShell as administrator. View the current state:

```powershell
Get-Service wuauserv | Select-Object Status, StartType
Get-ItemProperty 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU' -ErrorAction SilentlyContinue | Select-Object NoAutoUpdate, AUOptions
```

Restore the default settings:

```powershell
Set-Service -Name wuauserv -StartupType Manual
Start-Service -Name wuauserv
Remove-ItemProperty -Path 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU' -Name NoAutoUpdate, AUOptions -ErrorAction SilentlyContinue
```

## How to check

Run the first two commands again: the service must not be `Disabled`, and `NoAutoUpdate` and `AUOptions` must be empty. In **Settings → Windows Update**, checking for updates works without errors. Run WinAudit again: the finding “Automatic Windows updates are turned off” will be gone.

## If something goes wrong

- The service becomes "Disabled" again — an update blocker program or a Task Scheduler task that disables it is still on the computer. Find and remove that program.
- The update ends with an error — in **Settings → System → Troubleshoot → Other troubleshooters**, run the "Windows Update" troubleshooter.
- If something stopped working after an update, the update can be uninstalled: **Settings → Windows Update → Update history → Uninstall updates**.
