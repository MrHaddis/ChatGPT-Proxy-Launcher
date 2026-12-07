# ChatGPT Proxy Launcher - EXE 版

本目录包含编译成真正 `.exe` 所需的全部源码与工程文件。

## 一、编译

双击上一级目录的 `build-exe.bat`，或在本目录执行：

```bat
cd ..
build-exe.bat
```

产物：`ChatGPT Proxy Launcher.exe`（与 build-exe.bat 同级）

编译成功后脚本会问是否立即自检，建议选 Y。

## 二、使用

- 双击 `ChatGPT Proxy Launcher.exe` → 图形界面
- `"ChatGPT Proxy Launcher.exe" --selftest` → 自检模式，不弹主界面，
  只读一次状态 + 探测连通性，结果弹框并写入 `%TEMP%\cgpl-exe-selftest.txt`

## 三、界面实现（深色科技风）

`MainForm.cs` 中除主窗体外还有一组自绘控件，全部手工布局、无 designer 文件：

| 类 | 作用 |
|---|---|
| `Theme` | 统一配色（深色底 + 青绿主色 + 网格线） |
| `TitleBarPanel` | 自绘标题栏：深色底、最小化/关闭按钮、支持拖动；窗体 `FormBorderStyle.None` |
| `HeaderPanel` | 渐变顶栏 + 网格 + LIVE 徽章 + 实时时钟，**文字直接 `DrawString` 绘制** |
| `RoundedPanel` | 圆角卡片容器 |
| `StatusDot` | 发光状态点（三层半透明外圈 + 高光） |
| `NeonButton` | 渐变霓虹按钮，hover 变色，主按钮/危险按钮样式 |
| `NeonCheckBox` | 自绘复选框，替代系统 CheckBox |
| `DarkField` | 深色圆角输入框容器 |

**标题栏拖动（两个机制缺一不可）**：
1. `TitleBarPanel` 的 `OnMouseDown` 里 `ReleaseCapture()` + 向**顶层窗体句柄**发送
   `WM_NCLBUTTONDOWN(HTCAPTION)`。发给 Panel 自己的句柄只会移动子控件、窗口不动。
2. 主窗体 `WndProc` 拦截 `WM_NCHITTEST`，把标题栏区域（除两个按钮外）当作 `HTCAPTION`。

**窗口居中**：不要只依赖 `StartPosition = CenterScreen` —— 手动 DPI 缩放 + 无边框
组合下它会算错（4K 屏实测落在 456,456）。在 `OnLoad` 里用
`Screen.FromHandle(Handle).WorkingArea` 按实际物理尺寸重新计算 `Left/Top`。

**新增自绘控件时**：如果背景透明，务必在 `OnPaintBackground` 里用父控件背景色
填充整个 `ClientRectangle`，否则重绘时旧帧会叠加成残影（状态点会变成方块、
复选框文字会重影）。

## 四、源文件说明

| 文件 | 作用 |
|---|---|
| `ChatGPTProxyLauncher.csproj` | SDK 风格工程文件，目标是 `net48` |
| `Program.cs` | 入口、全局异常兜底、`--selftest` 自检模式 |
| `MainForm.cs` | 图形界面（WinForms，手工布局无 designer 文件） |
| `ProxyEngine.cs` | 核心逻辑：状态检测 / 设代理 / 恢复 / 探测 / Codex 配置 / 启动应用 |
| `app.manifest` | 应用程序清单：不请求管理员权限 + 系统级 DPI 感知 |
| `app.ico` | 程序图标：OpenAI 六瓣花结 + 青色 VPN 徽章，7 种尺寸（16~256） |
| `make_icon.py` | 图标生成脚本（Pillow，改图标后运行它重新生成 `app.ico`） |

## 五、编译环境

- 编译器：**.NET SDK 8.0**（`dotnet build`）
- 目标框架：**`net48`**（.NET Framework 4.8）
- 编译参数：`OutputType=WinExe`（无控制台窗口）、`PlatformTarget=x64`、`Optimize=true`
- 引用：`System`、`System.Core`、`System.Drawing`、`System.Windows.Forms`、
  `System.Web.Extensions`（JSON 序列化）、`Microsoft.CSharp`（dynamic）

### 为什么目标选 net48 而不是 net8.0-windows

1. **零运行时依赖**——Windows 10/11 自带 .NET Framework 4.8，编译出的 exe
   拷到任何机器都能直接双击运行，不需要对方安装 .NET 8 Desktop Runtime。
2. **产物极小**——约 45 KB；`net8.0-windows` 自包含单文件约 70 MB。
3. **源码零改动**——本来就用了 `System.Web.Script.Serialization`、
   `Microsoft.Win32.Registry`、`HttpWebRequest` 这些 .NET Framework 专有 API。

`Microsoft.NETFramework.ReferenceAssemblies` 是**编译期**用的引用程序集包，
只装在构建机上，不会被打进 exe（`PrivateAssets="all"`）。

### 装 .NET SDK

```powershell
iwr https://dot.net/v1/dotnet-install.ps1 -OutFile $env:TEMP\di.ps1
& $env:TEMP\di.ps1 -Channel 8.0 -InstallDir $env:USERPROFILE\.dotnet
```

装到用户目录不需要管理员权限。

## 六、六个必须注意的坑（改代码时务必记住）

### 1. 不要用 WinForms 的 `AutoScaleMode.Dpi`

在 .NET Framework + 150% 缩放下，`AutoScaleMode.Dpi` 会放大控件却**不同步放大窗体**，
结果窗口只有设计尺寸的 2/3，右侧和下方内容被裁掉。

`MainForm.cs` 已改为手动换算：构造时读 `CreateGraphics().DpiX / 96` 得到缩放因子 `_s`，
所有坐标用 `P(x, y)`、尺寸用 `S(w, h)`、字体用 `F(family, size)` 包一层，
并设 `AutoScaleMode = AutoScaleMode.None`。

**新增控件时必须用 `P()` / `S()` / `F()`**，直接写 `new Point(x, y)` 会在高 DPI 下错位。

### 2. `catch` 顺序：派生类写在前面

`ObjectDisposedException` 继承自 `InvalidOperationException`。
`SafeInvoke` 里先 catch 基类再 catch 派生类会报 **CS0160**（后面的 catch 永不命中）。
正确顺序：`catch (ObjectDisposedException)` 在 `catch (InvalidOperationException)` 之前。

### 3. 源文件必须带 UTF-8 BOM

无 BOM 的文件会被按系统 ANSI 代码页读取，**中文字符串全部乱码**，
通常报一串看不懂的 `CS1002` / `CS1513` 语法错误。

用记事本或 VS Code 改过源码，保存时选 **UTF-8 with BOM**（VS Code 状态栏可切换）。

### 4. AutoSize 标签会遮挡右侧控件

`Clash 端口` 这类 `AutoSize = true` 的标签宽度由文字决定，
如果右侧控件的起点给得太近，标签会**压在输入框上**，
看起来像输入框里的字符被吃掉了几位。

给右侧控件留够起点，或把标签改成固定 `Size` + `AutoEllipsis`。

### 5. 自绘透明控件必须清背景

`StatusDot` / `NeonCheckBox` 这类自绘控件的 `OnPaintBackground` 如果留空，
重绘时旧帧不会被擦掉：状态点会变成方块、复选框文字会叠成重影。
正确做法是在 `OnPaintBackground` 里用父控件背景色填充整个 `ClientRectangle`。

### 6. 顶栏文字不要用 Label

DPI 缩放下 `Label` 的 `AutoSize` / 高度度量会裁掉文字下半行。
`HeaderPanel` 改为在 `OnPaint` 里用 `Graphics.DrawString` 直接绘制标题、
副标题、徽章和时钟，完全绕开 Label 的布局度量。

### 7. 程序图标：csproj 指定 + 不要在代码里覆盖

`csproj` 里设 `<ApplicationIcon>app.ico</ApplicationIcon>` 把图标嵌入 exe
（单文件分发不用带 ico）。**同时**必须删掉 `MainForm` 构造里的
`Icon = SystemIcons.Application;`，否则窗体图标会被系统默认图标覆盖，
资源管理器里仍显示通用 exe 图标。改图标时运行 `make_icon.py` 重新生成
`app.ico`（依赖 Pillow），再重新编译即可。

## 七、编译报错速查

| 报错 | 原因与处理 |
|---|---|
| `CS1056` / `CS1002` / `CS1513` 且中文乱码 | 源码丢了 UTF-8 BOM，重新保存为 UTF-8 with BOM |
| `CS0246` 找不到类型/命名空间 | 缺 `using`，或漏了某个 `.cs` 文件 |
| `CS0160` 上一个 catch 已捕获此类型 | catch 顺序反了，派生类要写在基类前面 |
| `CS0012` 类型在未引用的程序集中定义 | 在 csproj 的 `<ItemGroup>` 里补 `<Reference>` |
| `CS0016` 无法写入输出文件 | exe 正在运行，先关掉再编译 |
| `MSB4019` / `NETSDK1045` | .NET SDK 版本太旧，装 .NET 8 |
| 找不到 `dotnet` | 按上面「装 .NET SDK」安装到 `%USERPROFILE%\.dotnet` |

## 八、与 PowerShell 版的关系

`.exe` 版逻辑与上一级的 `ChatGPT-Proxy-Engine.ps1` 完全一致，数据文件共用：

- 日志：`%LOCALAPPDATA%\ChatGPTProxyLauncher\launcher.log`
- 代理备份：`%LOCALAPPDATA%\ChatGPTProxyLauncher\internet-settings-backup.json`

所以两个版本可以混用，备份不会互相覆盖。
