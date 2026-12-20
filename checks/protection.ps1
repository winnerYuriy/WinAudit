# Section: protection - antivirus products, Microsoft Defender state, exclusions, threats, SmartScreen.
$defender = $null
$mpStatus = $null
try {
    $mpStatus = Get-MpComputerStatus -ErrorAction Stop
    if ($mpStatus -and $mpStatus.AMServiceEnabled) {
        $defender = [ordered]@{
            mode             = "$($mpStatus.AMRunningMode)"
            realTime         = [bool]$mpStatus.RealTimeProtectionEnabled
            signatureAgeDays = [int]$mpStatus.AntivirusSignatureAge
            tamperProtected  = [bool]$mpStatus.IsTamperProtected
        }
    }
} catch { $defender = $null }

$amRunningMode = $null
if ($mpStatus) { $amRunningMode = "$($mpStatus.AMRunningMode)" }

# productState of a Security Center product: byte 1 = scanner state (0x10/0x11 on), byte 0 = signatures (0x00 up to date).
function ConvertFrom-ProductState($State) {
    try { $hex = '{0:X6}' -f [uint32]$State } catch { return $null }
    [ordered]@{ enabled = [bool]($hex.Substring($hex.Length - 4, 2) -in '10', '11'); upToDate = [bool]($hex.Substring($hex.Length - 2, 2) -eq '00') }
}

# Overall antivirus health as Windows Security Center reports it through wscapi.dll, without WMI:
# 'good', 'notMonitored', 'poor', 'snooze', or $null when it cannot be read (Windows Server has no Security Center).
if (-not (Get-Command Get-WscAvHealth -CommandType Function -ErrorAction SilentlyContinue)) {
    function Get-WscAvHealth {
        try {
            $t = 'WinAudit.Wsc' -as [type]
            if (-not $t) {
                Add-Type -Namespace WinAudit -Name Wsc -ErrorAction Stop -MemberDefinition '[DllImport("wscapi.dll")] public static extern int WscGetSecurityProviderHealth(int providers, out int health);'
                $t = 'WinAudit.Wsc' -as [type]
            }
            $h = 0
            if ($t::WscGetSecurityProviderHealth(4, [ref]$h) -ne 0) { return $null }   # 4 = WSC_SECURITY_PROVIDER_ANTIVIRUS
            switch ($h) { 0 { 'good' } 1 { 'notMonitored' } 2 { 'poor' } 3 { 'snooze' } default { $null } }
        } catch { $null }
    }
}

$avProducts = @()
$scOk = $false
$scError = $null
try {
    $scRaw = @(Get-CimInstance -Namespace root/SecurityCenter2 -ClassName AntivirusProduct -ErrorAction Stop)
    $scOk = $true
    # One product with an odd productState must not hide the others.
    foreach ($prod in $scRaw) {
        if ($null -eq $prod) { continue }
        $st = ConvertFrom-ProductState $prod.productState
        $item = [ordered]@{ name = "$($prod.displayName)"; enabled = $null; upToDate = $null }
        if ($st) { $item.enabled = $st.enabled; $item.upToDate = $st.upToDate }
        $avProducts += $item
    }
} catch { $scError = "$($_.Exception.Message)" }
# Windows Server has no Security Center: describe Defender from its own status instead.
if (-not $scOk -and $defender) {
    $avProducts = @([ordered]@{ name = 'Windows Defender'; enabled = [bool]$mpStatus.AntivirusEnabled; upToDate = [bool]($defender.signatureAgeDays -le 7) })
}
$wscAvHealth = Get-WscAvHealth

# Running services of known antivirus vendors, confirmed by the file's valid signature. A third-party antivirus
# can work while Security Center has no registration for it (then Windows shows only Defender, turned off).
$avVendors = 'ESET', 'Kaspersky', 'Bitdefender', 'AVAST Software', 'AVG Technologies', 'McAfee', 'Sophos', 'Doctor Web',
    'Trend Micro', 'Symantec', 'NortonLifeLock', 'F-Secure', 'Panda Security', 'Emsisoft', 'G DATA', 'Avira'
$avServices = @()
try {
    $seen = @{}
    foreach ($svc in @(Get-CimInstance Win32_Service -Filter "State='Running'" -ErrorAction Stop)) {
        $text = "$($svc.Name) $($svc.DisplayName) $($svc.PathName)"
        if ($text -notmatch '(?i)ESET|ekrn|Kaspersky|\bAVP|Bitdefender|vsserv|Avast|\bAVG|McAfee|Sophos|Dr\.?Web|Trend ?Micro|Symantec|Norton|F-Secure|Panda|Emsisoft|G ?DATA|Avira') { continue }
        $signer = Get-Signer (Get-ExePath $svc.PathName)
        $vendor = $avVendors | Where-Object { $signer -like "*$_*" } | Select-Object -First 1
        if (-not $vendor -or $seen.ContainsKey($vendor)) { continue }
        $seen[$vendor] = $true
        $avServices += [ordered]@{ vendor = $vendor; service = "$($svc.Name)"; displayName = "$($svc.DisplayName)"; signer = $signer }
    }
} catch {}

$exclusions = [ordered]@{ paths = @(); processes = @(); extensions = @() }
try {
    $p = Get-MpPreference -ErrorAction Stop
    $exclusions = [ordered]@{
        paths      = @(@($p.ExclusionPath) | Where-Object { $_ } | ForEach-Object { "$_" })
        processes  = @(@($p.ExclusionProcess) | Where-Object { $_ } | ForEach-Object { "$_" })
        extensions = @(@($p.ExclusionExtension) | Where-Object { $_ } | ForEach-Object { "$_" })
    }
} catch {}

$threats = @()
try { $threats = @(Get-MpThreat -ErrorAction Stop | ForEach-Object { [ordered]@{ name = "$($_.ThreatName)"; active = [bool]$_.IsActive } }) } catch {}

$smart = Get-RegValue 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer' 'SmartScreenEnabled'
$smartScreen = $null
if ($null -ne $smart) { $smartScreen = "$smart" }

New-Section 'protection' ([ordered]@{
    avProducts    = $avProducts
    scError       = $scError
    wscAvHealth   = $wscAvHealth
    amRunningMode = $amRunningMode
    avServices    = $avServices
    defender    = $defender
    exclusions  = $exclusions
    threats     = $threats
    smartScreen = $smartScreen
})
