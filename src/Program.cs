// Program.cs
// 入口 + 自检模式
using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace ChatGPTProxyLauncher
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += OnThreadException;
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

            // --selftest：不弹界面，只做一次状态快照 + 连通性探测，结果写到临时文件后退出。
            // 编译完可以先跑这个确认逻辑正常，再打开界面。
            if (args != null && args.Length > 0
                && string.Equals(args[0], "--selftest", StringComparison.OrdinalIgnoreCase))
            {
                SelfTest.Run();
                return;
            }

            Application.Run(new MainForm());
        }

        private static void OnThreadException(object sender, System.Threading.ThreadExceptionEventArgs e)
        {
            MessageBox.Show("发生未处理的错误：\r\n\r\n" + e.Exception.Message,
                "ChatGPT Proxy Launcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            try
            {
                Exception ex = e.ExceptionObject as Exception;
                if (ex != null)
                    Engine.Log("FATAL: " + ex.ToString());
            }
            catch { }
        }
    }

    internal static class SelfTest
    {
        internal static void Run()
        {
            StringBuilder sb = new StringBuilder();
            string host;
            int port;
            Engine.LoadEndpoint(out host, out port);
            try
            {
                ProxyStatus st = Engine.GetStatus(host, port);
                sb.AppendLine("=== STATUS ===");
                sb.AppendLine("Endpoint      = " + host + ":" + port);
                sb.AppendLine("PortOk        = " + st.PortOk);
                sb.AppendLine("ProxyEnable   = " + st.ProxyEnable + " (exists=" + st.ProxyEnableExists + ")");
                sb.AppendLine("ProxyServer   = " + st.ProxyServer);
                sb.AppendLine("ProxyIsTarget = " + st.ProxyIsTarget);
                sb.AppendLine("BackupExists  = " + st.BackupExists + "  " + st.BackupEnable);
                sb.AppendLine("AppFound      = " + st.AppFound + "  " + st.AppName + " / " + st.AppId);
                sb.AppendLine("AppRunning    = " + st.AppRunning);
                sb.AppendLine("CodexConfig   = " + st.CodexConfigExists + "  respect=" + st.CodexRespect);

                sb.AppendLine();
                sb.AppendLine("=== PROBE ===");
                foreach (ProbeResult pr in Engine.Probe(host, port))
                {
                    sb.AppendLine((pr.Ok ? "[OK]   " : "[FAIL] ") + pr.Url + "  " + pr.Detail + "  " + pr.Ms + "ms");
                }

                sb.AppendLine();
                sb.AppendLine("SELFTEST RESULT = OK");
            }
            catch (Exception ex)
            {
                sb.AppendLine();
                sb.AppendLine("SELFTEST RESULT = FAIL");
                sb.AppendLine(ex.ToString());
            }

            string outPath = Path.Combine(Path.GetTempPath(), "cgpl-exe-selftest.txt");
            try { File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(true)); }
            catch { }

            // winexe 没有控制台，顺手弹个框告知结果位置
            MessageBox.Show(sb.ToString() + "\r\n结果已写入：\r\n" + outPath,
                "ChatGPT Proxy Launcher 自检", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
