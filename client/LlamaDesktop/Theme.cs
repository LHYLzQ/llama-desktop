using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace LlamaDesktop
{
    /// <summary>中性黑白灰（mono）主题，与定制版 llama.cpp 界面保持一致；支持浅色 / 深色。</summary>
    public static class Theme
    {
        public static bool IsDark = true;
        public static float FontScale = 1f;

        public static Color Bg, Rail, HeaderBg, ContentBg, Panel, PanelAlt, Card, CardSel, Border, BorderSoft;
        public static Color Text, SubText, Faint, Accent, AccentHover, AccentPressed, AccentSoft, OnAccent, InputBg;
        public static Color Danger, Green, Amber, Red, SelectedBg, HoverBg;

        static Theme()
        {
            Init(true);
        }

        public static void Init(bool dark)
        {
            IsDark = dark;
            if (dark)
            {
                Bg = Color.FromArgb(0x10, 0x10, 0x12);
                Rail = Color.FromArgb(0x0D, 0x0D, 0x0F);
                HeaderBg = Color.FromArgb(0x13, 0x13, 0x15);
                ContentBg = Color.FromArgb(0x10, 0x10, 0x12);
                Panel = Color.FromArgb(0x1A, 0x1A, 0x1D);
                PanelAlt = Color.FromArgb(0x16, 0x16, 0x18);
                Card = Color.FromArgb(0x1C, 0x1C, 0x1F);
                CardSel = Color.FromArgb(0x26, 0x26, 0x2A);
                Border = Color.FromArgb(0x2E, 0x2E, 0x33);
                BorderSoft = Color.FromArgb(0x23, 0x23, 0x27);
                Text = Color.FromArgb(0xF2, 0xF2, 0xF4);
                SubText = Color.FromArgb(0xA6, 0xA6, 0xAE);
                Faint = Color.FromArgb(0x73, 0x73, 0x7B);
                Accent = Color.FromArgb(0xF2, 0xF2, 0xF3);
                AccentHover = Color.FromArgb(0xFF, 0xFF, 0xFF);
                AccentPressed = Color.FromArgb(0xD4, 0xD4, 0xD8);
                AccentSoft = Color.FromArgb(0xDC, 0xDC, 0xE0);
                OnAccent = Color.FromArgb(0x15, 0x15, 0x17);
                InputBg = Color.FromArgb(0x23, 0x23, 0x27);
                Danger = Color.FromArgb(0xF2, 0x7A, 0x7A);
                Green = Color.FromArgb(0x3D, 0xD6, 0x9A);
                Amber = Color.FromArgb(0xF5, 0xB9, 0x4C);
                Red = Color.FromArgb(0xF2, 0x6D, 0x6D);
                SelectedBg = Color.FromArgb(0x27, 0x27, 0x2B);
                HoverBg = Color.FromArgb(0x1E, 0x1E, 0x22);
            }
            else
            {
                Bg = Color.FromArgb(0xF4, 0xF4, 0xF5);
                Rail = Color.FromArgb(0xFA, 0xFA, 0xFA);
                HeaderBg = Color.FromArgb(0xFF, 0xFF, 0xFF);
                ContentBg = Color.FromArgb(0xF4, 0xF4, 0xF5);
                Panel = Color.FromArgb(0xFF, 0xFF, 0xFF);
                PanelAlt = Color.FromArgb(0xF0, 0xF0, 0xF1);
                Card = Color.FromArgb(0xFF, 0xFF, 0xFF);
                CardSel = Color.FromArgb(0xEC, 0xEC, 0xEE);
                Border = Color.FromArgb(0xE1, 0xE1, 0xE4);
                BorderSoft = Color.FromArgb(0xEB, 0xEB, 0xEE);
                Text = Color.FromArgb(0x17, 0x17, 0x1A);
                SubText = Color.FromArgb(0x6B, 0x6B, 0x73);
                Faint = Color.FromArgb(0x9B, 0x9B, 0xA2);
                Accent = Color.FromArgb(0x17, 0x17, 0x1A);
                AccentHover = Color.FromArgb(0x2E, 0x2E, 0x34);
                AccentPressed = Color.FromArgb(0x00, 0x00, 0x00);
                AccentSoft = Color.FromArgb(0x31, 0x31, 0x36);
                OnAccent = Color.FromArgb(0xFA, 0xFA, 0xFA);
                InputBg = Color.FromArgb(0xFF, 0xFF, 0xFF);
                Danger = Color.FromArgb(0xC0, 0x39, 0x2B);
                Green = Color.FromArgb(0x1E, 0x8E, 0x63);
                Amber = Color.FromArgb(0xB4, 0x53, 0x09);
                Red = Color.FromArgb(0xC0, 0x39, 0x2B);
                SelectedBg = Color.FromArgb(0xEC, 0xEC, 0xEE);
                HoverBg = Color.FromArgb(0xF1, 0xF1, 0xF3);
            }
        }

        /// <summary>读取系统是否使用浅色主题（AppsUseLightTheme）。</summary>
        public static bool SystemPrefersDark()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (k != null)
                    {
                        object v = k.GetValue("AppsUseLightTheme");
                        if (v != null) return Convert.ToInt32(v) == 0;
                    }
                }
            }
            catch { }
            return true;
        }

        public static Color Mix(Color a, Color b, float t)
        {
            if (t < 0) t = 0; if (t > 1) t = 1;
            return Color.FromArgb(
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        public static string UiFontName = "Microsoft YaHei UI";

        public static Font Font(float size, FontStyle style = FontStyle.Regular)
        {
            return new Font(UiFontName, size * FontScale, style, GraphicsUnit.Point);
        }

        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            float d = radius * 2;
            if (d <= 0) { path.AddRectangle(r); return path; }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRound(Graphics g, Color color, RectangleF r, float radius)
        {
            using (var p = RoundRect(r, radius))
            using (var b = new SolidBrush(color))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillPath(b, p);
            }
        }

        public static void DrawRound(Graphics g, Color color, RectangleF r, float radius, float width = 1f)
        {
            using (var p = RoundRect(r, radius))
            using (var pen = new Pen(color, width))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.DrawPath(pen, p);
            }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        /// <summary>Win10 1809+ / Win11 标题栏配色（跟随应用浅色/深色）。</summary>
        public static void ApplyDarkTitleBar(IntPtr handle)
        {
            try
            {
                int on = IsDark ? 1 : 0;
                if (DwmSetWindowAttribute(handle, 20, ref on, sizeof(int)) != 0)
                    DwmSetWindowAttribute(handle, 19, ref on, sizeof(int));
                int round = 2;
                DwmSetWindowAttribute(handle, 33, ref round, sizeof(int));
            }
            catch { }
        }

        public static void ApplyDarkTitleBar(Form f)
        {
            if (f.IsHandleCreated) ApplyDarkTitleBar(f.Handle);
            else f.HandleCreated += (s, e) => ApplyDarkTitleBar(f.Handle);
        }
    }

    /// <summary>中性风格扁平圆角按钮：Primary 用主色填充（浅色=黑，深色=白），其余为描边按钮。</summary>
    public class FlatButton : Button
    {
        public bool Primary { get; set; }
        public int Radius { get; set; }

        public FlatButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Cursor = Cursors.Hand;
            Radius = 9;
            Font = Theme.Font(9.5f);
            UseVisualStyleBackColor = false;
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Color parentBg = Parent != null ? Parent.BackColor : Theme.Bg;
            g.Clear(parentBg);
            Color back, fore;
            if (!Enabled)
            {
                back = Primary ? Theme.Mix(Theme.Bg, Theme.Text, 0.14f) : Theme.Card;
                fore = Theme.Faint;
            }
            else if (Primary)
            {
                back = _down ? Theme.AccentPressed : (_hover ? Theme.AccentHover : Theme.Accent);
                fore = Theme.OnAccent;
            }
            else
            {
                back = _down ? Theme.CardSel : (_hover ? Theme.HoverBg : Theme.Card);
                fore = _hover ? Theme.Text : Theme.Mix(Theme.Text, Theme.SubText, 0.35f);
            }
            var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Theme.FillRound(g, back, rect, Radius);
            if (!Primary && Enabled)
                Theme.DrawRound(g, Theme.Border, rect, Radius);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height), fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private bool _hover, _down;

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
    }

    /// <summary>不确定进度条（中性主题）。</summary>
    public class WaitingBar : Control
    {
        private readonly Timer _timer;
        private float _phase;

        public WaitingBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 4;
            _timer = new Timer { Interval = 20 };
            _timer.Tick += (s, e) => { _phase += 0.012f; if (_phase > 1f) _phase -= 1f; Invalidate(); };
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) _timer.Start(); else _timer.Stop();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            var track = new RectangleF(0, 0, Width, Height);
            Theme.FillRound(g, Theme.Mix(Theme.Bg, Theme.Text, 0.12f), track, Height / 2f);
            float segW = Math.Max(48f, Width * 0.3f);
            float x = -segW + (Width + segW) * _phase;
            using (var path = Theme.RoundRect(track, Height / 2f))
            {
                g.SetClip(path);
                var seg = new RectangleF(x, 0, segW, Height);
                using (var brush = new LinearGradientBrush(new RectangleF(x - 10, 0, segW + 20, Height), Theme.Mix(Theme.Text, Theme.Bg, 0.45f), Theme.Text, 0f))
                {
                    g.FillRectangle(brush, seg);
                }
                g.ResetClip();
            }
        }
    }
}
