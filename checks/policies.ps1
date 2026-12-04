# Section: policies - values set under HKLM/HKCU\SOFTWARE\Policies (first 500).
$entries = @()
try {
    $entries = @(@(foreach ($root in 'HKLM:\SOFTWARE\Policies', 'HKCU:\SOFTWARE\Policies') {
        foreach ($k in @(Get-ChildItem $root -Recurse -ErrorAction SilentlyContinue)) {
            foreach ($n in $k.GetValueNames()) {
                [ordered]@{ key = "$($k.Name)"; name = "$n"; value = ((@($k.GetValue($n)) | ForEach-Object { "$_" }) -join ',') }
            }
        }
    }) | Select-Object -First 500)
} catch {}

New-Section 'policies' ([ordered]@{ entries = @($entries) })
