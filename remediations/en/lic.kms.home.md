## What this means

Windows or Office is activated through a corporate license server (KMS), although the computer is not joined to an organization's domain. On a home or office computer without a domain, this almost always means pirated activation. Activator programs run with full system rights and often contain viruses.

## Before you start

- **If the computer belongs to an organization** that has its own license server (ask the IT administrator), this activation may be legal — then do not change anything.
- After the key is replaced, you need a legal key: buy a Windows/Office license or check whether a key is built into the motherboard (command below).
- If the installed edition is **Windows Enterprise** or **LTSC**, a Home or Pro key will not work with it — Windows Home/Pro will have to be reinstalled (save your data first).
- You will need administrator rights.

## Steps in Windows

1. First follow the guide for the finding “Traces of an activator program found”, if it is in the report: the activator must be removed before the key is changed, otherwise it will put everything back.
2. **Windows:** open **Settings → System → Activation** (in Windows 10: **Update & Security → Activation**) → **Change product key** and enter a legal key.
3. If Windows was once legally activated on this computer (for example, an upgrade from licensed Windows 7/8/10), click **Troubleshoot** — Windows may restore the digital license.
4. **Office:** uninstall the volume-licensed Office (for example, "Office Professional Plus 2019/2021") in **Settings → Apps → Installed apps** and install legal Office from office.com or free LibreOffice/OnlyOffice.

## PowerShell commands

Run PowerShell as administrator. See how Windows is activated (the description line will contain `VOLUME_KMSCLIENT`):

```powershell
cscript //nologo "$env:SystemRoot\System32\slmgr.vbs" /dli
```

The key built into the motherboard (empty means there is none):

```powershell
(Get-CimInstance SoftwareLicensingService).OA3xOriginalProductKey
```

Clear the KMS server address, install a legal key and activate Windows (replace the X's with your key):

```powershell
cscript //nologo "$env:SystemRoot\System32\slmgr.vbs" /ckms
cscript //nologo "$env:SystemRoot\System32\slmgr.vbs" /ipk XXXXX-XXXXX-XXXXX-XXXXX-XXXXX
cscript //nologo "$env:SystemRoot\System32\slmgr.vbs" /ato
```

Office license status (if Office is installed):

```powershell
Get-ChildItem "$env:ProgramFiles\Microsoft Office", "${env:ProgramFiles(x86)}\Microsoft Office" -Recurse -Filter OSPP.VBS -ErrorAction SilentlyContinue | ForEach-Object { cscript //nologo $_.FullName /dstatus }
```

## How to check

Run the `slmgr.vbs /dli` command again: the description line must not contain `VOLUME_KMSCLIENT`, and the status must be "Licensed". Run WinAudit again: the finding “… is activated illegally (pirated)” will be gone.

## If something goes wrong

- The key is not accepted — check that it is for the same edition (Home or Pro). The edition is shown in **Settings → System → About**.
- Windows says "not activated" — it keeps working and only reminds you about activation until you enter a legal key.
- If the activation becomes KMS again, an activator is still on the computer — follow the guide for the finding “Traces of an activator program found”.
