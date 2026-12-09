## What this means

The `WUServer` policy tells Windows to look for updates not on Microsoft servers but on a separate server (WSUS). Organizations do this on purpose: the administrator checks updates before handing them out. On a home or standalone computer, this is used to block updates — for example, by pointing to a non-existent address or `127.0.0.1`. The server address is shown in the technical details of this finding.

## Before you start

- **If the computer is joined to an organization's domain or managed by an IT administrator, do not change anything** — this is normal. You can check whether the computer is in a domain with the command below.
- If the computer used to belong to an organization but no longer does, the server is most likely unreachable, and updates do not install at all. Then the policy should be removed.
- Save a copy of the policies (command below). You will need administrator rights.

## Steps in Windows

In Windows Pro you can use the Group Policy Editor:

1. Press **Win+R**, type `gpedit.msc` and press Enter.
2. Open **Computer Configuration → Administrative Templates → Windows Components → Windows Update** (in Windows 11 — the **Manage updates offered from Windows Server Update Service** subfolder).
3. Open "Specify intranet Microsoft update service location" and set **"Not Configured"**.
4. Restart the computer or run the last command below, then **Settings → Windows Update → Check for updates**.

Windows Home has no Group Policy Editor — use the commands below.

## PowerShell commands

Whether the computer is in a domain and which update server is set:

```powershell
(Get-CimInstance Win32_ComputerSystem) | Select-Object PartOfDomain, Domain
Get-ItemProperty 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate' -ErrorAction SilentlyContinue | Select-Object WUServer, WUStatusServer
```

If `PartOfDomain` is `True`, stop and contact the administrator. Otherwise run PowerShell as administrator and save a copy of the policies:

```powershell
reg export "HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate" "$env:USERPROFILE\Desktop\wsus-policy.reg" /y
```

Remove the policy and restart the update service:

```powershell
foreach ($hive in 'HKLM:', 'HKCU:') {
  $wu = "$hive\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate"
  Remove-ItemProperty -Path $wu -Name WUServer, WUStatusServer -ErrorAction SilentlyContinue
  Remove-ItemProperty -Path "$wu\AU" -Name UseWUServer -ErrorAction SilentlyContinue
}
gpupdate /force
Restart-Service wuauserv
```

## How to check

Run the second command from the first block again — the `WUServer` value must be empty. In **Settings → Windows Update**, checking for updates works without errors. Run WinAudit again: the finding “Updates do not come from Microsoft servers” will be gone.

## If something goes wrong

- The policy comes back after a restart — the domain or a blocker program hands it out. In a domain, contact the administrator; otherwise find and remove the blocker.
- To bring back the previous state, double-click the saved `wsus-policy.reg` file and confirm the import.
