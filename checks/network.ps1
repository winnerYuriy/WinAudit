# Section: network - RDP, SMB, legacy name resolution, shares, listening ports, connections, DNS, proxy, hosts, remote tools.
$procs = Get-ProcessTable
$ts = 'HKLM:\SYSTEM\CurrentControlSet\Control\Terminal Server'
$rdp = [ordered]@{
    enabled = [bool]((ConvertTo-IntOrNull (Get-RegValue $ts 'fDenyTSConnections')) -eq 0)
    nla     = [bool]((ConvertTo-IntOrNull (Get-RegValue "$ts\WinStations\RDP-Tcp" 'UserAuthentication')) -eq 1)
    port    = (ConvertTo-IntOrNull (Get-RegValue "$ts\WinStations\RDP-Tcp" 'PortNumber'))
}

$smbConf = $null
try { $smbConf = Get-SmbServerConfiguration -ErrorAction Stop } catch {}
$smb1Feature = ''
try { $smb1Feature = "$((Get-WindowsOptionalFeature -Online -FeatureName SMB1Protocol -ErrorAction Stop).State)" } catch {}

function Get-SvcState([string]$name) {
    try { $s = Get-Service $name -ErrorAction Stop; return "$($s.Status) / $($s.StartType)" } catch { return '' }
}

$netbios = @()
try {
    $netbios = @(Get-CimInstance Win32_NetworkAdapterConfiguration -Filter 'IPEnabled=true' -ErrorAction Stop | ForEach-Object {
        [ordered]@{ adapter = "$($_.Description)"; option = (ConvertTo-IntOrNull $_.TcpipNetbiosOptions) }
    })
} catch {}

$shares = @()
try {
    $everyone = (New-Object Security.Principal.SecurityIdentifier 'S-1-1-0').Translate([Security.Principal.NTAccount]).Value
    $shares = @(Get-SmbShare -ErrorAction Stop | ForEach-Object {
        $name = $_.Name
        $acc = @(Get-SmbShareAccess -Name $name -ErrorAction SilentlyContinue | Where-Object { "$($_.AccessControlType)" -eq 'Allow' -and ($_.AccountName -eq $everyone -or $_.AccountName -eq 'Everyone') })
        [ordered]@{ name = "$name"; path = "$($_.Path)"; everyone = [bool]($acc.Count -gt 0) }
    })
} catch {}

$listeners = @()
try {
    $listeners = @(Get-NetTCPConnection -State Listen -ErrorAction Stop | Sort-Object LocalPort, LocalAddress | ForEach-Object {
        $p = $procs[[int]$_.OwningProcess]
        [ordered]@{ proto = 'TCP'; address = "$($_.LocalAddress)"; port = [int]$_.LocalPort; process = "$($p.ProcessName)"; path = "$($p.Path)" }
    })
} catch {}
try {
    $listeners += @(Get-NetUDPEndpoint -ErrorAction Stop | Where-Object { $_.LocalAddress -notin '127.0.0.1', '::1' } | Sort-Object LocalPort | ForEach-Object {
        $p = $procs[[int]$_.OwningProcess]
        [ordered]@{ proto = 'UDP'; address = "$($_.LocalAddress)"; port = [int]$_.LocalPort; process = "$($p.ProcessName)"; path = "$($p.Path)" }
    })
} catch {}

$connections = @()
try {
    $connections = @(Get-NetTCPConnection -State Established -ErrorAction Stop | Where-Object { $_.RemoteAddress -notmatch '^(127\.|::1$|0\.0\.0\.0)' } | ForEach-Object {
        [ordered]@{ process = "$($procs[[int]$_.OwningProcess].ProcessName)"; remote = "$($_.RemoteAddress)"; port = [int]$_.RemotePort }
    } | Sort-Object { $_.process }, { $_.remote })
} catch {}

$dns = @()
try {
    $dns = @(Get-DnsClientServerAddress -AddressFamily IPv4 -ErrorAction Stop | Where-Object { $_.ServerAddresses } | ForEach-Object {
        [ordered]@{ iface = "$($_.InterfaceAlias)"; servers = ($_.ServerAddresses -join ', ') }
    })
} catch {}

$ie = 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Internet Settings'
$proxy = [ordered]@{
    enabled = [bool]((ConvertTo-IntOrNull (Get-RegValue $ie 'ProxyEnable')) -eq 1)
    server  = "$(Get-RegValue $ie 'ProxyServer')"
    pac     = "$(Get-RegValue $ie 'AutoConfigURL')"
}

$hostsCustom = @()
try {
    $hostsCustom = @(Get-Content -LiteralPath "$env:SystemRoot\System32\drivers\etc\hosts" -ErrorAction Stop |
        Where-Object { $_ -match '^\s*[^#\s]' -and $_ -notmatch '^\s*(127\.0\.0\.1|::1)\s+localhost\s*$' } | ForEach-Object { $_.Trim() })
} catch {}

$remoteTools = @()
try {
    $known = [ordered]@{ 'AnyDesk' = 'AnyDesk'; 'TeamViewer' = 'TeamViewer'; 'RustDesk' = 'RustDesk'; 'Ammyy' = 'Ammyy'; 'LiteManager' = 'LiteManager|ROMServer'
                         'Radmin' = 'Radmin|RServer3'; 'Splashtop' = 'Splashtop|SRService'; 'ScreenConnect' = 'ScreenConnect|ConnectWise' }
    $services = @(Get-CimInstance Win32_Service -ErrorAction Stop)
    $running = @($procs.Values | ForEach-Object { $_.ProcessName })
    foreach ($k in $known.Keys) {
        $rx = $known[$k]
        $svc = @($services | Where-Object { "$($_.Name) $($_.DisplayName) $($_.PathName)" -match $rx })
        $proc = @($running | Where-Object { $_ -match $rx })
        if ($svc.Count -gt 0 -or $proc.Count -gt 0) {
            $remoteTools += [ordered]@{ name = $k; service = [bool]($svc.Count -gt 0); autoStart = [bool](@($svc | Where-Object { $_.StartMode -eq 'Auto' }).Count -gt 0) }
        }
    }
} catch {}

New-Section 'network' ([ordered]@{
    rdp                = $rdp
    smb1               = [ordered]@{ server = [bool]($smbConf -and $smbConf.EnableSMB1Protocol); feature = $smb1Feature }
    smbSigningRequired = [bool]($smbConf -and $smbConf.RequireSecuritySignature)
    llmnrDisabled      = [bool]((ConvertTo-IntOrNull (Get-RegValue 'HKLM:\SOFTWARE\Policies\Microsoft\Windows NT\DNSClient' 'EnableMulticast')) -eq 0)
    netbios            = $netbios
    winrm              = (Get-SvcState 'WinRM')
    remoteRegistry     = (Get-SvcState 'RemoteRegistry')
    shares             = $shares
    listeners          = $listeners
    connections        = $connections
    dns                = $dns
    proxy              = $proxy
    hostsCustom        = $hostsCustom
    remoteTools        = @($remoteTools)
})
