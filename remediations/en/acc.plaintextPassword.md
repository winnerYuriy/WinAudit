## What this means

For automatic sign-in to Windows, the user's password is written to the registry as plain text (the `DefaultPassword` value). Any program on the computer can read it, and if the same password is used anywhere else (email, a Microsoft account), it can be used there too.

## Before you start

- After the change, the computer will no longer sign in to Windows automatically: you will have to enter a password or PIN when it starts.
- If automatic sign-in is really needed (for example, on a till or a kiosk), you can keep it, but the password must be kept in Windows protected storage, not in the registry (step 4 below).
- You will need administrator rights.

## Steps in Windows

1. Run the commands in the next section to remove the saved password (Windows settings do not show this value).
2. Change the account password: press **Ctrl+Alt+Del** → **Change a password**. For a Microsoft account, the password is changed at account.microsoft.com.
3. If the same password was used for email or other sites, change it there too.
4. If automatic sign-in is needed: press **Win+R**, type `netplwiz`, clear **"Users must enter a user name and password to use this computer"**, click **OK** and enter the password. This way Windows keeps it in protected storage. If the checkbox is missing, turn off "For improved security, only allow Windows Hello sign-in for Microsoft accounts on this device" in **Settings → Accounts → Sign-in options**.

## PowerShell commands

Run PowerShell as administrator. See what is saved (the password itself is not shown):

```powershell
$wl = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon'
Get-ItemProperty $wl | Select-Object AutoAdminLogon, DefaultUserName, @{ n = 'PasswordSaved'; e = { [bool]$_.DefaultPassword } }
```

Delete the saved password and turn off automatic sign-in:

```powershell
$wl = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon'
Remove-ItemProperty -Path $wl -Name DefaultPassword -ErrorAction SilentlyContinue
Set-ItemProperty -Path $wl -Name AutoAdminLogon -Value '0'
```

## How to check

Run the first command again: the `PasswordSaved` column must show `False`. Run WinAudit again: the finding “A user password is stored as plain text” will be gone.

## If something goes wrong

- Forgot the password after a restart? For a Microsoft account, reset it on the sign-in screen ("I forgot my password"). For a local account, sign in as another administrator and change the password in **Computer Management → Local Users and Groups**.
- To bring automatic sign-in back, use `netplwiz` (step 4) — do not put the password back into the registry by hand.
- If the `DefaultPassword` value appears again, some automatic sign-in program writes it: find it and set it up properly or uninstall it.
