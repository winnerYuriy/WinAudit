## What this means

The Windows Update policy is set so that the system only notifies you about updates, and you have to download and install them by hand. Such notifications are easy to forget, and protection against new viruses falls weeks or months behind.

## Before you start

- If the computer belongs to an organization, its IT administrator may manage updates — ask them first.
- After the change, Windows downloads updates by itself and offers to restart outside your working hours. Working hours can be set in **Settings → Windows Update → Advanced options → Active hours**.
- You will need administrator rights.

## Steps in Windows

In Windows Pro:

1. Press **Win+R**, type `gpedit.msc` and press Enter.
2. Open **Computer Configuration → Administrative Templates → Windows Components → Windows Update** (in Windows 11 — the **Manage end user experience** subfolder).
3. Double-click **"Configure Automatic Updates"**, choose **"Not Configured"** and click **OK**.

Windows Home has no Group Policy Editor — use the commands below.

## PowerShell commands

Run PowerShell as administrator. Save a copy of the policy and remove the limit:

```powershell
reg export "HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate" "$env:USERPROFILE\Desktop\windowsupdate-policy.reg" /y
Remove-ItemProperty -Path 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU' -Name AUOptions -ErrorAction SilentlyContinue
gpupdate /force
```

## How to check

```powershell
Get-ItemProperty 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU' -ErrorAction SilentlyContinue | Select-Object AUOptions
```

The `AUOptions` value must be empty. **Settings → Windows Update** no longer says "Some of these settings are managed by your organization" (if there are no other policies). Run WinAudit again: the finding “Windows updates do not install by themselves” will be gone.

## If something goes wrong

- To bring back the previous settings, double-click the saved `windowsupdate-policy.reg` file on the desktop and confirm the import.
- If the value comes back, the organization's Group Policy or an "optimizer" program sets it: uninstall such a program.
