## What this means

Windows signs in to the account automatically, without a password. Anyone who turns on the computer — a colleague, a guest, a thief — immediately gets access to email, documents and the passwords saved in the browser.

## Before you start

- After the change, you will have to enter a password or PIN when the computer starts. Make sure you remember them.
- If automatic sign-in is needed on purpose (a till, a kiosk, a display board), keep it, but use a separate account on that computer with no access to important data.
- You will need administrator rights.

## Steps in Windows

1. Press **Win+R**, type `netplwiz` and press Enter.
2. Check **"Users must enter a user name and password to use this computer"** and click **OK**.
3. If this checkbox is missing, open **Settings → Accounts → Sign-in options** and turn on **"For improved security, only allow Windows Hello sign-in for Microsoft accounts on this device"**, then go back to step 1. If the checkbox is still missing, use the commands in the next section.
4. Restart the computer and make sure Windows asks for a password or PIN.

## PowerShell commands

Run PowerShell as administrator. View the current settings (the password itself is not shown):

```powershell
$wl = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon'
Get-ItemProperty $wl | Select-Object AutoAdminLogon, DefaultUserName, @{ n = 'PasswordSaved'; e = { [bool]$_.DefaultPassword } }
```

Turn off automatic sign-in and delete the saved password, if there is one:

```powershell
$wl = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon'
Set-ItemProperty -Path $wl -Name AutoAdminLogon -Value '0'
Remove-ItemProperty -Path $wl -Name DefaultPassword -ErrorAction SilentlyContinue
```

## How to check

Run the first command again: `AutoAdminLogon` must be `0`, and `PasswordSaved` must be `False`. After a restart, Windows asks for a password or PIN. Run WinAudit again: the finding “Windows signs in automatically, without a password” will be gone.

## If something goes wrong

- Forgot the password? For a Microsoft account, reset it on the sign-in screen ("I forgot my password"). For a local account, sign in as another administrator and change the password: **Win+R** → `lusrmgr.msc` → **Users** → right-click → **Set Password**.
- To bring automatic sign-in back, clear the checkbox from step 2 in `netplwiz` and enter the password: Windows saves it in protected storage, not in the registry.
- If automatic sign-in turns on again, some program sets it up (for example, for a till or remote access). Find that program and change its settings.
