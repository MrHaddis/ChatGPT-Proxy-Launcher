ChatGPT + Clash Verge Rev 启动器（Windows 11）
================================================

代理端点：默认 127.0.0.1:7890（Clash Verge Rev 的 Mixed/HTTP 端口）
端口会自动记忆：在界面里改成其他端口后，下次打开仍是上次填写的值。

【日常使用】
1. 启动 Clash Verge Rev，确认 Mixed/HTTP 端口（默认 7890）。
2. 双击「ChatGPT Proxy Launcher.exe」→ 打开图形界面（推荐）。
   备用：双击「ChatGPT-Proxy-Launcher.vbs」→ 打开 PowerShell 版图形界面。
3. 界面里点「一键启动 ChatGPT」→ 自动设代理 + 启动 ChatGPT。
4. 不用了，点「一键恢复原代理」→ 恢复成备份里的原始代理设置。

【界面风格】
深色科技风：自绘深色标题栏（可拖动，右上角最小化/关闭）、网格背景、
圆角卡片、发光状态点、青绿渐变主按钮、实时时钟与 LIVE 徽章。
界面按 150% 缩放做了手动 DPI 换算，文字与控件不会错位或被裁切。
程序图标：OpenAI 六瓣花结 + 青色 VPN 徽章，已嵌入 exe（单文件分发无需附带 ico）。

【图形界面功能】
- 代理状态检测（每 10 秒自动刷新，可在界面取消勾选）
  · Clash 代理端口是否可用
  · 系统代理是否已开启并指向 Clash
  · ChatGPT 应用是否已安装 / 是否运行中
  · Codex 是否已启用 respect_system_proxy
  · 原始代理备份是否存在
- 一键启动：检测端口 → 备份原设置（仅首次）→ 设系统代理 → 通知 WinINET
  → 写入 Codex 配置 → 启动 ChatGPT
- 一键恢复：从备份还原 ProxyEnable / ProxyServer / ProxyOverride
- 连通性测试：通过代理访问 google.com/generate_204 与 chatgpt.com，显示状态码和耗时
- 端口/地址可改（改完点「刷新状态」生效）；改动自动保存到
  %LOCALAPPDATA%\ChatGPTProxyLauncher\endpoint.json，下次打开自动恢复
- 打开日志 / 打开数据目录
- 无黑色命令行窗口（由 VBS 以隐藏窗口方式拉起 PowerShell 界面）

【命令行用法（可选）】
powershell -ExecutionPolicy Bypass -File ChatGPT-Proxy-Engine.ps1 -Action <动作>
动作：status | launch | restore | probe | notify | backup
可选参数：-ProxyHost 127.0.0.1  -ProxyPort 7890  -DryRun  -NoLaunch  -ForceBackup

例：只检测状态
  powershell -ExecutionPolicy Bypass -File ChatGPT-Proxy-Engine.ps1 -Action status

【文件说明】
ChatGPT Proxy Launcher.exe   独立可执行文件（推荐双击这个，约 100 KB，
                             .NET Framework 4.8，Windows 10/11 自带运行时，无需安装任何东西）
build-exe.bat                编译脚本：重新生成上面的 exe
src\                         C# 源码与工程文件（说明见 src\README.md）

ChatGPT-Proxy-Launcher.vbs   PowerShell 版图形界面启动器（无黑窗）
ChatGPT-Proxy-Launcher.ps1   PowerShell 版图形界面本体（WinForms）
ChatGPT-Proxy-Engine.ps1     核心引擎（状态检测/设代理/恢复/探测/Codex 配置）
Launch-ChatGPT-Proxy.ps1     旧版命令行启动脚本（保留备用）
Restore-Proxy.ps1            旧版命令行恢复脚本（保留备用）

【两个版本的关系】
exe 版与 PowerShell 版功能完全一致，且共用同一份数据文件（日志 + 代理备份），
所以可以混用，备份不会互相覆盖。日常用 exe 即可，PowerShell 版留着当备用。

【重新编译 exe】
双击 build-exe.bat。需要 .NET SDK 8.0（装到 %USERPROFILE%\.dotnet 即可，
不需要管理员权限）。产物是 .NET Framework 4.8 的 exe，约 100 KB。

【数据与日志】
%LOCALAPPDATA%\ChatGPTProxyLauncher\launcher.log
%LOCALAPPDATA%\ChatGPTProxyLauncher\internet-settings-backup.json
%LOCALAPPDATA%\ChatGPTProxyLauncher\endpoint.json（记住上次的端口/地址）

【代理与流量关系】
一键启动后的链路：程序先把流量交给本地 Clash，再由 Clash 决定直连还是走节点。

  遵循系统代理的程序（ChatGPT / 浏览器 / Codex 等）
        -> 系统代理 127.0.0.1:7890
        -> 本地 Clash Verge Rev
        -> 按 Clash 的「模式」处理：
           规则模式：命中 DIRECT 的直连；命中代理规则的（OpenAI、Google 等）走节点
           全局模式：所有流量都走节点
           直连模式：所有流量都直连（等于没用代理）

要点：
- 启动器只负责把「当前 Windows 用户」的系统代理指向 Clash 的混合端口；
  哪些走代理、哪些直连，由 Clash 按规则决定。
- 分流依据是「域名/规则」，不是「应用」：浏览器访问 google.com 时，
  只要规则判它走代理，它也会从节点出去，不会因为「不是 ChatGPT」就直连。
- 不遵循系统代理的程序（自带代理设置的、或根本不读系统代理的）不会进 Clash，
  照常直连；同一台电脑上的其他 Windows 用户也不受影响（改的是当前用户的 HKCU）。
- 系统代理只覆盖 HTTP/HTTPS，不配置 SOCKS；走 SOCKS 的程序需要自行设置。
- 生命周期：系统代理写进注册表后是持久的——
  · 关闭启动器 exe 不会自动恢复系统代理，代理继续有效（只要 Clash 还开着）；
  · 要取消代理，点「一键恢复原代理」，或手动改回系统设置；
  · 只要系统代理还指向 Clash，Clash 就必须保持运行；Clash 一关，
    遵循系统代理的程序会连不上网。

【注意事项】
- 「一键启动」会同时改两处：
  ① 当前 Windows 用户的系统代理（HKCU 的 Internet Settings）：
     ProxyEnable=1，ProxyServer=http=<host>:<port>;https=<host>:<port>，
     ProxyOverride=<local>;localhost;127.*;[::1]（本机地址不走代理）；
  ② Codex 配置 %USERPROFILE%\.codex\config.toml：写入
     respect_system_proxy = true（只改这一项，文件没有 [features] 段时自动补上，
     其余内容保留）。
- 改的是「当前 Windows 用户」的系统代理，不是只给 ChatGPT 单独设代理：
  浏览器、ChatGPT 桌面版、Codex 等遵循系统代理的程序都会走这个代理；
  不遵循系统代理的程序不受影响；同一台电脑上的其他 Windows 用户也不受影响。
- 系统代理只设置 HTTP/HTTPS，不写 SOCKS；走 SOCKS 的程序需另行配置。
- 第一次「一键启动」时会把当时的系统代理备份到
  %LOCALAPPDATA%\ChatGPTProxyLauncher\internet-settings-backup.json，之后不再覆盖。
  「一键恢复」只还原 ProxyEnable / ProxyServer / ProxyOverride 三项
  （原本不存在的键会被删除），不会删除备份文件，也不会改回 Codex 的
  config.toml——respect_system_proxy = true 会保留，需要时请手动改回。
- 恢复代理后，需要完全退出并重新打开 ChatGPT 才会生效。
- 如果 Clash 端口不是 7890，在界面里改端口，或用 -ProxyPort 参数；
  界面改过的端口会被记住，无需每次重填。
