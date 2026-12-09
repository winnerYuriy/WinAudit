## What this means

The system `hosts` file blocks the Microsoft servers that check the license and activation. Activators do this to hide pirated activation. As a side effect, Windows, Office and antivirus updates may stop working. The blocked addresses are listed in the technical details of this finding.

## Before you start

- If Windows or Office is activated illegally, after `hosts` is cleaned they may show "not activated". Then also follow the guides for the activator findings.
- Before the change, save a copy of the `hosts` file (command below).
- You will need administrator rights.

## Steps in Windows

1. Click **Start**, type `Notepad`, right-click it → **Run as administrator**.
2. **File → Open**, paste `C:\Windows\System32\drivers\etc\hosts` into the file name box and click **Open**.
3. Delete the lines with Microsoft addresses and the words `activation`, `licensing`, `validation`, `genuine` (for example, `0.0.0.0 activation.sls.microsoft.com`). Lines starting with `#` are comments; you can leave them alone.
4. Save the file (**Ctrl+S**).

## PowerShell commands

Run PowerShell as administrator. Save a copy and see which lines block Microsoft:

```powershell
$h = "$env:SystemRoot\System32\drivers\etc\hosts"
Copy-Item $h "$h.winaudit.bak" -Force
Select-String -Path $h -Pattern 'microsoft|activation|licens|validation|genuine' | Where-Object { $_.Line -notmatch '^\s*#' }
```

Delete these lines and clear the DNS cache:

```powershell
$h = "$env:SystemRoot\System32\drivers\etc\hosts"
$keep = Get-Content $h | Where-Object { $_ -match '^\s*#' -or $_ -notmatch 'microsoft|activation|licens|validation|genuine' }
Set-Content -Path $h -Value $keep -Encoding ASCII
ipconfig /flushdns
```

## How to check

Run the `Select-String` command from the first block again — it must print nothing. Run WinAudit again: the finding “Microsoft license check servers are blocked” will be gone.

## If something goes wrong

- The antivirus or Windows does not let you save the file — make sure Notepad or PowerShell is running as administrator.
- To bring back the previous file:

```powershell
Copy-Item "$env:SystemRoot\System32\drivers\etc\hosts.winaudit.bak" "$env:SystemRoot\System32\drivers\etc\hosts" -Force
```

- If the lines come back, an activator that writes them is still on the computer. Follow the guide for the finding “Traces of an activator program found”.
