# Section: autostart - startup entries, suspicious scheduled tasks, non-Microsoft services and processes.
$startup = @()
try {
    $startup = @(Get-CimInstance Win32_StartupCommand -ErrorAction Stop | ForEach-Object {
        [ordered]@{ name = "$($_.Name)"; location = "$($_.Location)"; signer = (Get-Signer (Get-ExePath $_.Command)); command = "$($_.Command)" }
    } | Sort-Object { $_.location }, { $_.name })
} catch {}

$suspicious = @()
try {
    $interpRx   = '(^|\\)(powershell|pwsh|cmd|wscript|cscript|mshta|rundll32|regsvr32|bitsadmin|certutil|curl|msiexec)(\.exe)?$'
    $badArgRx   = '-enc\b|-encodedcommand|-w(indowstyle)?\s+hidden|bypass|\biex\b|invoke-expression|downloadstring|downloadfile|invoke-webrequest|frombase64|https?://|\.vbs\b|\.js\b|\.hta\b|\\appdata\\|\\temp\\|\\users\\public\\|\\programdata\\'
    $userPathRx = '\\AppData\\|\\Temp\\|\\Users\\Public\\|\\Downloads\\'
    $suspicious = @(foreach ($t in @(Get-ScheduledTask -ErrorAction Stop | Where-Object { $_.State -ne 'Disabled' })) {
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
            if ($flags.Count -gt 0) {
                [ordered]@{
                    task   = $t.TaskPath + $t.TaskName
                    runAs  = ("$($t.Principal.UserId)$($t.Principal.GroupId) $($t.Principal.RunLevel)").Trim()
                    signer = $sig
                    flags  = @($flags)
                    action = "$($a.Execute) $argStr".Trim()
                }
            }
        }
    })
} catch {}

$allServices = @()
try { $allServices = @(Get-CimInstance Win32_Service -ErrorAction Stop) } catch {}

$services = @(foreach ($s in $allServices) {
    if ($s.StartMode -ne 'Auto' -and $s.State -ne 'Running') { continue }
    $sig = Get-Signer (Get-ExePath $s.PathName)
    if ($sig -notmatch 'Microsoft') {
        [ordered]@{ name = "$($s.Name)"; display = "$($s.DisplayName)"; state = "$($s.State)"; start = "$($s.StartMode)"; account = "$($s.StartName)"; signer = $sig; path = "$($s.PathName)" }
    }
})

$unquoted = @(foreach ($s in $allServices) {
    $p = "$($s.PathName)"
    if ($p -and $p -notmatch '^\s*"') {
        $m = [regex]::Match($p, '^(.+?\.exe)', 'IgnoreCase')
        if ($m.Success -and $m.Groups[1].Value -match ' ') { [ordered]@{ name = "$($s.Name)"; path = $p } }
    }
})

$processes = @()
try {
    $processes = @(Get-Process | Where-Object { $_.Path -and $_.Id -ne $PID } | Group-Object Path | ForEach-Object {
        $sig = Get-Signer $_.Name
        if ($sig -notmatch 'Microsoft') { [ordered]@{ name = "$($_.Group[0].ProcessName)"; count = [int]$_.Count; signer = $sig; path = "$($_.Name)" } }
    })
} catch {}

New-Section 'autostart' ([ordered]@{
    startup          = $startup
    suspiciousTasks  = $suspicious
    services         = @($services)
    unquotedServices = @($unquoted)
    processes        = $processes
})
