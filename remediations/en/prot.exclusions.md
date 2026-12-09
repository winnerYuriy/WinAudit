## What this means

Some files, folders, programs or file types are excluded from Microsoft Defender scanning. The antivirus simply does not see them. Viruses and activators often add such exclusions so they are not found. The list of exclusions is in the technical details of this finding.

## Before you start

- **Exclusions for database folders** (accounting software, SQL Server, PostgreSQL) are often added on purpose: without them the program may run slowly. Keep such exclusions if you know where they came from.
- Remove exclusions you do not recognize, and especially dangerous ones: whole drives (`C:\`), the `Temp`, `Downloads`, `AppData`, `ProgramData` folders, system programs (`powershell.exe`, `cmd.exe`, `rundll32.exe`) and file types (`.exe`, `.dll`, `.ps1`).
- If the report has the finding “Traces of an activator program found”, follow its guide too.
- You will need administrator rights.

## Steps in Windows

1. Press **Win+R**, type `windowsdefender:` and press Enter.
2. Open **Virus & threat protection → Manage settings**.
3. Scroll to **Exclusions** and click **Add or remove exclusions**.
4. Next to each exclusion you do not need, click the arrow → **Remove**.
5. Go back and run a **Quick scan**, or better, a **Full scan**.

## PowerShell commands

Run PowerShell as administrator. View all exclusions:

```powershell
$mp = Get-MpPreference
[pscustomobject]@{ Paths = $mp.ExclusionPath -join '; '; Processes = $mp.ExclusionProcess -join '; '; Extensions = $mp.ExclusionExtension -join '; ' } | Format-List
```

Remove an exclusion you do not need (put in a value from the list):

```powershell
Remove-MpPreference -ExclusionPath 'C:\path\to\folder'
Remove-MpPreference -ExclusionProcess 'name.exe'
Remove-MpPreference -ExclusionExtension '.exe'
```

If the exclusions do not go away, they are set by a policy. Save a copy and view them:

```powershell
reg export "HKLM\SOFTWARE\Policies\Microsoft\Windows Defender\Exclusions" "$env:USERPROFILE\Desktop\defender-exclusions.reg" /y
Get-ChildItem 'HKLM:\SOFTWARE\Policies\Microsoft\Windows Defender\Exclusions' -ErrorAction SilentlyContinue | ForEach-Object { $_.Name; $_.GetValueNames() }
```

Delete a policy value you do not need (put in the `Paths`, `Processes` or `Extensions` key and the value itself):

```powershell
Remove-ItemProperty -Path 'HKLM:\SOFTWARE\Policies\Microsoft\Windows Defender\Exclusions\Paths' -Name 'C:\path\to\folder'
```

## How to check

Run the first command again: the list must keep only the exclusions you left on purpose. Run WinAudit again: if no exclusions are left, the finding “Some files are excluded from antivirus scanning” will be gone; if you kept the ones you need, it will remind you about them.

## If something goes wrong

- The database program started running slowly — bring back the exclusion only for its data folder: `Add-MpPreference -ExclusionPath 'C:\path\to\database'`.
- Defender removed a file you need after the exclusion was removed — restore it: "Windows Security" → **Protection history** → the entry → **Actions → Restore**, but only if you are sure the file is safe.
- The exclusions keep coming back — malware or an activator adds them. Run an offline scan: "Windows Security" → **Scan options → Microsoft Defender Offline scan**.
- To bring back the exclusions from the policy: double-click the saved `defender-exclusions.reg` file on the desktop.
