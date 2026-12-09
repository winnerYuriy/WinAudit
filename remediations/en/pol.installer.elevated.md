## What this means

The "Always install with elevated privileges" policy (`AlwaysInstallElevated`) is on. Because of it, every `.msi` installer gets full system rights without a UAC prompt. Viruses use this to take over the computer.

## Before you start

- Some organizations turn on this policy so that employees can install programs themselves. On an organization's computer, ask the IT administrator first.
- After it is turned off, installing programs will again ask for an administrator's password or confirmation — that is how it should be.
- You will need administrator rights.

## Steps in Windows

In Windows Pro:

1. Press **Win+R**, type `gpedit.msc` and press Enter.
2. Open **Computer Configuration → Administrative Templates → Windows Components → Windows Installer**.
3. Double-click **"Always install with elevated privileges"**, choose **"Not Configured"** and click **OK**.
4. Do the same under **User Configuration → Administrative Templates → Windows Components → Windows Installer**.

Windows Home has no Group Policy Editor — use the commands below.

## PowerShell commands

Run PowerShell as administrator. Save a backup copy:

```powershell
reg export "HKLM\SOFTWARE\Policies\Microsoft\Windows\Installer" "$env:USERPROFILE\Desktop\installer-policy.reg" /y
```

Turn off the policy for the computer and the current user:

```powershell
Remove-ItemProperty -Path 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\Installer', 'HKCU:\Software\Policies\Microsoft\Windows\Installer' -Name AlwaysInstallElevated -ErrorAction SilentlyContinue
gpupdate /force
```

## How to check

```powershell
Get-ItemProperty 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\Installer', 'HKCU:\Software\Policies\Microsoft\Windows\Installer' -ErrorAction SilentlyContinue | Select-Object PSPath, AlwaysInstallElevated
```

The `AlwaysInstallElevated` column must not show `1`. Run WinAudit again: the finding “Any program installs with administrator rights” will be gone.

## If something goes wrong

- If the policy comes back, the organization's Group Policy or malware sets it. On a home computer, scan it with an antivirus.
- To bring back the previous state, double-click the saved `installer-policy.reg` file on the desktop and confirm the import.
