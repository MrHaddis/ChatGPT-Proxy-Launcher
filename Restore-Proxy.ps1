$ErrorActionPreference = 'Stop'
$RegPath = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Internet Settings'
$BackupFile = Join-Path $env:LOCALAPPDATA 'ChatGPTProxyLauncher\internet-settings-backup.json'

try {
    if (-not (Test-Path -LiteralPath $BackupFile)) {
        throw "Backup file not found: $BackupFile"
    }

    $snapshot = Get-Content -LiteralPath $BackupFile -Raw | ConvertFrom-Json
    foreach ($name in @('ProxyEnable', 'ProxyServer', 'ProxyOverride')) {
        $entry = $snapshot.$name
        if ($null -ne $entry -and $entry.Exists) {
            Set-ItemProperty -Path $RegPath -Name $name -Value $entry.Value
        } else {
            Remove-ItemProperty -Path $RegPath -Name $name -ErrorAction SilentlyContinue
        }
    }

    Write-Host 'Original per-user Windows proxy settings restored.' -ForegroundColor Green
    Write-Host 'Completely exit and restart ChatGPT for the change to take effect.'
    exit 0
}
catch {
    Write-Host "ERROR: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
