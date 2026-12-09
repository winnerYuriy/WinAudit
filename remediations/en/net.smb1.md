## What this means

The outdated SMB 1.0 file sharing protocol is turned on. The WannaCry ransomware spread through it in 2017. Microsoft does not recommend using SMB1 and turns it off by default in new versions of Windows.

## Before you start

- SMB1 is sometimes needed by very old devices: network storage (NAS), printers and scanners with "scan to folder", routers with a USB drive, computers with Windows XP. After it is turned off, they may stop seeing shared folders.
- It is better to update the firmware of such a device or turn on SMB2/SMB3 on it than to keep SMB1 on all computers.
- You will need administrator rights and a restart.

## Steps in Windows

1. Press **Win+R**, type `optionalfeatures` and press Enter.
2. Clear the **"SMB 1.0/CIFS File Sharing Support"** checkbox (together with all the items inside it).
3. Click **OK** and restart the computer when Windows asks.

## PowerShell commands

Run PowerShell as administrator:

```powershell
Set-SmbServerConfiguration -EnableSMB1Protocol $false -Force
Disable-WindowsOptionalFeature -Online -FeatureName SMB1Protocol -NoRestart
```

Then restart the computer:

```powershell
Restart-Computer
```

## How to check

```powershell
Get-WindowsOptionalFeature -Online -FeatureName SMB1Protocol | Select-Object State
Get-SmbServerConfiguration | Select-Object EnableSMB1Protocol
```

They must be `Disabled` and `False`. Run WinAudit again: the finding “The outdated SMB1 file sharing protocol is on” will be gone.

## If something goes wrong

- If an old printer, scanner or NAS stopped working, first look for a firmware update on the device vendor's site.
- To bring SMB1 back temporarily (and restart the computer):

```powershell
Enable-WindowsOptionalFeature -Online -FeatureName SMB1Protocol -NoRestart
```
