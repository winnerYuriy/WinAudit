## What this means

Policies turn off Windows Update: automatic updates, access to Microsoft servers or the update buttons in "Settings". Without security updates, known holes in Windows stay open, and viruses use them. Exactly which values were found is shown in the technical details of this finding.

## Before you start

- **If the computer belongs to an organization with an IT administrator, do not change anything** — contact the administrator: updates may be installed centrally.
- Such policies are often set by update "blockers" (Windows Update Blocker, StopUpdates10, Win Update Stop and "optimizers"). Uninstall them first in **Settings → Apps**, otherwise they will put the policies back.
- After the policies are removed, Windows may download many updates and ask for a restart — choose a convenient time.
- Save a copy of the policies (command below). You will need administrator rights.

## Steps in Windows

In Windows Pro you can use the Group Policy Editor:

1. Press **Win+R**, type `gpedit.msc` and press Enter.
2. Open **Computer Configuration → Administrative Templates → Windows Components → Windows Update** (in Windows 11 also the **Manage end user experience** subfolder).
3. Set "Configure Automatic Updates", "Remove access to use all Windows Update features", "Do not connect to any Windows Update Internet locations" and "Remove access to "Pause updates" feature" to **"Not Configured"**.
4. Open **Settings → Windows Update** and click **Check for updates**.

Windows Home has no Group Policy Editor — use the commands below.

## PowerShell commands

Run PowerShell as administrator. Save a copy of the policies to the desktop:

```powershell
reg export "HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate" "$env:USERPROFILE\Desktop\update-policy.reg" /y
```

Remove the policies that turn updates off:

```powershell
foreach ($hive in 'HKLM:', 'HKCU:') {
  $wu = "$hive\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate"
  Remove-ItemProperty -Path $wu -Name DisableWindowsUpdateAccess, DoNotConnectToWindowsUpdateInternetLocations, SetDisableUXWUAccess -ErrorAction SilentlyContinue
  Remove-ItemProperty -Path "$wu\AU" -Name NoAutoUpdate -ErrorAction SilentlyContinue
}
gpupdate /force
Restart-Service wuauserv
```

## How to check

**Settings → Windows Update** does not say "Some of these settings are managed by your organization", and checking for updates works without errors. Run WinAudit again: the finding “Windows updates are turned off by a policy” will be gone.

## If something goes wrong

- `Restart-Service wuauserv` reports that the service is disabled — follow the guide for the finding “Automatic Windows updates are turned off”.
- The policies come back — the blocker program is still on the computer or in Task Scheduler. Find and remove it.
- To bring back the previous state, double-click the saved `update-policy.reg` file and confirm the import.
