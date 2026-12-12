<h1 align="center">ChatGPT Proxy Launcher</h1>

<p align="center">Windows 下 ChatGPT 一键代理启动工具，让 ChatGPT 和 Codex 轻松使用本地代理。</p>

<p align="center">
  <a href="https://github.com/MrHaddis/ChatGPT-Proxy-Launcher/releases/latest"><img alt="Download Latest" src="https://img.shields.io/badge/Download-Latest-00b894?style=for-the-badge"></a>
  <img alt="Windows 10 / 11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?style=for-the-badge">
  <img alt=".NET Framework 4.8" src="https://img.shields.io/badge/.NET-4.8-512BD4?style=for-the-badge">
  <a href="LICENSE"><img alt="License: MIT" src="https://img.shields.io/badge/License-MIT-yellow?style=for-the-badge"></a>
</p>

<p align="center"><a href="https://github.com/MrHaddis/ChatGPT-Proxy-Launcher/releases/latest"><strong>⬇️ 点击下载最新版 EXE</strong></a></p>

![主界面](docs/screenshots/main.png)

## 它解决什么问题

在国内网络环境下，ChatGPT 桌面版需要走代理才能正常登录和使用。手动操作至少要三步：开系统代理、改 Codex 配置、启动应用，用完还得记得改回来。

这个工具把这几步合成一个按钮：**一键设置系统代理 → 通知系统生效 → 写好 Codex 配置 → 启动 ChatGPT**；不用了再一键恢复。

## 功能

- **代理状态检测**（每 10 秒自动刷新，可关闭）
  - Clash 端口是否可用
  - 系统代理是否指向 Clash
  - ChatGPT 应用是否安装 / 是否运行
  - Codex 是否已启用 `respect_system_proxy`
  - 原始代理备份是否存在
- **一键启动**：检测端口 → 备份原设置（仅首次）→ 设系统代理 → 通知 WinINET → 写 Codex 配置 → 启动 ChatGPT
- **一键恢复**：还原 `ProxyEnable` / `ProxyServer` / `ProxyOverride`
- **一键关闭 ChatGPT**：结束正在运行的 ChatGPT 桌面客户端进程（只针对 ChatGPT，不影响启动器本身和其他程序）
- **连通性测试**：通过代理访问 `google.com/generate_204` 与 `chatgpt.com`，显示状态码和耗时
- **端口/地址可改**，自动记忆到 `%LOCALAPPDATA%\ChatGPTProxyLauncher\endpoint.json`
- **无黑窗**：exe 版直接双击；PowerShell 版由 VBS 隐藏窗口启动
- **深色科技风界面**：自绘标题栏、网格背景、圆角卡片、发光状态点、渐变按钮，按 DPI 缩放

## 下载与安装

从 [Releases](../../releases) 或仓库根目录下载 `ChatGPT Proxy Launcher.exe`。

- 系统要求：**Windows 10 / 11**（自带 .NET Framework 4.8，无需另装运行时）
- 需要先安装并启动 **Clash Verge Rev**（或兼容的 Clash，混合端口默认 `7890`）
- 需要已安装 **ChatGPT** 桌面应用（Microsoft Store / MSIX）
- **不需要管理员权限**（只改当前用户 HKCU 的代理设置）

可选校验：

```
SHA256  B626AD0C205A8B99A2F78539162D1D6809EA5417D39604A19D5F81BBAAF1665F
```

### ⚠️ 使用前须知

本工具会修改**当前 Windows 用户**的系统代理设置，并可能修改 **Codex** 的系统代理配置。

- 修改当前用户的 HTTP/HTTPS 系统代理（HKCU `Internet Settings`）
- 遵循系统代理的其他应用**也会受到影响**
- 首次启动会备份原有系统代理设置
- 可以通过「一键恢复原代理」恢复备份
- 恢复操作**不会**自动撤销 Codex 配置中的 `respect_system_proxy = true`，如有需要请手动恢复
- 本工具**不会**修改其他 Windows 用户的代理设置

建议首次使用前先确认当前代理配置，并保留原始设置备份。

## 使用教程

1. 启动 Clash Verge Rev，确认 Mixed/HTTP 端口（默认 `7890`）。
2. 双击 `ChatGPT Proxy Launcher.exe` 打开界面。
3. 点「一键启动 ChatGPT」→ 自动设置代理并启动 ChatGPT。
4. 不用了，点「一键恢复原代理」→ 恢复成备份里的原始代理设置。

命令行（可选）：

```
powershell -ExecutionPolicy Bypass -File ChatGPT-Proxy-Engine.ps1 -Action <status|launch|restore|probe|notify|backup>
可选参数：-ProxyHost 127.0.0.1 -ProxyPort 7890 -DryRun -NoLaunch -ForceBackup
```

## 代理与流量关系

一键启动后的链路：**程序先把流量交给本地 Clash，再由 Clash 决定直连还是走节点。**

```
遵循系统代理的程序（ChatGPT / 浏览器 / Codex 等）
      -> 系统代理 127.0.0.1:7890
      -> 本地 Clash Verge Rev
      -> 按 Clash 的「模式」处理：
         规则模式：命中 DIRECT 的直连；命中代理规则的（OpenAI、Google 等）走节点
         全局模式：所有流量都走节点
         直连模式：所有流量都直连（等于没用代理）
```

要点：

- 启动器只负责把「当前 Windows 用户」的系统代理指向 Clash 的混合端口；**哪些走代理、哪些直连，由 Clash 按规则决定**。
- 分流依据是**「域名/规则」，不是「应用」**：浏览器访问 `google.com` 时，只要规则判它走代理，它也会从节点出去，不会因为「不是 ChatGPT」就直连。
- **不遵循系统代理**的程序不会进 Clash，照常直连；同一台电脑上的其他 Windows 用户也不受影响（改的是当前用户的 HKCU）。
- 系统代理只覆盖 **HTTP/HTTPS，不配置 SOCKS**；走 SOCKS 的程序需要自行设置。
- **生命周期**：系统代理写进注册表后是持久的——
  - 关闭启动器 exe **不会**自动恢复系统代理，代理继续有效（只要 Clash 还开着）；
  - 要取消代理，点「一键恢复原代理」，或手动改回系统设置；
  - 只要系统代理还指向 Clash，Clash 就必须保持运行；Clash 一关，遵循系统代理的程序会连不上网。

## 注意事项

- 「一键启动」会同时改两处：
  1. 当前 Windows 用户的系统代理（HKCU 的 `Internet Settings`）：
     `ProxyEnable=1`，`ProxyServer=http=<host>:<port>;https=<host>:<port>`，
     `ProxyOverride=<local>;localhost;127.*;[::1]`（本机地址不走代理）；
  2. Codex 配置 `%USERPROFILE%\.codex\config.toml`：写入
     `respect_system_proxy = true`（只改这一项，文件没有 `[features]` 段时自动补上，其余内容保留）。
- 改的是「当前 Windows 用户」的系统代理，**不是只给 ChatGPT 单独设代理**：
  浏览器、ChatGPT 桌面版、Codex 等遵循系统代理的程序都会走这个代理；
  不遵循系统代理的程序不受影响；同一台电脑上的其他 Windows 用户也不受影响。
- 系统代理只设置 HTTP/HTTPS，不写 SOCKS；走 SOCKS 的程序需另行配置。
- 第一次「一键启动」时会把当时的系统代理备份到
  `%LOCALAPPDATA%\ChatGPTProxyLauncher\internet-settings-backup.json`，之后不再覆盖。
  「一键恢复」只还原 `ProxyEnable` / `ProxyServer` / `ProxyOverride` 三项
  （原本不存在的键会被删除），不会删除备份文件，也不会改回 Codex 的
  `config.toml`——`respect_system_proxy = true` 会保留，需要时请手动改回。
- 恢复代理后，需要完全退出并重新打开 ChatGPT 才会生效。
- 如果 Clash 端口不是 7890，在界面里改端口，或用 `-ProxyPort` 参数；
  界面改过的端口会被记住，无需每次重填。

## 常见问题 FAQ

**Q：点了一键启动，ChatGPT 还是连不上？**
A：按顺序检查——① Clash Verge Rev 是否在运行；② 界面端口是否与 Clash 的 Mixed/HTTP 端口一致；③ Clash 是否处于「规则模式」且 OpenAI/ChatGPT 域名确实被路由到代理组（而不是 DIRECT）；④ 点「连通性测试」看是否报错。

**Q：关掉这个 exe，会关闭我设置的系统代理吗？**
A：不会。代理写进注册表后是持久的，关闭 exe 不影响它。要取消代理，点「一键恢复原代理」。

**Q：会影响浏览器和其他软件吗？**
A：会。因为它改的是「当前用户」的系统代理，所有遵循系统代理的程序都会走 Clash。好在 Clash 规则模式会按域名分流：国内站点 / 命中 DIRECT 的照样直连，只有命中代理规则的才出境。如果只想让 ChatGPT 走代理，可改用 Clash 的进程分流（TUN + 进程规则），或在启动器里做 PAC 域名过滤。

**Q：会影响家里其他 Windows 用户吗？**
A：不会。改的是 HKCU（当前用户），其他账号不受影响。

**Q：端口不是 7890 怎么办？**
A：在界面里改端口，或用 `-ProxyPort` 参数；改过的端口会被记住。

**Q：需要管理员权限吗？**
A：不需要。只改当前用户的 HKCU 设置。

**Q：数据存在哪？**
A：`%LOCALAPPDATA%\ChatGPTProxyLauncher\`——`launcher.log`（日志）、`internet-settings-backup.json`（代理备份）、`endpoint.json`（记住的端口/地址）。

**Q：exe 被杀毒软件报毒？**
A：这类「改系统代理」的工具容易触发启发式误报。你可以：① 核对上面的 SHA256；② 直接用 `build-exe.bat` 从源码自行编译；③ 把源码交给安全人员检查。

**Q：支持 SOCKS5 吗？**
A：不支持。本工具只配置 HTTP/HTTPS 系统代理，不设置 SOCKS5。目标就是配合 Clash 的混合端口（同时接受 HTTP/SOCKS，但系统代理这里只写 HTTP）。

## 技术实现

- **语言/框架**：C# + .NET Framework 4.8 + WinForms（手写布局，无 designer），产物约 100 KB，Windows 10/11 自带运行时。
- **系统代理**：读写 HKCU `Software\Microsoft\Windows\CurrentVersion\Internet Settings` 的 `ProxyEnable` / `ProxyServer` / `ProxyOverride`，并用 `InternetSetOption`（`INTERNET_OPTION_SETTINGS_CHANGED` / `INTERNET_OPTION_REFRESH`）通知 WinINET。
- **Codex 配置**：逐行改写 `~/.codex/config.toml` 的 `[features] respect_system_proxy = true`，不破坏其他内容。
- **应用查找**：优先 Shell COM 枚举 `shell:AppsFolder`，回退 `Get-StartApps` / `Get-AppxPackage`。
- **启动**：`explorer.exe shell:AppsFolder\<AppID>`。
- **PowerShell 版**：`ChatGPT-Proxy-Engine.ps1` 为核心引擎，与 exe 版共用同一份数据文件，可混用。
- **编译**：`build-exe.bat`（需要 .NET SDK 8.0，编译目标 `net48`，无需管理员权限）。

```
git clone <repo>
cd ChatGPT-Proxy-Launcher
build-exe.bat
```

## 开源协议

本项目基于 [MIT License](LICENSE) 开源 —— 你可以自由使用、修改和分发，保留版权声明即可。
