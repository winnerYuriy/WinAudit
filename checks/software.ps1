# Section: software - installed programs (machine-wide, current user and other loaded user profiles) and non-Microsoft Store (MSIX) apps.
$programs = @()
try {
    $sources = [ordered]@{
        'HKLM' = @('HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*')
        'HKCU' = @('HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*')
    }
    # Programs installed "for me" (Zoom, Telegram, often Chrome) live in each user's profile; read the profiles that are loaded.
    $me = ''
    try { $me = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value } catch {}
    foreach ($k in @(Get-ChildItem 'Registry::HKEY_USERS' -ErrorAction SilentlyContinue)) {
        $sid = "$($k.PSChildName)"
        if ($sid -match '^S-1-5-21-[\d-]+$' -and $sid -ne $me) {
            $sources["HKU:$sid"] = @("Registry::HKEY_USERS\$sid\Software\Microsoft\Windows\CurrentVersion\Uninstall\*")
        }
    }
    $seen = @{}
    $programs = @(foreach ($scope in $sources.Keys) {
        Get-ItemProperty $sources[$scope] -ErrorAction SilentlyContinue | Where-Object { $_.DisplayName -and -not $_.SystemComponent -and -not $_.ParentKeyName } | ForEach-Object {
            $key = "$($_.DisplayName)|$($_.DisplayVersion)|$scope"
            if (-not $seen.ContainsKey($key)) {
                $seen[$key] = $true
                [ordered]@{ name = "$($_.DisplayName)"; version = "$($_.DisplayVersion)"; publisher = "$($_.Publisher)"; installDate = (ConvertTo-IsoDate $_.InstallDate); scope = $scope }
            }
        }
    }) | Sort-Object { $_.name }, { $_.scope }
} catch {}

$msix = @()
try {
    $msix = @(Get-AppxPackage -ErrorAction Stop | Where-Object { "$($_.SignatureKind)" -ne 'System' -and $_.Publisher -notmatch 'Microsoft' } | Sort-Object Name |
        ForEach-Object { [ordered]@{ name = "$($_.Name)"; version = "$($_.Version)"; signatureKind = "$($_.SignatureKind)" } })
} catch {}

New-Section 'software' ([ordered]@{ programs = @($programs); msix = $msix })
