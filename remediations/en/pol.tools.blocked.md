## What this means

The Windows registry has policies that block system tools: Task Manager, Registry Editor, Command Prompt or "Folder Options". Viruses often do this so they cannot be found and stopped. The exception is an organization's computers, where an administrator set such limits on purpose.

## Before you start

- **If the computer belongs to an organization with an IT administrator, do not change anything** — contact the administrator.
- First scan the computer with an antivirus (a full or offline scan): if a virus is active, it will set the blocks again.
- Make a backup of the policies so you can bring them back if needed (command in the next section).
- Blocks can apply to the whole computer (HKLM, administrator rights needed) or to a specific user (HKCU). Remove a user's blocks while signed in to Windows as that very user.

## Steps in Windows

In Windows Pro you can use the Group Policy Editor:

1. Press **Win+R**, type `gpedit.msc` and press Enter.
2. Open **User Configuration → Administrative Templates → System** and set **"Not Configured"** for the policies "Prevent access to registry editing tools" and "Prevent access to the command prompt".
3. In the same place open **Ctrl+Alt+Del Options** → "Remove Task Manager" → **"Not Configured"**.
4. Open **Windows Components → File Explorer** → "Do not allow Folder Options to be opened…" → **"Not Configured"**.
5. Do the same under **Computer Configuration** if such policies are there.

Windows Home has no Group Policy Editor — use the commands below. PowerShell works even if Command Prompt and Registry Editor are blocked.

## PowerShell commands

Save a backup of the policies to the desktop:

```powershell
reg export "HKCU\Software\Microsoft\Windows\CurrentVersion\Policies" "$env:USERPROFILE\Desktop\policies-user.reg" /y
reg export "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies" "$env:USERPROFILE\Desktop\policies-machine.reg" /y
```

Remove the blocks (for HKLM blocks, run PowerShell as administrator):

```powershell
$paths = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Policies\System', 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer', 'HKCU:\Software\Policies\Microsoft\Windows\System',
         'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System', 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer', 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\System'
foreach ($p in $paths) { Remove-ItemProperty -Path $p -Name DisableTaskMgr, DisableRegistryTools, DisableCMD, NoFolderOptions -ErrorAction SilentlyContinue }
gpupdate /force
```

## How to check

Press **Ctrl+Shift+Esc** — Task Manager must open. **Win+R** → `regedit` — Registry Editor must open. Run WinAudit again: the finding “Windows system tools are blocked” will be gone.

## If something goes wrong

- The blocks come back after a restart — malware is active on the computer. Run a Microsoft Defender Offline scan: "Windows Security" → **Virus & threat protection → Scan options → Microsoft Defender Offline scan**.
- To bring back the previous state, double-click the saved `policies-user.reg` and `policies-machine.reg` files on the desktop and confirm the import.
