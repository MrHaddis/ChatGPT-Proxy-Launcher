// MainForm.cs
// 图形界面：代理状态检测 / 一键启动 / 一键恢复 / 连通性测试
// 视觉：深色科技风（圆角卡片 / 网格背景 / 发光状态点 / 渐变霓虹按钮）
// 语言级别严格限制在 C# 5（.NET Framework 自带 csc.exe 只支持到 C# 5）
// 因此不使用：$"" 插值、?. 、nameof、内联 out、表达式体成员、auto-property 初始化器
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace ChatGPTProxyLauncher
{
    // ================================================================ 主题配色
    internal static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(10, 14, 23);
        public static readonly Color HeaderTop = Color.FromArgb(12, 31, 48);
        public static readonly Color HeaderBottom = Color.FromArgb(8, 15, 26);
        public static readonly Color Card = Color.FromArgb(16, 24, 39);
        public static readonly Color Field = Color.FromArgb(11, 17, 28);
        public static readonly Color LogBg = Color.FromArgb(8, 13, 22);
        public static readonly Color Muted = Color.FromArgb(124, 141, 165);
        public static readonly Color Text = Color.FromArgb(215, 227, 244);
        public static readonly Color Border = Color.FromArgb(32, 47, 68);
        public static readonly Color Green = Color.FromArgb(0, 229, 160);
        public static readonly Color Red = Color.FromArgb(255, 77, 106);
        public static readonly Color Amber = Color.FromArgb(255, 184, 77);
        public static readonly Color Gray = Color.FromArgb(108, 126, 150);
        public static readonly Color Brand = Color.FromArgb(0, 212, 168);
        public static readonly Color Cyan = Color.FromArgb(34, 211, 238);
        public static readonly Color Grid = Color.FromArgb(16, 26, 40);
    }

    // ================================================================ 圆角卡片
    internal class RoundedPanel : Panel
    {
        public int Radius = 10;
        public Color BorderColor = Theme.Border;
        public bool DrawBorder = true;

        public RoundedPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            using (GraphicsPath path = Path(r, Radius))
            {
                using (SolidBrush brush = new SolidBrush(BackColor)) g.FillPath(brush, path);
                if (DrawBorder)
                    using (Pen pen = new Pen(BorderColor)) g.DrawPath(pen, path);
            }
        }

        internal static GraphicsPath Path(Rectangle r, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            if (d <= 0) { path.AddRectangle(r); return path; }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    // ================================================================ 顶栏（渐变 + 网格）
    internal sealed class HeaderPanel : Panel
    {
        public string Clock = "";

        public HeaderPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle r = ClientRectangle;

            using (LinearGradientBrush b = new LinearGradientBrush(
                new Point(0, 0), new Point(r.Width, r.Height), Theme.HeaderTop, Theme.HeaderBottom))
                g.FillRectangle(b, r);

            float s = g.DpiX / 96f;
            if (s < 0.5f) s = 1f;

            int step = (int)Math.Round(22f * s);
            if (step < 8) step = 22;
            using (Pen p = new Pen(Color.FromArgb(14, 42, 62)))
            {
                for (int x = 0; x < r.Width; x += step) g.DrawLine(p, x, 0, x, r.Height);
                for (int y = 0; y < r.Height; y += step) g.DrawLine(p, 0, y, r.Width, y);
            }

            int bar = Math.Max(2, (int)Math.Round(4f * s));
            using (LinearGradientBrush b2 = new LinearGradientBrush(
                new Point(0, 0), new Point(0, r.Height), Theme.Green, Theme.Cyan))
                g.FillRectangle(b2, 0, 0, bar, r.Height);

            // 顶栏文字直接绘制，不走 Label：DPI 缩放下 Label 的 AutoSize/高度度量会裁掉下半行
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            using (Font f1 = new Font("Segoe UI", 15f * s, FontStyle.Bold))
            using (SolidBrush br1 = new SolidBrush(Color.FromArgb(232, 251, 255)))
                g.DrawString("CHATGPT  PROXY", f1, br1, 20f * s, 11f * s);

            using (Font f2 = new Font("Microsoft YaHei UI", 8f * s))
            using (SolidBrush br2 = new SolidBrush(Color.FromArgb(110, 142, 166)))
                g.DrawString("本地代理控制台  ·  CLASH VERGE REV", f2, br2, 21f * s, 44f * s);

            Rectangle badge = new Rectangle((int)Math.Round(458f * s), (int)Math.Round(18f * s),
                                            (int)Math.Round(144f * s), (int)Math.Round(30f * s));
            using (GraphicsPath path = RoundedPanel.Path(badge, (int)Math.Round(15f * s)))
            {
                using (SolidBrush br3 = new SolidBrush(Color.FromArgb(12, 38, 48))) g.FillPath(br3, path);
                using (Pen pen = new Pen(Color.FromArgb(0, 140, 125))) g.DrawPath(pen, path);
            }
            using (Font f3 = new Font("Consolas", 8.5f * s, FontStyle.Bold))
            using (SolidBrush br4 = new SolidBrush(Theme.Green))
                g.DrawString("●  LIVE", f3, br4, 472f * s, 25f * s);

            using (Font f4 = new Font("Consolas", 8f * s))
            using (SolidBrush br5 = new SolidBrush(Color.FromArgb(110, 142, 166)))
                g.DrawString(Clock, f4, br5, 506f * s, 50f * s);

            using (SolidBrush br6 = new SolidBrush(Color.FromArgb(120, 0, 212, 168)))
                g.FillRectangle(br6, 0, r.Height - 1, r.Width, 1);
        }
    }

    // ================================================================ 自绘标题栏（去掉系统白色标题条）
    internal sealed class TitleBarPanel : Panel
    {
        [DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(
            IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        private const uint WM_NCLBUTTONDOWN = 0x00A1;
        private const int HTCAPTION = 2;

        private bool _hoverMin, _hoverClose;

        public TitleBarPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer, true);
        }

        // 子控件会吃掉 WM_NCHITTEST，主窗体的 HTCAPTION 判断收不到。
        // 这里用标准做法：按下时释放鼠标捕获并发 WM_NCLBUTTONDOWN(HTCAPTION) 让系统接管拖动。
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (Zone(e.X, e.Y) != 0) return;   // 最小化/关闭按钮区域不拖动
            Form f = FindForm();
            if (f == null) return;
            ReleaseCapture();
            // 必须发给顶层窗体：子窗口收到 HTCAPTION 只会移动自己，不会移动整个窗口
            SendMessage(f.Handle, WM_NCLBUTTONDOWN, new IntPtr(HTCAPTION), IntPtr.Zero);
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle r = ClientRectangle;
            using (SolidBrush b = new SolidBrush(Color.FromArgb(7, 12, 20))) g.FillRectangle(b, r);

            float s = g.DpiX / 96f;
            if (s < 0.5f) s = 1f;
            using (SolidBrush br = new SolidBrush(Color.FromArgb(24, 38, 56)))
                g.FillRectangle(br, 0, r.Height - 1, r.Width, 1);

            int ico = Math.Max(8, (int)Math.Round(10f * s));
            using (GraphicsPath p = RoundedPanel.Path(
                new Rectangle((int)Math.Round(10f * s), (int)Math.Round(11f * s), ico, ico),
                Math.Max(2, (int)Math.Round(2f * s))))
            using (SolidBrush b2 = new SolidBrush(Theme.Green))
                g.FillPath(b2, p);

            using (Font f = new Font("Segoe UI", 9f * s))
            using (SolidBrush b3 = new SolidBrush(Color.FromArgb(143, 166, 190)))
                g.DrawString("ChatGPT Proxy Launcher", f, b3, 26f * s, 7f * s);

            int minX = (int)Math.Round(540f * s), closeX = (int)Math.Round(580f * s);
            int bw = (int)Math.Round(36f * s), bh = (int)Math.Round(32f * s);
            if (_hoverMin)
                using (SolidBrush b4 = new SolidBrush(Color.FromArgb(30, 45, 64)))
                    g.FillRectangle(b4, minX, 0, bw, bh);
            if (_hoverClose)
                using (SolidBrush b5 = new SolidBrush(Color.FromArgb(200, 50, 70)))
                    g.FillRectangle(b5, closeX, 0, bw, bh);

            using (Pen pen = new Pen(Color.FromArgb(120, 140, 165), Math.Max(1f, s)))
            {
                g.DrawLine(pen, minX + bw / 2 - 5, bh / 2 + 1, minX + bw / 2 + 5, bh / 2 + 1);
                g.DrawLine(pen, closeX + bw / 2 - 5, bh / 2 - 5, closeX + bw / 2 + 5, bh / 2 + 5);
                g.DrawLine(pen, closeX + bw / 2 + 5, bh / 2 - 5, closeX + bw / 2 - 5, bh / 2 + 5);
            }
        }

        private int Zone(int x, int y)
        {
            float s = Width / 620f;
            if (y > 32f * s) return 0;
            if (x >= 540f * s && x < 576f * s) return 1;
            if (x >= 580f * s && x < 616f * s) return 2;
            return 0;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int z = Zone(e.X, e.Y);
            bool hm = z == 1, hc = z == 2;
            if (hm != _hoverMin || hc != _hoverClose)
            {
                _hoverMin = hm; _hoverClose = hc; Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hoverMin = false; _hoverClose = false; Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            int z = Zone(e.X, e.Y);
            Form f = FindForm();
            if (z == 1 && f != null) { f.WindowState = FormWindowState.Minimized; return; }
            if (z == 2 && f != null) { f.Close(); return; }
            base.OnMouseClick(e);
        }
    }

    // ================================================================ 发光状态点
    internal sealed class StatusDot : Control
    {
        public StatusDot()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // 透明自绘控件必须自己清背景，否则重绘时旧帧残留、发光的圆点会变成方块
            Color bg = Parent != null ? Parent.BackColor : Theme.Bg;
            using (SolidBrush b = new SolidBrush(bg)) e.Graphics.FillRectangle(b, ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = g.DpiX / 96f;
            if (s < 0.5f) s = 1f;
            int cx = Width / 2, cy = Height / 2;
            Color c = ForeColor;

            for (int i = 3; i >= 1; i--)
            {
                int d = (int)Math.Round((6 + i * 4) * s);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(12 * i, c)))
                    g.FillEllipse(b, cx - d / 2, cy - d / 2, d, d);
            }

            int core = Math.Max(4, (int)Math.Round(9f * s));
            using (SolidBrush b = new SolidBrush(c))
                g.FillEllipse(b, cx - core / 2, cy - core / 2, core, core);
            using (SolidBrush b = new SolidBrush(Color.FromArgb(150, 255, 255, 255)))
                g.FillEllipse(b, cx - core / 2 + 1, cy - core / 2 + 1,
                              Math.Max(1, core / 4), Math.Max(1, core / 4));
        }

        protected override void OnForeColorChanged(EventArgs e)
        {
            base.OnForeColorChanged(e);
            Invalidate();
        }
    }

    // ================================================================ 霓虹按钮
    internal sealed class NeonButton : Button
    {
        public bool Primary = false;
        public bool Danger = false;
        private bool _hover = false;

        public NeonButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true; Invalidate(); base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false; Invalidate(); base.OnMouseLeave(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            Color c1, c2, border;

            if (!Enabled)
            {
                c1 = Color.FromArgb(32, 42, 57);
                c2 = Color.FromArgb(26, 35, 49);
                border = Color.FromArgb(45, 56, 72);
            }
            else if (Primary)
            {
                c1 = _hover ? Color.FromArgb(0, 236, 194) : Color.FromArgb(0, 212, 168);
                c2 = _hover ? Color.FromArgb(0, 198, 212) : Color.FromArgb(0, 160, 185);
                border = _hover ? Color.FromArgb(140, 255, 240) : Color.FromArgb(80, 230, 205);
            }
            else
            {
                c1 = _hover ? Color.FromArgb(30, 46, 68) : Color.FromArgb(21, 32, 49);
                c2 = _hover ? Color.FromArgb(24, 38, 58) : Color.FromArgb(17, 26, 41);
                border = Danger
                    ? (_hover ? Color.FromArgb(255, 100, 125) : Color.FromArgb(96, 48, 62))
                    : (_hover ? Color.FromArgb(60, 140, 170) : Color.FromArgb(38, 54, 76));
            }

            using (GraphicsPath path = RoundedPanel.Path(r, Primary ? 9 : 7))
            {
                using (LinearGradientBrush brush = new LinearGradientBrush(
                    new Point(0, 0), new Point(r.Width, r.Height), c1, c2))
                    g.FillPath(brush, path);
                using (Pen pen = new Pen(border, Primary && _hover ? 2f : 1f))
                    g.DrawPath(pen, path);
                if (Primary && Enabled)
                    using (Pen hi = new Pen(Color.FromArgb(55, 255, 255, 255), 1f))
                        g.DrawLine(hi, 12, 1, Width - 13, 1);
            }

            Color fg;
            if (!Enabled) fg = Color.FromArgb(90, 104, 124);
            else if (Primary) fg = Color.White;
            else if (Danger) fg = _hover ? Color.FromArgb(255, 150, 170) : Color.FromArgb(255, 122, 138);
            else fg = _hover ? Color.FromArgb(228, 242, 255) : Color.FromArgb(186, 205, 228);

            TextRenderer.DrawText(g, Text, Font, ClientRectangle, fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }
    }

    // ================================================================ 深色复选框
    internal sealed class NeonCheckBox : Control
    {
        private bool _checked = false;
        private bool _hover = false;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked == value) return;
                _checked = value;
                Invalidate();
            }
        }

        public event EventHandler CheckedChanged;

        public NeonCheckBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer, true);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true; Invalidate(); base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false; Invalidate(); base.OnMouseLeave(e);
        }

        protected override void OnClick(EventArgs e)
        {
            Checked = !Checked;
            if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            base.OnClick(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // 同上：不清背景会造成多次刷新后文字叠加成残影
            Color bg = Parent != null ? Parent.BackColor : Theme.Bg;
            using (SolidBrush b = new SolidBrush(bg)) e.Graphics.FillRectangle(b, ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = g.DpiX / 96f;
            if (s < 0.5f) s = 1f;
            int box = Math.Max(10, (int)Math.Round(14f * s));
            int y = (Height - box) / 2;
            Rectangle r = new Rectangle(0, y, box - 1, box - 1);

            using (GraphicsPath path = RoundedPanel.Path(r, Math.Max(2, (int)Math.Round(3f * s))))
            {
                if (_checked)
                {
                    using (LinearGradientBrush br = new LinearGradientBrush(
                        new Point(0, y), new Point(box, y + box), Theme.Green, Theme.Cyan))
                        g.FillPath(br, path);
                    using (Pen p = new Pen(Color.FromArgb(160, 255, 255, 255))) g.DrawPath(p, path);
                }
                else
                {
                    using (SolidBrush br = new SolidBrush(Theme.Field)) g.FillPath(br, path);
                    using (Pen p = new Pen(_hover ? Color.FromArgb(70, 150, 180) : Color.FromArgb(52, 70, 96)))
                        g.DrawPath(p, path);
                }
            }

            if (_checked)
            {
                using (Pen p = new Pen(Color.White, Math.Max(1.5f, 2f * s)))
                {
                    p.LineJoin = LineJoin.Round;
                    g.DrawLines(p, new Point[] {
                        new Point((int)Math.Round(3f * s), y + box / 2),
                        new Point((int)Math.Round(6f * s), y + (int)Math.Round(10f * s)),
                        new Point(box - (int)Math.Round(3f * s), y + (int)Math.Round(4f * s))
                    });
                }
            }

            TextRenderer.DrawText(g, Text, Font,
                new Rectangle(box + (int)Math.Round(8f * s), 0, Width - box - (int)Math.Round(8f * s), Height),
                _hover ? Theme.Text : Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPadding);
        }
    }

    // ================================================================ 输入字段容器
    internal sealed class DarkField : Panel
    {
        public int Radius = 6;

        public DarkField()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer, true);
            BackColor = Theme.Field;
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            using (GraphicsPath path = RoundedPanel.Path(r, Radius))
            {
                using (SolidBrush brush = new SolidBrush(BackColor)) g.FillPath(brush, path);
                using (Pen pen = new Pen(Color.FromArgb(44, 64, 90))) g.DrawPath(pen, path);
            }
        }
    }

    // ================================================================ 主窗体
    internal sealed class MainForm : Form
    {
        // ---- 状态行控件
        private StatusDot _dotPort, _dotProxy, _dotApp, _dotCodex, _dotBackup;
        private Label _valPort, _valProxy, _valApp, _valCodex, _valBackup;

        // ---- 输入 / 操作控件
        private TextBox _txtHost, _txtPort;
        private NeonButton _btnLaunch, _btnRestore, _btnRefresh, _btnProbe, _btnLog, _btnFolder, _btnKill;
        private NeonCheckBox _chkAuto, _chkClose;
        private Label _lblMsg;
        private HeaderPanel _header;
        private TextBox _txtLog;

        private System.Windows.Forms.Timer _timer;
        private System.Windows.Forms.Timer _clockTimer;
        private bool _busy;

        // ---- DPI 缩放因子
        // 不用 WinForms 的 AutoScaleMode.Dpi：在 .NET Framework + 150% 缩放下它会放大控件
        // 却不同步放大窗体，导致右侧和下方被裁掉。这里改为手动换算，逻辑像素按 96 DPI 设计。
        private float _s = 1f;

        private Point P(int x, int y)
        {
            return new Point((int)Math.Round(x * _s), (int)Math.Round(y * _s));
        }

        private Size S(int w, int h)
        {
            return new Size((int)Math.Round(w * _s), (int)Math.Round(h * _s));
        }

        private Font F(string family, float size)
        {
            return new Font(family, size * _s);
        }

        private Font F(string family, float size, FontStyle style)
        {
            return new Font(family, size * _s, style);
        }

        // ---- 兼容原有逻辑引用的颜色别名
        private static readonly Color ColBg = Theme.Bg;
        private static readonly Color ColHeader = Theme.HeaderTop;
        private static readonly Color ColCard = Theme.Card;
        private static readonly Color ColMuted = Theme.Muted;
        private static readonly Color ColText = Theme.Text;
        private static readonly Color ColBorder = Theme.Border;
        private static readonly Color ColGreen = Theme.Green;
        private static readonly Color ColRed = Theme.Red;
        private static readonly Color ColAmber = Theme.Amber;
        private static readonly Color ColGray = Theme.Gray;
        private static readonly Color ColBrand = Theme.Brand;

        internal MainForm()
        {
            // 先取当前 DPI，再决定缩放因子；必须在设置 ClientSize 之前
            using (Graphics g0 = CreateGraphics())
            {
                _s = g0.DpiX / 96f;
                if (_s < 0.5f) _s = 1f;
            }

            // 默认 127.0.0.1:7890；如果上次改过端口/地址，自动恢复上次的值
            string initialHost;
            int initialPort;
            Engine.LoadEndpoint(out initialHost, out initialPort);

            Text = "ChatGPT Proxy Launcher";
            ClientSize = S(620, 672);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = ColBg;
            Font = F("Microsoft YaHei UI", 9F);
            AutoScaleMode = AutoScaleMode.None;
            // 图标由 csproj 的 ApplicationIcon 嵌入， here 不再覆盖为系统默认图标

            BuildHeader();
            BuildStatusCard();
            BuildEndpointRow(initialHost, initialPort);
            // 端口/地址一改动就记住，下次打开仍是上次填写的值
            _txtPort.TextChanged += OnEndpointChanged;
            _txtHost.TextChanged += OnEndpointChanged;
            BuildButtons();
            BuildOptions();
            BuildLog();

            // 去掉系统标题栏后，自建标题栏并整体下移 32 逻辑像素
            int shift = P(0, 32).Y;
            foreach (Control c in Controls) c.Top += shift;
            TitleBarPanel bar = new TitleBarPanel();
            bar.Location = P(0, 0);
            bar.Size = S(620, 32);
            Controls.Add(bar);

            // 构造期 TextChanged 已把光标推到文本中间，窄框会因此向左滚动、只露出末几位。
            _txtPort.SelectionStart = 0;
            _txtPort.SelectionLength = 0;
            _txtPort.ScrollToCaret();
            _txtHost.SelectionStart = 0;
            _txtHost.SelectionLength = 0;
            _txtHost.ScrollToCaret();

            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = 10000;
            _timer.Tick += OnTimerTick;
            _timer.Start();

            _clockTimer = new System.Windows.Forms.Timer();
            _clockTimer.Interval = 1000;
            _clockTimer.Tick += OnClockTick;
            _clockTimer.Start();

            Shown += OnFormShown;
            FormClosing += OnFormClosing;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            // 手动 DPI 缩放 + 无边框组合下，StartPosition=CenterScreen 会把位置算错
            // （4K 屏实测落在 456,456）。按窗体实际物理尺寸重新居中。
            Rectangle wa = Screen.FromHandle(Handle).WorkingArea;
            Left = wa.Left + (wa.Width - Width) / 2;
            Top = wa.Top + (wa.Height - Height) / 2;
        }

        /// <summary>无边框窗体的拖动区：标题栏除最小化/关闭按钮外都当作标题栏。</summary>
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0084) // WM_NCHITTEST
            {
                long lp = m.LParam.ToInt64();
                int x = (int)(lp & 0xFFFF);
                int y = (int)((lp >> 16) & 0xFFFF);
                if (x > 32767) x -= 65536;
                if (y > 32767) y -= 65536;
                Point pt = PointToClient(new Point(x, y));
                float s = Width / 620f;
                if (pt.Y >= 0 && pt.Y < 32f * s &&
                    !(pt.X >= 540f * s && pt.X < 616f * s))
                {
                    m.Result = new IntPtr(2); // HTCAPTION
                    return;
                }
            }
            base.WndProc(ref m);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
            Graphics g = e.Graphics;
            int step = (int)Math.Round(28f * _s);
            if (step < 8) step = 28;
            using (Pen p = new Pen(Theme.Grid))
            {
                for (int x = 0; x < Width; x += step) g.DrawLine(p, x, 0, x, Height);
                for (int y = 0; y < Height; y += step) g.DrawLine(p, 0, y, Width, y);
            }
            int glow = (int)Math.Round(170f * _s);
            using (LinearGradientBrush b = new LinearGradientBrush(
                new Point(0, Height), new Point(0, Height - glow),
                Color.FromArgb(26, 0, 170, 150), Color.Transparent))
                g.FillRectangle(b, 0, Height - glow, Width, glow);
        }

        // ============================================================== 构建 UI

        private void BuildHeader()
        {
            _header = new HeaderPanel();
            _header.Location = P(0, 0);
            _header.Size = S(620, 72);
            _header.Clock = DateTime.Now.ToString("HH:mm:ss");
            Controls.Add(_header);
        }

        private void AddStatusRow(Panel card, int y, string title, out StatusDot dot, out Label value)
        {
            dot = new StatusDot();
            dot.Location = P(18, y);
            dot.Size = S(18, 18);
            dot.ForeColor = Theme.Gray;
            card.Controls.Add(dot);

            Label lbl = new Label();
            lbl.Text = title;
            lbl.ForeColor = Theme.Muted;
            lbl.Font = F("Microsoft YaHei UI", 9F);
            lbl.Location = P(44, y + 1);
            lbl.Size = S(158, 20);
            lbl.TextAlign = ContentAlignment.MiddleLeft;
            lbl.BackColor = Color.Transparent;
            card.Controls.Add(lbl);

            value = new Label();
            value.Text = "检测中…";
            value.ForeColor = Theme.Text;
            value.Font = F("Microsoft YaHei UI", 9F);
            value.Location = P(206, y + 1);
            value.Size = S(358, 20);
            value.TextAlign = ContentAlignment.MiddleLeft;
            value.AutoEllipsis = true;
            value.BackColor = Color.Transparent;
            card.Controls.Add(value);
        }

        private void BuildStatusCard()
        {
            RoundedPanel card = new RoundedPanel();
            card.Location = P(18, 86);
            card.Size = S(584, 170);
            card.BackColor = Theme.Card;
            card.Radius = 10;
            Controls.Add(card);

            Label cap = new Label();
            cap.Text = "SYSTEM STATUS";
            cap.ForeColor = Theme.Green;
            cap.Font = F("Consolas", 8.5F, FontStyle.Bold);
            cap.Location = P(18, 12);
            cap.AutoSize = true;
            cap.BackColor = Color.Transparent;
            card.Controls.Add(cap);

            Label cnt = new Label();
            cnt.Text = "05 CHECKS";
            cnt.ForeColor = Color.FromArgb(88, 108, 135);
            cnt.Font = F("Consolas", 8F);
            cnt.Location = P(478, 12);
            cnt.AutoSize = true;
            cnt.BackColor = Color.Transparent;
            card.Controls.Add(cnt);

            Panel line = new Panel();
            line.Location = P(18, 34);
            line.Size = S(548, 1);
            line.BackColor = Theme.Border;
            card.Controls.Add(line);

            // C# 5 不支持内联 out，必须先声明再传入
            StatusDot d;
            Label v;

            AddStatusRow(card, 40, "Clash 代理端口", out d, out v);
            _dotPort = d; _valPort = v;

            AddStatusRow(card, 66, "系统代理", out d, out v);
            _dotProxy = d; _valProxy = v;

            AddStatusRow(card, 92, "ChatGPT 应用", out d, out v);
            _dotApp = d; _valApp = v;

            AddStatusRow(card, 118, "Codex 遵循系统代理", out d, out v);
            _dotCodex = d; _valCodex = v;

            AddStatusRow(card, 144, "原始代理备份", out d, out v);
            _dotBackup = d; _valBackup = v;
        }

        private TextBox MakeField(Panel parent, int x, int y, int w, int h, string text)
        {
            DarkField f = new DarkField();
            f.Location = P(x, y);
            f.Size = S(w, h);
            f.Radius = 6;
            parent.Controls.Add(f);

            TextBox t = new TextBox();
            t.Text = text;
            t.BorderStyle = BorderStyle.None;
            t.Location = P(9, 5);
            t.Size = S(w - 18, h - 10);
            t.BackColor = Theme.Field;
            t.ForeColor = Theme.Text;
            t.Font = F("Consolas", 9F);
            t.TabStop = false;
            f.Controls.Add(t);
            return t;
        }

        private void BuildEndpointRow(string host, int port)
        {
            RoundedPanel ep = new RoundedPanel();
            ep.Location = P(18, 266);
            ep.Size = S(584, 56);
            ep.BackColor = Theme.Card;
            ep.Radius = 9;
            Controls.Add(ep);

            Label lblPort = new Label();
            lblPort.Text = "HOST";
            lblPort.ForeColor = Color.FromArgb(88, 108, 135);
            lblPort.Font = F("Consolas", 8.5F, FontStyle.Bold);
            lblPort.Location = P(18, 19);
            lblPort.AutoSize = true;
            lblPort.BackColor = Color.Transparent;
            ep.Controls.Add(lblPort);
            _txtHost = MakeField(ep, 62, 12, 136, 30, host);

            Label lblHost = new Label();
            lblHost.Text = "PORT";
            lblHost.ForeColor = Color.FromArgb(88, 108, 135);
            lblHost.Font = F("Consolas", 8.5F, FontStyle.Bold);
            lblHost.Location = P(212, 19);
            lblHost.AutoSize = true;
            lblHost.BackColor = Color.Transparent;
            ep.Controls.Add(lblHost);
            _txtPort = MakeField(ep, 254, 12, 96, 30, port.ToString(CultureInfo.InvariantCulture));

            Label hint = new Label();
            hint.Text = "端口需与 Clash 端口一致";
            hint.ForeColor = Color.FromArgb(108, 126, 150);
            hint.Font = F("Microsoft YaHei UI", 8F);
            hint.Location = P(364, 18);
            hint.Size = S(202, 20);
            hint.TextAlign = ContentAlignment.MiddleRight;
            hint.AutoEllipsis = true;
            hint.BackColor = Color.Transparent;
            ep.Controls.Add(hint);
        }

        private NeonButton MakeNeonButton(string text, int x, int y, int w, int h, bool primary)
        {
            NeonButton b = new NeonButton();
            b.Text = text;
            b.Location = P(x, y);
            b.Size = S(w, h);
            b.Font = F("Microsoft YaHei UI", primary ? 10F : 9F,
                       primary ? FontStyle.Bold : FontStyle.Regular);
            b.Primary = primary;
            Controls.Add(b);
            return b;
        }

        private void BuildButtons()
        {
            _btnLaunch = MakeNeonButton("⚡   一键启动 ChatGPT   ·   设置代理并启动", 18, 334, 584, 46, true);
            _btnLaunch.Click += OnLaunchClick;

            _btnRestore = MakeNeonButton("恢复原代理", 18, 390, 186, 36, false);
            _btnRestore.Danger = true;
            _btnRestore.Click += OnRestoreClick;

            _btnProbe = MakeNeonButton("连通性测试", 214, 390, 186, 36, false);
            _btnProbe.Click += OnProbeClick;

            _btnKill = MakeNeonButton("关闭 ChatGPT", 410, 390, 192, 36, false);
            _btnKill.Danger = true;
            _btnKill.Click += OnKillClick;

            _btnRefresh = MakeNeonButton("刷新状态", 18, 434, 186, 32, false);
            _btnRefresh.Click += OnRefreshClick;

            _btnLog = MakeNeonButton("打开日志", 214, 434, 186, 32, false);
            _btnLog.Click += OnLogClick;

            _btnFolder = MakeNeonButton("数据目录", 410, 434, 192, 32, false);
            _btnFolder.Click += OnFolderClick;
        }

        private void BuildOptions()
        {
            _chkAuto = new NeonCheckBox();
            _chkAuto.Text = "每 10 秒自动刷新状态";
            _chkAuto.Checked = true;
            _chkAuto.Location = P(20, 476);
            _chkAuto.Size = S(196, 22);
            _chkAuto.Font = F("Microsoft YaHei UI", 8.5F);
            _chkAuto.CheckedChanged += OnAutoChanged;
            Controls.Add(_chkAuto);

            _chkClose = new NeonCheckBox();
            _chkClose.Text = "启动成功后自动关闭本窗口";
            _chkClose.Checked = false;
            _chkClose.Location = P(240, 476);
            _chkClose.Size = S(244, 22);
            _chkClose.Font = F("Microsoft YaHei UI", 8.5F);
            Controls.Add(_chkClose);

            // 状态提示挪到日志标题同一行，避免和两个复选框挤在一起
            _lblMsg = new Label();
            _lblMsg.Text = "";
            _lblMsg.Location = P(400, 504);
            _lblMsg.Size = S(202, 18);
            _lblMsg.ForeColor = Theme.Muted;
            _lblMsg.Font = F("Microsoft YaHei UI", 8F);
            _lblMsg.TextAlign = ContentAlignment.MiddleRight;
            _lblMsg.AutoEllipsis = true;
            _lblMsg.BackColor = Color.Transparent;
            Controls.Add(_lblMsg);
        }

        private void BuildLog()
        {
            Label lbl = new Label();
            lbl.Text = "ACTIVITY LOG";
            lbl.ForeColor = Theme.Cyan;
            lbl.Font = F("Consolas", 8.5F, FontStyle.Bold);
            lbl.Location = P(20, 504);
            lbl.AutoSize = true;
            lbl.BackColor = Color.Transparent;
            Controls.Add(lbl);

            RoundedPanel box = new RoundedPanel();
            box.Location = P(18, 520);
            box.Size = S(584, 104);
            box.BackColor = Theme.LogBg;
            box.Radius = 8;
            Controls.Add(box);

            _txtLog = new TextBox();
            _txtLog.Multiline = true;
            _txtLog.ReadOnly = true;
            _txtLog.BorderStyle = BorderStyle.None;
            _txtLog.Location = P(10, 8);
            _txtLog.Size = S(564, 88);
            _txtLog.BackColor = Theme.LogBg;
            _txtLog.ForeColor = Color.FromArgb(150, 170, 195);
            _txtLog.Font = F("Consolas", 8.5F);
            box.Controls.Add(_txtLog);
        }

        // ============================================================== 辅助

        private void SetBusy(bool busy, string message)
        {
            _busy = busy;
            _btnLaunch.Enabled = !busy;
            _btnRestore.Enabled = !busy;
            _btnRefresh.Enabled = !busy;
            _btnProbe.Enabled = !busy;
            _btnKill.Enabled = !busy;
            _lblMsg.Text = message ?? "";
            _lblMsg.ForeColor = ColMuted;
            Application.DoEvents();
        }

        /// <summary>后台线程回调 UI；窗口已关闭时静默丢弃，避免 ObjectDisposedException。</summary>
        private void SafeInvoke(MethodInvoker action)
        {
            if (IsDisposed || !IsHandleCreated) return;
            // 注意顺序：ObjectDisposedException 继承自 InvalidOperationException，
            // 派生类必须写在前面，否则编译器报 CS0160（后面的 catch 永远不会命中）。
            try { BeginInvoke(action); }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }

        private void SetRow(StatusDot dot, Label value, Color color, string text)
        {
            dot.ForeColor = color;
            value.Text = text;
            value.ForeColor = ColText;
        }

        private bool TryReadEndpoint(out string host, out int port)
        {
            if (TryReadEndpointSilent(out host, out port)) return true;
            MessageBox.Show(this, "端口必须是 1–65535 之间的数字。", Text,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        /// <summary>不弹提示地读取输入框，供自动保存/关闭窗口等后台场景使用。</summary>
        private bool TryReadEndpointSilent(out string host, out int port)
        {
            host = (_txtHost.Text ?? "").Trim();
            if (host.Length == 0) host = Engine.DefaultHost;

            int p;
            if (!int.TryParse((_txtPort.Text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out p)
                || p < 1 || p > 65535)
            {
                port = 0;
                return false;
            }
            port = p;
            return true;
        }

        private void UpdateLogBox()
        {
            _txtLog.Lines = Engine.ReadLogTail(14);
            _txtLog.SelectionStart = _txtLog.TextLength;
            _txtLog.ScrollToCaret();
        }

        private void ApplyStatus(ProxyStatus st)
        {
            // 端口
            if (st.PortOk)
                SetRow(_dotPort, _valPort, ColGreen, "可用  " + st.Host + ":" + st.Port);
            else
                SetRow(_dotPort, _valPort, ColRed, "不可用  " + st.Host + ":" + st.Port + "（请先启动 Clash Verge Rev）");

            // 系统代理
            if (st.ProxyIsTarget)
                SetRow(_dotProxy, _valProxy, ColGreen, "已开启并指向 Clash（HTTP/HTTPS）");
            else if (st.ProxyEnableExists && st.ProxyEnable == 1)
                SetRow(_dotProxy, _valProxy, ColAmber, "已开启，但指向 " + st.ProxyServer);
            else
                SetRow(_dotProxy, _valProxy, ColGray, "未开启（系统直连）");

            // ChatGPT 应用
            if (st.AppFound)
                SetRow(_dotApp, _valApp, ColGreen,
                    "已安装 · " + (st.AppRunning ? "运行中" : "未运行") + " · " + st.AppId);
            else
                SetRow(_dotApp, _valApp, ColRed, "未找到 ChatGPT 应用");

            // Codex
            if (st.CodexRespect == 1)
                SetRow(_dotCodex, _valCodex, ColGreen, "已启用 respect_system_proxy");
            else if (st.CodexConfigExists)
                SetRow(_dotCodex, _valCodex, ColAmber, "配置文件存在，但未启用");
            else
                SetRow(_dotCodex, _valCodex, ColGray, "未找到 .codex\\config.toml");

            // 备份
            if (st.BackupExists)
                SetRow(_dotBackup, _valBackup, ColGreen, "已备份 · " + st.BackupEnable);
            else
                SetRow(_dotBackup, _valBackup, ColAmber, "尚无备份（首次启动时自动创建）");
        }

        // ============================================================== 事件

        private void OnClockTick(object sender, EventArgs e)
        {
            if (IsDisposed || _header == null) return;
            _header.Clock = DateTime.Now.ToString("HH:mm:ss");
            _header.Invalidate();
        }

        private void OnFormShown(object sender, EventArgs e)
        {
            RefreshStatus();
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            string host;
            int port;
            if (TryReadEndpointSilent(out host, out port)) Engine.SaveEndpoint(host, port);
            if (_timer != null) _timer.Stop();
            if (_clockTimer != null) _clockTimer.Stop();
        }

        private void OnTimerTick(object sender, EventArgs e)
        {
            if (_busy) return;
            if (!_chkAuto.Checked) return;
            RefreshStatus();
        }

        private void OnAutoChanged(object sender, EventArgs e)
        {
            if (_chkAuto.Checked) _timer.Start();
            else _timer.Stop();
        }

        private void OnEndpointChanged(object sender, EventArgs e)
        {
            // 输入合法就立即记住；输入清空或非法时保留上一次的有效值
            string host;
            int port;
            if (TryReadEndpointSilent(out host, out port)) Engine.SaveEndpoint(host, port);

            if (_lblMsg != null)
            {
                _lblMsg.Text = "已修改，点击「刷新状态」生效";
                _lblMsg.ForeColor = ColMuted;
            }
        }

        private void RefreshStatus()
        {
            if (_busy) return;
            string host;
            int port;
            if (!TryReadEndpoint(out host, out port)) return;

            SetBusy(true, "正在检测状态…");
            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                object[] args = (object[])state;
                string h = (string)args[0];
                int p = (int)args[1];
                ProxyStatus st = null;
                string err = null;
                try { st = Engine.GetStatus(h, p); }
                catch (Exception ex) { err = ex.Message; }

                SafeInvoke(delegate
                {
                    if (err != null)
                    {
                        SetBusy(false, "状态检测失败");
                        _lblMsg.ForeColor = ColRed;
                    }
                    else
                    {
                        ApplyStatus(st);
                        SetBusy(false, "状态已更新  " + DateTime.Now.ToString("HH:mm:ss"));
                    }
                    UpdateLogBox();
                });
            }, new object[] { host, port });
        }

        private void OnRefreshClick(object sender, EventArgs e)
        {
            RefreshStatus();
        }

        private void OnLaunchClick(object sender, EventArgs e)
        {
            if (_busy) return;
            string host;
            int port;
            if (!TryReadEndpoint(out host, out port)) return;

            SetBusy(true, "正在设置代理并启动…");
            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                object[] args = (object[])state;
                string h = (string)args[0];
                int p = (int)args[1];
                string err = null;
                try { Engine.Launch(h, p); }
                catch (Exception ex) { err = ex.Message; }

                ProxyStatus st = null;
                if (err == null)
                {
                    try { st = Engine.GetStatus(h, p); }
                    catch { }
                }

                SafeInvoke(delegate
                {
                    UpdateLogBox();
                    if (err != null)
                    {
                        SetBusy(false, "启动失败");
                        _lblMsg.ForeColor = ColRed;
                        MessageBox.Show(this,
                            "启动失败：\r\n\r\n" + err +
                            "\r\n\r\n请确认 Clash Verge Rev 正在运行，且端口与界面中填写的一致。",
                            Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                    if (st != null) ApplyStatus(st);
                    SetBusy(false, "已启动 ChatGPT");
                    if (_chkClose.Checked) Close();
                });
            }, new object[] { host, port });
        }

        private void OnRestoreClick(object sender, EventArgs e)
        {
            if (_busy) return;
            DialogResult r = MessageBox.Show(this,
                "将把当前 Windows 用户代理恢复为备份中的原始设置。\r\n\r\n" +
                "恢复后请完全退出并重新打开 ChatGPT 才会生效。\r\n\r\n确定继续吗？",
                "恢复原代理设置", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r != DialogResult.Yes) return;

            string host;
            int port;
            if (!TryReadEndpoint(out host, out port)) return;

            SetBusy(true, "正在恢复…");
            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                object[] args = (object[])state;
                string h = (string)args[0];
                int p = (int)args[1];
                string err = null;
                try { Engine.Restore(); }
                catch (Exception ex) { err = ex.Message; }

                ProxyStatus st = null;
                try { st = Engine.GetStatus(h, p); }
                catch { }

                SafeInvoke(delegate
                {
                    UpdateLogBox();
                    if (st != null) ApplyStatus(st);
                    if (err != null)
                    {
                        SetBusy(false, "恢复失败");
                        _lblMsg.ForeColor = ColRed;
                        MessageBox.Show(this, "恢复失败：\r\n\r\n" + err, Text,
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                    SetBusy(false, "已恢复原代理");
                    MessageBox.Show(this,
                        "已恢复为原始代理设置。\r\n\r\n请完全退出并重新打开 ChatGPT 让设置生效。",
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                });
            }, new object[] { host, port });
        }

        private void OnProbeClick(object sender, EventArgs e)
        {
            if (_busy) return;
            string host;
            int port;
            if (!TryReadEndpoint(out host, out port)) return;

            SetBusy(true, "正在测试连通性…");
            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                object[] args = (object[])state;
                string h = (string)args[0];
                int p = (int)args[1];
                List<ProbeResult> results = null;
                string err = null;
                try { results = Engine.Probe(h, p); }
                catch (Exception ex) { err = ex.Message; }

                SafeInvoke(delegate
                {
                    SetBusy(false, "");
                    UpdateLogBox();
                    if (err != null)
                    {
                        MessageBox.Show(this, "测试失败：\r\n\r\n" + err, Text,
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                    string msg = "通过代理 " + h + ":" + p + " 访问：\r\n\r\n";
                    foreach (ProbeResult pr in results)
                    {
                        msg += (pr.Ok ? "[OK]    " : "[失败]  ") + pr.Url + "  —  " + pr.Detail
                             + "  (" + pr.Ms + " ms)\r\n";
                    }
                    MessageBox.Show(this, msg, "连通性测试结果",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                });
            }, new object[] { host, port });
        }

        private void OnKillClick(object sender, EventArgs e)
        {
            if (_busy) return;
            DialogResult r = MessageBox.Show(this,
                "将结束所有正在运行的 ChatGPT 桌面客户端进程。\r\n\r\n确定吗？",
                "关闭 ChatGPT", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (r != DialogResult.Yes) return;

            string host;
            int port;
            bool haveEndpoint = TryReadEndpointSilent(out host, out port);

            SetBusy(true, "正在关闭 ChatGPT…");
            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                object[] args = (object[])state;
                string h = (string)args[0];
                int p = (int)args[1];
                bool ok = (bool)args[2];

                int killed = 0;
                string err = null;
                try { killed = Engine.KillChatGPT(); }
                catch (Exception ex) { err = ex.Message; }

                ProxyStatus st = null;
                if (ok) { try { st = Engine.GetStatus(h, p); } catch { } }

                SafeInvoke(delegate
                {
                    UpdateLogBox();
                    if (st != null) ApplyStatus(st);
                    if (err != null)
                    {
                        SetBusy(false, "关闭失败");
                        _lblMsg.ForeColor = ColRed;
                        MessageBox.Show(this, "关闭失败：\r\n\r\n" + err, Text,
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                    if (killed > 0) SetBusy(false, "已关闭 ChatGPT（" + killed + " 个进程）");
                    else SetBusy(false, "没有找到正在运行的 ChatGPT");
                });
            }, new object[] { host, port, haveEndpoint });
        }

        private void OnLogClick(object sender, EventArgs e)
        {
            if (!System.IO.File.Exists(Engine.LogFile))
            {
                MessageBox.Show(this, "日志文件还不存在：\r\n" + Engine.LogFile, Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                System.Diagnostics.Process.Start("notepad.exe", "\"" + Engine.LogFile + "\"");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "打开日志失败：\r\n" + ex.Message, Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnFolderClick(object sender, EventArgs e)
        {
            try
            {
                Engine.EnsureDataDir();
                System.Diagnostics.Process.Start("explorer.exe", "\"" + Engine.DataDir + "\"");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "打开目录失败：\r\n" + ex.Message, Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
