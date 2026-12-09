## What this means

Windows Firewall is turned off by a policy for one or more networks (domain, private, public). The computer accepts connections from the network without any filtering, and the firewall cannot be turned on in "Settings" — the switch is greyed out. Which networks it is off for is shown in the technical details of this finding.

## Before you start

- **If the computer belongs to an organization with an IT administrator, do not change anything** — contact the administrator.
- Sometimes the firewall is turned off so that **other computers** can connect to this one: a shared accounting database, a printer, shared folders. After the firewall is on, such a connection may stop working — then allow that specific program (see the last section) instead of turning the firewall off again.
- Save a copy of the policies (command below). You will need administrator rights.

## Steps in Windows

In Windows Pro you can use the Group Policy Editor:

1. Press **Win+R**, type `gpedit.msc` and press Enter.
2. Open **Computer Configuration → Administrative Templates → Network → Network Connections → Windows Defender Firewall**.
3. In the **Domain Profile** and **Standard Profile** folders, open "Windows Defender Firewall: Protect all network connections" and set **"Not Configured"**.
4. Open **Windows Security → Firewall & network protection** and turn on the firewall for every network.

Windows Home has no Group Policy Editor — use the commands below.

## PowerShell commands

Run PowerShell as administrator. Save a copy of the policies to the desktop:

```powershell
reg export "HKLM\SOFTWARE\Policies\Microsoft\WindowsFirewall" "$env:USERPROFILE\Desktop\firewall-policy.reg" /y
```

Remove the policies and turn on the firewall:

```powershell
foreach ($hive in 'HKLM:', 'HKCU:') {
  foreach ($profile in 'DomainProfile', 'StandardProfile', 'PublicProfile') {
    Remove-ItemProperty -Path "$hive\SOFTWARE\Policies\Microsoft\WindowsFirewall\$profile" -Name EnableFirewall -ErrorAction SilentlyContinue
  }
}
gpupdate /force
Set-NetFirewallProfile -Profile Domain, Private, Public -Enabled True
```

## How to check

```powershell
Get-NetFirewallProfile -PolicyStore ActiveStore | Select-Object Name, Enabled
```

All networks must show `True`. Run WinAudit again: the findings “The firewall is turned off by a policy” and “Firewall is turned off” will be gone.

## If something goes wrong

- Other computers cannot connect to a program they need — allow it: **Windows Security → Firewall & network protection → Allow an app through firewall → Change settings** → check the program for the **private** network. Add programs that are not on the list with the **Allow another app…** button.
- The policy comes back — a program or a virus sets it. Scan the computer with an antivirus.
- To bring back the previous state, double-click the saved `firewall-policy.reg` file and confirm the import.
