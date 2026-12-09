## What this means

A policy blocks system restore points or the System Protection settings. After a failed update, a driver crash or a virus, Windows cannot be rolled back to an earlier state. Ransomware often turns off restore exactly this way.

## Before you start

- **If the computer belongs to an organization with an IT administrator, do not change anything** — contact the administrator: a different backup may be in use there.
- Restore points take a few percent of drive C:. On an almost full drive, free up some space first.
- Restore points do not replace backups of documents — they roll back only system files and programs.
- Save a copy of the policies (command below). You will need administrator rights.

## Steps in Windows

In Windows Pro you can use the Group Policy Editor:

1. Press **Win+R**, type `gpedit.msc` and press Enter.
2. Open **Computer Configuration → Administrative Templates → System → System Restore**.
3. Set "Turn off Configuration" and "Turn off System Restore" to **"Not Configured"**.

Windows Home has no Group Policy Editor — use the first two commands below. Then turn protection on:

1. Press **Win+R**, type `SystemPropertiesProtection` and press Enter.
2. Select drive **C:** → **Configure…** → **Turn on system protection**, set the space to 5–10% and click **OK**.
3. Click **Create…**, type a name for the point and click **Create**.

## PowerShell commands

Run PowerShell as administrator. Save a copy of the policies to the desktop:

```powershell
reg export "HKLM\SOFTWARE\Policies\Microsoft\Windows NT\SystemRestore" "$env:USERPROFILE\Desktop\restore-policy.reg" /y
```

Remove the block:

```powershell
foreach ($hive in 'HKLM:', 'HKCU:') {
  Remove-ItemProperty -Path "$hive\SOFTWARE\Policies\Microsoft\Windows NT\SystemRestore" -Name DisableSR, DisableConfig -ErrorAction SilentlyContinue
}
gpupdate /force
```

Turn on protection for the system drive and create a restore point:

```powershell
Enable-ComputerRestore -Drive "$env:SystemDrive\"
Checkpoint-Computer -Description 'After WinAudit' -RestorePointType MODIFY_SETTINGS
```

Windows creates at most one such point per day: if a point was already created today, a new one will not appear — that is normal.

## How to check

```powershell
Get-ComputerRestorePoint | Select-Object -Last 3 Description, CreationTime
```

The point "After WinAudit" must appear. In the `SystemPropertiesProtection` window, drive C: must show "On". Run WinAudit again: the finding “Restore points are blocked by a policy” will be gone.

## If something goes wrong

- `Enable-ComputerRestore` reports an error — check that the policy is removed (`gpupdate /force` was run) and that the **Volume Shadow Copy** service (`VSS`) is not disabled in `services.msc`.
- The policy comes back — a program or a virus sets it. Scan the computer with an antivirus.
- To bring back the previous state, double-click the saved `restore-policy.reg` file and confirm the import.
