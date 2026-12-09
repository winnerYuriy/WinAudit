## What this means

The computer runs Windows 10. Its support ended on 14 October 2025: Microsoft no longer fixes new holes in the system. The free Extended Security Updates (ESU) program for home users lasted only until 13 October 2026 and has already ended.

## Before you start

- **Before moving to Windows 11, make a backup** of important files to an external drive or the cloud. The upgrade usually keeps files and programs, but failures during the upgrade do happen.
- Check whether the programs you need (accounting, databases, equipment) will work on Windows 11 — ask their developers.
- Organizations can buy paid Extended Security Updates (ESU) for Windows 10 until October 2028 through Microsoft volume licensing.
- If you have Windows 10 Enterprise LTSC or IoT LTSC, its support lasts longer — check the date on the Microsoft site (learn.microsoft.com, the "Lifecycle" section).
- Do not install Windows 11 "bypassing" the hardware requirements by instructions from the internet: such a computer may stop getting updates.

## Steps in Windows

1. Open **Settings → Update & Security → Windows Update**. If it offers **"Upgrade to Windows 11 is ready"**, click **Download and install** — the upgrade is free.
2. If there is no offer, download the **PC Health Check** app from microsoft.com and check whether the computer is compatible.
3. A common reason for incompatibility is that the TPM security chip (it may be called "PTT" or "fTPM") or Secure Boot is turned off in the UEFI (BIOS). They can be turned on, and the computer becomes compatible (see also the finding “Secure Boot is turned off”).
4. If the processor is not supported, the only option is a new computer. Until it is replaced, do not keep important data on the old one and do not do your banking on it.

## PowerShell commands

Run PowerShell as administrator. View the main Windows 11 requirements: the TPM (must be ready, version 2.0), Secure Boot and the processor:

```powershell
Get-Tpm | Select-Object TpmPresent, TpmReady
Get-CimInstance -Namespace root/cimv2/Security/MicrosoftTpm -ClassName Win32_Tpm | Select-Object SpecVersion
Confirm-SecureBootUEFI
Get-CimInstance Win32_Processor | Select-Object Name
```

## How to check

After the upgrade, **Settings → System → About** shows "Windows 11". Run WinAudit again: the finding “Windows 10 no longer gets free security updates” will be gone.

## If something goes wrong

- For 10 days after the upgrade you can go back to Windows 10: **Settings → System → Recovery → Go back**. But after that the computer is again left without security updates.
- The upgrade ends with an error — write down its code and look it up at support.microsoft.com, or contact a specialist.
- `Confirm-SecureBootUEFI` says the command is not supported — the computer runs in Legacy (BIOS) mode; see the guide for the finding “Secure Boot is turned off”.
