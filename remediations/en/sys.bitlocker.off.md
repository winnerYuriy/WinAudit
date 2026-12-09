## What this means

The system drive is not encrypted (or encryption is suspended). If the laptop or the drive is stolen or lost, all files can be read simply by connecting the drive to another computer — the Windows password does not help here.

## Before you start

- **The key thing is the recovery key.** During encryption, Windows gives you a 48-digit recovery key. Without it, after a motherboard replacement, a BIOS update or a failure, the data cannot be opened in any way. Save the key **not on this same drive**: in your Microsoft account, print it, or write it to a USB stick that you keep separately.
- BitLocker is available in Windows Pro, Enterprise and Education. Windows Home has only "Device encryption", and not on every computer. If there is neither, this finding cannot be fixed without moving to Windows Pro.
- Encryption takes from a few minutes to a few hours, but you can use the computer while it runs. Plug the laptop into power.
- You will need administrator rights.

## Steps in Windows

1. First check the state with the command from the first block of the next section. If the drive is already encrypted and protection is only suspended, the `Resume-BitLocker` command is enough — nothing else is needed.
2. **Windows Home:** open **Settings → Privacy & security → Device encryption** (in Windows 10: **Update & Security → Device encryption**) and turn it on. The recovery key is saved in your Microsoft account — check this at account.microsoft.com/devices/recoverykey.
3. **Windows Pro:** press **Win+R**, type `control /name Microsoft.BitLockerDriveEncryption` and press Enter.
4. Next to the system drive click **Turn on BitLocker**.
5. Save the recovery key (to your Microsoft account, to a file on another drive or USB stick, or print it).
6. Choose **"Encrypt used disk space only"** and **"New encryption mode"**, then **Start encrypting**.

## PowerShell commands

Run PowerShell as administrator. View the encryption state of the system drive:

```powershell
Get-BitLockerVolume -MountPoint $env:SystemDrive | Select-Object MountPoint, VolumeStatus, ProtectionStatus, EncryptionPercentage
```

If `VolumeStatus` = `FullyEncrypted` and `ProtectionStatus` = `Off`, protection is suspended — resume it:

```powershell
Resume-BitLocker -MountPoint $env:SystemDrive
```

If the drive is not encrypted (Windows Pro), add a recovery key and turn on encryption:

```powershell
Add-BitLockerKeyProtector -MountPoint $env:SystemDrive -RecoveryPasswordProtector
Enable-BitLocker -MountPoint $env:SystemDrive -TpmProtector -UsedSpaceOnly
```

Show the recovery key so you can write it down (the `RecoveryPassword` line):

```powershell
(Get-BitLockerVolume -MountPoint $env:SystemDrive).KeyProtector | Where-Object KeyProtectorType -eq RecoveryPassword | Select-Object KeyProtectorId, RecoveryPassword
```

## How to check

Run the first command again: `ProtectionStatus` must be `On`, and `EncryptionPercentage` will reach `100`. Run WinAudit again: the finding “The system drive is not encrypted” will be gone.

## If something goes wrong

- Windows asks for the recovery key at startup — enter the saved 48 digits. If the key is in your Microsoft account, you can see it at account.microsoft.com/devices/recoverykey from your phone.
- `Enable-BitLocker` reports that there is no TPM — the computer has no security chip or it is turned off in the UEFI (BIOS) settings. Turn on the TPM (it is often called "PTT" or "fTPM") or contact a specialist.
- To decrypt the drive again (not recommended), run `Disable-BitLocker -MountPoint $env:SystemDrive`.
