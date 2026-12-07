@echo off
setlocal enabledelayedexpansion
cd /d "%~dp0"

echo ============================================================
echo  ChatGPT Proxy Launcher  -  EXE 编译脚本
echo ============================================================
echo.

set "SRCDIR=%~dp0src"
set "OUTEXE=%~dp0ChatGPT Proxy Launcher.exe"

rem ---------- 1. 定位 dotnet SDK ----------
rem 用 .NET SDK 编译 net48 目标：产物是几百 KB 的 .NET Framework 4.8 exe，
rem Windows 10/11 自带运行时，拷到任何机器都能直接运行，不需要装 .NET 8。
set "DOTNET="
if exist "%USERPROFILE%\.dotnet\dotnet.exe" set "DOTNET=%USERPROFILE%\.dotnet\dotnet.exe"
if not defined DOTNET (
    where dotnet >nul 2>&1 && set "DOTNET=dotnet"
)

if not defined DOTNET (
    echo [错误] 找不到 .NET SDK
    echo.
    echo 本项目用 .NET SDK 编译。可用以下任一方式安装（都不需要管理员权限）：
    echo.
    echo   方式一：装到用户目录
    echo     powershell -c "iwr https://dot.net/v1/dotnet-install.ps1 -OutFile $env:TEMP\di.ps1; & $env:TEMP\di.ps1 -Channel 8.0 -InstallDir $env:USERPROFILE\.dotnet"
    echo.
    echo   方式二：装 .NET 8 SDK
    echo     https://dotnet.microsoft.com/download/dotnet/8.0
    echo.
    pause
    exit /b 1
)
echo [1/4] 编译器: %DOTNET%

rem ---------- 2. 检查源码 ----------
set "MISSING="
if not exist "%SRCDIR%\Program.cs"                set "MISSING=!MISSING! src\Program.cs"
if not exist "%SRCDIR%\MainForm.cs"               set "MISSING=!MISSING! src\MainForm.cs"
if not exist "%SRCDIR%\ProxyEngine.cs"            set "MISSING=!MISSING! src\ProxyEngine.cs"
if not exist "%SRCDIR%\app.manifest"              set "MISSING=!MISSING! src\app.manifest"
if not exist "%SRCDIR%\ChatGPTProxyLauncher.csproj" set "MISSING=!MISSING! src\ChatGPTProxyLauncher.csproj"

if defined MISSING (
    echo [错误] 缺少以下文件:%MISSING%
    echo.
    echo 请确认 src 目录完整，且与本脚本在同一层级。
    pause
    exit /b 1
)
echo [2/4] 源码文件齐全

rem ---------- 3. 编译 ----------
echo [3/4] 正在编译...

tasklist /fi "imagename eq ChatGPT Proxy Launcher.exe" 2>nul | find /i "ChatGPT Proxy Launcher.exe" >nul
if not errorlevel 1 (
    echo.
    echo [错误] ChatGPT Proxy Launcher.exe 正在运行，无法覆盖。
    echo 请先关闭它再重新编译。
    echo.
    pause
    exit /b 1
)

"%DOTNET%" build "%SRCDIR%\ChatGPTProxyLauncher.csproj" -c Release -v minimal
set "RC=%ERRORLEVEL%"
echo.

if not "%RC%"=="0" (
    echo [失败] 编译出错，错误码 %RC%
    echo.
    echo 上方以 "error CSxxxx" 开头的行就是具体错误。
    echo 常见原因：
    echo   - CS1056 / CS1002 / CS1513 语法错误：源码被编辑器改坏
    echo   - CS0246 找不到类型：某个 .cs 文件缺失，或 using 被删
    echo   - CS0016 无法写入：exe 正在运行，或目标目录无权限
    echo   - NETSDK1045 / MSB4019：.NET SDK 版本太旧，装 .NET 8 即可
    echo.
    pause
    exit /b %RC%
)

rem ---------- 4. 复制产物 ----------
set "BUILT=%SRCDIR%\bin\Release\ChatGPT Proxy Launcher.exe"
if not exist "%BUILT%" (
    echo [失败] 编译器返回成功，但没有生成 exe
    pause
    exit /b 1
)

copy /y "%BUILT%" "%OUTEXE%" >nul
if not exist "%OUTEXE%" (
    echo [失败] 无法复制到 %OUTEXE%
    pause
    exit /b 1
)

for %%F in ("%OUTEXE%") do set "SIZE=%%~zF"
echo [4/4] 编译成功
echo.
echo   输出文件: %OUTEXE%
echo   文件大小: %SIZE% 字节
echo   目标框架: .NET Framework 4.8（Windows 10/11 自带，无需安装运行时）
echo.
echo ============================================================
echo  下一步
echo ============================================================
echo   1. 先跑自检（只读状态 + 探测连通性，不改动任何设置）：
echo        "ChatGPT Proxy Launcher.exe" --selftest
echo.
echo   2. 自检通过后，直接双击 exe 打开图形界面。
echo.
echo   说明：exe 已包含全部逻辑，不再需要 .vbs / .ps1 / .bat。
echo         建议右键 exe -^> 发送到 -^> 桌面快捷方式，或固定到任务栏。
echo.

choice /c YN /n /m "现在运行自检吗? [Y/N] "
if errorlevel 2 goto :end
if errorlevel 1 (
    echo.
    echo 正在自检，请稍候...
    start "" /wait "%OUTEXE%" --selftest
    echo.
    echo 自检结果同时写入了: %TEMP%\cgpl-exe-selftest.txt
)

:end
endlocal
exit /b 0
