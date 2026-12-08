# Section: policies - values set under HKLM/HKCU\SOFTWARE\Policies (recursively) and the classic
# HKLM/HKCU\...\CurrentVersion\Policies\System and \Explorer keys (first 500). Empty default values are skipped.
$entries = @()
try {
    $cvp = 'SOFTWARE\Microsoft\Windows\CurrentVersion\Policies'
    $keys = foreach ($hive in 'HKLM:', 'HKCU:') {
        @(Get-ChildItem "$hive\SOFTWARE\Policies" -Recurse -ErrorAction SilentlyContinue)
    }
    $keys = @($keys) + @(foreach ($hive in 'HKLM:', 'HKCU:') {
        foreach ($sub in 'System', 'Explorer') { Get-Item "$hive\$cvp\$sub" -ErrorAction SilentlyContinue }
    })
    $entries = @(@(foreach ($k in $keys) {
        if ($null -eq $k) { continue }
        foreach ($n in $k.GetValueNames()) {
            $v = ((@($k.GetValue($n)) | ForEach-Object { "$_" }) -join ',')
            if ("$n" -eq '' -and $v -eq '') { continue }
            [ordered]@{ key = "$($k.Name)"; name = "$n"; value = $v }
        }
    }) | Select-Object -First 500)
} catch {}

New-Section 'policies' ([ordered]@{ entries = @($entries) })
