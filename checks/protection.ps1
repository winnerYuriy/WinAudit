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

$avProducts = @()
$scOk = $false
try {
    $avProducts = @(Get-CimInstance -Namespace root/SecurityCenter2 -ClassName AntivirusProduct -ErrorAction Stop | ForEach-Object {
        $hex = '{0:X6}' -f [int]$_.productState
        [ordered]@{ name = "$($_.displayName)"; enabled = [bool]($hex.Substring(2, 2) -in '10', '11'); upToDate = [bool]($hex.Substring(4, 2) -eq '00') }
    })
    $scOk = $true
} catch {}
# Windows Server has no Security Center: describe Defender from its own status instead.
if (-not $scOk -and $defender) {
    $avProducts = @([ordered]@{ name = 'Windows Defender'; enabled = [bool]$mpStatus.AntivirusEnabled; upToDate = [bool]($defender.signatureAgeDays -le 7) })
}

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
    avProducts  = $avProducts
    defender    = $defender
    exclusions  = $exclusions
    threats     = $threats
    smartScreen = $smartScreen
})
