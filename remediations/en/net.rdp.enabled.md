## What this means

Remote Desktop (RDP) is turned on with Network Level Authentication. This is safer than without it, but attackers constantly try to guess RDP passwords. A weak password or a port open to the internet — and a stranger will control the computer.

## Before you start

- **If you are connected to this computer remotely right now**, do not turn off Remote Desktop — the connection will drop, and you will only be able to restore it while sitting at the computer.
- If colleagues or an IT specialist use remote access to this PC, ask them first.
- You will need administrator rights.

## Steps in Windows

**Option A — remote access is not needed:**

1. Press **Win+R**, type `SystemPropertiesRemote` and press Enter.
2. Choose **"Don't allow remote connections to this computer"** and click **OK**.

**Option B — remote access is needed:**

1. Make sure every account with access has a strong password (at least 12 characters).
2. Turn on account lockout after failed sign-in attempts (command in the next section).
3. Check that the router does not forward port 3389 to the internet. For access from outside, use a VPN.
4. Allow connections only from the local network (command in the next section).

## PowerShell commands

Run PowerShell as administrator.

Option A — turn off Remote Desktop:

```powershell
Set-ItemProperty -Path 'HKLM:\SYSTEM\CurrentControlSet\Control\Terminal Server' -Name fDenyTSConnections -Value 1
```

Option B — lock the account for 30 minutes after 10 failed sign-in attempts:

```powershell
net accounts /lockoutthreshold:10 /lockoutduration:30 /lockoutwindow:30
```

Option B — allow Remote Desktop only from the local network (the command works in any Windows language):

```powershell
Get-NetFirewallRule -Group '@FirewallAPI.dll,-28752' | Set-NetFirewallRule -RemoteAddress LocalSubnet
```

## How to check

```powershell
(Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\Terminal Server').fDenyTSConnections
Get-NetFirewallRule -Group '@FirewallAPI.dll,-28752' | Get-NetFirewallAddressFilter | Select-Object RemoteAddress
```

For Option A, the first command prints `1`, and WinAudit no longer shows the finding “Remote Desktop is turned on”. For Option B, the finding stays as a reminder, but `RemoteAddress` must show `LocalSubnet`.

## If something goes wrong

- Remote access is needed again — in `SystemPropertiesRemote` choose "Allow remote connections to this computer" together with the Network Level Authentication (NLA) checkbox.
- You cannot connect from home after Option B — that is how it should be: connect through the office VPN. To remove the limit: the same command with `-RemoteAddress Any`.
- The account is locked after failed attempts — wait 30 minutes or unlock it in `lusrmgr.msc` (user properties → clear "Account is locked out").
