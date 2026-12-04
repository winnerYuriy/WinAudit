#Requires -Version 5.1
<#
  Windows security audit - READ-ONLY. This script changes nothing on the system.
  It only reads settings and writes one report file to your Desktop.

  How to run (PowerShell as Administrator, from the folder with this file):
      powershell -ExecutionPolicy Bypass -File .\win-security-audit.ps1

  Output: win-security-audit-<date>.txt on the Desktop.
  Your Windows user name and computer name are replaced with <USER> and <PC>.
#>

$ErrorActionPreference = 'SilentlyContinue'
$ProgressPreference    = 'SilentlyContinue'

$stamp   = Get-Date -Format 'yyyyMMdd-HHmm'
$desktop = [Environment]::GetFolderPath('Desktop')
$out     = Join-Path $desktop "win-security-audit-$stamp.txt"
$sb      = New-Object System.Text.StringBuilder

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
    [Security.Principal.WindowsBuiltInRole]::Administrator)

function Add-Section {
    param([string]$Title, [scriptblock]$Body)
    Write-Host "[*] $Title"
    [void]$sb.AppendLine('')
    [void]$sb.AppendLine('=' * 90)
    [void]$sb.AppendLine("== $Title")
    [void]$sb.AppendLine('=' * 90)
    try {
        $r = & $Body 2>&1 | Out-String -Width 500
        if ([string]::IsNullOrWhiteSpace($r)) { $r = '(no data)' }
        [void]$sb.AppendLine($r.TrimEnd())
    } catch {
        [void]$sb.AppendLine("ERROR: $($_.Exception.Message)")
    }
}

function Get-RegValue([string]$Path, [string]$Name) {
    try { (Get-ItemProperty -Path $Path -Name $Name -ErrorAction Stop).$Name } catch { '<not set>' }
}

function Get-ExePath([string]$cmd) {
    if ([string]::IsNullOrWhiteSpace($cmd)) { return $null }
    $cmd = [Environment]::ExpandEnvironmentVariables($cmd.Trim())
    if ($cmd.StartsWith('"')) {
        $end = $cmd.IndexOf('"', 1)
        if ($end -gt 1) { return $cmd.Substring(1, $end - 1) }
    }
    $m = [regex]::Match($cmd, '^(.+?\.(exe|dll|com|bat|cmd|vbs|js|ps1))', 'IgnoreCase')
    if ($m.Success) { return $m.Groups[1].Value }
    return ($cmd -split '\s+')[0]
}

$sigCache = @{}
function Get-Signer([string]$path) {
    if ([string]::IsNullOrWhiteSpace($path)) { return 'NO PATH' }
    try {
        if (-not [IO.Path]::IsPathRooted($path)) {
            $c = Get-Command $path -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
            if ($c) { $path = $c.Source }
        }
    } catch {}
    if ($sigCache.ContainsKey($path)) { return $sigCache[$path] }
    if (-not (Test-Path -LiteralPath $path)) { $r = 'FILE NOT FOUND' }
    else {
        $s = Get-AuthenticodeSignature -LiteralPath $path
        if ($s.Status -eq 'Valid') { $r = ($s.SignerCertificate.Subject -replace '^CN="?([^",]+).*', '$1') }
        else { $r = "UNSIGNED/$($s.Status)" }
    }
    $sigCache[$path] = $r
    return $r
}

$procs = @{}
Get-Process | ForEach-Object { $procs[[int]$_.Id] = $_ }

Write-Host "Report will be saved to: $out"
if (-not $isAdmin) { Write-Host 'WARNING: not running as Administrator - some checks will be incomplete.' -ForegroundColor Yellow }

# ---------------------------------------------------------------- SYSTEM
Add-Section 'System' {
    $os = Get-CimInstance Win32_OperatingSystem
    $cs = Get-CimInstance Win32_ComputerSystem
    $cv = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
    [pscustomobject]@{
        OS             = $os.Caption
        DisplayVersion = $cv.DisplayVersion
        Build          = "$($cv.CurrentBuild).$($cv.UBR)"
        Architecture   = $os.OSArchitecture
        InstallDate    = $os.InstallDate
        LastBoot       = $os.LastBootUpTime
        PartOfDomain   = $cs.PartOfDomain
        RunAsAdmin     = $isAdmin
        PSVersion      = $PSVersionTable.PSVersion.ToString()
    } | Format-List
}

# ---------------------------------------------------------------- LICENSE / KMS / ACTIVATORS
# Ukrainian messages are stored as Base64 (UTF-8) so the script itself stays pure ASCII
# and works in Windows PowerShell 5.1 no matter how the file was saved.
function U([string]$b64) { [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($b64)) }
$msgLicTitle = U '0J/QldCg0JXQktCG0KDQmtCQINCb0IbQptCV0J3Ql9CG0Ic='
$msgLicHigh  = U '0KPQktCQ0JPQkCEg0JLQuNGP0LLQu9C10L3QviDQvtC30L3QsNC60Lgg0L/RltGA0LDRgtGB0YzQutC+0Zcg0LDQutGC0LjQstCw0YbRltGXIChLTVMt0LDQutGC0LjQstCw0YLQvtGAINCw0LHQviDQudC+0LPQviDRgdC70ZbQtNC4KS4g0KLQsNC60ZYg0ZbQvdGB0YLRgNGD0LzQtdC90YLQuCDQv9GA0LDRhtGO0Y7RgtGMINC3INC/0YDQsNCy0LDQvNC4INGB0LjRgdGC0LXQvNC4INGWINGH0LDRgdGC0L4g0LzRltGB0YLRj9GC0Ywg0YLRgNC+0Y/QvdC4LCDQvNCw0LnQvdC10YDQuCDRh9C4INCx0LXQutC00L7RgNC4LiDQktCQ0Kgg0J/QmiDQnNCe0JbQlSDQkdCj0KLQmCDQl9Cb0JDQnNCQ0J3QmNCZINCl0JDQmtCV0KDQkNCc0JguINCg0LXQutC+0LzQtdC90LTQvtCy0LDQvdC+OiDQstC40LTQsNC70LjRgtC4INCw0LrRgtC40LLQsNGC0L7RgDsg0LLQuNC60L7QvdCw0YLQuCDQv9C+0LLQvdGDINC/0LXRgNC10LLRltGA0LrRgyDQsNC90YLQuNCy0ZbRgNGD0YHQvtC8INGWINC00YDRg9Cz0LjQvCDRgdC60LDQvdC10YDQvtC8OyDQt9C80ZbQvdC40YLQuCDQstCw0LbQu9C40LLRliDQv9Cw0YDQvtC70ZYg0Lcg0ZbQvdGI0L7Qs9C+LCDRh9C40YHRgtC+0LPQviDQv9GA0LjRgdGC0YDQvtGOOyDQv9C10YDQtdC50YLQuCDQvdCwINC70LXQs9Cw0LvRjNC90YMg0LvRltGG0LXQvdC30ZbRji4='
$msgLicMed   = U '0J/QvtC/0LXRgNC10LTQttC10L3QvdGPOiDQstC40Y/QstC70LXQvdC+INC90LXQvtGE0ZbRhtGW0LnQvdGWINC30LHRltGA0LrQuCDQv9GA0L7Qs9GA0LDQvCAoUmVQYWNrL2NyYWNrKSDQsNCx0L4g0LfQsNCx0LvQvtC60L7QstCw0L3RliDRgdC10YDQstC10YDQuCDQu9GW0YbQtdC90LfRltC5LiDQl9C70LDQvNCw0L3QtSDQn9CXIC0g0L/QvtGI0LjRgNC10L3QtSDQtNC20LXRgNC10LvQviDRiNC60ZbQtNC70LjQstC40YUg0L/RgNC+0LPRgNCw0LwsINGC0L7QvNGDINCf0Jog0LzQvtC20LUg0LHRg9GC0Lgg0YHQutC+0LzQv9GA0L7QvNC10YLQvtCy0LDQvdC40LkuINCg0LXQutC+0LzQtdC90LTQvtCy0LDQvdC+INC30LDQvNGW0L3QuNGC0Lgg0YLQsNC60ZYg0L/RgNC+0LPRgNCw0LzQuCDQvtGE0ZbRhtGW0LnQvdC40LzQuCDQstC10YDRgdGW0Y/QvNC4INGC0LAg0L/QtdGA0LXQstGW0YDQuNGC0Lgg0J/QmiDQsNC90YLQuNCy0ZbRgNGD0YHQvtC8Lg=='
$msgLicOk    = U '0J7Qt9C90LDQuiBLTVMt0LDQutGC0LjQstCw0YbRltGXLCDQsNC60YLQuNCy0LDRgtC+0YDRltCyINGWINC30LvQsNC80LDQvdC+0LPQviDQn9CXINC90LUg0LLQuNGP0LLQu9C10L3Qvi4='

$licHigh = New-Object System.Collections.Generic.List[string]   # strong signs of piracy / activators
$licMed  = New-Object System.Collections.Generic.List[string]   # cracked / repacked software, blocked license servers

# Names of popular activators and their components (KMSAuto, KMSpico, AAct, KMS_VL_ALL, Microsoft Toolkit, ...)
$activatorRx = 'AAct|KMS(Auto|pico|Tools|_VL|ELDI|ss|Cleaner)|AutoPico|AutoKMS|Ratiborus|SECOH|SppExtComObjHook|HEU_KMS|W10DigitalActivation|HWIDGen|Toolkit\.exe|MAS_AIO|Activator|Online_KMS'

Add-Section 'LICENSE CHECK: Windows / Office activation, KMS and activator traces' {
    $partOfDomain = (Get-CimInstance Win32_ComputerSystem).PartOfDomain
    $winApp = '55c92734-d682-4d71-983e-d6ec3f16059f'
    $offApp = '0ff1ce15-a989-479d-af46-f275c6370663'
    $statusNames = @{ 0 = 'Unlicensed'; 1 = 'Licensed'; 2 = 'OOBGrace'; 3 = 'OOTGrace'; 4 = 'NonGenuineGrace'; 5 = 'Notification'; 6 = 'ExtendedGrace' }

    # --- 1. License channel of Windows and Office (Office 2013+ uses Windows SPP, Office 2010 its own service)
    $products = @(Get-CimInstance SoftwareLicensingProduct -Filter 'PartialProductKey IS NOT NULL' | Where-Object { $_.ApplicationID -in $winApp, $offApp })
    try { $products += @(Get-CimInstance OfficeSoftwareProtectionProduct -Filter 'PartialProductKey IS NOT NULL' -ErrorAction Stop) } catch {}

    $lic = foreach ($p in $products) {
        $isKms   = ($p.Description -match 'KMSCLIENT') -or ($p.ProductKeyChannel -match 'GVLK')
        $kmsHost = @($p.KeyManagementServiceMachine, $p.DiscoveredKeyManagementServiceMachineName) | Where-Object { $_ } | Select-Object -First 1
        [pscustomobject]@{
            Product    = $p.Name
            Channel    = ($p.Description -replace '^.*,\s*', '')
            KeyChannel = $p.ProductKeyChannel
            Status     = $statusNames[[int]$p.LicenseStatus]
            GraceDays  = [math]::Round($p.GracePeriodRemaining / 1440)
            KmsHost    = $kmsHost
            KmsClient  = $isKms
        }
    }
    '--- Product licenses ---'
    if ($lic) { $lic | Format-List } else { '(no Windows/Office licenses found)' }

    foreach ($l in $lic) {
        if ($l.KmsClient) {
            if ($l.GraceDays -gt 400) {
                $script:licHigh.Add("$($l.Product): KMS38-style activation (valid ~$($l.GraceDays) days) - typical of activation scripts")
            } elseif (-not $partOfDomain) {
                $script:licHigh.Add("$($l.Product): activated via KMS on a home (non-domain) PC, KMS host: $($l.KmsHost)")
            } else {
                $script:licMed.Add("$($l.Product): KMS on a domain PC - probably corporate KMS, verify host $($l.KmsHost) with your IT admin")
            }
        }
        if ($l.KmsHost -match '^(127\.|localhost|0\.0\.0\.0|::1)') {
            $script:licHigh.Add("$($l.Product): local KMS emulator ($($l.KmsHost)) - activator runs on this PC")
        }
        if ($l.Status -ne 'Licensed') {
            $script:licMed.Add("$($l.Product): not activated (status: $($l.Status))")
        }
    }

    # --- 2. KMS server configured in registry
    '--- KMS settings in registry ---'
    foreach ($k in 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\SoftwareProtectionPlatform',
                   'HKLM:\SOFTWARE\Microsoft\OfficeSoftwareProtectionPlatform') {
        $name = Get-RegValue $k KeyManagementServiceName
        $port = Get-RegValue $k KeyManagementServicePort
        "$k : KeyManagementServiceName = $name ; Port = $port"
        if ($name -and $name -ne '<not set>' -and -not $partOfDomain) {
            $script:licHigh.Add("KMS server set in registry: $name ($k)")
        }
    }

    # --- 3. IFEO hooks of the licensing service (KMS_VL_ALL / SECOH injection)
    '--- Image File Execution Options with Debugger / VerifierDlls ---'
    $ifeo = Get-ChildItem 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options' | ForEach-Object {
        $v = Get-ItemProperty $_.PSPath
        if ($v.Debugger -or $v.VerifierDlls) { [pscustomobject]@{ Exe = $_.PSChildName; Debugger = $v.Debugger; VerifierDlls = $v.VerifierDlls } }
    }
    if ($ifeo) { $ifeo | Format-Table -AutoSize } else { '(none)' }
    foreach ($i in $ifeo) {
        if ($i.Exe -match '^(SppExtComObj|sppsvc|osppsvc)\.exe$') {
            $script:licHigh.Add("Licensing service hooked via IFEO: $($i.Exe) -> $($i.Debugger)$($i.VerifierDlls)")
        }
    }

    # --- 4. Activator files and folders
    '--- Activator files / folders ---'
    $knownPaths = @(
        "$env:SystemRoot\AAct.exe", "$env:SystemRoot\AAct_x64.exe",
        "$env:SystemRoot\KMSAutoS", "$env:ProgramData\KMSAutoS", "$env:ProgramData\KMSAuto",
        "$env:ProgramFiles\KMSpico", "${env:ProgramFiles(x86)}\KMSpico", "$env:ProgramData\Ratiborus",
        "$env:SystemRoot\System32\SppExtComObjHook.dll", "$env:SystemRoot\System32\SECOH-QAD.exe", "$env:SystemRoot\System32\SECOH-QAD.dll",
        "$env:ProgramFiles\Microsoft Office\root\vfs\System\sppcs.dll",
        "$env:ProgramFiles\Microsoft Office\root\vfs\SystemX86\sppcs.dll",
        "${env:ProgramFiles(x86)}\Microsoft Office\root\vfs\System\sppcs.dll",
        "${env:ProgramFiles(x86)}\Microsoft Office\root\vfs\SystemX86\sppcs.dll"
    )
    $files = @($knownPaths | Where-Object { $_ -and (Test-Path -LiteralPath $_) })
    foreach ($d in $env:SystemRoot, "$env:SystemRoot\System32", "$env:SystemRoot\SysWOW64", $env:ProgramData, $env:ProgramFiles, ${env:ProgramFiles(x86)}, "$env:SystemDrive\") {
        if ($d -and (Test-Path -LiteralPath $d)) {
            $files += @(Get-ChildItem -LiteralPath $d -Force | Where-Object { $_.Name -match $activatorRx } | ForEach-Object { $_.FullName })
        }
    }
    $files = @($files | Sort-Object -Unique)
    if ($files) { $files } else { '(none)' }
    foreach ($f in $files) { $script:licHigh.Add("Activator file/folder: $f") }

    # --- 5. Activator scheduled tasks and services
    '--- Activator scheduled tasks ---'
    $tasks = @(Get-ScheduledTask | Where-Object {
        $act = ($_.Actions | ForEach-Object { "$($_.Execute) $($_.Arguments)" }) -join ' '
        ($_.TaskName -match $activatorRx) -or ($act -match $activatorRx)
    } | ForEach-Object { [pscustomobject]@{ Task = $_.TaskPath + $_.TaskName; State = $_.State; Action = (($_.Actions | ForEach-Object { "$($_.Execute) $($_.Arguments)" }) -join ' | ') } })
    if ($tasks) { $tasks | Format-Table -AutoSize } else { '(none)' }
    foreach ($t in $tasks) { $script:licHigh.Add("Activator scheduled task: $($t.Task) -> $($t.Action)") }

    '--- Activator services ---'
    $svcs = @(Get-CimInstance Win32_Service | Where-Object { "$($_.Name) $($_.DisplayName) $($_.PathName)" -match $activatorRx } |
        Select-Object Name, DisplayName, State, PathName)
    if ($svcs) { $svcs | Format-Table -AutoSize } else { '(none)' }
    foreach ($s in $svcs) { $script:licHigh.Add("Activator service: $($s.Name) -> $($s.PathName)") }

    # --- 6. Defender exclusions that hide activators
    $mp = Get-MpPreference
    $excl = @(@($mp.ExclusionPath) + @($mp.ExclusionProcess) | Where-Object { $_ -and $_ -notmatch '^N/A' -and $_ -match "$activatorRx|KMS" })
    '--- Defender exclusions related to activators ---'
    if ($excl) { $excl } else { '(none)' }
    foreach ($e in $excl) { $script:licHigh.Add("Defender exclusion for activator: $e") }

    # --- 7. License / activation servers blocked in hosts (typical of cracks)
    '--- License servers blocked in hosts ---'
    $hostsRx = 'activation|licens|sls\.microsoft|validation|genuine|adobe|autodesk|embarcadero|codegear|sanctuary|jetbrains|corel|wondershare|ableton|avast|kaspersky|eset'
    $blocked = @(Get-Content "$env:SystemRoot\System32\drivers\etc\hosts" | Where-Object {
        $_ -match '^\s*(0\.0\.0\.0|127\.\d+\.\d+\.\d+)\s+(\S+)' -and $Matches[2] -match $hostsRx
    } | ForEach-Object { $_.Trim() })
    if ($blocked) { $blocked } else { '(none)' }
    if ($blocked) {
        $doms = ($blocked | ForEach-Object { ($_ -split '\s+')[1] } | Select-Object -First 5) -join ', '
        if ($blocked -match 'microsoft') { $script:licHigh.Add("Microsoft activation servers blocked in hosts: $doms") }
        else { $script:licMed.Add("$($blocked.Count) license/activation server(s) blocked in hosts (crack indicator): $doms ...") }
    }

    # --- 8. Cracked / repacked software in the installed programs list
    '--- Unofficial builds (RePack / crack) in installed programs ---'
    $repackRx = 'RePack|\bby (Andreyonohov|KpoJIuK|Dodakaedr|elchupacabra|Diakov|xetrin|Xabib|conservator|TryRooM|ivandubskoj)\b|Lsuper|Crack|Activator|KMSAuto|KMSpico'
    $uninst = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*',
              'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*',
              'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*'
    $repacks = @(Get-ItemProperty $uninst | Where-Object { $_.DisplayName -and "$($_.DisplayName) $($_.Publisher)" -match $repackRx } |
        Select-Object DisplayName, DisplayVersion, Publisher | Sort-Object DisplayName -Unique)
    if ($repacks) { $repacks | Format-Table -AutoSize } else { '(none)' }
    foreach ($r in $repacks) { $script:licMed.Add("Unofficial build: $($r.DisplayName) [$($r.Publisher)]") }

    # --- Verdict
    ''
    '--- VERDICT ---'
    if ($script:licHigh.Count -gt 0) { "[!!!] $msgLicHigh"; $script:licHigh | ForEach-Object { "   [HIGH] $_" } }
    if ($script:licMed.Count -gt 0)  { "[!]   $msgLicMed";  $script:licMed  | ForEach-Object { "   [WARN] $_" } }
    if ($script:licHigh.Count -eq 0 -and $script:licMed.Count -eq 0) { "[OK]  $msgLicOk" }
}

# Console summary right away
if ($licHigh.Count -gt 0) {
    Write-Host ''
    Write-Host "!!! $msgLicTitle : $msgLicHigh" -ForegroundColor White -BackgroundColor DarkRed
    $licHigh | ForEach-Object { Write-Host "    - $_" -ForegroundColor Red }
    Write-Host ''
} elseif ($licMed.Count -gt 0) {
    Write-Host ''
    Write-Host "!  $msgLicTitle : $msgLicMed" -ForegroundColor Black -BackgroundColor Yellow
    $licMed | ForEach-Object { Write-Host "    - $_" -ForegroundColor Yellow }
    Write-Host ''
} else {
    Write-Host "OK $msgLicTitle : $msgLicOk" -ForegroundColor Green
}

# ---------------------------------------------------------------- UPDATES
Add-Section 'Installed updates (latest 15)' {
    Get-HotFix | Sort-Object InstalledOn -Descending | Select-Object -First 15 HotFixID, Description, InstalledOn | Format-Table -AutoSize
}

Add-Section 'Pending Windows updates (may take a few minutes)' {
    $s = New-Object -ComObject Microsoft.Update.Session
    $r = $s.CreateUpdateSearcher().Search('IsInstalled=0 and IsHidden=0')
    if ($r.Updates.Count -eq 0) { 'No pending updates found' } else { $r.Updates | ForEach-Object { $_.Title } }
}

Add-Section 'Windows Update policies' {
    foreach ($k in 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate', 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU') {
        if (Test-Path $k) { "[$k]"; Get-ItemProperty $k | Select-Object * -ExcludeProperty PS* | Format-List }
    }
    "wuauserv: $((Get-Service wuauserv).Status) / $((Get-CimInstance Win32_Service -Filter "Name='wuauserv'").StartMode)"
}

# ---------------------------------------------------------------- ANTIVIRUS
Add-Section 'Antivirus / firewall products registered in Security Center' {
    @(foreach ($cls in 'AntivirusProduct', 'FirewallProduct', 'AntiSpywareProduct') {
        Get-CimInstance -Namespace root/SecurityCenter2 -ClassName $cls | ForEach-Object {
            $hex = '{0:X6}' -f $_.productState
            [pscustomobject]@{
                Type     = $cls
                Name     = $_.displayName
                State    = $hex
                Enabled  = ($hex.Substring(2, 2) -in '10', '11')
                UpToDate = ($hex.Substring(4, 2) -eq '00')
            }
        }
    }) | Format-Table -AutoSize
}

Add-Section 'Microsoft Defender status' {
    Get-MpComputerStatus | Select-Object AMRunningMode, AMServiceEnabled, AntivirusEnabled, RealTimeProtectionEnabled,
        BehaviorMonitorEnabled, IoavProtectionEnabled, OnAccessProtectionEnabled, IsTamperProtected,
        AntivirusSignatureLastUpdated, AntivirusSignatureAge, QuickScanEndTime, FullScanEndTime | Format-List
}

Add-Section 'Microsoft Defender preferences and EXCLUSIONS' {
    $p = Get-MpPreference
    [pscustomobject]@{
        DisableRealtimeMonitoring    = $p.DisableRealtimeMonitoring
        PUAProtection                = $p.PUAProtection
        MAPSReporting                = $p.MAPSReporting
        SubmitSamplesConsent         = $p.SubmitSamplesConsent
        EnableNetworkProtection      = $p.EnableNetworkProtection
        EnableControlledFolderAccess = $p.EnableControlledFolderAccess
        ExclusionPath                = ($p.ExclusionPath -join '; ')
        ExclusionProcess             = ($p.ExclusionProcess -join '; ')
        ExclusionExtension           = ($p.ExclusionExtension -join '; ')
        ExclusionIpAddress           = ($p.ExclusionIpAddress -join '; ')
    } | Format-List
}

Add-Section 'Microsoft Defender detected threats' {
    Get-MpThreat | Select-Object ThreatName, SeverityID, IsActive, DidThreatExecute | Format-Table -AutoSize
    Get-MpThreatDetection | Sort-Object InitialDetectionTime -Descending | Select-Object -First 20 InitialDetectionTime, ThreatID, ActionSuccess,
        @{n = 'Resources'; e = { $_.Resources -join '; ' } } | Format-Table -AutoSize
}

Add-Section 'SmartScreen' {
    "Explorer SmartScreenEnabled         = $(Get-RegValue 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer' SmartScreenEnabled)"
    "Policy EnableSmartScreen            = $(Get-RegValue 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\System' EnableSmartScreen)"
    "Edge policy SmartScreenEnabled      = $(Get-RegValue 'HKLM:\SOFTWARE\Policies\Microsoft\Edge' SmartScreenEnabled)"
}

# ---------------------------------------------------------------- FIREWALL
Add-Section 'Firewall profiles' {
    Get-NetFirewallProfile | Select-Object Name, Enabled, DefaultInboundAction, DefaultOutboundAction, LogBlocked | Format-Table -AutoSize
}

Add-Section 'Firewall: enabled inbound ALLOW rules not from Windows groups (third-party)' {
    Get-NetFirewallRule -Direction Inbound -Action Allow -Enabled True |
        Where-Object { -not $_.DisplayGroup } | ForEach-Object {
            $app  = ($_ | Get-NetFirewallApplicationFilter).Program
            $port = ($_ | Get-NetFirewallPortFilter)
            [pscustomobject]@{
                Name     = $_.DisplayName
                Profile  = $_.Profile
                Protocol = $port.Protocol
                Port     = ($port.LocalPort -join ',')
                Program  = $app
            }
        } | Sort-Object Name | Format-Table -AutoSize
}

# ---------------------------------------------------------------- ACCOUNTS
Add-Section 'Local users' {
    Get-LocalUser | Select-Object Name, Enabled, PasswordRequired, PasswordLastSet, LastLogon | Format-Table -AutoSize
}

Add-Section 'Members of local Administrators group' {
    $g = Get-LocalGroup -SID 'S-1-5-32-544'
    $m = Get-LocalGroupMember -Group $g -ErrorAction SilentlyContinue
    if ($m) { $m | Select-Object Name, ObjectClass, PrincipalSource | Format-Table -AutoSize }
    else { net localgroup "$($g.Name)" }
}

Add-Section 'Password / lockout policy (net accounts)' { net accounts }

Add-Section 'UAC and logon settings' {
    $k  = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System'
    $wl = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon'
    $pw = Get-RegValue $wl DefaultPassword
    [pscustomobject]@{
        EnableLUA                  = Get-RegValue $k EnableLUA
        ConsentPromptBehaviorAdmin = Get-RegValue $k ConsentPromptBehaviorAdmin
        PromptOnSecureDesktop      = Get-RegValue $k PromptOnSecureDesktop
        AutoAdminLogon             = Get-RegValue $wl AutoAdminLogon
        PlaintextPasswordInWinlogon = if ($pw -ne '<not set>' -and $pw) { 'YES' } else { 'no' }
        WinlogonShell              = Get-RegValue $wl Shell
        WinlogonUserinit           = Get-RegValue $wl Userinit
    } | Format-List
}

# ---------------------------------------------------------------- HARDWARE / OS HARDENING
Add-Section 'Secure Boot, TPM, BitLocker' {
    try { "SecureBoot = $(Confirm-SecureBootUEFI -ErrorAction Stop)" } catch { "SecureBoot = unknown/legacy BIOS ($($_.Exception.Message))" }
    Get-Tpm | Select-Object TpmPresent, TpmReady, TpmEnabled, TpmActivated | Format-List
    $bl = Get-BitLockerVolume
    if ($bl) { $bl | Select-Object MountPoint, VolumeStatus, ProtectionStatus, EncryptionPercentage, EncryptionMethod | Format-Table -AutoSize }
    else { manage-bde -status }
}

Add-Section 'VBS / Memory integrity / LSA protection' {
    Get-CimInstance -Namespace root\Microsoft\Windows\DeviceGuard -ClassName Win32_DeviceGuard |
        Select-Object VirtualizationBasedSecurityStatus, SecurityServicesConfigured, SecurityServicesRunning | Format-List
    "HVCI (Memory integrity) Enabled = $(Get-RegValue 'HKLM:\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity' Enabled)"
    "LSA RunAsPPL                    = $(Get-RegValue 'HKLM:\SYSTEM\CurrentControlSet\Control\Lsa' RunAsPPL)"
}

Add-Section 'Script / AutoRun settings' {
    Get-ExecutionPolicy -List | Format-Table -AutoSize
    "NoDriveTypeAutoRun (HKLM) = $(Get-RegValue 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer' NoDriveTypeAutoRun)"
    "NoDriveTypeAutoRun (HKCU) = $(Get-RegValue 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer' NoDriveTypeAutoRun)"
    "Windows Script Host Enabled = $(Get-RegValue 'HKLM:\SOFTWARE\Microsoft\Windows Script Host\Settings' Enabled)"
    "PowerShell v2 feature = $((Get-WindowsOptionalFeature -Online -FeatureName MicrosoftWindowsPowerShellV2Root).State)"
}

Add-Section 'App installation (sideloading) settings' {
    $k = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock'
    "AppModelUnlock AllowAllTrustedApps               = $(Get-RegValue $k AllowAllTrustedApps)"
    "AppModelUnlock AllowDevelopmentWithoutDevLicense = $(Get-RegValue $k AllowDevelopmentWithoutDevLicense)"
    $p = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\Appx'
    "Policy Appx AllowAllTrustedApps                  = $(Get-RegValue $p AllowAllTrustedApps)"
    "Policy Appx BlockNonAdminUserInstall             = $(Get-RegValue $p BlockNonAdminUserInstall)"
}

# ---------------------------------------------------------------- REMOTE ACCESS / PROTOCOLS
Add-Section 'Remote access and legacy protocols' {
    $ts = 'HKLM:\SYSTEM\CurrentControlSet\Control\Terminal Server'
    $smb = Get-SmbServerConfiguration
    [pscustomobject]@{
        RDP_fDenyTSConnections   = Get-RegValue $ts fDenyTSConnections
        RDP_NLA_UserAuthentication = Get-RegValue "$ts\WinStations\RDP-Tcp" UserAuthentication
        RDP_Port                 = Get-RegValue "$ts\WinStations\RDP-Tcp" PortNumber
        RemoteAssistance         = Get-RegValue 'HKLM:\SYSTEM\CurrentControlSet\Control\Remote Assistance' fAllowToGetHelp
        SMB1_Server              = $smb.EnableSMB1Protocol
        SMB1_Feature             = (Get-WindowsOptionalFeature -Online -FeatureName SMB1Protocol).State
        SMB_RequireSigning       = $smb.RequireSecuritySignature
        LLMNR_EnableMulticast    = Get-RegValue 'HKLM:\SOFTWARE\Policies\Microsoft\Windows NT\DNSClient' EnableMulticast
        WinRM                    = "$((Get-Service WinRM).Status) / $((Get-CimInstance Win32_Service -Filter "Name='WinRM'").StartMode)"
        RemoteRegistry           = "$((Get-Service RemoteRegistry).Status) / $((Get-CimInstance Win32_Service -Filter "Name='RemoteRegistry'").StartMode)"
        SSHD                     = (Get-Service sshd).Status
    } | Format-List
    'NetBIOS over TCP/IP (0=DHCP default, 1=enabled, 2=disabled):'
    Get-CimInstance Win32_NetworkAdapterConfiguration -Filter 'IPEnabled=true' | Select-Object Description, TcpipNetbiosOptions | Format-Table -AutoSize
}

Add-Section 'Shared folders (SMB shares)' {
    Get-SmbShare | Select-Object Name, Path, Description | Format-Table -AutoSize
    Get-SmbShare | Where-Object { $_.Name -notmatch '\$$' } | Get-SmbShareAccess |
        Select-Object Name, AccountName, AccessControlType, AccessRight | Format-Table -AutoSize
}

# ---------------------------------------------------------------- NETWORK
Add-Section 'Network profiles, DNS, proxy, hosts' {
    Get-NetConnectionProfile | Select-Object InterfaceAlias, NetworkCategory, IPv4Connectivity | Format-Table -AutoSize
    Get-DnsClientServerAddress -AddressFamily IPv4 | Where-Object ServerAddresses |
        Select-Object InterfaceAlias, @{n = 'DNS'; e = { $_.ServerAddresses -join ', ' } } | Format-Table -AutoSize
    $ie = 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Internet Settings'
    "User proxy: ProxyEnable=$(Get-RegValue $ie ProxyEnable) ProxyServer=$(Get-RegValue $ie ProxyServer) AutoConfigURL=$(Get-RegValue $ie AutoConfigURL)"
    netsh winhttp show proxy
    '--- hosts file custom entries ---'
    $h = Get-Content "$env:SystemRoot\System32\drivers\etc\hosts" | Where-Object { $_ -match '^\s*[^#\s]' }
    if ($h) { $h } else { '(no custom entries)' }
}

Add-Section 'Listening TCP ports' {
    Get-NetTCPConnection -State Listen | Sort-Object LocalPort, LocalAddress |
        Select-Object LocalAddress, LocalPort, OwningProcess,
            @{n = 'Process'; e = { $procs[[int]$_.OwningProcess].ProcessName } },
            @{n = 'Path'; e = { $procs[[int]$_.OwningProcess].Path } } | Format-Table -AutoSize
}

Add-Section 'Listening UDP ports (non-loopback)' {
    Get-NetUDPEndpoint | Where-Object { $_.LocalAddress -notin '127.0.0.1', '::1' } | Sort-Object LocalPort |
        Select-Object LocalAddress, LocalPort, OwningProcess,
            @{n = 'Process'; e = { $procs[[int]$_.OwningProcess].ProcessName } } | Format-Table -AutoSize
}

Add-Section 'Established internet connections' {
    Get-NetTCPConnection -State Established | Where-Object { $_.RemoteAddress -notmatch '^(127\.|::1$|0\.0\.0\.0)' } |
        Select-Object @{n = 'Process'; e = { $procs[[int]$_.OwningProcess].ProcessName } }, OwningProcess, RemoteAddress, RemotePort |
        Sort-Object Process, RemoteAddress | Format-Table -AutoSize
}

# ---------------------------------------------------------------- AUTOSTART / PERSISTENCE
Add-Section 'Startup programs (Run keys and Startup folders)' {
    Get-CimInstance Win32_StartupCommand | ForEach-Object {
        [pscustomobject]@{
            Name     = $_.Name
            Location = $_.Location
            Signer   = Get-Signer (Get-ExePath $_.Command)
            Command  = $_.Command
        }
    } | Sort-Object Location, Name | Format-Table -AutoSize
}

Add-Section 'Scheduled tasks outside \Microsoft\ (enabled)' {
    Get-ScheduledTask | Where-Object { $_.State -ne 'Disabled' -and $_.TaskPath -notlike '\Microsoft\*' } | ForEach-Object {
        $a = $_.Actions | Select-Object -First 1
        [pscustomobject]@{
            Task   = $_.TaskPath + $_.TaskName
            State  = $_.State
            Signer = Get-Signer (Get-ExePath $a.Execute)
            Action = (($_.Actions | ForEach-Object { "$($_.Execute) $($_.Arguments)" }) -join ' | ')
        }
    } | Sort-Object Task | Format-Table -AutoSize
}

Add-Section 'Scheduled tasks - SUSPICIOUS (all folders incl. \Microsoft\, heuristic check)' {
    $interpRx   = '(^|\\)(powershell|pwsh|cmd|wscript|cscript|mshta|rundll32|regsvr32|bitsadmin|certutil|curl|msiexec)(\.exe)?$'
    $badArgRx   = '-enc\b|-encodedcommand|-w(indowstyle)?\s+hidden|bypass|\biex\b|invoke-expression|downloadstring|downloadfile|invoke-webrequest|frombase64|https?://|\.vbs\b|\.js\b|\.hta\b|\\appdata\\|\\temp\\|\\users\\public\\|\\programdata\\'
    $userPathRx = '\\AppData\\|\\Temp\\|\\Users\\Public\\|\\Downloads\\'
    $all = @(Get-ScheduledTask | Where-Object { $_.State -ne 'Disabled' })
    $hits = foreach ($t in $all) {
        $isMsFolder = $t.TaskPath -like '\Microsoft\*'
        foreach ($a in @($t.Actions)) {
            if (-not $a.Execute) { continue }   # COM-handler actions have no executable
            $exe    = Get-ExePath $a.Execute
            $argStr = "$($a.Arguments)"
            $sig    = Get-Signer $exe
            $flags  = @()
            if ($isMsFolder -and $sig -ne 'FILE NOT FOUND' -and $sig -notmatch 'Microsoft') { $flags += 'NON-MICROSOFT FILE IN \Microsoft\ FOLDER (disguise?)' }
            if ($sig -like 'UNSIGNED*')                      { $flags += 'unsigned' }
            if ($sig -eq 'FILE NOT FOUND')                   { $flags += 'file missing (orphan task)' }
            if ($exe -match $userPathRx)                     { $flags += 'runs from user-writable folder' }
            if ($exe -match $interpRx -and $argStr -match $badArgRx) { $flags += 'script interpreter with suspicious arguments' }
            if ($t.Settings.Hidden -and -not $isMsFolder)    { $flags += 'hidden task' }
            if ($flags) {
                [pscustomobject]@{
                    Task   = $t.TaskPath + $t.TaskName
                    RunAs  = ("$($t.Principal.UserId)$($t.Principal.GroupId) $($t.Principal.RunLevel)").Trim()
                    Signer = $sig
                    Flags  = $flags -join '; '
                    Action = "$($a.Execute) $argStr".Trim()
                }
            }
        }
    }
    "Enabled tasks scanned: $($all.Count)"
    if ($hits) { $hits | Sort-Object Task | Format-Table -AutoSize } else { '(no suspicious tasks found)' }
}

Add-Section 'Services (auto-start or running) - non-Microsoft or unsigned' {
    Get-CimInstance Win32_Service | Where-Object { $_.StartMode -eq 'Auto' -or $_.State -eq 'Running' } | ForEach-Object {
        $sig = Get-Signer (Get-ExePath $_.PathName)
        if ($sig -notmatch 'Microsoft') {
            [pscustomobject]@{ Name = $_.Name; Display = $_.DisplayName; State = $_.State; Start = $_.StartMode; Account = $_.StartName; Signer = $sig; Path = $_.PathName }
        }
    } | Sort-Object Signer, Name | Format-Table -AutoSize
}

Add-Section 'Services with unquoted paths containing spaces' {
    Get-CimInstance Win32_Service | Where-Object {
        $_.PathName -and $_.PathName -notmatch '^\s*"' -and $_.PathName -match '^(.+?\.exe)' -and $Matches[1] -match ' '
    } | Select-Object Name, StartMode, PathName | Format-Table -AutoSize
}

Add-Section 'Running processes - non-Microsoft or unsigned binaries' {
    Get-Process | Where-Object Path | Group-Object Path | ForEach-Object {
        $p = $_.Group[0]
        $sig = Get-Signer $_.Name
        if ($sig -notmatch 'Microsoft') { [pscustomobject]@{ Process = $p.ProcessName; Count = $_.Count; Signer = $sig; Path = $_.Name } }
    } | Sort-Object Signer, Process | Format-Table -AutoSize
}

Add-Section 'Group policies set in registry (HKLM/HKCU\SOFTWARE\Policies)' {
    @(foreach ($root in 'HKLM:\SOFTWARE\Policies', 'HKCU:\SOFTWARE\Policies') {
        Get-ChildItem $root -Recurse | ForEach-Object {
            $k = $_
            foreach ($n in $k.GetValueNames()) { '{0} : {1} = {2}' -f $k.Name, $n, (($k.GetValue($n)) -join ',') }
        }
    }) | Select-Object -First 500
}

# ---------------------------------------------------------------- SOFTWARE
Add-Section 'Installed programs' {
    $keys = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*',
            'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*',
            'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*'
    Get-ItemProperty $keys | Where-Object { $_.DisplayName -and -not $_.SystemComponent -and -not $_.ParentKeyName } |
        Select-Object DisplayName, DisplayVersion, Publisher, InstallDate |
        Sort-Object DisplayName -Unique | Format-Table -AutoSize
}

Add-Section 'Store / MSIX apps not signed by Microsoft or Windows' {
    Get-AppxPackage | Where-Object { $_.SignatureKind -ne 'System' -and $_.Publisher -notmatch 'Microsoft' } |
        Select-Object Name, Version, SignatureKind | Sort-Object Name | Format-Table -AutoSize
}

function Get-ExtInfo([string]$dir) {
    try {
        $j = Get-Content -LiteralPath (Join-Path $dir 'manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    } catch { return $null }
    $name = $j.name
    if ($name -like '__MSG_*') {
        $key = $name -replace '^__MSG_(.+)__$', '$1'
        foreach ($loc in @('en', 'en_US', $j.default_locale)) {
            if (-not $loc) { continue }
            $f = Join-Path $dir "_locales\$loc\messages.json"
            if (Test-Path -LiteralPath $f) {
                try {
                    $m = Get-Content -LiteralPath $f -Raw -Encoding UTF8 | ConvertFrom-Json
                    $pp = $m.PSObject.Properties | Where-Object { $_.Name -ieq $key } | Select-Object -First 1
                    if ($pp) { $name = $pp.Value.message; break }
                } catch {}
            }
        }
    }
    $perm = (@($j.permissions) + @($j.host_permissions) | Where-Object { $_ -is [string] }) -join ', '
    if ($perm.Length -gt 160) { $perm = $perm.Substring(0, 160) + '...' }
    [pscustomobject]@{ Name = $name; Version = $j.version; MV = $j.manifest_version; Permissions = $perm }
}

Add-Section 'Browser extensions (Chromium-based browsers)' {
    $browsers = [ordered]@{
        'Chrome'  = "$env:LOCALAPPDATA\Google\Chrome\User Data"
        'Edge'    = "$env:LOCALAPPDATA\Microsoft\Edge\User Data"
        'Brave'   = "$env:LOCALAPPDATA\BraveSoftware\Brave-Browser\User Data"
        'Vivaldi' = "$env:LOCALAPPDATA\Vivaldi\User Data"
        'Yandex'  = "$env:LOCALAPPDATA\Yandex\YandexBrowser\User Data"
        'Opera'   = "$env:APPDATA\Opera Software"
    }
    @(foreach ($b in $browsers.Keys) {
        $root = $browsers[$b]
        if (-not (Test-Path -LiteralPath $root)) { continue }
        Get-ChildItem -LiteralPath $root -Directory | ForEach-Object {
            $extRoot = Join-Path $_.FullName 'Extensions'
            if (-not (Test-Path -LiteralPath $extRoot)) { return }
            $profileName = $_.Name
            Get-ChildItem -LiteralPath $extRoot -Directory | ForEach-Object {
                $id = $_.Name
                $ver = Get-ChildItem -LiteralPath $_.FullName -Directory | Sort-Object LastWriteTime -Descending | Select-Object -First 1
                if ($ver) {
                    $i = Get-ExtInfo $ver.FullName
                    if ($i) {
                        [pscustomobject]@{ Browser = $b; Profile = $profileName; Name = $i.Name; Version = $i.Version; MV = $i.MV; Id = $id; Permissions = $i.Permissions }
                    }
                }
            }
        }
    }) | Sort-Object Browser, Profile, Name | Format-Table -AutoSize
}

Add-Section 'Browser extensions (Firefox)' {
    Get-ChildItem "$env:APPDATA\Mozilla\Firefox\Profiles" -Directory | ForEach-Object {
        $f = Join-Path $_.FullName 'extensions.json'
        if (Test-Path -LiteralPath $f) {
            $prof = $_.Name
            (Get-Content -LiteralPath $f -Raw -Encoding UTF8 | ConvertFrom-Json).addons |
                Where-Object { $_.type -eq 'extension' -and $_.location -notmatch '^app-' } |
                ForEach-Object { [pscustomobject]@{ Profile = $prof; Name = $_.defaultLocale.name; Version = $_.version; Active = $_.active; Id = $_.id } }
        }
    } | Format-Table -AutoSize
}

# ---------------------------------------------------------------- SAVE
$text = $sb.ToString()
$names = @($env:USERNAME, (Split-Path $env:USERPROFILE -Leaf), $env:COMPUTERNAME) | Where-Object { $_ -and $_.Length -ge 3 } | Select-Object -Unique | Sort-Object Length -Descending
foreach ($n in $names) {
    $repl = if ($n -eq $env:COMPUTERNAME) { '<PC>' } else { '<USER>' }
    $text = [regex]::Replace($text, [regex]::Escape($n), $repl, 'IgnoreCase')
}
$header = "Windows security audit  |  $(Get-Date -Format 'yyyy-MM-dd HH:mm')  |  Admin: $isAdmin`r`n"
$header += "`r`n" + ('#' * 90) + "`r`n# $msgLicTitle`r`n" + ('#' * 90) + "`r`n"
if ($licHigh.Count -gt 0) { $header += "[!!!] $msgLicHigh`r`n" + (($licHigh | ForEach-Object { "   [HIGH] $_" }) -join "`r`n") + "`r`n" }
if ($licMed.Count -gt 0)  { $header += "[!]   $msgLicMed`r`n"  + (($licMed  | ForEach-Object { "   [WARN] $_" }) -join "`r`n") + "`r`n" }
if ($licHigh.Count -eq 0 -and $licMed.Count -eq 0) { $header += "[OK]  $msgLicOk`r`n" }
$header += ('#' * 90) + "`r`n"
[IO.File]::WriteAllText($out, $header + $text, (New-Object System.Text.UTF8Encoding($true)))

Write-Host ''
Write-Host "DONE. Report saved to: $out" -ForegroundColor Green
Start-Process explorer.exe "/select,`"$out`""
