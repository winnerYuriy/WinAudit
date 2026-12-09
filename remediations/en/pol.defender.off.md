## What this means

The registry has policies that turn off or weaken Microsoft Defender: the antivirus, real-time protection, cloud protection, or that hide the "Virus & threat protection" area. Activators, Windows "optimizers" and viruses set such policies. While the policies are in force, protection cannot be turned on through "Settings". Exactly which values were found is shown in the technical details of this finding.

## Before you start

- **If the computer belongs to an organization with an IT administrator, do not change anything** — contact the administrator: protection may be managed centrally.
- If another antivirus is installed (Kaspersky, ESET, Avast and the like), Defender turns itself off without any policies. This finding is specifically about policies, so it is worth fixing in that case too.
- Save a copy of the policies (command below). You will need administrator rights.

## Steps in Windows

In Windows Pro you can use the Group Policy Editor:

1. Press **Win+R**, type `gpedit.msc` and press Enter.
2. Open **Computer Configuration → Administrative Templates → Windows Components → Microsoft Defender Antivirus**.
3. For every policy with the state "Enabled" or "Disabled" in this folder and its subfolders **Real-time Protection** and **MAPS**, set **"Not Configured"**.
4. Open **Windows Components → Windows Security → Virus and threat protection** → "Hide the Virus and threat protection area" → **"Not Configured"**.

Windows Home has no Group Policy Editor — use the commands below. After the policies are removed:

1. Open **Windows Security → Virus & threat protection → Manage settings** and turn on **Real-time protection**, **Cloud-delivered protection** and **Tamper Protection** — the last one stops programs from turning Defender off again.
2. Update the signatures: **Virus & threat protection updates → Check for updates**.
3. Run **Scan options → Full scan**.

## PowerShell commands

Run PowerShell as administrator. Save a copy of the policies to the desktop:

```powershell
reg export "HKLM\SOFTWARE\Policies\Microsoft\Windows Defender" "$env:USERPROFILE\Desktop\defender-policy.reg" /y
reg export "HKLM\SOFTWARE\Policies\Microsoft\Windows Defender Security Center" "$env:USERPROFILE\Desktop\defender-center-policy.reg" /y
```

Remove the policies that turn protection off:

```powershell
foreach ($hive in 'HKLM:', 'HKCU:') {
  $d = "$hive\SOFTWARE\Policies\Microsoft\Windows Defender"
  Remove-ItemProperty -Path $d -Name DisableAntiSpyware, DisableAntiVirus, DisableRoutinelyTakingAction -ErrorAction SilentlyContinue
  Remove-ItemProperty -Path "$d\Real-Time Protection" -Name DisableRealtimeMonitoring, DisableBehaviorMonitoring, DisableOnAccessProtection, DisableIOAVProtection, DisableScanOnRealtimeEnable -ErrorAction SilentlyContinue
  Remove-ItemProperty -Path "$d\Spynet" -Name SpynetReporting -ErrorAction SilentlyContinue
  Remove-ItemProperty -Path "$hive\SOFTWARE\Policies\Microsoft\Windows Defender Security Center\Virus and threat protection" -Name UILockdown -ErrorAction SilentlyContinue
}
gpupdate /force
```

Update the signatures and run a full scan:

```powershell
Update-MpSignature
Start-MpScan -ScanType FullScan
```

## How to check

```powershell
Get-MpComputerStatus | Select-Object AntivirusEnabled, RealTimeProtectionEnabled, IsTamperProtected
```

All three values must be `True`. Run WinAudit again: the finding “Microsoft Defender protection is turned off or weakened by a policy” will be gone.

## If something goes wrong

- The policies come back — the program that sets them is still on the computer. Uninstall "optimizers" and activators and run an offline scan: **Windows Security → Virus & threat protection → Scan options → Microsoft Defender Offline scan**.
- Defender does not turn on because another antivirus is installed — that is normal if that antivirus works and gets updates.
- To bring back the previous state (only if an administrator set these policies on purpose), double-click the saved `.reg` files on the desktop and confirm the import.
