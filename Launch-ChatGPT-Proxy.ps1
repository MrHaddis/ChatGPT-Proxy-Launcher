$ErrorActionPreference = 'Stop'

$ProxyHost = '127.0.0.1'
$ProxyPort = 7890
$ProxyServer = "http=${ProxyHost}:${ProxyPort};https=${ProxyHost}:${ProxyPort}"
$RegPath = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Internet Settings'
$DataDir = Join-Path $env:LOCALAPPDATA 'ChatGPTProxyLauncher'
$BackupFile = Join-Path $DataDir 'internet-settings-backup.json'
$LogFile = Join-Path $DataDir 'launcher.log'

New-Item -ItemType Directory -Path $DataDir -Force | Out-Null

function Write-Log([string]$Message) {
    $line = '{0}  {1}' -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'), $Message
    Write-Host $line
    Add-Content -LiteralPath $LogFile -Value $line -Encoding UTF8
}

try {
    Write-Log 'Starting ChatGPT proxy launcher.'

    # Verify the configured Clash HTTP/Mixed listener.
    $tcp = Test-NetConnection -ComputerName $ProxyHost -Port $ProxyPort -WarningAction SilentlyContinue
    if (-not $tcp.TcpTestSucceeded) {
        throw "Cannot connect to Clash at ${ProxyHost}:$ProxyPort. Check Clash Verge Rev and its Mixed Port."
    }
    Write-Log "Clash listener is reachable at ${ProxyHost}:$ProxyPort."

    # Back up the current per-user WinINET proxy values only once.
    if (-not (Test-Path -LiteralPath $BackupFile)) {
        $current = Get-ItemProperty -Path $RegPath -ErrorAction SilentlyContinue
        $snapshot = [ordered]@{}
        foreach ($name in @('ProxyEnable', 'ProxyServer', 'ProxyOverride')) {
            $prop = Get-ItemProperty -Path $RegPath -Name $name -ErrorAction SilentlyContinue
            if ($null -ne $prop) {
                $snapshot[$name] = @{ Exists = $true; Value = $prop.$name }
            } else {
                $snapshot[$name] = @{ Exists = $false; Value = $null }
            }
        }
        $snapshot | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $BackupFile -Encoding UTF8
        Write-Log "Saved original proxy settings to $BackupFile."
    } else {
        Write-Log 'Existing proxy backup found; leaving it unchanged.'
    }

    # Configure the current Windows user's manual proxy.
    New-ItemProperty -Path $RegPath -Name ProxyEnable -PropertyType DWord -Value 1 -Force | Out-Null
    New-ItemProperty -Path $RegPath -Name ProxyServer -PropertyType String -Value $ProxyServer -Force | Out-Null
    New-ItemProperty -Path $RegPath -Name ProxyOverride -PropertyType String -Value '<local>;localhost;127.*;[::1]' -Force | Out-Null
    Write-Log "Windows per-user proxy set to $ProxyServer."

    # Notify WinINET clients that proxy settings changed.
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

    # Enable the documented Codex system-proxy feature without overwriting other TOML content.
    $codexDir = Join-Path $env:USERPROFILE '.codex'
    $configPath = Join-Path $codexDir 'config.toml'
    New-Item -ItemType Directory -Path $codexDir -Force | Out-Null
    if (Test-Path -LiteralPath $configPath) {
        $config = Get-Content -LiteralPath $configPath -Raw
    } else {
        $config = ''
    }

    if ($config -match '(?m)^\s*respect_system_proxy\s*=') {
        $config = [regex]::Replace($config, '(?m)^(\s*respect_system_proxy\s*=\s*).*$',
            '${1}true')
    } elseif ($config -match '(?m)^\s*\[features\]\s*$') {
        $config = [regex]::Replace($config, '(?m)^\s*\[features\]\s*$',
            "[features]`r`nrespect_system_proxy = true")
    } else {
        if ($config.Length -gt 0 -and -not $config.EndsWith("`n")) { $config += "`r`n" }
        $config += "`r`n[features]`r`nrespect_system_proxy = true`r`n"
    }
    Set-Content -LiteralPath $configPath -Value $config -Encoding UTF8
    Write-Log "Codex config updated: $configPath."

    # Discover the installed ChatGPT Start Menu app entry.
    $apps = @(Get-StartApps | Where-Object { $_.Name -match 'ChatGPT' })
    if ($apps.Count -eq 0) {
        throw 'No Start Menu app named ChatGPT was found. Confirm the MSIX app is installed for this Windows user.'
    }

    $app = $apps | Select-Object -First 1
    if ([string]::IsNullOrWhiteSpace($app.AppID)) {
        throw "Found '$($app.Name)' but its AppID is empty."
    }

    Write-Log "Launching '$($app.Name)' using AppID '$($app.AppID)'."
    Start-Process -FilePath "$env:WINDIR\explorer.exe" -ArgumentList @("shell:AppsFolder\$($app.AppID)")
    Write-Log 'Launch request sent. Note: environment variables are not relied on; Windows per-user proxy is the primary UI proxy setting.'
    Write-Log 'Done.'
    exit 0
}
catch {
    Write-Log "ERROR: $($_.Exception.Message)"
    Write-Log "Full details: $($_ | Out-String)"
    Write-Host ''
    Write-Host "Log file: $LogFile" -ForegroundColor Yellow
    exit 1
}
