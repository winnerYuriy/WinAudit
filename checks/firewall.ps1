# Section: firewall - profiles, third-party firewalls, enabled inbound allow rules outside Windows groups.
$profiles = @()
try {
    $profiles = @(Get-NetFirewallProfile -ErrorAction Stop | ForEach-Object {
        [ordered]@{ name = "$($_.Name)"; enabled = [bool]("$($_.Enabled)" -eq 'True'); defaultInbound = "$($_.DefaultInboundAction)" }
    })
} catch {}

$third = @()
try {
    $third = @(Get-CimInstance -Namespace root/SecurityCenter2 -ClassName FirewallProduct -ErrorAction Stop | ForEach-Object {
        $hex = '{0:X6}' -f [int]$_.productState
        [ordered]@{ name = "$($_.displayName)"; enabled = [bool]($hex.Substring(2, 2) -in '10', '11') }
    })
} catch {}

$rules = @()
try {
    # Bulk-load filters once: per-rule filter queries take minutes on PCs with many rules.
    $apps = @{}; foreach ($a in @(Get-NetFirewallApplicationFilter -All -ErrorAction Stop)) { $apps[$a.InstanceID] = $a.Program }
    $ports = @{}; foreach ($p in @(Get-NetFirewallPortFilter -All -ErrorAction Stop)) { $ports[$p.InstanceID] = $p }
    $addrs = @{}; foreach ($a in @(Get-NetFirewallAddressFilter -All -ErrorAction Stop)) { $addrs[$a.InstanceID] = (@($a.RemoteAddress) -join ',') }
    $rules = @(Get-NetFirewallRule -Direction Inbound -Action Allow -Enabled True -ErrorAction Stop | Where-Object { -not $_.DisplayGroup } | ForEach-Object {
        $pf = $ports[$_.Name]
        [ordered]@{
            name     = "$($_.DisplayName)"
            profile  = "$($_.Profile)"
            protocol = "$($pf.Protocol)"
            port     = (@($pf.LocalPort) -join ',')
            program  = "$($apps[$_.Name])"
            remote   = "$($addrs[$_.Name])"
        }
    } | Sort-Object { $_.name })
} catch {}

New-Section 'firewall' ([ordered]@{ profiles = $profiles; thirdPartyFirewalls = $third; inboundAllowRules = $rules })
