using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LlamaDesktop
{
    public static class IconPainter
    {
        public static void Draw(Graphics g, string name, RectangleF r, Color color, float stroke = 1.7f)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(color, stroke))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                float x = r.X, y = r.Y, w = r.Width, h = r.Height;
                switch (name)
                {
                    case "chat":
                        {
                            var bubble = new RectangleF(x + 1.5f, y + 2f, w - 3f, h - 6.5f);
                            using (var p = Theme.RoundRect(bubble, 4.5f)) g.DrawPath(pen, p);
                            g.DrawLines(pen, new[]
                            {
                                new PointF(x + 6f, y + h - 4.5f),
                                new PointF(x + 5f, y + h - 1.2f),
                                new PointF(x + 10f, y + h - 4.5f)
                            });
                            using (var b = new SolidBrush(color))
                            {
                                g.FillEllipse(b, x + w * 0.34f - 1.2f, y + h * 0.43f - 1.2f, 2.4f, 2.4f);
                                g.FillEllipse(b, x + w * 0.50f - 1.2f, y + h * 0.43f - 1.2f, 2.4f, 2.4f);
                                g.FillEllipse(b, x + w * 0.66f - 1.2f, y + h * 0.43f - 1.2f, 2.4f, 2.4f);
                            }
                            break;
                        }
                    case "cube":
                        {
                            float cx = x + w / 2f, top = y + h * 0.18f;
                            g.DrawLines(pen, new[] {
                                new PointF(cx, top), new PointF(x + w * 0.88f, top + h * 0.18f),
                                new PointF(cx, top + h * 0.36f), new PointF(x + w * 0.12f, top + h * 0.18f),
                                new PointF(cx, top)
                            });
                            g.DrawLines(pen, new[] {
                                new PointF(x + w * 0.12f, y + h * 0.50f), new PointF(cx, y + h * 0.68f),
                                new PointF(x + w * 0.88f, y + h * 0.50f)
                            });
                            g.DrawLines(pen, new[] {
                                new PointF(x + w * 0.12f, y + h * 0.68f), new PointF(cx, y + h * 0.86f),
                                new PointF(x + w * 0.88f, y + h * 0.68f)
                            });
                            break;
                        }
                    case "sliders":
                        {
                            float x1 = x + w * 0.14f, x2 = x + w * 0.86f;
                            float[] ys = { y + h * 0.26f, y + h * 0.50f, y + h * 0.74f };
                            float[] knobs = { x + w * 0.62f, x + w * 0.34f, x + w * 0.70f };
                            for (int i = 0; i < 3; i++)
                            {
                                g.DrawLine(pen, x1, ys[i], x2, ys[i]);
                                using (var b = new SolidBrush(color))
                                    g.FillEllipse(b, knobs[i] - 2.6f, ys[i] - 2.6f, 5.2f, 5.2f);
                            }
                            break;
                        }
                    case "chip":
                        {
                            var body = new RectangleF(x + 4.5f, y + 4.5f, w - 9f, h - 9f);
                            using (var p = Theme.RoundRect(body, 2.5f)) g.DrawPath(pen, p);
                            float a = x + w * 0.34f, b2 = x + w * 0.50f, c = x + w * 0.66f;
                            foreach (float px in new[] { a, b2, c })
                            {
                                g.DrawLine(pen, px, y + 1.2f, px, y + 4.5f);
                                g.DrawLine(pen, px, y + h - 4.5f, px, y + h - 1.2f);
                            }
                            foreach (float py in new[] { y + h * 0.34f, y + h * 0.50f, y + h * 0.66f })
                            {
                                g.DrawLine(pen, x + 1.2f, py, x + 4.5f, py);
                                g.DrawLine(pen, x + w - 4.5f, py, x + w - 1.2f, py);
                            }
                            using (var b = new SolidBrush(color))
                                g.FillRectangle(b, x + w * 0.42f, y + h * 0.42f, w * 0.16f, h * 0.16f);
                            break;
                        }
                    case "doc":
                        {
                            var body = new RectangleF(x + 4f, y + 2f, w - 8f, h - 4f);
                            using (var p = Theme.RoundRect(body, 2.5f)) g.DrawPath(pen, p);
                            for (int i = 0; i < 3; i++)
                            {
                                float ly = y + h * (0.34f + i * 0.16f);
                                g.DrawLine(pen, x + w * 0.30f, ly, x + w * (i == 2 ? 0.56f : 0.70f), ly);
                            }
                            break;
                        }
                }
            }
        }

        // llama.cpp 官方闪电 logo（直接取自 ui 前端 static/favicon.svg 的路径与变换）
        private static PointF Map(float x, float y, RectangleF r)
        {
            float nx = (5.325f + 0.8192f * x) / 512f;
            float ny = (-2.048f + 0.8192f * y) / 512f + 0.018f;
            return new PointF(r.X + nx * r.Width, r.Y + ny * r.Height);
        }

        /// <summary>绘制 llama.cpp 闪电 logo（单色，浅色背景用深色，深色背景用浅色）。</summary>
        public static void DrawLlamaLogo(Graphics g, RectangleF r, Color color)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = new GraphicsPath())
            {
                // 右下部分
                path.StartFigure();
                path.AddLine(Map(600f, 392f, r), Map(504.249f, 558f, r));
                path.AddBezier(Map(504.249f, 558f, r), Map(487.252f, 584.069f, r), Map(458.193f, 600f, r), Map(426.864f, 600f, r));
                path.AddLine(Map(426.864f, 600f, r), Map(120f, 600f, r));
                path.AddLine(Map(120f, 600f, r), Map(240f, 392f, r));
                path.CloseFigure();
                // 左上部分
                path.StartFigure();
                path.AddLine(Map(240f, 392f, r), Map(0f, 392f, r));
                path.AddLine(Map(0f, 392f, r), Map(199.602f, 46.0254f, r));
                path.AddBezier(Map(199.602f, 46.0254f, r), Map(216.032f, 17.5463f, r), Map(246.411f, 0f, r), Map(279.29f, 0f, r));
                path.AddLine(Map(279.29f, 0f, r), Map(466.154f, 0f, r));
                path.CloseFigure();
                using (var b = new SolidBrush(color))
                    g.FillPath(b, path);
            }
        }
    }

    /// <summary>左侧导航栏（自绘）：llama 闪电 logo + 页面入口 + 底部运行状态。</summary>
    public class NavRail : Control
    {
        public class Item
        {
            public string Key;
            public string Icon;
            public string Label;
        }

        public readonly List<Item> Items = new List<Item>
        {
            new Item { Key = "chat", Icon = "chat", Label = "对话" },
            new Item { Key = "models", Icon = "cube", Label = "模型" },
            new Item { Key = "settings", Icon = "sliders", Label = "设置" },
            new Item { Key = "env", Icon = "chip", Label = "环境" },
            new Item { Key = "logs", Icon = "doc", Label = "日志" }
        };

        public event Action<string> NavClicked;
        private string _activeKey = "chat";
        private int _hover = -1;
        private string _statusLevel = "off";
        private string _statusLabel = "";
        private string _version = "v2.1";

        public string ActiveKey { get { return _activeKey; } set { _activeKey = value; Invalidate(); } }
        public string Version { set { _version = value; Invalidate(); } }

        private const int LogoY = 16;
        private const int StartY = 74;
        private const int ItemH = 60;

        public NavRail()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Width = 68;
            BackColor = Theme.Rail;
            Cursor = Cursors.Default;
            ReloadStrings();
        }

        public void ReloadStrings()
        {
            foreach (var it in Items) it.Label = L.T("nav." + it.Key);
            Invalidate();
        }

        public void SetStatus(string level, string label)
        {
            _statusLevel = level ?? "off";
            _statusLabel = label ?? "";
            Invalidate();
        }

        private int HitTest(int y)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                int top = StartY + i * ItemH;
                if (y >= top && y < top + ItemH - 4) return i;
            }
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = HitTest(e.Y);
            if (h != _hover) { _hover = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = -1; Cursor = Cursors.Default; Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            int h = HitTest(e.Y);
            if (h >= 0)
            {
                var handler = NavClicked;
                if (handler != null && Items[h].Key != _activeKey) handler(Items[h].Key);
            }
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Rail);
            int W = Width, H = Height;
            using (var pen = new Pen(Theme.BorderSoft))
                g.DrawLine(pen, W - 1, 0, W - 1, H);

            // llama 闪电 logo
            int logoSize = 30;
            IconPainter.DrawLlamaLogo(g, new RectangleF((W - logoSize) / 2f, LogoY, logoSize, logoSize), Theme.Text);

            // 导航项
            for (int i = 0; i < Items.Count; i++)
            {
                var it = Items[i];
                int top = StartY + i * ItemH;
                bool active = it.Key == _activeKey;
                bool hover = i == _hover && !active;
                var rect = new RectangleF(8, top, W - 16, ItemH - 6);
                if (active)
                    Theme.FillRound(g, Theme.SelectedBg, rect, 11f);
                else if (hover)
                    Theme.FillRound(g, Theme.HoverBg, rect, 11f);

                Color iconColor = active ? Theme.Text : (hover ? Theme.Mix(Theme.Text, Theme.SubText, 0.45f) : Theme.SubText);
                Color textColor = active ? Theme.Text : (hover ? Theme.Mix(Theme.Text, Theme.SubText, 0.35f) : Theme.SubText);
                var iconRect = new RectangleF((W - 21) / 2f, top + 8, 21, 21);
                IconPainter.Draw(g, it.Icon, iconRect, iconColor, 1.6f);
                var lblFont = FitFont(it.Label, 7.5f, active ? FontStyle.Bold : FontStyle.Regular, W - 8, 6.2f);
                TextRenderer.DrawText(g, it.Label, lblFont,
                    new Rectangle(0, top + 31, W, 18), textColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }

            // 底部运行状态
            Color dot = StatusDotColor(_statusLevel);
            float dy = H - 60;
            using (var b = new SolidBrush(dot))
                g.FillEllipse(b, W / 2f - 4f, dy, 8f, 8f);
            TextRenderer.DrawText(g, _statusLabel, Theme.Font(7.5f), new Rectangle(0, (int)dy + 12, W, 18), Theme.SubText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, _version, Theme.Font(7f), new Rectangle(0, H - 26, W, 16), Theme.Faint,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        /// <summary>根据可用宽度自动缩小字号，避免英文长标签被裁切。</summary>
        private Font FitFont(string text, float basePt, FontStyle style, int maxWidth, float minPt)
        {
            Font f = Theme.Font(basePt, style);
            int w = TextRenderer.MeasureText(text, f).Width;
            if (w <= maxWidth) return f;
            float pt = Math.Max(minPt, basePt * maxWidth / (float)w * 0.97f);
            f.Dispose();
            return Theme.Font(pt, style);
        }

        public static Color StatusDotColor(string level)
        {
            switch (level)
            {
                case "ok": return Theme.Green;
                case "busy": return Theme.Amber;
                case "error": return Theme.Red;
                default: return Theme.Mix(Theme.Bg, Theme.Text, 0.35f);
            }
        }
    }
}
