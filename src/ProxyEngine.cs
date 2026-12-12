// ProxyEngine.cs
// 核心逻辑：状态检测 / 设代理 / 恢复 / 连通性探测 / Codex 配置 / 启动 ChatGPT
// 目标框架：.NET Framework 4.x（csc.exe），语言级别 C# 5
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace ChatGPTProxyLauncher
{
    /// <summary>WinINET 代理变更通知（让已运行的程序立刻感知代理变化）</summary>
    internal static class WinInet
    {
        internal const int INTERNET_OPTION_REFRESH = 37;
        internal const int INTERNET_OPTION_SETTINGS_CHANGED = 39;

        [DllImport("wininet.dll", SetLastError = true)]
        internal static extern bool InternetSetOption(IntPtr hInternet, int dwOption, IntPtr lpBuffer, int dwBufferLength);
    }

    /// <summary>一次连通性探测的结果</summary>
    internal sealed class ProbeResult
    {
        internal string Name;
        internal string Url;
        internal bool Ok;
        internal string Detail;
        internal long Ms;
    }

    /// <summary>当前环境快照，供界面渲染</summary>
    internal sealed class ProxyStatus
    {
        internal string Host;
        internal int Port;
        internal bool PortOk;

        internal bool ProxyEnableExists;
        internal int ProxyEnable;
        internal bool ProxyServerExists;
        internal string ProxyServer;
        internal bool ProxyOverrideExists;
        internal string ProxyOverride;
        internal bool ProxyIsTarget;

        internal bool BackupExists;
        internal string BackupEnable = "";

        internal bool AppFound;
        internal string AppName = "";
        internal string AppId = "";
        internal bool AppRunning;

        internal bool CodexConfigExists;
        internal int CodexRespect;   // 1 = 已启用, 0 = 未启用, -1 = 无配置文件
    }

    internal static class Engine
    {
        private const string RegSubKey = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
        private const string ProxyOverrideValue = "<local>;localhost;127.*;[::1]";

        internal static readonly string DataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ChatGPTProxyLauncher");
        internal const string DefaultHost = "127.0.0.1";
        internal const int DefaultPort = 7890;
        internal static readonly string SettingsFile = Path.Combine(DataDir, "endpoint.json");
        internal static readonly string BackupFile = Path.Combine(DataDir, "internet-settings-backup.json");
        internal static readonly string LogFile = Path.Combine(DataDir, "launcher.log");
        internal static readonly string CodexConfig = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex", "config.toml");

        // ------------------------------------------------------------ 基础设施

        internal static void EnsureDataDir()
        {
            try { Directory.CreateDirectory(DataDir); }
            catch { }
        }

        internal static void Log(string message)
        {
            string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "  " + message;
            try
            {
                EnsureDataDir();
                File.AppendAllText(LogFile, line + Environment.NewLine, new UTF8Encoding(true));
            }
            catch { }
        }

        internal static string[] ReadLogTail(int count)
        {
            try
            {
                if (!File.Exists(LogFile)) return new string[] { "(no log yet)" };
                string[] all = File.ReadAllLines(LogFile);
                if (all.Length == 0) return new string[] { "(no log yet)" };
                int skip = all.Length - count;
                if (skip < 0) skip = 0;
                string[] tail = new string[all.Length - skip];
                Array.Copy(all, skip, tail, 0, tail.Length);
                return tail;
            }
            catch (Exception ex)
            {
                return new string[] { "Failed to read log: " + ex.Message };
            }
        }

        // ------------------------------------------------------------ 端点记忆（默认 127.0.0.1:7890）

        /// <summary>读取上次使用的代理地址和端口；文件不存在或内容无效时回退到默认值。</summary>
        internal static void LoadEndpoint(out string host, out int port)
        {
            host = DefaultHost;
            port = DefaultPort;
            try
            {
                if (!File.Exists(SettingsFile)) return;
                string json = File.ReadAllText(SettingsFile);
                Dictionary<string, object> cfg = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
                if (cfg == null) return;

                object h, p;
                if (cfg.TryGetValue("Host", out h) && h != null)
                {
                    string hs = Convert.ToString(h, CultureInfo.InvariantCulture);
                    if (!string.IsNullOrWhiteSpace(hs)) host = hs.Trim();
                }
                if (cfg.TryGetValue("Port", out p) && p != null)
                {
                    int pv = Convert.ToInt32(p, CultureInfo.InvariantCulture);
                    if (pv >= 1 && pv <= 65535) port = pv;
                }
            }
            catch { }
        }

        /// <summary>记住当前代理地址和端口，下次启动自动恢复。</summary>
        internal static void SaveEndpoint(string host, int port)
        {
            if (string.IsNullOrWhiteSpace(host) || port < 1 || port > 65535) return;
            try
            {
                EnsureDataDir();
                Dictionary<string, object> cfg = new Dictionary<string, object>();
                cfg["Host"] = host.Trim();
                cfg["Port"] = port;
                string json = new JavaScriptSerializer().Serialize(cfg);
                File.WriteAllText(SettingsFile, json, new UTF8Encoding(true));
            }
            catch (Exception ex)
            {
                Log("WARN: could not remember endpoint: " + ex.Message);
            }
        }

        // ------------------------------------------------------------ 端口检测

        internal static bool TestTcp(string host, int port, int timeoutMs)
        {
            TcpClient client = new TcpClient();
            try
            {
                IAsyncResult ar = client.BeginConnect(host, port, null, null);
                if (ar.AsyncWaitHandle.WaitOne(timeoutMs))
                {
                    client.EndConnect(ar);
                    return true;
                }
                return false;
            }
            catch
            {
                return false;
            }
            finally
            {
                try { client.Close(); }
                catch { }
            }
        }

        // ------------------------------------------------------------ 注册表读写

        private static object ReadRegValue(string name)
        {
            RegistryKey k = Registry.CurrentUser.OpenSubKey(RegSubKey, false);
            if (k == null) return null;
            using (k)
            {
                return k.GetValue(name, null);
            }
        }

        private static void WriteRegValue(string name, object value, RegistryValueKind kind)
        {
            RegistryKey k = Registry.CurrentUser.OpenSubKey(RegSubKey, true);
            if (k == null) k = Registry.CurrentUser.CreateSubKey(RegSubKey);
            using (k)
            {
                k.SetValue(name, value, kind);
            }
        }

        private static void DeleteRegValue(string name)
        {
            RegistryKey k = Registry.CurrentUser.OpenSubKey(RegSubKey, true);
            if (k == null) return;
            using (k)
            {
                try { k.DeleteValue(name, false); }
                catch { }
            }
        }

        // ------------------------------------------------------------ 备份 / 恢复

        private static Dictionary<string, object> ReadBackup()
        {
            try
            {
                if (!File.Exists(BackupFile)) return null;
                string json = File.ReadAllText(BackupFile);
                JavaScriptSerializer ser = new JavaScriptSerializer();
                return ser.Deserialize<Dictionary<string, object>>(json);
            }
            catch
            {
                return null;
            }
        }

        private static Dictionary<string, object> MakeBackupEntry(object value)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["Value"] = value;
            d["Exists"] = (value != null);
            return d;
        }

        /// <summary>备份当前代理设置。已存在备份且不强制时保持原样，避免覆盖最初的原始值。</summary>
        internal static string BackupProxySettings(bool force)
        {
            EnsureDataDir();
            if (File.Exists(BackupFile) && !force)
            {
                Log("Existing proxy backup found; leaving it unchanged.");
                return "kept";
            }

            Dictionary<string, object> snap = new Dictionary<string, object>();
            snap["ProxyEnable"] = MakeBackupEntry(ReadRegValue("ProxyEnable"));
            snap["ProxyServer"] = MakeBackupEntry(ReadRegValue("ProxyServer"));
            snap["ProxyOverride"] = MakeBackupEntry(ReadRegValue("ProxyOverride"));

            JavaScriptSerializer ser = new JavaScriptSerializer();
            string json = ser.Serialize(snap);
            File.WriteAllText(BackupFile, json, new UTF8Encoding(true));
            Log("Saved original proxy settings to " + BackupFile + ".");
            return "saved";
        }

        private static void ApplyBackupEntry(Dictionary<string, object> snap, string name, RegistryValueKind kind)
        {
            object raw;
            if (!snap.TryGetValue(name, out raw))
            {
                DeleteRegValue(name);
                return;
            }
            Dictionary<string, object> entry = raw as Dictionary<string, object>;
            if (entry == null)
            {
                DeleteRegValue(name);
                return;
            }
            object existsObj;
            bool exists = entry.TryGetValue("Exists", out existsObj) && Convert.ToBoolean(existsObj);
            object value;
            entry.TryGetValue("Value", out value);

            if (!exists || value == null)
            {
                DeleteRegValue(name);
                return;
            }
            if (kind == RegistryValueKind.DWord)
                WriteRegValue(name, Convert.ToInt32(value, CultureInfo.InvariantCulture), kind);
            else
                WriteRegValue(name, Convert.ToString(value, CultureInfo.InvariantCulture), kind);
        }

        internal static void RestoreProxySettings()
        {
            Dictionary<string, object> snap = ReadBackup();
            if (snap == null)
                throw new InvalidOperationException("Backup file not found: " + BackupFile);

            ApplyBackupEntry(snap, "ProxyEnable", RegistryValueKind.DWord);
            ApplyBackupEntry(snap, "ProxyServer", RegistryValueKind.String);
            ApplyBackupEntry(snap, "ProxyOverride", RegistryValueKind.String);
            Log("Original per-user Windows proxy settings restored.");
        }

        private static string DescribeBackupEnable(Dictionary<string, object> snap)
        {
            object raw;
            if (!snap.TryGetValue("ProxyEnable", out raw)) return "no such key";
            Dictionary<string, object> entry = raw as Dictionary<string, object>;
            if (entry == null) return "no such key";
            object existsObj;
            bool exists = entry.TryGetValue("Exists", out existsObj) && Convert.ToBoolean(existsObj);
            object value;
            entry.TryGetValue("Value", out value);
            if (!exists || value == null) return "no such key";
            return Convert.ToInt32(value, CultureInfo.InvariantCulture) == 1 ? "backup: proxy ON" : "backup: proxy OFF";
        }

        // ------------------------------------------------------------ 代理设置

        internal static string BuildProxyServer(string host, int port)
        {
            return "http=" + host + ":" + port.ToString(CultureInfo.InvariantCulture)
                 + ";https=" + host + ":" + port.ToString(CultureInfo.InvariantCulture);
        }

        internal static void SetProxy(string host, int port)
        {
            string server = BuildProxyServer(host, port);
            WriteRegValue("ProxyEnable", 1, RegistryValueKind.DWord);
            WriteRegValue("ProxyServer", server, RegistryValueKind.String);
            WriteRegValue("ProxyOverride", ProxyOverrideValue, RegistryValueKind.String);
            Log("Windows per-user proxy set to " + server + ".");
        }

        internal static bool NotifyWinInet()
        {
            try
            {
                WinInet.InternetSetOption(IntPtr.Zero, WinInet.INTERNET_OPTION_SETTINGS_CHANGED, IntPtr.Zero, 0);
                WinInet.InternetSetOption(IntPtr.Zero, WinInet.INTERNET_OPTION_REFRESH, IntPtr.Zero, 0);
                Log("Sent WinINET proxy-change notifications.");
                return true;
            }
            catch (Exception ex)
            {
                Log("WARN: WinINET notify failed: " + ex.Message);
                return false;
            }
        }

        // ------------------------------------------------------------ Codex 配置

        /// <summary>在 config.toml 的 [features] 段内启用 respect_system_proxy，逐行处理避免误伤其他内容。</summary>
        internal static void EnsureCodexRespectProxy()
        {
            string dir = Path.GetDirectoryName(CodexConfig);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            string[] raw = File.Exists(CodexConfig) ? File.ReadAllLines(CodexConfig) : new string[0];
            List<string> lines = new List<string>(raw);

            Regex featuresSection = new Regex(@"^\s*\[features\]\s*(#.*)?$");
            Regex anySection = new Regex(@"^\s*\[");
            Regex keyLine = new Regex(@"^\s*respect_system_proxy\s*=");

            int start = -1;
            int end = lines.Count;
            for (int i = 0; i < lines.Count; i++)
            {
                if (featuresSection.IsMatch(lines[i])) { start = i; break; }
            }
            if (start >= 0)
            {
                for (int i = start + 1; i < lines.Count; i++)
                {
                    if (anySection.IsMatch(lines[i])) { end = i; break; }
                }
            }

            bool replaced = false;
            for (int i = 0; i < lines.Count; i++)
            {
                if (keyLine.IsMatch(lines[i]))
                {
                    lines[i] = "respect_system_proxy = true";
                    replaced = true;
                    break;
                }
            }

            if (!replaced)
            {
                if (start >= 0)
                {
                    lines.Insert(end, "respect_system_proxy = true");
                }
                else
                {
                    if (lines.Count > 0 && lines[lines.Count - 1].Trim().Length > 0) lines.Add("");
                    lines.Add("[features]");
                    lines.Add("respect_system_proxy = true");
                }
            }

            string text = string.Join("\r\n", lines.ToArray()) + "\r\n";
            if (!Regex.IsMatch(text, @"respect_system_proxy\s*=\s*true"))
                text += "\r\n[features]\r\nrespect_system_proxy = true\r\n";

            File.WriteAllText(CodexConfig, text, new UTF8Encoding(true));
            Log("Codex config updated: " + CodexConfig + ".");
        }

        internal static int GetCodexRespect()
        {
            try
            {
                if (!File.Exists(CodexConfig)) return -1;
                string text = File.ReadAllText(CodexConfig);
                if (Regex.IsMatch(text, @"(?m)^\s*respect_system_proxy\s*=\s*true")) return 1;
                return 0;
            }
            catch
            {
                return -1;
            }
        }

        // ------------------------------------------------------------ ChatGPT 应用

        private static string RunHiddenPowerShell(string script)
        {
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            ProcessStartInfo psi = new ProcessStartInfo(
                "powershell.exe",
                "-NoLogo -NoProfile -ExecutionPolicy Bypass -EncodedCommand " + encoded);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.WindowStyle = ProcessWindowStyle.Hidden;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;

            using (Process p = Process.Start(psi))
            {
                string so = p.StandardOutput.ReadToEnd();
                p.StandardError.ReadToEnd();
                if (!p.WaitForExit(25000))
                {
                    try { p.Kill(); }
                    catch { }
                    return "";
                }
                return (so ?? "").Trim();
            }
        }

        /// <summary>查找 ChatGPT 的 AppID。优先用 Shell COM 枚举 AppsFolder，失败时回退到 PowerShell。</summary>
        internal static bool FindChatGPTApp(out string name, out string appId)
        {
            name = null;
            appId = null;

            // 1) Shell COM：直接枚举 shell:AppsFolder
            try
            {
                Type t = Type.GetTypeFromProgID("Shell.Application");
                if (t != null)
                {
                    dynamic shell = Activator.CreateInstance(t);
                    dynamic folder = shell.NameSpace("shell:AppsFolder");
                    if (folder != null)
                    {
                        dynamic items = folder.Items();
                        int count = Convert.ToInt32(items.Count);
                        for (int i = 0; i < count; i++)
                        {
                            dynamic item = items.Item(i);
                            string n = Convert.ToString(item.Name);
                            if (string.IsNullOrEmpty(n)) continue;
                            if (n.IndexOf("ChatGPT", StringComparison.OrdinalIgnoreCase) < 0) continue;
                            string p = Convert.ToString(item.Path);
                            if (!string.IsNullOrEmpty(p))
                            {
                                // item.Path 可能已带 "shell:AppsFolder\" 前缀；去掉它，
                                // 交给 StartApp 统一补前缀，避免拼成双重 "shell:AppsFolder\shell:AppsFolder\"。
                                const string shellPrefix = "shell:AppsFolder\\";
                                if (p.StartsWith(shellPrefix, StringComparison.OrdinalIgnoreCase))
                                    p = p.Substring(shellPrefix.Length);
                                if (p.IndexOf('!') >= 0)
                                {
                                    name = n;
                                    appId = p;
                                    return true;
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log("Shell COM lookup failed: " + ex.Message);
            }

            // 2) 回退：PowerShell Get-StartApps，再退到 Get-AppxPackage
            try
            {
                string script =
                    "$app = Get-StartApps | Where-Object { $_.Name -match 'ChatGPT' } | Select-Object -First 1; " +
                    "if (-not $app) { " +
                    "  $pkg = Get-AppxPackage | Where-Object { $_.Name -match '^OpenAI\\.(Codex|ChatGPT)' } | Select-Object -First 1; " +
                    "  if ($pkg) { $app = [pscustomobject]@{ Name = 'ChatGPT'; AppID = ($pkg.PackageFamilyName + '!App') } } " +
                    "}; " +
                    "if ($app) { $app.Name + '|' + $app.AppID }";
                string output = RunHiddenPowerShell(script);
                if (!string.IsNullOrEmpty(output))
                {
                    int sep = output.IndexOf('|');
                    if (sep > 0)
                    {
                        string n = output.Substring(0, sep).Trim();
                        string a = output.Substring(sep + 1).Trim();
                        if (a.Length > 0)
                        {
                            name = n;
                            appId = a;
                            return true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log("Get-StartApps fallback failed: " + ex.Message);
            }

            return false;
        }

        internal static bool IsAppRunning()
        {
            try
            {
                int selfPid = Process.GetCurrentProcess().Id;
                string selfName = Process.GetCurrentProcess().ProcessName;
                foreach (Process p in Process.GetProcesses())
                {
                    try
                    {
                        // 排除启动器自身：exe 的进程名 "ChatGPT Proxy Launcher" 也含 "ChatGPT"，
                        // 否则会把它自己误判成 ChatGPT 正在运行。
                        if (p.Id == selfPid) continue;
                        if (string.Equals(p.ProcessName, selfName, StringComparison.OrdinalIgnoreCase)) continue;
                        if (Regex.IsMatch(p.ProcessName, "ChatGPT|Codex", RegexOptions.IgnoreCase))
                            return true;
                    }
                    catch { }
                }
            }
            catch { }
            return false;
        }

        /// <summary>结束正在运行的 ChatGPT 桌面客户端进程，返回结束的进程数。</summary>
        internal static int KillChatGPT()
        {
            int killed = 0;
            int selfPid = Process.GetCurrentProcess().Id;
            foreach (Process p in Process.GetProcesses())
            {
                try
                {
                    if (p.Id == selfPid) continue;
                    string n = p.ProcessName;
                    if (string.IsNullOrEmpty(n)) continue;
                    // 只针对 ChatGPT 客户端：名字含 ChatGPT，排除启动器自身（名字含 Proxy / Launcher）
                    if (n.IndexOf("ChatGPT", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (n.IndexOf("Proxy", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (n.IndexOf("Launcher", StringComparison.OrdinalIgnoreCase) >= 0) continue;

                    try { if (p.CloseMainWindow()) p.WaitForExit(2000); }
                    catch { }
                    if (!p.HasExited)
                    {
                        try { p.Kill(); } catch { }
                    }
                    killed++;
                    Log("Closed ChatGPT client process: " + n + " (PID " + p.Id + ").");
                }
                catch { }
            }
            return killed;
        }

        internal static void StartApp(string appId)
        {
            ProcessStartInfo psi = new ProcessStartInfo("explorer.exe", "shell:AppsFolder\\" + appId);
            psi.UseShellExecute = true;
            Process.Start(psi);
        }

        // ------------------------------------------------------------ 状态快照

        internal static ProxyStatus GetStatus(string host, int port)
        {
            ProxyStatus st = new ProxyStatus();
            st.Host = host;
            st.Port = port;
            st.PortOk = TestTcp(host, port, 800);

            object e = ReadRegValue("ProxyEnable");
            st.ProxyEnableExists = (e != null);
            st.ProxyEnable = st.ProxyEnableExists ? Convert.ToInt32(e, CultureInfo.InvariantCulture) : 0;

            object s = ReadRegValue("ProxyServer");
            st.ProxyServerExists = (s != null);
            st.ProxyServer = st.ProxyServerExists ? Convert.ToString(s) : "";

            object o = ReadRegValue("ProxyOverride");
            st.ProxyOverrideExists = (o != null);
            st.ProxyOverride = st.ProxyOverrideExists ? Convert.ToString(o) : "";

            st.ProxyIsTarget = st.ProxyEnableExists
                            && st.ProxyEnable == 1
                            && string.Equals(st.ProxyServer, BuildProxyServer(host, port), StringComparison.OrdinalIgnoreCase);

            Dictionary<string, object> snap = ReadBackup();
            st.BackupExists = (snap != null);
            if (snap != null) st.BackupEnable = DescribeBackupEnable(snap);

            string name, appId;
            st.AppFound = FindChatGPTApp(out name, out appId);
            st.AppName = name ?? "";
            st.AppId = appId ?? "";
            st.AppRunning = IsAppRunning();

            st.CodexConfigExists = File.Exists(CodexConfig);
            st.CodexRespect = GetCodexRespect();

            return st;
        }

        // ------------------------------------------------------------ 组合动作

        internal static void Launch(string host, int port)
        {
            Log("Launch requested for " + host + ":" + port.ToString(CultureInfo.InvariantCulture) + ".");
            if (!TestTcp(host, port, 800))
                throw new InvalidOperationException(
                    "Cannot connect to Clash at " + host + ":" + port +
                    ". Start Clash Verge Rev and confirm its Mixed/HTTP port.");
            Log("Clash listener is reachable at " + host + ":" + port + ".");

            BackupProxySettings(false);
            SetProxy(host, port);
            NotifyWinInet();
            EnsureCodexRespectProxy();

            string name, appId;
            if (!FindChatGPTApp(out name, out appId))
                throw new InvalidOperationException(
                    "No Start Menu app named ChatGPT was found. Confirm the app is installed for this Windows user.");

            Log("Launching '" + name + "' using AppID '" + appId + "'.");
            StartApp(appId);
            Log("Done.");
        }

        internal static void Restore()
        {
            RestoreProxySettings();
            NotifyWinInet();
        }

        // ------------------------------------------------------------ 连通性探测

        private static ProbeResult ProbeOne(string name, string url, string host, int port)
        {
            ProbeResult r = new ProbeResult();
            r.Name = name;
            r.Url = url;
            r.Detail = "";
            Stopwatch sw = Stopwatch.StartNew();
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Proxy = new WebProxy("http://" + host + ":" + port.ToString(CultureInfo.InvariantCulture));
                req.Timeout = 8000;
                req.ReadWriteTimeout = 8000;
                req.AllowAutoRedirect = false;
                req.UserAgent = "Mozilla/5.0 ChatGPTProxyLauncher";

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    r.Ok = true;
                    r.Detail = "HTTP " + ((int)resp.StatusCode).ToString(CultureInfo.InvariantCulture);
                }
            }
            catch (WebException wex)
            {
                if (wex.Response != null)
                {
                    // 有响应就说明代理链路是通的（403 之类也算）
                    r.Ok = true;
                    r.Detail = "HTTP " + ((int)((HttpWebResponse)wex.Response).StatusCode).ToString(CultureInfo.InvariantCulture);
                    try { wex.Response.Close(); }
                    catch { }
                }
                else
                {
                    r.Detail = wex.Message;
                }
            }
            catch (Exception ex)
            {
                r.Detail = ex.Message;
            }
            sw.Stop();
            r.Ms = sw.ElapsedMilliseconds;
            r.Detail = (r.Detail ?? "").Replace("\r", " ").Replace("\n", " ");
            return r;
        }

        internal static List<ProbeResult> Probe(string host, int port)
        {
            List<ProbeResult> list = new List<ProbeResult>();
            list.Add(ProbeOne("google", "https://www.google.com/generate_204", host, port));
            list.Add(ProbeOne("chatgpt", "https://chatgpt.com/", host, port));
            return list;
        }
    }
}
