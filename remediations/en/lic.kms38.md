## What this means

Windows is "activated" until 2038 — this is how a KMS38-type activator works. It fakes the validity period of corporate activation so that the system never asks for a key. This is pirated activation, and the activator itself may have left dangerous files in the system.

## Before you start

- After the key is replaced, you need a legal Windows key or a digital license. Check whether a key is built into the motherboard (command below).
- If the installed edition is **Windows Enterprise** or **LTSC**, a Home or Pro key will not work with it — Windows Home/Pro will have to be reinstalled (save your data first).
- You will need administrator rights.

## Steps in Windows

1. Follow the guide for the finding “Traces of an activator program found”, if it is in the report.
2. Open **Settings → System → Activation** (in Windows 10: **Update & Security → Activation**) → **Change product key** and enter a legal key.
3. If this computer once had legal Windows, click **Troubleshoot** — Windows may restore the digital license.
4. Run a full antivirus scan: **Win+R** → `windowsdefender:` → **Virus & threat protection → Scan options → Full scan**.

## PowerShell commands

Run PowerShell as administrator. See until what date Windows is "activated":

```powershell
cscript //nologo "$env:SystemRoot\System32\slmgr.vbs" /xpr
```

The key built into the motherboard (empty means there is none):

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

Run the `slmgr.vbs /xpr` command again: it must say "The machine is permanently activated", not a date in 2038. Run WinAudit again: the finding “…: sign of an activator with “permanent” activation” will be gone.

## If something goes wrong

- The key is not accepted — check that it is for the same edition (Home or Pro): it is shown in **Settings → System → About**.
- After the key change, Windows says "not activated" — it keeps working and only reminds you about activation until the key is activated.
- If you need help activating a legal key, **Settings → System → Activation** has a link to Microsoft support.
