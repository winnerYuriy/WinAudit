## What this means

Policies weaken the protection of remote access. Which ones exactly is shown in the technical details of this finding:

- **UserAuthentication = 0** — Network Level Authentication (NLA) is turned off for Remote Desktop. An attacker sees the sign-in screen and can attack the computer even before a password is entered.
- **LocalAccountTokenFilterPolicy = 1** — local administrators get full rights even when connecting over the network. Anyone who knows or has stolen an administrator password can control the computer remotely.

## Before you start

- **If the computer belongs to an organization with an IT administrator, do not change anything** — contact the administrator.
- LocalAccountTokenFilterPolicy is sometimes turned on for remote management and network **backup** programs. After it is removed, they may ask for a different account — a domain account or the built-in "Administrator" account.
- After NLA is turned on, very old Remote Desktop clients (Windows XP and older) will not be able to connect to the computer.
- Save a copy of the settings (command below). You will need administrator rights.

## Steps in Windows

In Windows Pro you can use the Group Policy Editor:

1. Press **Win+R**, type `gpedit.msc` and press Enter.
2. Open **Computer Configuration → Administrative Templates → Windows Components → Remote Desktop Services → Remote Desktop Session Host → Security**.
3. Open "Require user authentication for remote connections by using Network Level Authentication" and set **"Not Configured"** or **"Enabled"**.
4. Press **Win+R**, type `SystemPropertiesRemote` and check that **"Allow connections only from computers running Remote Desktop with Network Level Authentication"** is checked.

The Group Policy Editor has no LocalAccountTokenFilterPolicy setting — remove it with the command below.

## PowerShell commands

Run PowerShell as administrator. Save a copy of the settings to the desktop:

```powershell
reg export "HKLM\SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services" "$env:USERPROFILE\Desktop\rdp-policy.reg" /y
reg export "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System" "$env:USERPROFILE\Desktop\system-policy.reg" /y
```

Restore the default values:

```powershell
Remove-ItemProperty -Path 'HKLM:\SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services' -Name UserAuthentication -ErrorAction SilentlyContinue
Remove-ItemProperty -Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System' -Name LocalAccountTokenFilterPolicy -ErrorAction SilentlyContinue
gpupdate /force
```

The changes apply to new connections; no restart is needed.

## How to check

Whether Remote Desktop requires NLA (must be `1`):

```powershell
(Get-CimInstance -Namespace root\cimv2\TerminalServices -ClassName Win32_TSGeneralSetting -Filter "TerminalName='RDP-Tcp'").UserAuthenticationRequired
```

If it prints `0`, check the box in `SystemPropertiesRemote` (step 4 above). Run WinAudit again: the findings “Remote access protection is weakened” and “Remote Desktop is on without extra protection” will be gone.

## If something goes wrong

- A backup or remote management program stopped connecting — give it another account with administrator rights or contact its support. Bring LocalAccountTokenFilterPolicy back only if there is no other way.
- You cannot connect remotely from an old computer — update the Remote Desktop client or Windows on it.
- To bring back the previous state, double-click the saved `rdp-policy.reg` and `system-policy.reg` files and confirm the import.
