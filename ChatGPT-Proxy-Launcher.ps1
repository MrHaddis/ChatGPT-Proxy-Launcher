# ChatGPT Proxy Launcher - GUI
# 图形界面：代理状态检测 / 一键启动 / 一键恢复 / 连通性测试
# 由 启动ChatGPT代理.vbs 或 .bat 以隐藏窗口方式调用
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
[System.Windows.Forms.Application]::EnableVisualStyles()

$EnginePath = Join-Path $PSScriptRoot 'ChatGPT-Proxy-Engine.ps1'
if (-not (Test-Path -LiteralPath $EnginePath)) {
    [System.Windows.Forms.MessageBox]::Show("缺少引擎文件：`r`n$EnginePath", 'ChatGPT Proxy Launcher', 'OK', 'Error') | Out-Null
    exit 1
}

$Script:Host_ = '127.0.0.1'
$Script:Port = 7890
$Script:Busy = $false
$Script:Timer = $null
$Script:SettingsFile = Join-Path $env:LOCALAPPDATA 'ChatGPTProxyLauncher\endpoint.json'

# ------------------------------------------------------------------ helpers
function Load-Endpoint {
    $result = @{ Host = '127.0.0.1'; Port = 7890 }
    try {
        if (Test-Path -LiteralPath $Script:SettingsFile) {
            $cfg = Get-Content -LiteralPath $Script:SettingsFile -Raw -ErrorAction Stop | ConvertFrom-Json
            if ($null -ne $cfg) {
                if ($cfg.Host) { $result.Host = [string]$cfg.Host }
                $p = 0
                if ($cfg.Port -and [int]::TryParse([string]$cfg.Port, [ref]$p) -and $p -ge 1 -and $p -le 65535) {
                    $result.Port = $p
                }
            }
        }
    } catch { }
    return $result
}

function Save-Endpoint {
    param([string]$EndpointHost, [int]$EndpointPort)
    if ([string]::IsNullOrWhiteSpace($EndpointHost) -or $EndpointPort -lt 1 -or $EndpointPort -gt 65535) { return }
    try {
        $dir = Split-Path -Parent $Script:SettingsFile
        if (-not (Test-Path -LiteralPath $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
        $obj = [pscustomobject]@{ Host = $EndpointHost; Port = $EndpointPort }
        $obj | ConvertTo-Json -Compress | Set-Content -LiteralPath $Script:SettingsFile -Encoding UTF8
    } catch { }
}

$loaded = Load-Endpoint
$Script:Host_ = [string]$loaded.Host
$Script:Port = [int]$loaded.Port

function Invoke-Engine {
    param(
        [string]$Action,
        [int]$TimeoutSec = 45,
        [switch]$ForceBackup,
        [switch]$NoLaunch
    )
    $outFile = Join-Path ([System.IO.Path]::GetTempPath()) ("cgpl-{0}-{1}.txt" -f $Action, [guid]::NewGuid().ToString('N'))
    $extra = ''
    if ($ForceBackup) { $extra += ' -ForceBackup' }
    if ($NoLaunch) { $extra += ' -NoLaunch' }

    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = 'powershell.exe'
    $psi.Arguments = "-NoLogo -NoProfile -ExecutionPolicy Bypass -File `"$EnginePath`" -Action $Action -ProxyHost $($Script:Host_) -ProxyPort $($Script:Port) -OutFile `"$outFile`"$extra"
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    $psi.WindowStyle = 'Hidden'
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true

    $map = @{}
    try {
        $proc = [System.Diagnostics.Process]::Start($psi)
        $stdout = $proc.StandardOutput.ReadToEnd()
        $stderr = $proc.StandardError.ReadToEnd()
        if (-not $proc.WaitForExit($TimeoutSec * 1000)) {
            try { $proc.Kill() } catch { }
            $map['RESULT'] = 'ERR'
            $map['ERRMSG'] = "操作超时（超过 $TimeoutSec 秒）。"
            return $map
        }
        if (Test-Path -LiteralPath $outFile) {
            foreach ($line in [System.IO.File]::ReadAllLines($outFile)) {
                if ([string]::IsNullOrWhiteSpace($line)) { continue }
                $idx = $line.IndexOf('=')
                if ($idx -lt 1) { continue }
                $map[$line.Substring(0, $idx)] = $line.Substring($idx + 1)
            }
        } else {
            $map['RESULT'] = 'ERR'
            $map['ERRMSG'] = '引擎没有返回结果。' + ($stderr -replace "`r?`n", ' ')
        }
    } catch {
        $map['RESULT'] = 'ERR'
        $map['ERRMSG'] = $_.Exception.Message
    } finally {
        if (Test-Path -LiteralPath $outFile) { Remove-Item -LiteralPath $outFile -Force -ErrorAction SilentlyContinue }
    }
    return $map
}

function Set-Dot {
    param($Label, [string]$Color, [string]$Text)
    $Label.ForeColor = [System.Drawing.ColorTranslator]::FromHtml($Color)
    $Label.Text = [char]0x25CF
    if ($null -ne $Text) { $Label.Tag = $Text }
}

function Set-Status {
    param($DotLabel, $ValueLabel, [string]$Color, [string]$Text)
    Set-Dot -Label $DotLabel -Color $Color
    $ValueLabel.Text = $Text
    $ValueLabel.ForeColor = [System.Drawing.ColorTranslator]::FromHtml('#1F2328')
}

function Get-LogTail([int]$Count = 14) {
    $logFile = Join-Path $env:LOCALAPPDATA 'ChatGPTProxyLauncher\launcher.log'
    if (-not (Test-Path -LiteralPath $logFile)) { return @('（暂无日志）') }
    try {
        $lines = Get-Content -LiteralPath $logFile -Tail $Count -ErrorAction Stop
        if ($null -eq $lines -or $lines.Count -eq 0) { return @('（暂无日志）') }
        return $lines
    } catch {
        return @("读取日志失败：$($_.Exception.Message)")
    }
}

function Update-LogBox {
    $lines = Get-LogTail
    $txtLog.Lines = [string[]]$lines
    $txtLog.SelectionStart = $txtLog.TextLength
    $txtLog.ScrollToCaret()
}

# ------------------------------------------------------------------ UI build
$form = New-Object System.Windows.Forms.Form
$form.Text = 'ChatGPT Proxy Launcher'
$form.ClientSize = [System.Drawing.Size]::new(620, 566)
$form.StartPosition = 'CenterScreen'
$form.FormBorderStyle = 'FixedDialog'
$form.MaximizeBox = $false
$form.MinimizeBox = $true
$form.BackColor = [System.Drawing.Color]::FromArgb(246, 247, 249)
$form.Font = New-Object System.Drawing.Font('Microsoft YaHei UI', 9)
$form.Icon = [System.Drawing.SystemIcons]::Application

# header
$header = New-Object System.Windows.Forms.Panel
$header.Location = [System.Drawing.Point]::new(0, 0)
$header.Size = [System.Drawing.Size]::new(620, 62)
$header.BackColor = [System.Drawing.Color]::FromArgb(16, 24, 40)
$form.Controls.Add($header)

$lblTitle = New-Object System.Windows.Forms.Label
$lblTitle.Text = 'ChatGPT 代理启动器'
$lblTitle.ForeColor = [System.Drawing.Color]::White
$lblTitle.Font = New-Object System.Drawing.Font('Microsoft YaHei UI', 13, [System.Drawing.FontStyle]::Bold)
$lblTitle.Location = [System.Drawing.Point]::new(18, 10)
$lblTitle.AutoSize = $true
$header.Controls.Add($lblTitle)

$lblSub = New-Object System.Windows.Forms.Label
$lblSub.Text = "Clash Verge Rev  ·  $($Script:Host_):$($Script:Port)  ·  一键启动 / 一键恢复"
$lblSub.ForeColor = [System.Drawing.Color]::FromArgb(160, 174, 192)
$lblSub.Font = New-Object System.Drawing.Font('Microsoft YaHei UI', 8.5)
$lblSub.Location = [System.Drawing.Point]::new(19, 37)
$lblSub.AutoSize = $true
$header.Controls.Add($lblSub)

# status card
$card = New-Object System.Windows.Forms.Panel
$card.Location = [System.Drawing.Point]::new(16, 76)
$card.Size = [System.Drawing.Size]::new(588, 172)
$card.BackColor = [System.Drawing.Color]::White
$card.BorderStyle = 'FixedSingle'
$form.Controls.Add($card)

$rowDefs = @(
    @{ Key = 'port';   Title = 'Clash 代理端口' },
    @{ Key = 'proxy';  Title = '系统代理' },
    @{ Key = 'app';    Title = 'ChatGPT 应用' },
    @{ Key = 'codex';  Title = 'Codex 遵循系统代理' },
    @{ Key = 'backup'; Title = '原始代理备份' }
)

$Script:Rows = @{}
$rowY = 12
foreach ($def in $rowDefs) {
    $dot = New-Object System.Windows.Forms.Label
    $dot.Text = [char]0x25CF
    $dot.ForeColor = [System.Drawing.Color]::LightGray
    $dot.Font = New-Object System.Drawing.Font('Microsoft YaHei UI', 11)
    $dot.Location = [System.Drawing.Point]::new(16, $rowY)
    $dot.AutoSize = $true
    $card.Controls.Add($dot)

    $title = New-Object System.Windows.Forms.Label
    $title.Text = $def.Title
    $title.ForeColor = [System.Drawing.Color]::FromArgb(102, 112, 133)
    $title.Location = [System.Drawing.Point]::new(40, $rowY + 3)
    $title.Size = [System.Drawing.Size]::new(150, 22)
    $card.Controls.Add($title)

    $value = New-Object System.Windows.Forms.Label
    $value.Text = '检测中…'
    $value.ForeColor = [System.Drawing.Color]::FromArgb(31, 35, 40)
    $value.Location = [System.Drawing.Point]::new(196, $rowY + 3)
    $value.Size = [System.Drawing.Size]::new(376, 22)
    $value.AutoEllipsis = $true
    $card.Controls.Add($value)

    $Script:Rows[$def.Key] = @{ Dot = $dot; Value = $value; Title = $title }
    $rowY += 30
}

# port row
$lblPort = New-Object System.Windows.Forms.Label
$lblPort.Text = 'Clash 端口'
$lblPort.ForeColor = [System.Drawing.Color]::FromArgb(102, 112, 133)
$lblPort.Location = [System.Drawing.Point]::new(18, 260)
$lblPort.AutoSize = $true
$form.Controls.Add($lblPort)

$txtPort = New-Object System.Windows.Forms.TextBox
$txtPort.Text = [string]$Script:Port
$txtPort.Location = [System.Drawing.Point]::new(96, 257)
$txtPort.Size = [System.Drawing.Size]::new(76, 24)
$form.Controls.Add($txtPort)

$lblHost = New-Object System.Windows.Forms.Label
$lblHost.Text = '地址'
$lblHost.ForeColor = [System.Drawing.Color]::FromArgb(102, 112, 133)
$lblHost.Location = [System.Drawing.Point]::new(186, 260)
$lblHost.AutoSize = $true
$form.Controls.Add($lblHost)

$txtHost = New-Object System.Windows.Forms.TextBox
$txtHost.Text = $Script:Host_
$txtHost.Location = [System.Drawing.Point]::new(222, 257)
$txtHost.Size = [System.Drawing.Size]::new(110, 24)
$form.Controls.Add($txtHost)

$lblHint = New-Object System.Windows.Forms.Label
$lblHint.Text = '端口需与 Clash Verge Rev 的 Mixed/HTTP 端口一致'
$lblHint.ForeColor = [System.Drawing.Color]::FromArgb(152, 162, 179)
$lblHint.Font = New-Object System.Drawing.Font('Microsoft YaHei UI', 8)
$lblHint.Location = [System.Drawing.Point]::new(344, 261)
$lblHint.AutoSize = $true
$form.Controls.Add($lblHint)

# buttons
function New-Button {
    param([string]$Text, [int]$X, [int]$Y, [int]$W, [int]$H, [string]$Back = '#FFFFFF', [string]$Fore = '#1F2328')
    $btn = New-Object System.Windows.Forms.Button
    $btn.Text = $Text
    $btn.Location = [System.Drawing.Point]::new($X, $Y)
    $btn.Size = [System.Drawing.Size]::new($W, $H)
    $btn.FlatStyle = 'Flat'
    $btn.FlatAppearance.BorderColor = [System.Drawing.Color]::FromArgb(208, 213, 221)
    $btn.FlatAppearance.BorderSize = 1
    $btn.BackColor = [System.Drawing.ColorTranslator]::FromHtml($Back)
    $btn.ForeColor = [System.Drawing.ColorTranslator]::FromHtml($Fore)
    $btn.Font = New-Object System.Drawing.Font('Microsoft YaHei UI', 9.5)
    $btn.Cursor = 'Hand'
    $form.Controls.Add($btn)
    return $btn
}

$btnLaunch = New-Button -Text '一键启动 ChatGPT（设代理 + 启动）' -X 16 -Y 294 -W 380 -H 40 -Back '#10A37F' -Fore '#FFFFFF'
$btnLaunch.FlatAppearance.BorderSize = 0
$btnLaunch.Font = New-Object System.Drawing.Font('Microsoft YaHei UI', 10, [System.Drawing.FontStyle]::Bold)

$btnRestore = New-Button -Text '一键恢复原代理' -X 404 -Y 294 -W 200 -H 40 -Back '#FFFFFF' -Fore '#B42318'
$btnRefresh = New-Button -Text '刷新状态' -X 16 -Y 342 -W 138 -H 32
$btnProbe = New-Button -Text '连通性测试' -X 162 -Y 342 -W 138 -H 32
$btnLog = New-Button -Text '打开日志' -X 308 -Y 342 -W 138 -H 32
$btnFolder = New-Button -Text '打开数据目录' -X 454 -Y 342 -W 150 -H 32

$chkAuto = New-Object System.Windows.Forms.CheckBox
$chkAuto.Text = '每 10 秒自动刷新状态'
$chkAuto.Checked = $true
$chkAuto.Location = [System.Drawing.Point]::new(18, 384)
$chkAuto.AutoSize = $true
$chkAuto.ForeColor = [System.Drawing.Color]::FromArgb(102, 112, 133)
$form.Controls.Add($chkAuto)

$chkClose = New-Object System.Windows.Forms.CheckBox
$chkClose.Text = '启动成功后自动关闭本窗口'
$chkClose.Checked = $false
$chkClose.Location = [System.Drawing.Point]::new(200, 384)
$chkClose.AutoSize = $true
$chkClose.ForeColor = [System.Drawing.Color]::FromArgb(102, 112, 133)
$form.Controls.Add($chkClose)

$lblMsg = New-Object System.Windows.Forms.Label
$lblMsg.Text = ''
$lblMsg.Location = [System.Drawing.Point]::new(408, 386)
$lblMsg.Size = [System.Drawing.Size]::new(196, 20)
$lblMsg.ForeColor = [System.Drawing.Color]::FromArgb(102, 112, 133)
$lblMsg.TextAlign = 'MiddleRight'
$lblMsg.AutoEllipsis = $true
$form.Controls.Add($lblMsg)

$lblLogTitle = New-Object System.Windows.Forms.Label
$lblLogTitle.Text = '运行日志（最近 14 行）'
$lblLogTitle.ForeColor = [System.Drawing.Color]::FromArgb(102, 112, 133)
$lblLogTitle.Location = [System.Drawing.Point]::new(18, 412)
$lblLogTitle.AutoSize = $true
$form.Controls.Add($lblLogTitle)

$txtLog = New-Object System.Windows.Forms.TextBox
$txtLog.Multiline = $true
$txtLog.ReadOnly = $true
$txtLog.ScrollBars = 'Vertical'
$txtLog.Location = [System.Drawing.Point]::new(16, 434)
$txtLog.Size = [System.Drawing.Size]::new(588, 116)
$txtLog.BackColor = [System.Drawing.Color]::FromArgb(252, 252, 253)
$txtLog.ForeColor = [System.Drawing.Color]::FromArgb(52, 64, 84)
$txtLog.Font = New-Object System.Drawing.Font('Consolas', 8.5)
$txtLog.BorderStyle = 'FixedSingle'
$form.Controls.Add($txtLog)

# ------------------------------------------------------------------ logic
function Set-Busy([bool]$State, [string]$Message = '') {
    $Script:Busy = $State
    $btnLaunch.Enabled = -not $State
    $btnRestore.Enabled = -not $State
    $btnRefresh.Enabled = -not $State
    $btnProbe.Enabled = -not $State
    $lblMsg.Text = $Message
    [System.Windows.Forms.Application]::DoEvents()
}

function Apply-Status($Map) {
    # port
    if ($Map['PORT_OK'] -eq '1') {
        Set-Status $Script:Rows.port.Dot $Script:Rows.port.Value '#12B76A' "可用  $($Map['PORT_HOST']):$($Map['PORT'])"
    } else {
        Set-Status $Script:Rows.port.Dot $Script:Rows.port.Value '#F04438' "不可用  $($Map['PORT_HOST']):$($Map['PORT'])（请先启动 Clash Verge Rev）"
    }

    # proxy
    if ($Map['PROXY_TARGET'] -eq '1') {
        Set-Status $Script:Rows.proxy.Dot $Script:Rows.proxy.Value '#12B76A' '已开启并指向 Clash（HTTP/HTTPS）'
    } elseif ($Map['PROXY_ENABLE'] -eq '1') {
        Set-Status $Script:Rows.proxy.Dot $Script:Rows.proxy.Value '#F79009' "已开启，但指向 $($Map['PROXY_SERVER'])"
    } else {
        Set-Status $Script:Rows.proxy.Dot $Script:Rows.proxy.Value '#98A2B3' '未开启（系统直连）'
    }

    # app
    if ($Map['APP_FOUND'] -eq '1') {
        $runTxt = if ($Map['APP_RUNNING'] -eq '1') { '运行中' } else { '未运行' }
        Set-Status $Script:Rows.app.Dot $Script:Rows.app.Value '#12B76A' "已安装 · $runTxt · $($Map['APP_ID'])"
    } else {
        Set-Status $Script:Rows.app.Dot $Script:Rows.app.Value '#F04438' '未找到 ChatGPT 应用'
    }

    # codex
    if ($Map['CODEX_RESPECT'] -eq '1') {
        Set-Status $Script:Rows.codex.Dot $Script:Rows.codex.Value '#12B76A' '已启用 respect_system_proxy'
    } elseif ($Map['CODEX_CFG'] -eq '1') {
        Set-Status $Script:Rows.codex.Dot $Script:Rows.codex.Value '#F79009' '配置文件存在，但未启用'
    } else {
        Set-Status $Script:Rows.codex.Dot $Script:Rows.codex.Value '#98A2B3' '未找到 .codex\config.toml'
    }

    # backup
    if ($Map['BACKUP'] -eq '1') {
        $be = $Map['BACKUP_ENABLE']
        $desc = if ($be -eq '1') { '原代理为开启' } elseif ($be -eq '0') { '原代理为关闭' } else { '原设置无该键' }
        Set-Status $Script:Rows.backup.Dot $Script:Rows.backup.Value '#12B76A' "已备份 · $desc"
    } else {
        Set-Status $Script:Rows.backup.Dot $Script:Rows.backup.Value '#F79009' '尚无备份（首次启动时自动创建）'
    }
}

function Sync-Endpoint {
    $h = $txtHost.Text.Trim()
    $p = 0
    if ([string]::IsNullOrWhiteSpace($h)) { $h = '127.0.0.1' }
    if (-not [int]::TryParse($txtPort.Text.Trim(), [ref]$p) -or $p -lt 1 -or $p -gt 65535) {
        [System.Windows.Forms.MessageBox]::Show('端口必须是 1–65535 之间的数字。', 'ChatGPT Proxy Launcher', 'OK', 'Warning') | Out-Null
        return $false
    }
    $Script:Host_ = $h
    $Script:Port = $p
    Save-Endpoint -EndpointHost $h -EndpointPort $p
    return $true
}

function Refresh-Status {
    if ($Script:Busy) { return }
    if (-not (Sync-Endpoint)) { return }
    Set-Busy $true '正在检测状态…'
    $map = Invoke-Engine -Action 'status' -TimeoutSec 20
    if ($map['RESULT'] -eq 'OK') {
        Apply-Status $map
    } else {
        $lblMsg.Text = '状态检测失败'
        $lblMsg.ForeColor = [System.Drawing.ColorTranslator]::FromHtml('#B42318')
    }
    Set-Busy $false '状态已更新  ' + (Get-Date -Format 'HH:mm:ss')
    $lblMsg.ForeColor = [System.Drawing.Color]::FromArgb(102, 112, 133)
    Update-LogBox
}

$btnLaunch.Add_Click({
    if ($Script:Busy) { return }
    if (-not (Sync-Endpoint)) { return }
    Set-Busy $true '正在设置代理并启动…'
    $map = Invoke-Engine -Action 'launch' -TimeoutSec 60
    if ($map['RESULT'] -eq 'OK') {
        Apply-Status $map
        Set-Busy $false '已启动 ChatGPT'
        Update-LogBox
        if ($chkClose.Checked) { $form.Close(); return }
    } else {
        Set-Busy $false ''
        Update-LogBox
        [System.Windows.Forms.MessageBox]::Show(
            "启动失败：`r`n`r`n$($map['ERRMSG'])`r`n`r`n请确认 Clash Verge Rev 正在运行，且端口与界面中填写的一致。",
            'ChatGPT Proxy Launcher', 'OK', 'Error') | Out-Null
    }
})

$btnRestore.Add_Click({
    if ($Script:Busy) { return }
    $answer = [System.Windows.Forms.MessageBox]::Show(
        "将把当前 Windows 用户代理恢复为备份中的原始设置。`r`n`r`n恢复后请完全退出并重新打开 ChatGPT 才会生效。`r`n`r`n确定继续吗？",
        '恢复原代理设置', 'YesNo', 'Question')
    if ($answer -ne 'Yes') { return }
    Set-Busy $true '正在恢复…'
    $map = Invoke-Engine -Action 'restore' -TimeoutSec 30
    if ($map['RESULT'] -eq 'OK') {
        Apply-Status $map
        Set-Busy $false '已恢复原代理'
        Update-LogBox
        [System.Windows.Forms.MessageBox]::Show(
            '已恢复为原始代理设置。`r`n`r`n请完全退出并重新打开 ChatGPT 让设置生效。',
            'ChatGPT Proxy Launcher', 'OK', 'Information') | Out-Null
    } else {
        Set-Busy $false ''
        Update-LogBox
        [System.Windows.Forms.MessageBox]::Show("恢复失败：`r`n`r`n$($map['ERRMSG'])", 'ChatGPT Proxy Launcher', 'OK', 'Error') | Out-Null
    }
})

$btnRefresh.Add_Click({ Refresh-Status })

$btnProbe.Add_Click({
    if ($Script:Busy) { return }
    if (-not (Sync-Endpoint)) { return }
    Set-Busy $true '正在测试连通性…'
    $map = Invoke-Engine -Action 'probe' -TimeoutSec 40
    Set-Busy $false ''
    if ($map['RESULT'] -ne 'OK') {
        [System.Windows.Forms.MessageBox]::Show("测试失败：`r`n$($map['ERRMSG'])", 'ChatGPT Proxy Launcher', 'OK', 'Error') | Out-Null
        return
    }
    $lines = @("通过代理 $($Script:Host_):$($Script:Port) 访问：", '')
    foreach ($k in @('PROBE_GOOGLE204', 'PROBE_CHATGPT')) {
        if (-not $map.ContainsKey($k)) { continue }
        $parts = $map[$k] -split '\|'
        $ok = $parts[0] -eq '1'
        $detail = if ($parts.Count -gt 1) { $parts[1] } else { '' }
        $ms = if ($parts.Count -gt 2) { $parts[2] } else { '' }
        $name = if ($k -eq 'PROBE_GOOGLE204') { 'google.com/generate_204' } else { 'chatgpt.com' }
        $lines += ("{0}  {1}  —  {2}  ({3} ms)" -f $(if ($ok) { '[OK]' } else { '[失败]' }), $name, $detail, $ms)
    }
    Update-LogBox
    [System.Windows.Forms.MessageBox]::Show(($lines -join "`r`n"), '连通性测试结果', 'OK', 'Information') | Out-Null
})

$btnLog.Add_Click({
    $logFile = Join-Path $env:LOCALAPPDATA 'ChatGPTProxyLauncher\launcher.log'
    if (-not (Test-Path -LiteralPath $logFile)) {
        [System.Windows.Forms.MessageBox]::Show("日志文件还不存在：`r`n$logFile", 'ChatGPT Proxy Launcher', 'OK', 'Information') | Out-Null
        return
    }
    Start-Process -FilePath 'notepad.exe' -ArgumentList @("`"$logFile`"")
})

$btnFolder.Add_Click({
    $dir = Join-Path $env:LOCALAPPDATA 'ChatGPTProxyLauncher'
    New-Item -ItemType Directory -Path $dir -Force | Out-Null
    Start-Process -FilePath 'explorer.exe' -ArgumentList @("`"$dir`"")
})

$chkAuto.Add_CheckedChanged({
    if ($chkAuto.Checked) { $Script:Timer.Start() } else { $Script:Timer.Stop() }
})

$txtPort.Add_TextChanged({
    $lblMsg.Text = '端口已修改，点击“刷新状态”生效'
    $p = 0
    if ([int]::TryParse($txtPort.Text.Trim(), [ref]$p) -and $p -ge 1 -and $p -le 65535) {
        $h = $txtHost.Text.Trim()
        if ([string]::IsNullOrWhiteSpace($h)) { $h = '127.0.0.1' }
        Save-Endpoint -EndpointHost $h -EndpointPort $p
    }
})
$txtHost.Add_TextChanged({ $lblMsg.Text = '地址已修改，点击“刷新状态”生效' })

$form.Add_Shown({ Refresh-Status })

$form.Add_FormClosing({
    $p = 0
    if ([int]::TryParse($txtPort.Text.Trim(), [ref]$p) -and $p -ge 1 -and $p -le 65535) {
        $h = $txtHost.Text.Trim()
        if ([string]::IsNullOrWhiteSpace($h)) { $h = '127.0.0.1' }
        Save-Endpoint -EndpointHost $h -EndpointPort $p
    }
    if ($null -ne $Script:Timer) { $Script:Timer.Stop() }
})

$Script:Timer = New-Object System.Windows.Forms.Timer
$Script:Timer.Interval = 10000
$Script:Timer.Add_Tick({
    if (-not $Script:Busy -and $chkAuto.Checked) { Refresh-Status }
})

[void]$form.ShowDialog()
