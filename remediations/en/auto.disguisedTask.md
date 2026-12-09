## What this means

Task Scheduler has a task in the system folder `\Microsoft\` that runs a file not signed by Microsoft. Viruses and activators often hide this way: the task looks like a system one and runs on a schedule with system rights. The task and file names are listed in the technical details of this finding.

## Before you start

- Do not delete the task right away: first **disable** it and save a copy. This way you can bring it back if it turns out to be needed.
- Some legitimate programs (graphics card drivers, office suites) also put tasks into the `\Microsoft\` folder. If the file is in `C:\Program Files\…` and is signed by a well-known vendor, it is most likely not a virus.
- You will need administrator rights.

## Steps in Windows

1. Press **Win+R**, type `taskschd.msc` and press Enter.
2. On the left, open **Task Scheduler Library → Microsoft → …** — the path to the task is in the technical details of the finding.
3. Select the task and open the **Actions** tab: it shows the file the task runs.
4. Right-click the task → **Export…** and save a copy to the desktop.
5. Right-click the task → **Disable**.
6. Scan the computer with an antivirus (full scan). If the antivirus finds this file, delete the task as well (right-click → **Delete**).

## PowerShell commands

Run PowerShell as administrator. See which files the tasks in the `\Microsoft\` folder run and who signed them:

```powershell
Get-ScheduledTask -TaskPath '\Microsoft\*' | ForEach-Object {
  foreach ($a in $_.Actions) {
    $exe = [Environment]::ExpandEnvironmentVariables("$($a.Execute)".Trim('"'))
    if ($exe -and (Test-Path -LiteralPath $exe)) {
      $sig = Get-AuthenticodeSignature -LiteralPath $exe
      if ($sig.SignerCertificate.Subject -notmatch 'Microsoft') { [pscustomobject]@{ Task = $_.TaskPath + $_.TaskName; File = $exe; Signer = $sig.SignerCertificate.Subject } }
    }
  }
} | Format-List
```

Save a copy and disable the task (put in the path and name from the list above):

```powershell
$path = '\Microsoft\Windows\FolderName\'; $name = 'TaskName'
Export-ScheduledTask -TaskPath $path -TaskName $name | Out-File "$env:USERPROFILE\Desktop\$name.xml"
Disable-ScheduledTask -TaskPath $path -TaskName $name
```

Scan the file with the antivirus:

```powershell
Start-MpScan -ScanType CustomScan -ScanPath 'C:\path\to\file.exe'
```

Once you are sure the task is malicious, delete it:

```powershell
Unregister-ScheduledTask -TaskPath $path -TaskName $name -Confirm:$false
```

## How to check

Run WinAudit again: the finding “A task disguised as a system task was found” will be gone (or it will list only the tasks you checked and kept on purpose).

## If something goes wrong

- If a program you need stopped working after the task was disabled, enable it again: in Task Scheduler right-click → **Enable**, or run `Enable-ScheduledTask -TaskPath $path -TaskName $name`.
- A deleted task can be restored from the saved copy: in Task Scheduler choose **Action → Import Task…** and select the `.xml` file on the desktop.
- If the task keeps coming back, malware is active on the computer — run a Microsoft Defender Offline scan.
