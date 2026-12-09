## What this means

The computer has traces of a program for "free" activation of Windows or Office (KMSAuto, KMSpico, AAct and the like): its files, Task Scheduler tasks, a service, antivirus exclusions or a replaced system activation file. Such programs run with full system rights and often contain viruses, and to make them work they themselves are added to the antivirus exclusions. The list of traces found is in the technical details of this finding.

## Before you start

- **After the activator is removed, Windows or Office may show "not activated".** This is expected: legal use needs a key or a digital license. Nothing will break — Windows keeps working and reminds you about activation.
- If the computer was sold with Windows (a laptop, a ready-made PC), the key is often built into the motherboard — you can find it with the command below.
- Save your open documents and create a restore point:

```powershell
Checkpoint-Computer -Description "WinAudit: before removing the activator" -RestorePointType MODIFY_SETTINGS
```

- You will need administrator rights.

## Steps in Windows

1. **Antivirus exclusions.** Press **Win+R**, type `windowsdefender:` → **Virus & threat protection → Manage settings → Exclusions → Add or remove exclusions**. Remove all exclusions containing KMS, AAct, AutoPico, Activator and the like.
2. **Tasks.** **Win+R** → `taskschd.msc`. Find the tasks with names from the technical details (for example, "AutoPico Daily Restart", "KMSAuto"), right-click → **Delete**.
3. **Services.** **Win+R** → `services.msc`. Find the activator's service (for example, "KMSELDI", "Service KMSELDI"), open it → **Stop**, startup type **"Disabled"**.
4. **Full antivirus scan.** In "Windows Security" → **Scan options → Full scan**. Defender removes most activator files by itself (it calls them `HackTool:Win32/AutoKMS` and the like).
5. **Leftover files.** Delete the folders and files from the technical details that the antivirus did not remove (for example, `C:\ProgramData\KMSAutoS`, `C:\Windows\AAct.exe`).
6. **Legal activation.** Open **Settings → System → Activation** and click **Change product key**, then enter a purchased key or the key from the motherboard. If Windows was once legally activated on this computer, click **Troubleshoot** — Windows may restore the digital license.

## PowerShell commands

Run PowerShell as administrator.

Antivirus exclusions related to the activator:

```powershell
$mp = Get-MpPreference
@($mp.ExclusionPath) + @($mp.ExclusionProcess) | Where-Object { $_ -match 'KMS|AAct|Pico|Ratiborus|SECOH|Activat' }
```

Remove them:

```powershell
$mp = Get-MpPreference
$mp.ExclusionPath | Where-Object { $_ -match 'KMS|AAct|Pico|Ratiborus|SECOH|Activat' } | ForEach-Object { Remove-MpPreference -ExclusionPath $_ }
$mp.ExclusionProcess | Where-Object { $_ -match 'KMS|AAct|Pico|Ratiborus|SECOH|Activat' } | ForEach-Object { Remove-MpPreference -ExclusionProcess $_ }
```

Remove the replacement of the system activation file (the `Debugger` value):

```powershell
$ifeo = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options'
foreach ($exe in 'SppExtComObj.exe', 'sppsvc.exe', 'osppsvc.exe') { Remove-ItemProperty -Path "$ifeo\$exe" -Name Debugger, VerifierDlls -ErrorAction SilentlyContinue }
```

Run a full antivirus scan:

```powershell
Start-MpScan -ScanType FullScan
```

The Windows key built into the motherboard (if there is one):

```powershell
(Get-CimInstance SoftwareLicensingService).OA3xOriginalProductKey
```

Install a legal key and activate Windows (replace the X's with your key):

```powershell
cscript //nologo "$env:SystemRoot\System32\slmgr.vbs" /ckms
cscript //nologo "$env:SystemRoot\System32\slmgr.vbs" /ipk XXXXX-XXXXX-XXXXX-XXXXX-XXXXX
cscript //nologo "$env:SystemRoot\System32\slmgr.vbs" /ato
```

## How to check

```powershell
cscript //nologo "$env:SystemRoot\System32\slmgr.vbs" /dli
```

The description line must not contain `VOLUME_KMSCLIENT`, and the license status must be "Licensed". Run WinAudit again: the finding “Traces of an activator program found” will be gone.

## If something goes wrong

- Windows says "not activated" — this is expected until you enter a legal key. A Windows Home or Pro key can be bought in the Microsoft Store or from official sellers.
- If the installed edition is Windows Enterprise or LTSC (it is often installed together with an activator), a Home or Pro key will not work with it. Then Windows Home/Pro has to be reinstalled (save your data first).
- If something works incorrectly after the changes, use the restore point: **Win+R** → `rstrui` → "WinAudit: before removing the activator". Note: the restore point brings the activator back too.
