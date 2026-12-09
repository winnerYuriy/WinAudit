## What this means

Policies block the user from some Windows settings: Control Panel and "Settings", the "Run" window (Win+R), starting selected programs, changing the password or locking the computer. Organization administrators set such limits, but so do viruses — to make themselves harder to find and remove. Exactly which blocks were found is shown in the technical details of this finding.

## Before you start

- **If the computer belongs to an organization with an IT administrator, do not change anything** — contact the administrator.
- First scan the computer with an antivirus: if a virus is active, it will set the blocks again.
- Blocks can apply to the whole computer (HKLM, administrator rights needed) or to a specific user (HKCU). Remove a user's blocks while signed in to Windows as that very user.
- Save a copy of the policies (command below).

## Steps in Windows

In Windows Pro you can use the Group Policy Editor:

1. Press **Win+R** (or find `gpedit.msc` through **Start** if "Run" is blocked) and open `gpedit.msc`.
2. Open **User Configuration → Administrative Templates → Control Panel** → "Prohibit access to Control Panel and PC settings" → **"Not Configured"**.
3. Open **Start Menu and Taskbar** → "Remove Run menu from Start Menu" → **"Not Configured"**.
4. Open **System** → "Don't run specified Windows applications" → **"Not Configured"**.
5. Open **System → Ctrl+Alt+Del Options** → "Remove Change Password" and "Remove Lock Computer" → **"Not Configured"**.
6. Sign out of the account and sign in again.

Windows Home has no Group Policy Editor — use the commands below.

## PowerShell commands

Open PowerShell through **Start** (for HKLM blocks — as administrator). Save a copy of the policies to the desktop:

```powershell
reg export "HKCU\Software\Microsoft\Windows\CurrentVersion\Policies" "$env:USERPROFILE\Desktop\policies-user.reg" /y
reg export "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies" "$env:USERPROFILE\Desktop\policies-machine.reg" /y
```

Remove the blocks:

```powershell
foreach ($hive in 'HKCU:', 'HKLM:') {
  $exp = "$hive\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer"
  Remove-ItemProperty -Path $exp -Name NoControlPanel, NoRun, DisallowRun -ErrorAction SilentlyContinue
  Remove-Item -Path "$exp\DisallowRun" -Recurse -ErrorAction SilentlyContinue
  Remove-ItemProperty -Path "$hive\Software\Microsoft\Windows\CurrentVersion\Policies\System" -Name DisableChangePassword, DisableLockWorkstation -ErrorAction SilentlyContinue
}
gpupdate /force
```

Then sign out of the account and sign in again.

## How to check

Press **Win+R** — the "Run" window must open. Open **Settings** and Control Panel (`control`). Press **Win+L** — the computer must lock. Run WinAudit again: the finding “The user is blocked from some Windows settings” will be gone.

## If something goes wrong

- PowerShell does not start because it is also on the "Don't run specified Windows applications" list — sign in with another administrator account and remove the block through `gpedit.msc`, or contact a specialist.
- The commands say "Access is denied" — do not sign out of the user's account; switch to an administrator account (**Win+L → Other user**) and, in PowerShell as administrator, run the same commands for the `Registry::HKEY_USERS\<SID>` key; the user's SID is shown by `Get-CimInstance Win32_UserAccount | Select-Object Name, SID`.
- The blocks come back — malware is active on the computer. Run a Microsoft Defender Offline scan.
- To bring back the previous state, double-click the saved `policies-user.reg` and `policies-machine.reg` files and confirm the import.
