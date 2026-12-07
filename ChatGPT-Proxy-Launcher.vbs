' ChatGPT Proxy Launcher - 无窗口启动器
' 双击即可打开图形界面，不弹出黑色命令行窗口
Option Explicit

Dim fso, shell, scriptDir, ps1, cmd
Set fso = CreateObject("Scripting.FileSystemObject")
Set shell = CreateObject("WScript.Shell")

scriptDir = fso.GetParentFolderName(WScript.ScriptFullName)
ps1 = scriptDir & "\ChatGPT-Proxy-Launcher.ps1"

If Not fso.FileExists(ps1) Then
    MsgBox "缺少界面脚本：" & vbCrLf & ps1, 16, "ChatGPT Proxy Launcher"
    WScript.Quit 1
End If

cmd = "powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File """ & ps1 & """"
' 0 = 隐藏窗口, False = 不等待
shell.Run cmd, 0, False
