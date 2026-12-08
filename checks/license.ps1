# Section: license - Windows/Office activation channel, KMS, activator traces, cracked software.
$activatorRx = 'AAct|KMS(Auto|pico|Tools|_VL|ELDI|ss|Cleaner)|AutoPico|AutoKMS|Ratiborus|SECOH|SppExtComObjHook|HEU_KMS|W10DigitalActivation|HWIDGen|Toolkit\.exe|MAS_AIO|Activator|Online_KMS'

$partOfDomain = $false
try { $partOfDomain = [bool](Get-CimInstance Win32_ComputerSystem -ErrorAction Stop).PartOfDomain } catch {}

$products = @()
try {
    $winApp = '55c92734-d682-4d71-983e-d6ec3f16059f'
    $offApp = '0ff1ce15-a989-479d-af46-f275c6370663'
    $statusNames = @{ 0 = 'Unlicensed'; 1 = 'Licensed'; 2 = 'OOBGrace'; 3 = 'OOTGrace'; 4 = 'NonGenuineGrace'; 5 = 'Notification'; 6 = 'ExtendedGrace' }
    $raw = @(Get-CimInstance SoftwareLicensingProduct -Filter 'PartialProductKey IS NOT NULL' -ErrorAction Stop | Where-Object { $_.ApplicationID -in $winApp, $offApp })
    try { $raw += @(Get-CimInstance OfficeSoftwareProtectionProduct -Filter 'PartialProductKey IS NOT NULL' -ErrorAction Stop) } catch {}
    $products = @(foreach ($p in $raw) {
        $kmsHost = @($p.KeyManagementServiceMachine, $p.DiscoveredKeyManagementServiceMachineName) | Where-Object { $_ } | Select-Object -First 1
        [ordered]@{
            name       = "$($p.Name)"
            channel    = ("$($p.Description)" -replace '^.*,\s*', '')
            keyChannel = "$($p.ProductKeyChannel)"
            status     = $statusNames[[int]$p.LicenseStatus]
            graceDays  = [int][math]::Round([double]$p.GracePeriodRemaining / 1440)
            kmsHost    = "$kmsHost"
            kmsClient  = [bool](("$($p.Description)" -match 'KMSCLIENT') -or ("$($p.ProductKeyChannel)" -match 'GVLK'))
        }
    })
} catch {}

$kmsRegistry = @(foreach ($k in 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\SoftwareProtectionPlatform',
                                'HKLM:\SOFTWARE\Microsoft\OfficeSoftwareProtectionPlatform') {
    $v = Get-RegValue $k 'KeyManagementServiceName'
    if ($v) { [ordered]@{ path = $k; value = "$v" } }
})

$ifeoHooks = @()
try {
    $ifeoHooks = @(Get-ChildItem 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options' -ErrorAction Stop | ForEach-Object {
        $v = Get-ItemProperty -LiteralPath $_.PSPath
        if ($v.Debugger -or $v.VerifierDlls) { [ordered]@{ exe = $_.PSChildName; debugger = "$($v.Debugger)"; verifierDlls = "$($v.VerifierDlls)" } }
    })
} catch {}

$activatorFiles = @()
try {
    $known = @(
        "$env:SystemRoot\AAct.exe", "$env:SystemRoot\AAct_x64.exe",
        "$env:SystemRoot\KMSAutoS", "$env:ProgramData\KMSAutoS", "$env:ProgramData\KMSAuto",
        "$env:ProgramFiles\KMSpico", "${env:ProgramFiles(x86)}\KMSpico", "$env:ProgramData\Ratiborus",
        "$env:SystemRoot\System32\SppExtComObjHook.dll", "$env:SystemRoot\System32\SECOH-QAD.exe", "$env:SystemRoot\System32\SECOH-QAD.dll",
        "$env:ProgramFiles\Microsoft Office\root\vfs\System\sppcs.dll", "$env:ProgramFiles\Microsoft Office\root\vfs\SystemX86\sppcs.dll",
        "${env:ProgramFiles(x86)}\Microsoft Office\root\vfs\System\sppcs.dll", "${env:ProgramFiles(x86)}\Microsoft Office\root\vfs\SystemX86\sppcs.dll")
    $f = @($known | Where-Object { $_ -and (Test-Path -LiteralPath $_) })
    foreach ($d in $env:SystemRoot, "$env:SystemRoot\System32", "$env:SystemRoot\SysWOW64", $env:ProgramData, $env:ProgramFiles, ${env:ProgramFiles(x86)}, "$env:SystemDrive\") {
        if ($d -and (Test-Path -LiteralPath $d)) {
            $f += @(Get-ChildItem -LiteralPath $d -Force | Where-Object { $_.Name -match $activatorRx } | ForEach-Object { $_.FullName })
        }
    }
    $activatorFiles = @($f | Sort-Object -Unique)
} catch {}

$activatorTasks = @()
try {
    $activatorTasks = @(Get-ScheduledTask -ErrorAction Stop | ForEach-Object {
        $act = (@($_.Actions) | ForEach-Object { "$($_.Execute) $($_.Arguments)".Trim() }) -join ' | '
        if (($_.TaskName -match $activatorRx) -or ($act -match $activatorRx)) { [ordered]@{ task = $_.TaskPath + $_.TaskName; action = $act } }
    })
} catch {}

$activatorServices = @()
try {
    $activatorServices = @(Get-CimInstance Win32_Service -ErrorAction Stop | Where-Object { "$($_.Name) $($_.DisplayName) $($_.PathName)" -match $activatorRx } |
        ForEach-Object { [ordered]@{ name = "$($_.Name)"; path = "$($_.PathName)" } })
} catch {}

$defenderExclusions = @()
try {
    $mp = Get-MpPreference -ErrorAction Stop
    $defenderExclusions = @(@($mp.ExclusionPath) + @($mp.ExclusionProcess) | Where-Object { $_ -and "$_" -notmatch '^N/A' -and "$_" -match "$activatorRx|KMS" } | ForEach-Object { "$_" })
} catch {}

$hostsBlocked = @()
try {
    $hostsRx = 'activation|licens|sls\.microsoft|validation|genuine|adobe|autodesk|embarcadero|codegear|sanctuary|jetbrains|corel|wondershare|ableton|avast|kaspersky|eset'
    $hostsBlocked = @(Get-Content -LiteralPath "$env:SystemRoot\System32\drivers\etc\hosts" -ErrorAction Stop | ForEach-Object {
        $m = [regex]::Match($_, '^\s*(0\.0\.0\.0|127\.\d+\.\d+\.\d+)\s+(\S+)')
        if ($m.Success -and $m.Groups[2].Value -match $hostsRx) { $m.Groups[2].Value }
    } | Select-Object -Unique)
} catch {}

$repacks = @()
$pirateProne = @()
try {
    $uninst = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*',
              'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*',
              'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*'
    $entries = @(Get-ItemProperty $uninst | Where-Object { $_.DisplayName } | Sort-Object DisplayName -Unique)
    $repacks = @($entries | Where-Object { Test-RepackEntry $_.DisplayName $_.Publisher } |
        ForEach-Object { [ordered]@{ name = "$($_.DisplayName)"; publisher = "$($_.Publisher)" } })
    $pirateProne = @($entries | Where-Object { -not (Test-RepackEntry $_.DisplayName $_.Publisher) -and (Test-PirateProneEntry $_.DisplayName) } |
        ForEach-Object { [ordered]@{ name = "$($_.DisplayName)"; publisher = "$($_.Publisher)"; version = "$($_.DisplayVersion)" } })
} catch {}

New-Section 'license' ([ordered]@{
    partOfDomain       = $partOfDomain
    products           = $products
    kmsRegistry        = $kmsRegistry
    ifeoHooks          = $ifeoHooks
    activatorFiles     = $activatorFiles
    activatorTasks     = $activatorTasks
    activatorServices  = $activatorServices
    defenderExclusions = $defenderExclusions
    hostsBlocked       = $hostsBlocked
    repacks            = $repacks
    pirateProne        = $pirateProne
})
