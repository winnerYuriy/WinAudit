# Section: accounts - local users, administrators (by SID), password policy, UAC, auto logon.
$adminSids = @{}
$adminNames = @{}
try {
    foreach ($m in @(Get-LocalGroupMember -SID 'S-1-5-32-544' -ErrorAction Stop)) { $adminSids["$($m.SID)"] = $true }
} catch {
    # Get-LocalGroupMember fails when the group contains orphaned SIDs; fall back to ADSI.
    try {
        $gname = (New-Object Security.Principal.SecurityIdentifier 'S-1-5-32-544').Translate([Security.Principal.NTAccount]).Value.Split('\')[-1]
        $g = [ADSI]"WinNT://./$gname,group"
        foreach ($m in @($g.Invoke('Members'))) { $adminNames[[string]$m.GetType().InvokeMember('Name', 'GetProperty', $null, $m, $null)] = $true }
    } catch {}
}

$users = @()
try {
    $users = @(Get-LocalUser -ErrorAction Stop | ForEach-Object {
        [ordered]@{
            name             = "$($_.Name)"
            enabled          = [bool]$_.Enabled
            passwordRequired = [bool]$_.PasswordRequired
            isAdmin          = [bool]($adminSids.ContainsKey("$($_.SID)") -or $adminNames.ContainsKey("$($_.Name)"))
            lastLogon        = (ConvertTo-IsoDate $_.LastLogon -WithTime)
        }
    })
} catch {}

$minLen = $null
try { $minLen = [int]([ADSI]"WinNT://$env:COMPUTERNAME").MinPasswordLength.Value } catch {}

$k  = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System'
$wl = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon'
$pw = Get-RegValue $wl 'DefaultPassword'

New-Section 'accounts' ([ordered]@{
    users              = $users
    minPasswordLength  = $minLen
    uac                = [ordered]@{
        enableLua     = (ConvertTo-IntOrNull (Get-RegValue $k 'EnableLUA'))
        consentAdmin  = (ConvertTo-IntOrNull (Get-RegValue $k 'ConsentPromptBehaviorAdmin'))
        secureDesktop = (ConvertTo-IntOrNull (Get-RegValue $k 'PromptOnSecureDesktop'))
    }
    autoAdminLogon     = [bool]("$(Get-RegValue $wl 'AutoAdminLogon')" -eq '1')
    plaintextPassword  = [bool](-not [string]::IsNullOrEmpty("$pw"))
})
