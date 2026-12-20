# Pester 5 tests for checks/*.ps1. Each check runs in a separate Windows PowerShell 5.1 process
# (the same engine WinAudit.exe hosts) and must print one JSON line that follows the facts contract.
BeforeDiscovery {
    $script:Ids = 'license', 'protection', 'updates', 'firewall', 'network', 'accounts', 'system', 'autostart', 'software', 'browsers', 'policies'
}

BeforeAll {
    $script:ChecksDir = Join-Path $PSScriptRoot '..\..\checks' | Resolve-Path
    $script:Contract = @{
        license    = 'partOfDomain', 'products', 'kmsRegistry', 'ifeoHooks', 'activatorFiles', 'activatorTasks', 'activatorServices', 'defenderExclusions', 'hostsBlocked', 'repacks', 'pirateProne'
        protection = 'avProducts', 'defender', 'exclusions', 'threats', 'smartScreen'
        updates    = 'osCaption', 'displayVersion', 'build', 'isWindows10', 'hotfixes', 'lastSecurityUpdate', 'pending', 'auOptions', 'wuService'
        firewall   = 'profiles', 'thirdPartyFirewalls', 'inboundAllowRules'
        network    = 'rdp', 'smb1', 'smbSigningRequired', 'llmnrDisabled', 'netbios', 'winrm', 'remoteRegistry', 'shares', 'listeners', 'connections', 'dns', 'proxy', 'hostsCustom', 'remoteTools'
        accounts   = 'users', 'minPasswordLength', 'uac', 'autoAdminLogon', 'plaintextPassword'
        system     = 'secureBoot', 'tpm', 'bitlocker', 'vbsRunning', 'hvci', 'lsaPpl', 'wshEnabled', 'autorunRestricted', 'systemDrive'
        autostart  = 'startup', 'suspiciousTasks', 'services', 'unquotedServices', 'processes'
        software   = 'programs', 'msix'
        browsers   = 'chromium', 'firefox'
        policies   = 'entries'
    }

    function Invoke-Check([string]$Id, [string]$Prelude = '', [bool]$Search = $false) {
        $common = Join-Path $script:ChecksDir '_common.ps1'
        $check = Join-Path $script:ChecksDir "$Id.ps1"
        $s = if ($Search) { '$true' } else { '$false' }
        $cmd = "$Prelude; `$AuditOptions = @{ SearchPendingUpdates = $s }; . '$common'; . '$check'"
        $out = & "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -ExecutionPolicy Bypass -Command $cmd
        $lines = @($out | Where-Object { "$_".Trim() -ne '' })
        return [pscustomobject]@{ Lines = $lines; Raw = ($lines -join "`n") }
    }
}

Describe 'Check <_>' -ForEach $Ids {
    BeforeAll {
        $script:R = Invoke-Check $_
        $script:J = $script:R.Raw | ConvertFrom-Json
    }

    It 'emits exactly one JSON line' {
        $script:R.Lines.Count | Should -Be 1
    }

    It 'has the section id' {
        $script:J.section | Should -Be $_
    }

    It 'has every contract key in data' {
        $names = @($script:J.data.PSObject.Properties.Name)
        foreach ($k in $script:Contract[$_]) { $names | Should -Contain $k }
    }

    It 'contains no Microsoft JSON dates' {
        $script:R.Raw | Should -Not -Match '\\/Date\('
    }

    It 'has no PS 5.1 array wrappers' {
        $script:R.Raw | Should -Not -Match '"value":\[.*"Count":'
    }
}

Describe 'Specific facts' {
    It 'software programs carry a scope' {
        $j = (Invoke-Check 'software').Raw | ConvertFrom-Json
        foreach ($p in @($j.data.programs)) { $p.scope | Should -Match '^(HKLM|HKCU|HKU:S-1-5-21-[\d-]+)$' }
    }

    It 'updates.lastSecurityUpdate is null or yyyy-MM-dd' {
        $j = (Invoke-Check 'updates').Raw | ConvertFrom-Json
        if ($null -ne $j.data.lastSecurityUpdate) { $j.data.lastSecurityUpdate | Should -Match '^\d{4}-\d{2}-\d{2}$' }
    }

    It 'updates.pending is null when search is off' {
        $j = (Invoke-Check 'updates').Raw | ConvertFrom-Json
        $j.data.pending | Should -BeNullOrEmpty
        (Invoke-Check 'updates').Raw | Should -Match '"pending":null'
    }

    It 'protection keeps every Security Center product when one has an odd productState' {
        $pre = 'function Get-WscAvHealth { ''good'' }; function Get-CimInstance { [pscustomobject]@{ displayName = ''Windows Defender''; productState = 393472 }; [pscustomobject]@{ displayName = ''Odd AV''; productState = ''x'' }; [pscustomobject]@{ displayName = ''ESET Security''; productState = 266240 } }'
        $j = (Invoke-Check 'protection' $pre).Raw | ConvertFrom-Json
        @($j.data.avProducts).Count | Should -Be 3
        $eset = @($j.data.avProducts) | Where-Object { $_.name -eq 'ESET Security' }
        $eset.enabled | Should -BeTrue
        $eset.upToDate | Should -BeTrue
        (@($j.data.avProducts) | Where-Object { $_.name -eq 'Windows Defender' }).enabled | Should -BeFalse
        $j.data.wscAvHealth | Should -Be 'good'
        $j.data.scError | Should -BeNullOrEmpty
    }

    It 'protection records why the Security Center query failed' {
        $j = (Invoke-Check 'protection' 'function Get-CimInstance { throw ''no security center'' }').Raw | ConvertFrom-Json
        $j.data.scError | Should -Match 'no security center'
    }

    It 'protection lists running antivirus services only with a vendor' {
        $j = (Invoke-Check 'protection').Raw | ConvertFrom-Json
        $j.data.PSObject.Properties.Name | Should -Contain 'avServices'
        foreach ($s in @($j.data.avServices)) { $s.vendor | Should -Not -BeNullOrEmpty; $s.service | Should -Not -BeNullOrEmpty }
    }

    It 'protection reads Security Center health through wscapi without failing' {
        $j = (Invoke-Check 'protection').Raw | ConvertFrom-Json
        $j.data.PSObject.Properties.Name | Should -Contain 'wscAvHealth'
        if ($null -ne $j.data.wscAvHealth) { $j.data.wscAvHealth | Should -BeIn 'good', 'notMonitored', 'poor', 'snooze' }
    }

    It 'protection survives Get-MpComputerStatus throwing' {
        $r = Invoke-Check 'protection' 'function Get-MpComputerStatus { throw ''x'' }'
        $r.Lines.Count | Should -Be 1
        $j = $r.Raw | ConvertFrom-Json
        $j.data.defender | Should -BeNullOrEmpty
        $r.Raw | Should -Match '"defender":null'
    }

    It 'network listeners carry integer ports' {
        $j = (Invoke-Check 'network').Raw | ConvertFrom-Json
        foreach ($l in @($j.data.listeners)) { $l.port | Should -BeOfType [long] -Because 'ports are numbers' }
    }

    It 'firewall lists the three profiles' {
        $j = (Invoke-Check 'firewall').Raw | ConvertFrom-Json
        @($j.data.profiles).Count | Should -Be 3
    }

    It 'firewall rules carry their remote address scope' {
        $j = (Invoke-Check 'firewall').Raw | ConvertFrom-Json
        foreach ($r in @($j.data.inboundAllowRules)) {
            $r.PSObject.Properties.Name | Should -Contain 'remote' -Because $r.name
            "$($r.remote)" | Should -Not -BeNullOrEmpty -Because $r.name
        }
    }

    It 'accounts marks at least one administrator' {
        $j = (Invoke-Check 'accounts').Raw | ConvertFrom-Json
        @($j.data.users | Where-Object { $_.isAdmin }).Count | Should -BeGreaterThan 0
    }

    It 'every check script is ASCII only' {
        foreach ($f in Get-ChildItem $script:ChecksDir -Filter *.ps1) {
            [IO.File]::ReadAllBytes($f.FullName) | Where-Object { $_ -gt 127 } | Should -BeNullOrEmpty -Because $f.Name
        }
    }
}

Describe 'Repack and old-version detection' {
    BeforeAll { . (Join-Path $script:ChecksDir '_common.ps1') }

    It 'flags "<N>" [<P>] as a repack' -ForEach @(
        @{ N = 'AIDA64 Business v7.50'; P = 'RePack by Andreyonohov' }
        @{ N = 'Hetman Partition Recovery'; P = 'Hetman Software (RePack by Dodakaedr)' }
        @{ N = 'Total Commander 11.03'; P = 'BELOFF' }
        @{ N = 'Adobe Acrobat Pro'; P = 'SanLex' }
        @{ N = 'WinRAR 7.01'; P = 'Lrepacks' }
        @{ N = 'Revo Uninstaller Pro'; P = 'by ZVSRus' }
        @{ N = 'Embarcadero RAD Studio 10.4'; P = 'Lsuper' }
        @{ N = 'KMSAuto Net'; P = '' }
        @{ N = 'Office Activator'; P = '' }
        @{ N = 'Some Tool Cracked'; P = '' }
    ) { Test-RepackEntry $N $P | Should -BeTrue }

    It 'does not flag "<N>" [<P>]' -ForEach @(
        @{ N = 'Crackle'; P = 'Crackle Inc' }
        @{ N = 'Google Chrome'; P = 'Google LLC' }
        @{ N = 'Reactivator'; P = 'Example Ltd' }
        @{ N = 'Repackager Tool'; P = 'Example Ltd' }
    ) { Test-RepackEntry $N $P | Should -BeFalse }

    It 'flags old version "<_>"' -ForEach @(
        'Adobe Photoshop CS5', 'Adobe Illustrator CS6', 'Adobe Creative Suite 6 Master Collection', 'Adobe Acrobat XI Pro',
        'Adobe Acrobat X Standard', 'CorelDRAW Graphics Suite X7', 'Sony Vegas Pro 13.0'
    ) { Test-PirateProneEntry $_ | Should -BeTrue }

    It 'does not flag current version "<_>"' -ForEach @(
        'Adobe Photoshop 2024', 'Adobe Acrobat (64-bit)', 'Adobe Acrobat DC', 'CorelDRAW Graphics Suite 2023',
        'VEGAS Pro 21.0', 'Adobe Genuine Service'
    ) { Test-PirateProneEntry $_ | Should -BeFalse }
}
