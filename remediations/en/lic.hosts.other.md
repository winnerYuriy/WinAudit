## What this means

The system `hosts` file blocks the servers that programs use to check their license (Adobe, Autodesk, Corel, JetBrains, Wondershare, antiviruses and the like). "Cracked" versions of programs do this so that they do not find out there is no license. Cracked software is downloaded from unverified sites and often contains viruses or miners. The blocked addresses are listed in the technical details of this finding.

## Before you start

- Tell the program by its addresses: `adobe` — Photoshop, Acrobat and the like; `autodesk` — AutoCAD; `corel` — CorelDRAW; `jetbrains` — developer tools; `kaspersky`, `eset`, `avast` — an antivirus.
- After `hosts` is cleaned, the cracked program may **stop working** or start asking for a license — this is expected. The right solution is to buy a license or switch to a free alternative (for example, GIMP, LibreOffice Draw, FreeCAD).
- Save a copy of the `hosts` file (command below). You will need administrator rights.

## Steps in Windows

1. Uninstall the cracked program: **Settings → Apps → Installed apps** → the program → **Uninstall**.
2. Click **Start**, type `Notepad`, right-click it → **Run as administrator**.
3. **File → Open**, paste `C:\Windows\System32\drivers\etc\hosts` and click **Open**.
4. Delete the lines with the addresses from the technical details of the finding (for example, `127.0.0.1 activate.adobe.com`). Lines starting with `#` are comments; you can leave them alone.
5. Save the file (**Ctrl+S**).
6. Run a full antivirus scan: **Win+R** → `windowsdefender:` → **Virus & threat protection → Scan options → Full scan**.

## PowerShell commands

Run PowerShell as administrator. Save a copy and view the lines that block license servers:

```powershell
$h = "$env:SystemRoot\System32\drivers\etc\hosts"
Copy-Item $h "$h.winaudit.bak" -Force
Select-String -Path $h -Pattern 'activation|licens|validation|genuine|adobe|autodesk|embarcadero|codegear|sanctuary|jetbrains|corel|wondershare|ableton|avast|kaspersky|eset' | Where-Object { $_.Line -notmatch '^\s*#' }
```

Delete these lines and clear the DNS cache:

```powershell
$h = "$env:SystemRoot\System32\drivers\etc\hosts"
$rx = 'activation|licens|validation|genuine|adobe|autodesk|embarcadero|codegear|sanctuary|jetbrains|corel|wondershare|ableton|avast|kaspersky|eset'
$keep = Get-Content $h | Where-Object { $_ -match '^\s*#' -or $_ -notmatch $rx }
Set-Content -Path $h -Value $keep -Encoding ASCII
ipconfig /flushdns
```

## How to check

Run the `Select-String` command from the first block again — it must print nothing. Run WinAudit again: the finding “License check servers of programs are blocked” will be gone.

## If something goes wrong

- A program you bought legally stopped working — sign in to it with the account you bought it with, or contact the vendor's support.
- To bring back the previous file:

```powershell
Copy-Item "$env:SystemRoot\System32\drivers\etc\hosts.winaudit.bak" "$env:SystemRoot\System32\drivers\etc\hosts" -Force
```

- The lines keep coming back — the cracked program or its "activator" is still on the computer. Find and remove them, then repeat the steps.
