## What this means

Secure Boot is turned off. It stops unsigned code from running before Windows starts. Without it, especially dangerous viruses ("bootkits") can load before Windows and the antivirus and hide from them.

## Before you start

- **Check the boot mode and the disk type.** Secure Boot works only in UEFI mode with a GPT disk. If Windows is installed in Legacy (BIOS) mode on an **MBR** disk and you simply turn on Secure Boot or UEFI, **Windows will not start**. First the disk has to be converted (step 3 below), and before that, back up your important files.
- After it is turned on, Linux installed next to Windows and very old unsigned drivers or graphics cards may stop booting.
- The settings are changed in the computer's UEFI (BIOS), and every manufacturer has its own menu. If you are not sure, contact a specialist.
- You will need administrator rights.

## Steps in Windows

1. Press **Win+R**, type `msinfo32` and press Enter. Look at the **"BIOS Mode"** and **"Secure Boot State"** lines.
2. If "BIOS Mode" is **UEFI**: open **Settings → System → Recovery → Advanced startup → Restart now**, then **Troubleshoot → Advanced options → UEFI Firmware Settings → Restart**. In the UEFI menu find **Secure Boot** (usually in the Security or Boot section), set it to **Enabled**, save (often the **F10** key) and exit. If the item is unavailable, first choose **Restore Factory Keys** or **Install default Secure Boot keys**.
3. If "BIOS Mode" is **Legacy**: check the disk type with the command in the next section. For an MBR disk, make a backup, run the `mbr2gpt` check and conversion, then in the UEFI menu switch the boot mode from Legacy/CSM to **UEFI** and turn on **Secure Boot**.

## PowerShell commands

Run PowerShell as administrator. See whether Secure Boot is on and what type the system disk is (`GPT` or `MBR`):

```powershell
Confirm-SecureBootUEFI
Get-Disk | Where-Object IsSystem | Select-Object Number, PartitionStyle
```

Only for Legacy mode with an MBR disk, **after a backup**: check whether the disk can be converted, and convert it:

```powershell
mbr2gpt /validate /allowFullOS
mbr2gpt /convert /allowFullOS
```

Right after `mbr2gpt /convert`, switch the mode to UEFI in the UEFI menu — otherwise Windows will not start.

## How to check

After it is turned on, the `Confirm-SecureBootUEFI` command prints `True`, and `msinfo32` shows "Secure Boot State" as "On". Run WinAudit again: the finding “Secure Boot is turned off” will be gone.

## If something goes wrong

- The computer does not boot after Secure Boot is turned on — enter the UEFI menu (the **F2**, **Del** or **F10** key right after power-on) and turn Secure Boot off again.
- Windows does not start after `mbr2gpt` — in the UEFI menu make sure UEFI mode is selected (not Legacy/CSM). If that does not help, contact a specialist with your backup.
- The `mbr2gpt /validate` command reports an error — do not run `/convert`. Leave Secure Boot off and contact a specialist.
