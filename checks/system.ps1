# Section: system - Secure Boot, TPM, BitLocker, VBS/HVCI, LSA protection, script host, AutoRun.
$secureBoot = $null
try { $secureBoot = [bool](Confirm-SecureBootUEFI -ErrorAction Stop) } catch { $secureBoot = $null }

$tpm = [ordered]@{ present = $false; ready = $false }
try { $t = Get-Tpm -ErrorAction Stop; $tpm = [ordered]@{ present = [bool]$t.TpmPresent; ready = [bool]$t.TpmReady } } catch {}

$bitlocker = @()
try {
    $bitlocker = @(Get-BitLockerVolume -ErrorAction Stop | ForEach-Object {
        [ordered]@{ mount = "$($_.MountPoint)"; protection = "$($_.ProtectionStatus)"; status = "$($_.VolumeStatus)" }
    })
} catch {}

$vbs = $false; $hvci = $false
try {
    $dg = Get-CimInstance -Namespace root\Microsoft\Windows\DeviceGuard -ClassName Win32_DeviceGuard -ErrorAction Stop
    $vbs = [bool]([int]$dg.VirtualizationBasedSecurityStatus -eq 2)
    $hvci = [bool](@($dg.SecurityServicesRunning) -contains 2)
} catch {}

$ppl = ConvertTo-IntOrNull (Get-RegValue 'HKLM:\SYSTEM\CurrentControlSet\Control\Lsa' 'RunAsPPL')
$wsh = ConvertTo-IntOrNull (Get-RegValue 'HKLM:\SOFTWARE\Microsoft\Windows Script Host\Settings' 'Enabled')
$ar1 = ConvertTo-IntOrNull (Get-RegValue 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer' 'NoDriveTypeAutoRun')
$ar2 = ConvertTo-IntOrNull (Get-RegValue 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer' 'NoDriveTypeAutoRun')

New-Section 'system' ([ordered]@{
    secureBoot        = $secureBoot
    tpm               = $tpm
    bitlocker         = $bitlocker
    vbsRunning        = $vbs
    hvci              = $hvci
    lsaPpl            = [bool]($ppl -in 1, 2)
    wshEnabled        = [bool]($wsh -ne 0)
    autorunRestricted = [bool]($ar1 -eq 255 -or $ar2 -eq 255)
    systemDrive       = "$env:SystemDrive"
})
