## What this means

User Account Control (UAC) is on but does not ask for confirmation: programs get administrator rights silently, without the "Do you want to allow this app to make changes to your device?" window. This makes it much easier for a virus to install itself unnoticed.

## Before you start

- After the change, a prompt window will appear again when you install programs or change Windows settings. That is normal: this way you see which program asks for full rights.
- If the computer belongs to an organization, its IT administrator may set this — ask them first.
- You will need administrator rights. No restart is needed.

## Steps in Windows

1. Press **Win+R**, type `UserAccountControlSettings` and press Enter.
2. Move the slider to the **third position from the top** ("Notify me only when apps try to make changes to my computer (default)") — this is the Windows default.
3. Click **OK** and confirm the change.

## PowerShell commands

Run PowerShell as administrator and restore the Windows defaults:

```powershell
$k = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System'
Set-ItemProperty -Path $k -Name ConsentPromptBehaviorAdmin -Value 5 -Type DWord
Set-ItemProperty -Path $k -Name PromptOnSecureDesktop -Value 1 -Type DWord
```

## How to check

```powershell
Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System' | Select-Object ConsentPromptBehaviorAdmin, PromptOnSecureDesktop
```

They must be `5` and `1`. Right-click any program → **Run as administrator**: a prompt appears. Run WinAudit again: the finding “User Account Control does not ask for confirmation” will be gone.

## If something goes wrong

- If the prompts get in the way of a particular program, do not turn them off for everything: right-click the program's shortcut → **Properties** → **Compatibility** → **"Run this program as an administrator"**.
- If the value goes back to `0`, it is set by the organization's Group Policy or by a system "optimizer": uninstall such an "optimizer" and scan the computer with an antivirus.
