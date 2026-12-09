## What this means

Some programs or services that start with Windows are not signed by their vendor. There is no way to check who made them or whether the file has been replaced, and viruses often disguise themselves exactly like this. The names are listed in the technical details of this finding. Many unsigned programs are perfectly safe (small utilities, old drivers), so each one needs checking.

## Before you start

- Do not delete anything at random: first turn off the automatic start, live with that for a few days, and only then uninstall the program.
- You can check a file for free at virustotal.com (dozens of antiviruses scan it), but do not upload personal documents there — only programs.
- For services you will need administrator rights.

## Steps in Windows

**Startup programs:**

1. Press **Ctrl+Shift+Esc** — Task Manager opens.
2. Open the **Startup** tab (in Windows 11 — **Startup apps**).
3. Right-click the program from the technical details → **Open file location** to see where it starts from.
4. If the program is unknown to you or not needed, right-click it → **Disable**.

**Services:**

1. Press **Win+R**, type `services.msc` and press Enter.
2. Double-click the service from the technical details and look at **Path to executable**.
3. If the service is unknown, click **Stop** and choose the startup type **"Manual"**.

## PowerShell commands

View the startup programs and check a file's signature (put in the path):

```powershell
Get-CimInstance Win32_StartupCommand | Select-Object Name, Command, Location
Get-AuthenticodeSignature -LiteralPath 'C:\path\to\program.exe' | Select-Object Status, @{ n = 'Signer'; e = { $_.SignerCertificate.Subject } }
```

Scan the file with the antivirus (PowerShell as administrator):

```powershell
Start-MpScan -ScanType CustomScan -ScanPath 'C:\path\to\program.exe'
```

Switch an unknown service to manual start (put in the service name):

```powershell
Stop-Service -Name 'ServiceName'
Set-Service -Name 'ServiceName' -StartupType Manual
```

## How to check

Run WinAudit again: the finding “Unsigned programs start automatically: …” will list only the programs you checked and kept on purpose (or the finding will be gone).

## If something goes wrong

- A program you need stopped working after it was disabled — enable it again in Task Manager (right-click → **Enable**) or give the service its startup type back: `Set-Service -Name 'ServiceName' -StartupType Automatic`.
- The antivirus found a threat — follow the guide for the finding “The antivirus found threats that are not removed yet”.
