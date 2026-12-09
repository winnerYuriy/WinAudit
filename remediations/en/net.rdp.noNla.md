## What this means

Remote Desktop (RDP) is turned on, but without Network Level Authentication (NLA). Without NLA, an attacker can attack the computer even before a password is entered, and guessing passwords becomes easier.

## Before you start

- **If you are connected to this computer remotely right now**, do not turn off Remote Desktop — the connection will drop. Turn on NLA only (Option B).
- All modern clients support NLA: Windows 7 and later, and the official Microsoft Remote Desktop app for macOS, Android and iOS. Only very old devices (Windows XP, old thin clients) will not connect.
- You will need administrator rights.

## Steps in Windows

**Option A — remote access to this computer is not needed:**

1. Press **Win+R**, type `SystemPropertiesRemote` and press Enter.
2. Under "Remote Desktop" choose **"Don't allow remote connections to this computer"** and click **OK**.

**Option B — remote access is needed:**

1. Press **Win+R**, type `SystemPropertiesRemote`.
2. Check **"Allow connections only from computers running Remote Desktop with Network Level Authentication (recommended)"** and click **OK**.
3. Make sure the router does not forward port 3389 to the internet. For access from outside, a VPN is better.

## PowerShell commands

Run PowerShell as administrator.

Option A — turn off Remote Desktop:

```powershell
Set-ItemProperty -Path 'HKLM:\SYSTEM\CurrentControlSet\Control\Terminal Server' -Name fDenyTSConnections -Value 1
```

Option B — keep remote access but turn on NLA:

```powershell
Set-ItemProperty -Path 'HKLM:\SYSTEM\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp' -Name UserAuthentication -Value 1
```

## How to check

```powershell
$ts = 'HKLM:\SYSTEM\CurrentControlSet\Control\Terminal Server'
[pscustomobject]@{ RdpOff = (Get-ItemProperty $ts).fDenyTSConnections; Nla = (Get-ItemProperty "$ts\WinStations\RDP-Tcp").UserAuthentication }
```

It must show `RdpOff` = `1` (Option A) or `Nla` = `1` (Option B). Run WinAudit again: the finding “Remote Desktop is on without extra protection” will be gone.

## If something goes wrong

- An old device no longer connects — update the remote access app on it. You can temporarily bring back the previous state with the Option B command using `-Value 0` instead of `-Value 1`.
- If the value comes back, it is set by Group Policy (`HKLM:\SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services`): on an organization's computer, contact the administrator.
- To turn Remote Desktop back on after Option A, choose "Allow remote connections to this computer" in `SystemPropertiesRemote` together with the NLA checkbox.
