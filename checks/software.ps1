# Section: software - installed programs and non-Microsoft Store (MSIX) apps.
$programs = @()
try {
    $keys = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*',
            'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*',
            'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*'
    $programs = @(Get-ItemProperty $keys | Where-Object { $_.DisplayName -and -not $_.SystemComponent -and -not $_.ParentKeyName } |
        Sort-Object DisplayName -Unique | ForEach-Object {
            [ordered]@{ name = "$($_.DisplayName)"; version = "$($_.DisplayVersion)"; publisher = "$($_.Publisher)"; installDate = (ConvertTo-IsoDate $_.InstallDate) }
        })
} catch {}

$msix = @()
try {
    $msix = @(Get-AppxPackage -ErrorAction Stop | Where-Object { "$($_.SignatureKind)" -ne 'System' -and $_.Publisher -notmatch 'Microsoft' } | Sort-Object Name |
        ForEach-Object { [ordered]@{ name = "$($_.Name)"; version = "$($_.Version)"; signatureKind = "$($_.SignatureKind)" } })
} catch {}

New-Section 'software' ([ordered]@{ programs = $programs; msix = $msix })
