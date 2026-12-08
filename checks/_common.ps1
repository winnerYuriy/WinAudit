# Shared helpers for AuditApp checks. READ-ONLY: nothing here changes the system.
# Each check script is executed after this file in the same runspace and must output
# exactly one JSON line produced by New-Section.
$ErrorActionPreference = 'SilentlyContinue'
$ProgressPreference    = 'SilentlyContinue'
# Windows PowerShell 5.1 serializes arrays wrapped in PSObject as {"value":[...],"Count":n}; drop that type data.
Remove-TypeData System.Array -ErrorAction SilentlyContinue
if (-not $AuditOptions) { $AuditOptions = @{ SearchPendingUpdates = $false } }

function Get-RegValue([string]$Path, [string]$Name) {
    try { (Get-ItemProperty -LiteralPath $Path -Name $Name -ErrorAction Stop).$Name } catch { $null }
}

function ConvertTo-IntOrNull($v) {
    if ($null -eq $v -or "$v" -eq '') { return $null }
    $i = 0
    if ([int]::TryParse("$v", [ref]$i)) { return $i }
    return $null
}

function ConvertTo-IsoDate($d, [switch]$WithTime) {
    if ($null -eq $d -or "$d" -eq '') { return $null }
    $dt = $null
    if ($d -is [datetime]) { $dt = $d }
    else {
        $s = "$d".Trim()
        $formats = [string[]]@('yyyyMMdd', 'M/d/yyyy', 'M/d/yyyy h:mm:ss tt', 'yyyy-MM-dd', 'yyyy-MM-ddTHH:mm:ss', 'dd.MM.yyyy', 'dd.MM.yyyy H:mm:ss')
        $p = [datetime]::MinValue
        if ([datetime]::TryParseExact($s, $formats, [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::None, [ref]$p)) { $dt = $p }
    }
    if ($null -eq $dt -or $dt.Year -lt 1990) { return $null }
    if ($WithTime) { return $dt.ToString('yyyy-MM-ddTHH:mm:ss', [Globalization.CultureInfo]::InvariantCulture) }
    return $dt.ToString('yyyy-MM-dd', [Globalization.CultureInfo]::InvariantCulture)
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

$script:SigCache = @{}
# Publisher name from the certificate CN (wherever it is in the Subject), 'UNSIGNED/<status>' or 'FILE NOT FOUND'.
function Get-Signer([string]$path) {
    if ([string]::IsNullOrWhiteSpace($path)) { return 'NO PATH' }
    try {
        if (-not [IO.Path]::IsPathRooted($path)) {
            $c = Get-Command $path -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
            if ($c) { $path = $c.Source }
        }
    } catch {}
    if ($script:SigCache.ContainsKey($path)) { return $script:SigCache[$path] }
    $r = 'FILE NOT FOUND'
    if (Test-Path -LiteralPath $path) {
        try {
            $s = Get-AuthenticodeSignature -LiteralPath $path -ErrorAction Stop
            if ($s.Status -eq 'Valid') {
                $m = [regex]::Match($s.SignerCertificate.Subject, '(?:^|,\s*)CN=(?:"([^"]+)"|([^,]+))')
                if ($m.Success) { $r = ($m.Groups[1].Value + $m.Groups[2].Value).Trim() } else { $r = $s.SignerCertificate.Subject }
            } else { $r = "UNSIGNED/$($s.Status)" }
        } catch { $r = 'UNSIGNED/Error' }
    }
    $script:SigCache[$path] = $r
    return $r
}

function Get-ProcessTable {
    $t = @{}
    foreach ($p in @(Get-Process)) { $t[[int]$p.Id] = $p }
    return $t
}

function New-Section([string]$Id, $Data) {
    $o = [ordered]@{ section = $Id; data = $Data }
    return (ConvertTo-Json -InputObject $o -Depth 10 -Compress)
}

# Unofficial (cracked) builds: "RePack" in the name or publisher, known repack authors, crack/activator
# names. Whole words only, so "Repackager" or "Crackle" do not match.
function Test-RepackEntry([string]$Name, [string]$Publisher) {
    return ("$Name $Publisher" -match '(?i)\bRe-?Packs?\b|\b(Andreyonohov|KpoJIuK|Dodakaedr|elchupacabra|Diakov|xetrin|Xabib|conservator|TryRooM|ivandubskoj|BELOFF|SanLex|LRepacks|ZVSRus|Lsuper)\b|\bCrack(ed)?\b|\bActivator\b|\bKMSAuto\b|\bKMSpico\b')
}

# Old versions that are rarely bought today and are mostly installed cracked (Adobe CS2-CS6,
# Acrobat X/XI, CorelDRAW X3-X8, Sony Vegas Pro). Only a hint for the technician, not proof.
function Test-PirateProneEntry([string]$Name) {
    return ($Name -match '(?i)^Adobe\b.*\bCS[2-6](\.\d)?\b|^Adobe Creative Suite [2-6]\b|^Adobe Acrobat (X|XI)\b|^CorelDRAW\b.*\bX[3-8]\b|^Sony Vegas Pro\b')
}
