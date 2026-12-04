# Section: updates - OS version, installed hotfixes, pending updates (optional, slow), Windows Update policy.
$cv = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
$caption = ''
try { $caption = "$((Get-CimInstance Win32_OperatingSystem -ErrorAction Stop).Caption)" } catch {}
$buildNum = ConvertTo-IntOrNull $cv.CurrentBuild

$hotfixes = @()
try {
    $hotfixes = @(Get-CimInstance Win32_QuickFixEngineering -ErrorAction Stop | ForEach-Object {
        [ordered]@{ id = "$($_.HotFixID)"; description = "$($_.Description)"; installedOn = (ConvertTo-IsoDate $_.InstalledOn) }
    } | Sort-Object { $_.installedOn } -Descending)
} catch {}

$sec = @($hotfixes | Where-Object { $_.installedOn -and $_.description -match 'Security' } | ForEach-Object { $_.installedOn } | Sort-Object -Descending)
if ($sec.Count -eq 0) { $sec = @($hotfixes | Where-Object { $_.installedOn } | ForEach-Object { $_.installedOn } | Sort-Object -Descending) }
$lastSecurityUpdate = $null
if ($sec.Count -gt 0) { $lastSecurityUpdate = $sec[0] }

$pending = $null
if ($AuditOptions.SearchPendingUpdates) {
    try {
        $s = New-Object -ComObject Microsoft.Update.Session
        $r = $s.CreateUpdateSearcher().Search('IsInstalled=0 and IsHidden=0')
        $pending = @(foreach ($u in $r.Updates) { "$($u.Title)" })
    } catch { $pending = $null }
}

$wu = [ordered]@{ status = ''; startType = '' }
try { $svc = Get-Service wuauserv -ErrorAction Stop; $wu = [ordered]@{ status = "$($svc.Status)"; startType = "$($svc.StartType)" } } catch {}

New-Section 'updates' ([ordered]@{
    osCaption          = $caption
    displayVersion     = "$($cv.DisplayVersion)"
    build              = "$($cv.CurrentBuild).$($cv.UBR)"
    isWindows10        = [bool]($buildNum -and $buildNum -lt 22000)
    hotfixes           = @($hotfixes | Select-Object -First 30)
    lastSecurityUpdate = $lastSecurityUpdate
    pending            = $pending
    auOptions          = (ConvertTo-IntOrNull (Get-RegValue 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU' 'AUOptions'))
    wuService          = $wu
})
