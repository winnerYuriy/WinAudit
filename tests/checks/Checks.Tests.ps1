# Pester 5 tests for checks/*.ps1. Each check runs in a separate Windows PowerShell 5.1 process
# (the same engine AuditApp.exe hosts) and must print one JSON line that follows the facts contract.
BeforeDiscovery {
    $script:Ids = 'license', 'protection', 'updates', 'firewall', 'network', 'accounts', 'system', 'autostart', 'software', 'browsers', 'policies'
}

BeforeAll {
    $script:ChecksDir = Join-Path $PSScriptRoot '..\..\checks' | Resolve-Path
    $script:Contract = @{
        license    = 'partOfDomain', 'products', 'kmsRegistry', 'ifeoHooks', 'activatorFiles', 'activatorTasks', 'activatorServices', 'defenderExclusions', 'hostsBlocked', 'repacks'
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
    It 'updates.lastSecurityUpdate is null or yyyy-MM-dd' {
        $j = (Invoke-Check 'updates').Raw | ConvertFrom-Json
        if ($null -ne $j.data.lastSecurityUpdate) { $j.data.lastSecurityUpdate | Should -Match '^\d{4}-\d{2}-\d{2}$' }
    }

    It 'updates.pending is null when search is off' {
        $j = (Invoke-Check 'updates').Raw | ConvertFrom-Json
        $j.data.pending | Should -BeNullOrEmpty
        (Invoke-Check 'updates').Raw | Should -Match '"pending":null'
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
