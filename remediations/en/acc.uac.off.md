## What this means

User Account Control (UAC) is the "Do you want to allow this app to make changes to your device?" window. It is now turned off completely: any program, including a virus, gets administrator rights at once without any prompt.

## Before you start

- You will need administrator rights and a restart of the computer.
- If the computer belongs to an organization, ask its IT administrator first: the setting may come back through Group Policy.
- Sometimes UAC is turned off for an old program that "did not work" with it. After UAC is on, such a program may ask to be run as administrator — that is normal.
- Before the change, we recommend creating a restore point:

```powershell
Checkpoint-Computer -Description "WinAudit: before turning on UAC" -RestorePointType MODIFY_SETTINGS
```

## Steps in Windows

1. Press **Win+R**, type `UserAccountControlSettings` and press Enter.
2. Move the slider to the **third position from the top** ("Notify me only when apps try to make changes to my computer (default)") — this is the Windows default.
3. Click **OK** and confirm the change.
4. If WinAudit still shows this finding after a restart, run the commands in the next section: the slider does not change every setting.
5. Restart the computer.

## PowerShell commands

Run PowerShell as administrator and run (this restores the Windows defaults):

```powershell
$k = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System'
Set-ItemProperty -Path $k -Name EnableLUA -Value 1 -Type DWord
Set-ItemProperty -Path $k -Name ConsentPromptBehaviorAdmin -Value 5 -Type DWord
Set-ItemProperty -Path $k -Name PromptOnSecureDesktop -Value 1 -Type DWord
```

Then restart the computer:

```powershell
Restart-Computer
```

## How to check

After the restart, run:

```powershell
Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System' | Select-Object EnableLUA, ConsentPromptBehaviorAdmin
```

`EnableLUA` must be `1`. Running any program "as administrator" now shows a prompt. Run WinAudit again: the finding “User Account Control (UAC) is turned off” will be gone.

## If something goes wrong

- If a program you need stopped working, right-click its shortcut → **Properties** → **Compatibility** → check **"Run this program as an administrator"**. Do not turn off UAC for the sake of one program.
- If the value comes back by itself after a restart, it is set by the organization's Group Policy or by malware: scan the computer with an antivirus.
- To undo the changes completely, use the restore point you created: **Win+R** → `rstrui` → choose the point "WinAudit: before turning on UAC".
