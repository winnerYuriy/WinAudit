## What this means

Task Scheduler has tasks with signs typical of malware. The task names and the signs are listed in the technical details of this finding:

- **unsigned** — the file is not signed by its vendor, so there is no way to check who made it;
- **runs from user-writable folder** — the program runs from a folder where any program can write a file (`AppData`, `Temp`, `Downloads`, `Users\Public`);
- **script interpreter with suspicious arguments** — PowerShell, wscript or mshta runs with a hidden window, an encoded command, bypassing protection or with an internet address;
- **hidden task** — the task is hidden from normal view.

## Before you start

- Do not delete the task right away: first **disable** it and save a copy. This way you can bring it back if it turns out to be needed.
- Updaters of well-known vendors (Google, Zoom, Microsoft Teams, Adobe) may run from `AppData` — if the file is signed by that vendor, it is not a threat.
- You will need administrator rights.

## Steps in Windows

1. Press **Win+R**, type `taskschd.msc` and press Enter.
2. Find the task from the technical details of the finding (its path is part of the name) and open the **Actions** tab: it shows the program and its start parameters.
3. Right-click the task → **Export…** and save a copy to the desktop.
4. Right-click the task → **Disable**.
5. Scan the file with the antivirus (command below) and run a full scan.
6. If the file is malicious, or unknown to you and nothing has stopped working after a few days, delete the task (right-click → **Delete**).

## PowerShell commands

Run PowerShell as administrator. See the task's program, parameters and signature (put in the path and name from the technical details):

```powershell
$path = '\'; $name = 'TaskName'
$t = Get-ScheduledTask -TaskPath $path -TaskName $name
$t.Actions | Select-Object Execute, Arguments
Get-AuthenticodeSignature -LiteralPath ([Environment]::ExpandEnvironmentVariables("$($t.Actions[0].Execute)".Trim('"'))) | Select-Object Status, @{ n = 'Signer'; e = { $_.SignerCertificate.Subject } }
```

Save a copy and disable the task:

```powershell
$path = '\'; $name = 'TaskName'
Export-ScheduledTask -TaskPath $path -TaskName $name | Out-File "$env:USERPROFILE\Desktop\$name.xml"
Disable-ScheduledTask -TaskPath $path -TaskName $name
```

Scan the file with the antivirus:

```powershell
Start-MpScan -ScanType CustomScan -ScanPath 'C:\path\to\file.exe'
```

Once you are sure the task is not needed or is malicious, delete it:

```powershell
Unregister-ScheduledTask -TaskPath '\' -TaskName 'TaskName' -Confirm:$false
```

## How to check

Run WinAudit again: the finding “Suspicious tasks in Task Scheduler: …” will be gone, or it will list only the tasks you checked and kept on purpose.

## If something goes wrong

- A program you need stopped working after the task was disabled — enable the task: in Task Scheduler right-click → **Enable**, or run `Enable-ScheduledTask -TaskPath '\' -TaskName 'TaskName'`.
- A deleted task can be restored from the saved copy: in Task Scheduler choose **Action → Import Task…** and select the `.xml` file on the desktop.
- The task keeps coming back — malware is active on the computer. Run an offline scan: "Windows Security" → **Scan options → Microsoft Defender Offline scan**.
