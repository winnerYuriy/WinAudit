# Section: browsers - extensions of Chromium-based browsers and Firefox.
Add-Type -AssemblyName System.Web.Extensions -ErrorAction SilentlyContinue
$script:Ser = $null
try { $script:Ser = New-Object System.Web.Script.Serialization.JavaScriptSerializer; $script:Ser.MaxJsonLength = 104857600 } catch {}

# JavaScriptSerializer keeps keys that differ only in case, which breaks ConvertFrom-Json in PS 5.1.
function Read-JsonFile([string]$path) {
    try {
        $text = [IO.File]::ReadAllText($path, [Text.Encoding]::UTF8)
        if ($script:Ser) { return $script:Ser.DeserializeObject($text) }
        return ($text | ConvertFrom-Json)
    } catch { return $null }
}

function Get-Prop($obj, [string]$name) {
    if ($null -eq $obj) { return $null }
    if ($obj -is [Collections.IDictionary]) {
        if ($obj.Contains($name)) { return $obj[$name] }
        foreach ($k in $obj.Keys) { if ("$k" -ieq $name) { return $obj[$k] } }
        return $null
    }
    $p = $obj.PSObject.Properties | Where-Object { $_.Name -ieq $name } | Select-Object -First 1
    if ($p) { return $p.Value }
    return $null
}

function Resolve-Message([string]$dir, $manifest, [string]$value) {
    if ($value -notlike '__MSG_*') { return $value }
    $key = $value -replace '^__MSG_(.+)__$', '$1'
    foreach ($loc in @('uk', 'en', 'en_US', 'en_GB', (Get-Prop $manifest 'default_locale'))) {
        if (-not $loc) { continue }
        $f = Join-Path $dir "_locales\$loc\messages.json"
        if (-not (Test-Path -LiteralPath $f)) { continue }
        $m = Read-JsonFile $f
        $entry = Get-Prop $m $key
        $msg = Get-Prop $entry 'message'
        if ($msg) { return "$msg" }
    }
    return $null
}

$prefCache = @{}
function Get-NameFromPreferences([string]$profileDir, [string]$id) {
    foreach ($file in 'Secure Preferences', 'Preferences') {
        $path = Join-Path $profileDir $file
        if (-not $prefCache.ContainsKey($path)) { $prefCache[$path] = if (Test-Path -LiteralPath $path) { Read-JsonFile $path } else { $null } }
        $n = Get-Prop (Get-Prop (Get-Prop (Get-Prop (Get-Prop $prefCache[$path] 'extensions') 'settings') $id) 'manifest') 'name'
        if ($n -and "$n" -notlike '__MSG_*') { return "$n" }
    }
    return $null
}

$chromium = @()
$browsers = [ordered]@{
    'Chrome'  = "$env:LOCALAPPDATA\Google\Chrome\User Data"
    'Edge'    = "$env:LOCALAPPDATA\Microsoft\Edge\User Data"
    'Brave'   = "$env:LOCALAPPDATA\BraveSoftware\Brave-Browser\User Data"
    'Vivaldi' = "$env:LOCALAPPDATA\Vivaldi\User Data"
    'Yandex'  = "$env:LOCALAPPDATA\Yandex\YandexBrowser\User Data"
    'Opera'   = "$env:APPDATA\Opera Software"
}
foreach ($b in $browsers.Keys) {
    $root = $browsers[$b]
    if (-not (Test-Path -LiteralPath $root)) { continue }
    foreach ($prof in @(Get-ChildItem -LiteralPath $root -Directory -ErrorAction SilentlyContinue)) {
        $extRoot = Join-Path $prof.FullName 'Extensions'
        if (-not (Test-Path -LiteralPath $extRoot)) { continue }
        foreach ($ext in @(Get-ChildItem -LiteralPath $extRoot -Directory -ErrorAction SilentlyContinue)) {
            try {
                $ver = Get-ChildItem -LiteralPath $ext.FullName -Directory | Sort-Object LastWriteTime -Descending | Select-Object -First 1
                if (-not $ver) { continue }
                $j = Read-JsonFile (Join-Path $ver.FullName 'manifest.json')
                $name = Resolve-Message $ver.FullName $j "$(Get-Prop $j 'name')"
                if (-not $name) { $name = Get-NameFromPreferences $prof.FullName $ext.Name }
                if (-not $name) { $name = $ext.Name }
                $perm = @(@(Get-Prop $j 'permissions') + @(Get-Prop $j 'host_permissions') | Where-Object { $_ -is [string] } | ForEach-Object { "$_" })
                $mv = ConvertTo-IntOrNull (Get-Prop $j 'manifest_version')
                $chromium += [ordered]@{ browser = $b; profile = $prof.Name; id = $ext.Name; name = "$name"; version = "$(Get-Prop $j 'version')"; mv = $mv; permissions = $perm }
            } catch {}
        }
    }
}

$firefox = @()
try {
    foreach ($prof in @(Get-ChildItem "$env:APPDATA\Mozilla\Firefox\Profiles" -Directory -ErrorAction Stop)) {
        $f = Join-Path $prof.FullName 'extensions.json'
        if (-not (Test-Path -LiteralPath $f)) { continue }
        $j = Read-JsonFile $f
        foreach ($a in @(Get-Prop $j 'addons')) {
            if ("$(Get-Prop $a 'type')" -ne 'extension' -or "$(Get-Prop $a 'location')" -match '^app-') { continue }
            $firefox += [ordered]@{ profile = $prof.Name; id = "$(Get-Prop $a 'id')"; name = "$(Get-Prop (Get-Prop $a 'defaultLocale') 'name')"; version = "$(Get-Prop $a 'version')"; active = [bool](Get-Prop $a 'active') }
        }
    }
} catch {}

New-Section 'browsers' ([ordered]@{ chromium = @($chromium); firefox = @($firefox) })
