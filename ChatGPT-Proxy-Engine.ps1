# ChatGPT Proxy Engine v2
# Actions: status | launch | restore | probe | notify | backup
# Designed to be called by the GUI (hidden) or from the console.
[CmdletBinding()]
param(
    [ValidateSet('status', 'launch', 'restore', 'probe', 'notify', 'backup')]
    [string]$Action = 'status',
    [string]$ProxyHost = '127.0.0.1',
    [int]$ProxyPort = 7890,
    [string]$OutFile = '',
    [switch]$DryRun,
    [switch]$NoLaunch,
    [switch]$ForceBackup
)

$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$ProxyServer = "http=${ProxyHost}:${ProxyPort};https=${ProxyHost}:${ProxyPort}"
$ProxyOverride = '<local>;localhost;127.*;[::1]'
$RegPath = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Internet Settings'
$DataDir = Join-Path $env:LOCALAPPDATA 'ChatGPTProxyLauncher'
$BackupFile = Join-Path $DataDir 'internet-settings-backup.json'
$LogFile = Join-Path $DataDir 'launcher.log'
$CodexDir = Join-Path $env:USERPROFILE '.codex'
$CodexConfig = Join-Path $CodexDir 'config.toml'

New-Item -ItemType Directory -Path $DataDir -Force | Out-Null

# ---------------------------------------------------------------- helpers
$ResultLines = New-Object 'System.Collections.Generic.List[string]'

function Write-Log([string]$Message) {
    $line = '{0}  {1}' -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'), $Message
    Write-Host $line
    try { Add-Content -LiteralPath $LogFile -Value $line -Encoding UTF8 } catch { }
}

function Add-Result([string]$Key, $Value) {
    $text = [string]$Value
    if ($null -eq $Value) { $text = '' }
    $text = $text -replace "`r", ' ' -replace "`n", ' '
    $ResultLines.Add(('{0}={1}' -f $Key, $text))
}

function Flush-Result {
    if ($OutFile) {
        try {
            [System.IO.File]::WriteAllLines($OutFile, $ResultLines.ToArray(), (New-Object System.Text.UTF8Encoding($false)))
        } catch { }
    }
}

function Test-TcpPort([string]$HostName, [int]$Port, [int]$TimeoutMs = 800) {
    $client = New-Object System.Net.Sockets.TcpClient
    try {
        $async = $client.BeginConnect($HostName, $Port, $null, $null)
        if ($async.AsyncWaitHandle.WaitOne($TimeoutMs)) {
            $client.EndConnect($async)
            return $true
        }
        return $false
    } catch {
        return $false
    } finally {
        $client.Close()
    }
}

function Get-ProxyState {
    $state = [ordered]@{ ProxyEnable = $null; ProxyServer = $null; ProxyOverride = $null }
    foreach ($name in @('ProxyEnable', 'ProxyServer', 'ProxyOverride')) {
        $prop = Get-ItemProperty -Path $RegPath -Name $name -ErrorAction SilentlyContinue
        if ($null -ne $prop) { $state[$name] = $prop.$name }
    }
    return $state
}

function Get-BackupSnapshot {
    if (-not (Test-Path -LiteralPath $BackupFile)) { return $null }
    try { return (Get-Content -LiteralPath $BackupFile -Raw | ConvertFrom-Json) } catch { return $null }
}

function Backup-ProxySettings([switch]$Force) {
    if ((Test-Path -LiteralPath $BackupFile) -and -not $Force) {
        Write-Log 'Existing proxy backup found; leaving it unchanged.'
        return 'kept'
    }
    if ($DryRun) { Write-Log '[DryRun] Would write proxy backup.'; return 'dryrun' }
    $snapshot = [ordered]@{}
    foreach ($name in @('ProxyEnable', 'ProxyServer', 'ProxyOverride')) {
        $prop = Get-ItemProperty -Path $RegPath -Name $name -ErrorAction SilentlyContinue
        if ($null -ne $prop) {
            $snapshot[$name] = [ordered]@{ Exists = $true; Value = $prop.$name }
        } else {
            $snapshot[$name] = [ordered]@{ Exists = $false; Value = $null }
        }
    }
    $snapshot | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $BackupFile -Encoding UTF8
    Write-Log "Saved original proxy settings to $BackupFile."
    return 'saved'
}

function Set-SystemProxy {
    if ($DryRun) { Write-Log "[DryRun] Would set system proxy to $ProxyServer."; return }
    New-ItemProperty -Path $RegPath -Name ProxyEnable -PropertyType DWord -Value 1 -Force | Out-Null
    New-ItemProperty -Path $RegPath -Name ProxyServer -PropertyType String -Value $ProxyServer -Force | Out-Null
    New-ItemProperty -Path $RegPath -Name ProxyOverride -PropertyType String -Value $ProxyOverride -Force | Out-Null
    Write-Log "Windows per-user proxy set to $ProxyServer."
}

function Send-WinInetNotify {
    if ($DryRun) { Write-Log '[DryRun] Would send WinINET notifications.'; return $true }
    try {
        if (-not ('ChatGPTProxyLauncher.WinInet' -as [type])) {
            Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
namespace ChatGPTProxyLauncher {
    public static class WinInet {
        [DllImport("wininet.dll", SetLastError = true)]
        public static extern bool InternetSetOption(IntPtr hInternet, int dwOption, IntPtr lpBuffer, int dwBufferLength);
    }
}
'@
        }
        [ChatGPTProxyLauncher.WinInet]::InternetSetOption([IntPtr]::Zero, 39, [IntPtr]::Zero, 0) | Out-Null
        [ChatGPTProxyLauncher.WinInet]::InternetSetOption([IntPtr]::Zero, 37, [IntPtr]::Zero, 0) | Out-Null
        Write-Log 'Sent WinINET proxy-change notifications.'
        return $true
    } catch {
        Write-Log "WARN: WinINET notify failed: $($_.Exception.Message)"
        return $false
    }
}

function Restore-SystemProxy {
    $snapshot = Get-BackupSnapshot
    if ($null -eq $snapshot) {
        throw "Backup file not found: $BackupFile"
    }
    if ($DryRun) { Write-Log '[DryRun] Would restore proxy settings from backup.'; return }
    foreach ($name in @('ProxyEnable', 'ProxyServer', 'ProxyOverride')) {
        $entry = $snapshot.$name
        if ($null -ne $entry -and $entry.Exists) {
            Set-ItemProperty -Path $RegPath -Name $name -Value $entry.Value
        } else {
            Remove-ItemProperty -Path $RegPath -Name $name -ErrorAction SilentlyContinue
        }
    }
    Write-Log 'Original per-user Windows proxy settings restored.'
}

function Set-CodexRespectSystemProxy {
    New-Item -ItemType Directory -Path $CodexDir -Force | Out-Null
    $lines = @()
    if (Test-Path -LiteralPath $CodexConfig) {
        $lines = [System.IO.File]::ReadAllLines($CodexConfig)
    }
    $keyRegex = '^\s*respect_system_proxy\s*='
    $sectionRegex = '^\s*\[features\]\s*(#.*)?$'
    $anySectionRegex = '^\s*\['

    $start = -1
    $end = $lines.Count
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -match $sectionRegex) { $start = $i; break }
    }
    if ($start -ge 0) {
        for ($i = $start + 1; $i -lt $lines.Count; $i++) {
            if ($lines[$i] -match $anySectionRegex) { $end = $i; break }
        }
    }

    $replaced = $false
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -match $keyRegex) { $lines[$i] = 'respect_system_proxy = true'; $replaced = $true; break }
    }

    if (-not $replaced) {
        $newLine = 'respect_system_proxy = true'
        if ($start -ge 0) {
            $insertAt = $end
            $list = New-Object 'System.Collections.Generic.List[string]'
            $list.AddRange([string[]]$lines)
            $list.Insert($insertAt, $newLine)
            $lines = $list.ToArray()
        } else {
            $list = New-Object 'System.Collections.Generic.List[string]'
            $list.AddRange([string[]]$lines)
            if ($list.Count -gt 0 -and $list[$list.Count - 1].Trim() -ne '') { $list.Add('') }
            $list.Add('[features]')
            $list.Add($newLine)
            $lines = $list.ToArray()
        }
    }

    if ($DryRun) { Write-Log '[DryRun] Would update Codex config.'; return $true }

    $text = ($lines -join "`r`n") + "`r`n"
    if ($text -notmatch 'respect_system_proxy\s*=\s*true') {
        $text = $text + "`r`n[features]`r`nrespect_system_proxy = true`r`n"
    }
    [System.IO.File]::WriteAllText($CodexConfig, $text, (New-Object System.Text.UTF8Encoding($true)))
    Write-Log "Codex config updated: $CodexConfig."
    return $true
}

function Get-CodexRespect {
    if (-not (Test-Path -LiteralPath $CodexConfig)) { return $null }
    try {
        $text = Get-Content -LiteralPath $CodexConfig -Raw
        if ($text -match '(?m)^\s*respect_system_proxy\s*=\s*true') { return $true }
        if ($text -match '(?m)^\s*respect_system_proxy\s*=') { return $false }
        return $false
    } catch { return $null }
}

function Get-ChatGPTApp {
    $app = $null
    try {
        $apps = @(Get-StartApps | Where-Object { $_.Name -match 'ChatGPT' })
        if ($apps.Count -gt 0) { $app = $apps | Select-Object -First 1 }
    } catch { }
    if ($null -eq $app) {
        try {
            $pkg = Get-AppxPackage | Where-Object { $_.Name -match '^OpenAI\.(Codex|ChatGPT)' } | Select-Object -First 1
            if ($null -ne $pkg) {
                $app = [pscustomobject]@{ Name = 'ChatGPT'; AppID = "$($pkg.PackageFamilyName)!App" }
            }
        } catch { }
    }
    return $app
}

function Start-ChatGPTApp($App) {
    if ($DryRun -or $NoLaunch) { Write-Log "[DryRun/NoLaunch] Would launch '$($App.Name)' ($($App.AppID))."; return }
    Write-Log "Launching '$($App.Name)' using AppID '$($App.AppID)'."
    Start-Process -FilePath "$env:WINDIR\explorer.exe" -ArgumentList @("shell:AppsFolder\$($App.AppID)")
}

function Test-ProxyConnectivity {
    $targets = @(
        @{ Name = 'google204'; Url = 'https://www.google.com/generate_204' },
        @{ Name = 'chatgpt'; Url = 'https://chatgpt.com/' }
    )
    foreach ($t in $targets) {
        $ok = $false
        $detail = ''
        $sw = [System.Diagnostics.Stopwatch]::StartNew()
        try {
            $req = [System.Net.HttpWebRequest]::Create($t.Url)
            $req.Proxy = New-Object System.Net.WebProxy("http://${ProxyHost}:${ProxyPort}")
            $req.Timeout = 8000
            $req.ReadWriteTimeout = 8000
            $req.AllowAutoRedirect = $false
            $req.UserAgent = 'Mozilla/5.0 ChatGPTProxyLauncher'
            $resp = $req.GetResponse()
            $code = [int]$resp.StatusCode
            $resp.Close()
            $ok = $true
            $detail = "HTTP $code"
        } catch [System.Net.WebException] {
            if ($null -ne $_.Exception.Response) {
                $code = [int]$_.Exception.Response.StatusCode
                $ok = $true
                $detail = "HTTP $code"
            } else {
                $detail = $_.Exception.Message
            }
        } catch {
            $detail = $_.Exception.Message
        }
        $sw.Stop()
        $detail = $detail -replace "`r", ' ' -replace "`n", ' '
        Add-Result ("PROBE_{0}" -f $t.Name.ToUpper()) ("{0}|{1}|{2}" -f $(if ($ok) { '1' } else { '0' }), $detail, $sw.ElapsedMilliseconds)
    }
}

# ---------------------------------------------------------------- status
function Invoke-Status {
    $portOk = Test-TcpPort -HostName $ProxyHost -Port $ProxyPort
    Add-Result 'PORT_HOST' $ProxyHost
    Add-Result 'PORT' $ProxyPort
    Add-Result 'PORT_OK' $(if ($portOk) { 1 } else { 0 })

    $state = Get-ProxyState
    $enable = $state.ProxyEnable
    Add-Result 'PROXY_ENABLE' $(if ($null -eq $enable) { '' } else { $enable })
    Add-Result 'PROXY_SERVER' $(if ($null -eq $state.ProxyServer) { '' } else { $state.ProxyServer })
    Add-Result 'PROXY_OVERRIDE' $(if ($null -eq $state.ProxyOverride) { '' } else { $state.ProxyOverride })
    $isTarget = ($enable -eq 1) -and ($state.ProxyServer -eq $ProxyServer)
    Add-Result 'PROXY_TARGET' $(if ($isTarget) { 1 } else { 0 })

    $snap = Get-BackupSnapshot
    Add-Result 'BACKUP' $(if ($null -ne $snap) { 1 } else { 0 })
    if ($null -ne $snap) {
        Add-Result 'BACKUP_ENABLE' $(if ($null -ne $snap.ProxyEnable) { $snap.ProxyEnable.Value } else { '' })
        Add-Result 'BACKUP_SERVER' $(if ($null -ne $snap.ProxyServer) { $snap.ProxyServer.Value } else { '' })
    }

    $app = Get-ChatGPTApp
    Add-Result 'APP_FOUND' $(if ($null -ne $app) { 1 } else { 0 })
    if ($null -ne $app) {
        Add-Result 'APP_NAME' $app.Name
        Add-Result 'APP_ID' $app.AppID
    }

    # 排除启动器自身：exe 版进程名 "ChatGPT Proxy Launcher" 也含 "ChatGPT"，
    # 否则会把它误判成 ChatGPT 正在运行。
    $running = @(Get-Process -ErrorAction SilentlyContinue | Where-Object {
        $_.ProcessName -match 'ChatGPT|Codex' -and $_.ProcessName -notmatch 'Proxy\s*Launcher'
    })
    Add-Result 'APP_RUNNING' $(if ($running.Count -gt 0) { 1 } else { 0 })

    $codexExists = Test-Path -LiteralPath $CodexConfig
    Add-Result 'CODEX_CFG' $(if ($codexExists) { 1 } else { 0 })
    $respect = Get-CodexRespect
    Add-Result 'CODEX_RESPECT' $(if ($null -eq $respect) { '' } elseif ($respect) { 1 } else { 0 })

    Add-Result 'LOG_FILE' $LogFile
    Add-Result 'BACKUP_FILE' $BackupFile
    Add-Result 'DATA_DIR' $DataDir
}

# ---------------------------------------------------------------- actions
try {
    Write-Log "Engine action: $Action (port ${ProxyHost}:${ProxyPort})"

    switch ($Action) {
        'status' {
            Invoke-Status
            Add-Result 'RESULT' 'OK'
        }

        'notify' {
            $ok = Send-WinInetNotify
            Add-Result 'RESULT' $(if ($ok) { 'OK' } else { 'WARN' })
        }

        'backup' {
            $r = Backup-ProxySettings -Force:$ForceBackup
            Add-Result 'BACKUP_ACTION' $r
            Invoke-Status
            Add-Result 'RESULT' 'OK'
        }

        'launch' {
            if (-not (Test-TcpPort -HostName $ProxyHost -Port $ProxyPort)) {
                throw "Cannot connect to Clash at ${ProxyHost}:${ProxyPort}. Start Clash Verge Rev and confirm its Mixed/HTTP port."
            }
            Write-Log "Clash listener is reachable at ${ProxyHost}:${ProxyPort}."
            $backupResult = Backup-ProxySettings
            Add-Result 'BACKUP_ACTION' $backupResult
            Set-SystemProxy
            $notified = Send-WinInetNotify
            Add-Result 'NOTIFY' $(if ($notified) { 1 } else { 0 })
            Set-CodexRespectSystemProxy | Out-Null
            $app = Get-ChatGPTApp
            if ($null -eq $app) {
                throw 'No Start Menu app named ChatGPT was found. Confirm the app is installed for this Windows user.'
            }
            Add-Result 'APP_NAME' $app.Name
            Add-Result 'APP_ID' $app.AppID
            Start-ChatGPTApp $app
            Add-Result 'LAUNCHED' $(if ($DryRun -or $NoLaunch) { 0 } else { 1 })
            Invoke-Status
            Add-Result 'RESULT' 'OK'
        }

        'restore' {
            Restore-SystemProxy
            $notified = Send-WinInetNotify
            Add-Result 'NOTIFY' $(if ($notified) { 1 } else { 0 })
            Invoke-Status
            Add-Result 'RESULT' 'OK'
        }

        'probe' {
            Add-Result 'PORT_OK' $(if (Test-TcpPort -HostName $ProxyHost -Port $ProxyPort) { 1 } else { 0 })
            Test-ProxyConnectivity
            Add-Result 'RESULT' 'OK'
        }
    }
}
catch {
    Write-Log "ERROR: $($_.Exception.Message)"
    Add-Result 'RESULT' 'ERR'
    Add-Result 'ERRMSG' $_.Exception.Message
}
finally {
    Flush-Result
}
