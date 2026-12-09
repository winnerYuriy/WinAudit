## What this means

Windows or Office is "activated" through a license server running on this very computer (the address `127.0.0.1` or `localhost`). Real license servers do not work this way — this is a fake server installed by an activator. It runs in the background all the time with system rights.

## Before you start

- After the fake server is removed, Windows or Office may show "not activated". Legal use needs a key or a digital license.
- Create a restore point:

```powershell
Checkpoint-Computer -Description "WinAudit: before removing the KMS server" -RestorePointType MODIFY_SETTINGS
```

- You will need administrator rights.

## Steps in Windows

1. Follow the guide for the finding “Traces of an activator program found”, if it is in the report: it explains how to remove the service, tasks, files and antivirus exclusions.
2. If there is no such finding, open **Win+R** → `services.msc` and find a service with "KMS" in its name (for example, "KMSELDI"). Open it → **Stop**, startup type **"Disabled"**.
3. Run a full scan in "Windows Security" (**Win+R** → `windowsdefender:` → **Virus & threat protection → Scan options → Full scan**).
4. Enter a legal key: **Settings → System → Activation → Change product key**.

## PowerShell commands

Run PowerShell as administrator. Find the program that works as a license server (port 1688):

```powershell
Get-NetTCPConnection -State Listen -LocalPort 1688 -ErrorAction SilentlyContinue | ForEach-Object { Get-Process -Id $_.OwningProcess | Select-Object Id, ProcessName, Path }
Get-CimInstance Win32_Service | Where-Object { "$($_.Name) $($_.DisplayName) $($_.PathName)" -match 'KMS' } | Select-Object Name, State, PathName
```

Stop and disable the service you found (put in its name):

```powershell
Stop-Service -Name 'ServiceName' -Force
Set-Service -Name 'ServiceName' -StartupType Disabled
```

Remove the fake server's address from the settings of Windows and, if present, Office:

```powershell
cscript //nologo "$env:SystemRoot\System32\slmgr.vbs" /ckms
Get-ChildItem "$env:ProgramFiles\Microsoft Office", "${env:ProgramFiles(x86)}\Microsoft Office" -Recurse -Filter OSPP.VBS -ErrorAction SilentlyContinue | ForEach-Object { cscript //nologo $_.FullName /remhst }
```

Install a legal key and activate Windows (replace the X's with your key):

```powershell
cscript //nologo "$env:SystemRoot\System32\slmgr.vbs" /ipk XXXXX-XXXXX-XXXXX-XXXXX-XXXXX
cscript //nologo "$env:SystemRoot\System32\slmgr.vbs" /ato
```

## How to check

Run the first command again: nothing must be running on port 1688. The command `cscript //nologo "$env:SystemRoot\System32\slmgr.vbs" /dli` does not show `127.0.0.1` as the KMS server address. Run WinAudit again: the finding “…: a fake activation server is running on the computer” will be gone.

## If something goes wrong

- Windows says "not activated" — this is expected until you enter a legal key; the system keeps working.
- The service comes back — the activator's files or tasks are still on the computer. Follow the guide for the finding “Traces of an activator program found” and run a Defender offline scan.
- You can put everything back as it was with the restore point: **Win+R** → `rstrui` (but the activator comes back with it).
