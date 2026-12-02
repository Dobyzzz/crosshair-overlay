// Custom-drawn studio UI controls with Light (white + orange) and Dark (carbon + teal) themes.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CrosshairOverlay
{
    enum Surface { Custom, Main, Side, Card, Field }

    static class T
    {
        public static float S = 1f;
        public static int D(int v) { return (int)Math.Round(v * S); }

        public static Color Rgb(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }

        // Theme: true = Studio Light (white + orange), false = Studio Dark (carbon + teal).
        public static bool Light = true;

        public static Color Side, Main, Card, CardHi, Border, Divider, Text, Dim, Muted;
        public static Color Accent, AccentHi, AccentDown, AccentSoft, AccentBorder, AccentText;
        public static Color Danger, Success, SuccessSoft, Warn, WarnBg, WarnBorder, Thumb;
        public static Color Field, FieldBorder, HoverBorder, Knob, KnobBorder, Ring, HoverText, Shadow, ShadowStrong;
        public static bool DarkTitleBar;
        public static int CaptionBgr;            // title bar colour as COLORREF (0x00BBGGRR)
        public static string ScrollTheme;        // visual style for scroll bars

        static void ApplyTheme()
        {
            Danger = Rgb(0xef4444);
            if (Light)
            {
                Side = Rgb(0xffffff);
                Main = Rgb(0xf3f5f9);
                Card = Rgb(0xffffff);
                CardHi = Rgb(0xf8fafc);
                Border = Rgb(0xe2e7f0);
                Divider = Rgb(0xedf0f6);
                Text = Rgb(0x0f172a);
                Dim = Rgb(0x64748b);
                Muted = Rgb(0x94a3b8);

                Accent = Rgb(0xea580c);
                AccentHi = Rgb(0xf97316);
                AccentDown = Rgb(0xc2410c);
                AccentSoft = Rgb(0xfff3e8);
                AccentBorder = Rgb(0xfdba74);
                AccentText = Rgb(0xffffff);

                Success = Rgb(0x16a34a);
                SuccessSoft = Rgb(0xecfdf5);
                Warn = Rgb(0xb45309);
                WarnBg = Rgb(0xfffbeb);
                WarnBorder = Rgb(0xfde68a);

                Thumb = Rgb(0x1c1f26);
                Field = Rgb(0xf1f4f9);
                FieldBorder = Rgb(0xd8dfe9);
                HoverBorder = Rgb(0xfdba74);
                Knob = Rgb(0xffffff);
                KnobBorder = Accent;
                Ring = Text;
                HoverText = Rgb(0x020617);
                Shadow = Color.FromArgb(14, 15, 23, 42);
                ShadowStrong = Color.FromArgb(26, 15, 23, 42);
                DarkTitleBar = false;
                CaptionBgr = 0xffffff;
                ScrollTheme = "Explorer";
            }
            else
            {
                Side = Rgb(0x0f1117);
                Main = Rgb(0x14171f);
                Card = Rgb(0x1b1f2a);
                CardHi = Rgb(0x232938);
                Border = Rgb(0x293142);
                Divider = Rgb(0x232a3a);
                Text = Rgb(0xf1f5f9);
                Dim = Rgb(0x8e99ad);
                Muted = Rgb(0x647084);

                Accent = Rgb(0x2dd4bf);
                AccentHi = Rgb(0x5eead4);
                AccentDown = Rgb(0x14b8a6);
                AccentSoft = Rgb(0x132e33);
                AccentBorder = Rgb(0x1f5e5b);
                AccentText = Rgb(0x04211e);

                Success = Rgb(0x22c55e);
                SuccessSoft = Rgb(0x112b1f);
                Warn = Rgb(0xfbbf24);
                WarnBg = Rgb(0x2b2212);
                WarnBorder = Rgb(0x634818);

                Thumb = Rgb(0x0d0f13);
                Field = Rgb(0x13161e);
                FieldBorder = Rgb(0x2d3649);
                HoverBorder = Rgb(0x3f4c66);
                Knob = Color.White;
                KnobBorder = Color.Empty;
                Ring = Color.White;
                HoverText = Color.White;
                Shadow = Color.FromArgb(55, 0, 0, 0);
                ShadowStrong = Color.FromArgb(95, 0, 0, 0);
                DarkTitleBar = true;
                CaptionBgr = 0x17110f;
                ScrollTheme = "DarkMode_Explorer";
            }
        }

        public static Color RoleColor(Surface role)
        {
            if (role == Surface.Side) return Side;
            if (role == Surface.Card) return Card;
            if (role == Surface.Field) return Field;
            return Main;
        }

        // Switch theme while the app is open: walks every control and updates roles cleanly.
        public static void SetTheme(bool light, Control root)
        {
            Light = light;
            ApplyTheme();
            ApplyTree(root);
        }

        static void ApplyTree(Control c)
        {
            if (c is Form)
            {
                c.BackColor = Main;
                c.ForeColor = Text;
            }
            else if (c is DControl)
            {
                var dc = (DControl)c;
                if (dc.BgRole != Surface.Custom) dc.BackColor = RoleColor(dc.BgRole);
                dc.ForeColor = Text;
                dc.OnThemeApplied();
            }
            else if (c is GroupCard)
            {
                var gc = (GroupCard)c;
                gc.BackColor = RoleColor(gc.HostRole);
                gc.ForeColor = Text;
            }
            else if (c is SurfacePanel)
            {
                var sp = (SurfacePanel)c;
                if (sp.BgRole != Surface.Custom) sp.BackColor = RoleColor(sp.BgRole);
                sp.ForeColor = Text;
            }
            else if (c is DividerLine)
            {
                var dl = (DividerLine)c;
                dl.BackColor = dl.Subtle ? Divider : Border;
            }
            foreach (Control child in c.Controls) ApplyTree(child);
            c.Invalidate();
        }

        // Title bar colours + Windows 11 rounded corners for any window of the app.
        public static void StyleTitleBar(IntPtr hwnd)
        {
            try
            {
                int dark = DarkTitleBar ? 1 : 0;
                if (DwmSetWindowAttribute(hwnd, 20, ref dark, 4) != 0) DwmSetWindowAttribute(hwnd, 19, ref dark, 4);
                int caption = CaptionBgr;
                DwmSetWindowAttribute(hwnd, 35, ref caption, 4);
                int corner = 2; // DWMWCP_ROUND on Windows 11
                DwmSetWindowAttribute(hwnd, 33, ref corner, 4);
            }
            catch { }
        }

        public static Font Body, Small, SmallSemi, Micro, Semi, Bold, Heading, Title, Logo, Icon, IconSmall;

        static Font MakeFont(string[] families, float size, FontStyle style)
        {
            foreach (string f in families)
            {
                using (var probe = new Font(f, size, style))
                    if (string.Equals(probe.Name, f, StringComparison.OrdinalIgnoreCase))
                        return new Font(f, size, style);
            }
            return new Font("Segoe UI", size, style);
        }

        public static void Init(float scale)
        {
            S = scale;
            ApplyTheme();
            string[] textFam = { "Segoe UI Variable Text", "Segoe UI" };
            string[] semiFam = { "Segoe UI Variable Text Semibold", "Segoe UI Semibold", "Segoe UI" };
            string[] dispFam = { "Segoe UI Variable Display", "Segoe UI" };

            Body = MakeFont(textFam, 9.25f, FontStyle.Regular);
            Small = MakeFont(textFam, 8.25f, FontStyle.Regular);
            SmallSemi = MakeFont(semiFam, 8f, FontStyle.Regular);
            Micro = MakeFont(semiFam, 7.25f, FontStyle.Bold);
            Semi = MakeFont(semiFam, 9.25f, FontStyle.Regular);
            Bold = MakeFont(textFam, 9.25f, FontStyle.Bold);
            Heading = MakeFont(dispFam, 10.5f, FontStyle.Bold);
            Title = MakeFont(dispFam, 16.5f, FontStyle.Bold);
            Logo = MakeFont(dispFam, 11.5f, FontStyle.Bold);
            string ic = IconFamily();
            Icon = new Font(ic, 11f);
            IconSmall = new Font(ic, 8.5f);
        }

        static string IconFamily()
        {
            foreach (string n in new[] { "Segoe Fluent Icons", "Segoe MDL2 Assets" })
                using (var f = new Font(n, 10f)) if (f.Name == n) return n;
            return "Segoe UI Symbol";
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Fill(Graphics g, RectangleF r, float rad, Color c)
        {
            using (GraphicsPath p = Round(r, rad)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
        }

        public static void Stroke(Graphics g, RectangleF r, float rad, Color c, float w)
        {
            using (GraphicsPath p = Round(r, rad)) using (var pen = new Pen(c, w)) g.DrawPath(pen, p);
        }

        public static void DrawShadow(Graphics g, RectangleF r, float rad)
        {
            var s2 = new RectangleF(r.X, r.Y + D(2), r.Width, r.Height);
            var s1 = new RectangleF(r.X, r.Y + D(1), r.Width, r.Height);
            Fill(g, s2, rad, Shadow);
            Fill(g, s1, rad, Shadow);
        }

        // Input-like surface (value boxes, +/- buttons, dropdowns).
        public static void FillField(Graphics g, RectangleF r, float rad, Color c)
        {
            Fill(g, r, rad, c);
            if (FieldBorder != Color.Empty)
                Stroke(g, new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), rad, FieldBorder, 1);
        }

        // Draws a miniature keyboard keycap pill and returns its total width.
        public static int DrawKeycap(Graphics g, string key, int x, int y, int h)
        {
            Size sz = TextRenderer.MeasureText(g, key, SmallSemi, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            int w = Math.Max(D(26), sz.Width + D(14));
            var r = new RectangleF(x + 0.5f, y + 0.5f, w - 1, h - 1);
            // subtle keycap bottom lip
            Fill(g, new RectangleF(r.X, r.Y + D(1), r.Width, r.Height), D(6), FieldBorder);
            Fill(g, r, D(6), Light ? Color.White : CardHi);
            Stroke(g, r, D(6), FieldBorder, 1);
            Txt(g, key, SmallSemi, new Rectangle(x, y, w, h), Text, C);
            return w;
        }

        public static int DrawPill(Graphics g, string text, Font font, int x, int y, int h, Color bg, Color fg, Color border)
        {
            Size sz = TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            int w = sz.Width + D(14);
            var r = new RectangleF(x + 0.5f, y + 0.5f, w - 1, h - 1);
            Fill(g, r, h / 2f, bg);
            if (border != Color.Empty) Stroke(g, r, h / 2f, border, 1);
            Txt(g, text, font, new Rectangle(x, y, w, h), fg, C);
            return w;
        }

        public static bool IsLightColor(int rgb)
        {
            int r = (rgb >> 16) & 255, g = (rgb >> 8) & 255, b = rgb & 255;
            return (r * 299 + g * 587 + b * 114) / 1000 > 195;
        }

        // Human-readable name for any virtual key code (shown on keycaps and HotkeyRow).
        public static string KeyLabel(int vk)
        {
            Keys k = (Keys)vk;
            if (k >= Keys.D0 && k <= Keys.D9) return ((char)('0' + (k - Keys.D0))).ToString();
            if (k >= Keys.NumPad0 && k <= Keys.NumPad9) return "Num " + (k - Keys.NumPad0);
            switch (k)
            {
                case Keys.Oemtilde: return "~";
                case Keys.OemMinus: return "-";
                case Keys.Oemplus: return "=";
                case Keys.OemOpenBrackets: return "[";
                case Keys.OemCloseBrackets: return "]";
                case Keys.OemPipe: return "\\";
                case Keys.OemSemicolon: return ";";
                case Keys.OemQuotes: return "'";
                case Keys.Oemcomma: return ",";
                case Keys.OemPeriod: return ".";
                case Keys.OemQuestion: return "/";
                case Keys.Prior: return "PgUp";
                case Keys.Next: return "PgDn";
                case Keys.Insert: return "Ins";
                case Keys.Delete: return "Del";
                case Keys.Back: return "Bksp";
                case Keys.Return: return "Enter";
                case Keys.Space: return "Space";
                case Keys.Capital: return "Caps";
                case Keys.Scroll: return "ScrLk";
                case Keys.Multiply: return "Num *";
                case Keys.Add: return "Num +";
                case Keys.Subtract: return "Num -";
                case Keys.Decimal: return "Num .";
                case Keys.Divide: return "Num /";
                default: return k.ToString();
            }
        }

        // ---- backgrounds behind crosshair previews: 0 = dark, 1 = light, 2 = game wall ----
        static Bitmap wall;

        // A plaster-like wall texture in mid tones, so both light and dark crosshairs stay visible.
        static Bitmap Wall()
        {
            if (wall != null) return wall;
            const int n = 340;
            var rnd = new Random(1234);
            Func<int, float[,]> grid = cells =>
            {
                var gr = new float[cells + 2, cells + 2];
                for (int y = 0; y < cells + 2; y++) for (int x = 0; x < cells + 2; x++) gr[x, y] = (float)rnd.NextDouble();
                return gr;
            };
            float[,] big = grid(5), mid = grid(14);
            Func<float[,], int, float, float, float> sample = (gr, cells, fx, fy) =>
            {
                float gx = fx * cells, gy = fy * cells;
                int x0 = (int)gx, y0 = (int)gy;
                float tx = gx - x0, ty = gy - y0;
                tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty);
                float a = gr[x0, y0] + (gr[x0 + 1, y0] - gr[x0, y0]) * tx;
                float c = gr[x0, y0 + 1] + (gr[x0 + 1, y0 + 1] - gr[x0, y0 + 1]) * tx;
                return a + (c - a) * ty;
            };
            var px = new int[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = x / (float)n, fy = y / (float)n;
                    float v = (sample(big, 5, fx, fy) - 0.5f) * 26 + (sample(mid, 14, fx, fy) - 0.5f) * 12 + (float)(rnd.NextDouble() - 0.5) * 9;
                    float shade = 1f - fy * 0.10f;
                    int r = (int)((196 + v) * shade), gch = (int)((180 + v) * shade), bch = (int)((156 + v) * shade);
                    r = Math.Max(0, Math.Min(255, r)); gch = Math.Max(0, Math.Min(255, gch)); bch = Math.Max(0, Math.Min(255, bch));
                    px[y * n + x] = (255 << 24) | (r << 16) | (gch << 8) | bch;
                }
            var b = new Bitmap(n, n, PixelFormat.Format32bppArgb);
            BitmapData d = b.LockBits(new Rectangle(0, 0, n, n), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(px, 0, d.Scan0, px.Length);
            b.UnlockBits(d);
            wall = b;
            return wall;
        }

        public static void PaintBackdrop(Graphics g, Rectangle r, int mode)
        {
            if (mode == 1)
            {
                using (var b = new LinearGradientBrush(r, Rgb(0xeef1f5), Rgb(0xc6cdd8), 90f)) g.FillRectangle(b, r);
            }
            else if (mode == 2)
            {
                InterpolationMode im = g.InterpolationMode;
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                Bitmap w = Wall();
                int sw = Math.Min(w.Width, r.Width), sh = Math.Min(w.Height, r.Height);
                g.DrawImage(w, r, new Rectangle((w.Width - sw) / 2, (w.Height - sh) / 2, sw, sh), GraphicsUnit.Pixel);
                g.InterpolationMode = im;
            }
            else
            {
                using (var b = new LinearGradientBrush(r, Rgb(0x1f2530), Rgb(0x0b0d12), 90f)) g.FillRectangle(b, r);
            }
        }

        // Fill a rounded preview area with the chosen backdrop + subtle inner hairline border.
        public static void PaintBackdrop(Graphics g, Rectangle r, int mode, float radius)
        {
            using (GraphicsPath p = Round(r, radius))
            {
                Region old = g.Clip;
                g.SetClip(p, CombineMode.Intersect);
                PaintBackdrop(g, r, mode);
                g.Clip = old;
            }
            Color rim = mode == 0 ? Color.FromArgb(24, 255, 255, 255) : Color.FromArgb(28, 15, 23, 42);
            Stroke(g, new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), radius, rim, 1);
        }

        public const TextFormatFlags L = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
        public const TextFormatFlags C = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
        public const TextFormatFlags R = TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;

        public static void Txt(Graphics g, string s, Font f, Rectangle r, Color c, TextFormatFlags fl)
        {
            TextRenderer.DrawText(g, s, f, r, c, fl | TextFormatFlags.NoPrefix);
        }

        // Renders a crosshair into a rect, scaled with nearest-neighbour so pixels stay crisp.
        public static void DrawCrosshair(Graphics g, Settings s, int rgb, Rectangle area, int zoom)
        {
            int ext = Renderer.Extent(s);
            int size = 2 * ext + 2;
            if (zoom <= 0) zoom = Math.Max(1, Math.Min(4, (int)(Math.Min(area.Width, area.Height) * 0.85 / size)));
            using (var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (Graphics bg = Graphics.FromImage(bmp))
                {
                    bg.Clear(Color.Transparent);
                    Renderer.Draw(bg, s, ext, ext, rgb);
                }
                InterpolationMode im = g.InterpolationMode;
                PixelOffsetMode pm = g.PixelOffsetMode;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                int cx = area.X + area.Width / 2, cy = area.Y + area.Height / 2;
                g.DrawImage(bmp, new Rectangle(cx - ext * zoom, cy - ext * zoom, size * zoom, size * zoom));
                g.InterpolationMode = im;
                g.PixelOffsetMode = pm;
            }
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        public static extern int SetWindowTheme(IntPtr hWnd, string app, string idList);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wp, string lp);
        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);
    }

    class SurfacePanel : Panel
    {
        public Surface BgRole = Surface.Main;
        public SurfacePanel(Surface role)
        {
            BgRole = role;
            BackColor = T.RoleColor(role);
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }
    }

    class DividerLine : Control
    {
        public bool Subtle;
        public DividerLine(bool subtle)
        {
            Subtle = subtle;
            BackColor = subtle ? T.Divider : T.Border;
            Enabled = false;
        }
    }

    // Elevated rounded surface card for grouping related rows in Editor, Settings, and Setup.
    class GroupCard : Panel
    {
        public Surface HostRole = Surface.Main;
        public readonly List<int> Dividers = new List<int>();
        public int PadX;

        public GroupCard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = T.Main;
            PadX = T.D(16);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(T.RoleColor(HostRole));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - T.D(3) - 1);
            T.DrawShadow(g, r, T.D(12));
            T.Fill(g, r, T.D(12), T.Card);
            T.Stroke(g, r, T.D(12), T.Border, 1);
            if (Dividers.Count > 0)
            {
                g.SmoothingMode = SmoothingMode.None;
                using (var pen = new Pen(T.Divider))
                {
                    foreach (int y in Dividers)
                        g.DrawLine(pen, PadX, y, Width - PadX, y);
                }
            }
        }
    }

    class Stacker
    {
        readonly Control host;
        public int X, Y, W;
        public Surface ChildRole = Surface.Main;

        public Stacker(Control host, int x, int y, int w) { this.host = host; X = x; Y = y; W = w; }
        public Stacker(Control host, int x, int y, int w, Surface childRole) { this.host = host; X = x; Y = y; W = w; ChildRole = childRole; }

        void ApplyRole(Control c)
        {
            if (c is DControl)
            {
                var dc = (DControl)c;
                if (dc.BgRole == Surface.Main && ChildRole != Surface.Main)
                {
                    dc.BgRole = ChildRole;
                    dc.BackColor = T.RoleColor(ChildRole);
                }
            }
        }

        public TC Add<TC>(TC c, int h, int gap) where TC : Control
        {
            ApplyRole(c);
            c.SetBounds(X, Y, W, h);
            host.Controls.Add(c);
            Y += h + gap;
            return c;
        }
        public TC Add<TC>(TC c, int h) where TC : Control { return Add(c, h, T.D(4)); }
        public TC Place<TC>(TC c, int x, int w, int h) where TC : Control
        {
            ApplyRole(c);
            c.SetBounds(X + x, Y, w, h);
            host.Controls.Add(c);
            return c;
        }
        public void Gap(int g) { Y += g; }
    }

    class DControl : Control
    {
        public Surface BgRole = Surface.Main;
        protected bool Hover, Down;
        protected Point M = new Point(-1, -1);

        public DControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            BackColor = T.Main;
            ForeColor = T.Text;
            Font = T.Body;
        }

        public void SetRole(Surface role)
        {
            BgRole = role;
            BackColor = T.RoleColor(role);
        }

        public virtual void OnThemeApplied() { }

        protected override void OnMouseEnter(EventArgs e) { Hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hover = false; Down = false; M = new Point(-1, -1); Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseMove(MouseEventArgs e) { M = e.Location; Invalidate(); base.OnMouseMove(e); }
        protected override void OnMouseDown(MouseEventArgs e) { Down = true; M = e.Location; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { Down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected Graphics Prep(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            return g;
        }
    }

    class PageHeader : DControl
    {
        public string Sub;
        public PageHeader(string title, string sub) { Text = title; Sub = sub; }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            T.Txt(g, Text, T.Title, new Rectangle(0, 0, Width, T.D(32)), T.Text, T.L);
            T.Txt(g, Sub, T.Body, new Rectangle(0, T.D(34), Width, T.D(22)), T.Dim, T.L);
        }
    }

    class SectionLabel : DControl
    {
        public bool ShowRule;
        public SectionLabel(string text) { Text = text; }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            T.Txt(g, Text, T.SmallSemi, new Rectangle(0, 0, Width, Height), T.Dim, T.L);
            if (ShowRule)
            {
                Size sz = TextRenderer.MeasureText(g, Text, T.SmallSemi, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                using (var pen = new Pen(T.Divider)) g.DrawLine(pen, sz.Width + T.D(10), Height / 2, Width, Height / 2);
            }
        }
    }

    class InfoBox : DControl
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - T.D(2) - 1);
            T.DrawShadow(g, r, T.D(10));
            T.Fill(g, r, T.D(10), T.Card);
            T.Stroke(g, r, T.D(10), T.Border, 1);
            int p = T.D(14);
            TextRenderer.DrawText(g, Text, T.Body, new Rectangle(p, p, Width - 2 * p, Height - 2 * p), T.Dim,
                TextFormatFlags.WordBreak | TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix);
        }
    }

    // Compact shortcuts + status card in the right inspector panel.
    class ShortcutCard : DControl
    {
        public string ToggleKey = "F8";
        public string MenuKey = "F9";
        public string WarningText;

        public ShortcutCard() { SetRole(Surface.Side); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            T.Fill(g, r, T.D(12), T.Light ? T.Field : T.Card);
            T.Stroke(g, r, T.D(12), T.Border, 1);

            int pad = T.D(11);
            int y = pad;

            if (!string.IsNullOrEmpty(WarningText))
            {
                int wh = T.D(38);
                var wr = new RectangleF(pad, y, Width - 2 * pad, wh);
                T.Fill(g, wr, T.D(8), T.WarnBg);
                T.Stroke(g, wr, T.D(8), T.WarnBorder, 1);
                Icons.Draw(g, IconKind.Warning, new RectangleF(pad + T.D(8), y + T.D(5), T.D(15), T.D(15)));
                TextRenderer.DrawText(g, WarningText, T.Small, new Rectangle(pad + T.D(28), y + T.D(4), Width - 2 * pad - T.D(34), wh - T.D(6)),
                    T.Warn, TextFormatFlags.WordBreak | TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix);
                y += wh + T.D(8);
            }

            int rowH = T.D(24);
            int kw1 = T.DrawKeycap(g, ToggleKey, pad, y + T.D(1), T.D(21));
            T.Txt(g, "Show / hide crosshair", T.Body, new Rectangle(pad + kw1 + T.D(10), y, Width - 2 * pad - kw1 - T.D(10), rowH), T.Text, T.L);
            y += rowH + T.D(5);

            int kw2 = T.DrawKeycap(g, MenuKey, pad, y + T.D(1), T.D(21));
            T.Txt(g, "Open / hide window", T.Body, new Rectangle(pad + kw2 + T.D(10), y, Width - 2 * pad - kw2 - T.D(10), rowH), T.Text, T.L);
            y += rowH + T.D(8);

            using (var pen = new Pen(T.Divider)) g.DrawLine(pen, pad, y, Width - pad, y);
            y += T.D(7);

            Icons.Draw(g, IconKind.Monitor, new RectangleF(pad + T.D(1), y + T.D(1), T.D(17), T.D(17)));
            T.Txt(g, "Tip: Borderless / Windowed Fullscreen", T.Small, new Rectangle(pad + T.D(24), y, Width - 2 * pad - T.D(24), T.D(19)), T.Dim, T.L);
        }
    }

    // Numbered step guide card used on the Settings page.
    class StepGuideCard : DControl
    {
        readonly string[] steps;
        public StepGuideCard(string[] steps) { this.steps = steps; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - T.D(3) - 1);
            T.DrawShadow(g, r, T.D(12));
            T.Fill(g, r, T.D(12), T.Card);
            T.Stroke(g, r, T.D(12), T.Border, 1);

            int pad = T.D(16), y = T.D(14);
            int badge = T.D(22);
            for (int i = 0; i < steps.Length; i++)
            {
                var br = new RectangleF(pad, y + T.D(1), badge, badge);
                T.Fill(g, br, badge / 2f, T.AccentSoft);
                T.Stroke(g, br, badge / 2f, T.AccentBorder, 1);
                T.Txt(g, (i + 1).ToString(), T.SmallSemi, new Rectangle(pad, y + T.D(1), badge, badge), T.Accent, T.C);

                int tx = pad + badge + T.D(12);
                int tw = Width - tx - pad;
                Size sz = TextRenderer.MeasureText(g, steps[i], T.Body, new Size(tw, 200), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                int h = Math.Max(badge + T.D(2), sz.Height);
                TextRenderer.DrawText(g, steps[i], T.Body, new Rectangle(tx, y + T.D(2), tw, h + T.D(4)), T.Text,
                    TextFormatFlags.WordBreak | TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix);
                y += h + T.D(10);
            }
        }
    }

    // Polished About card with app mark, version pill, and safety note.
    class AboutCard : DControl
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - T.D(3) - 1);
            T.DrawShadow(g, r, T.D(12));
            T.Fill(g, r, T.D(12), T.Card);
            T.Stroke(g, r, T.D(12), T.Border, 1);

            int pad = T.D(16), ls = T.D(40);
            Logo.Draw(g, new RectangleF(pad, T.D(16), ls, ls), true);

            int tx = pad + ls + T.D(14);
            Size ns = TextRenderer.MeasureText(g, AppInfo.Name, T.Heading, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            T.Txt(g, AppInfo.Name, T.Heading, new Rectangle(tx, T.D(16), ns.Width + T.D(6), T.D(22)), T.Text, T.L);
            T.DrawPill(g, "v" + AppInfo.Version, T.Micro, tx + ns.Width + T.D(10), T.D(17), T.D(19), T.AccentSoft, T.Accent, T.AccentBorder);
            T.Txt(g, "Data folder: %APPDATA%\\CrosshairOverlay", T.Small, new Rectangle(tx, T.D(39), Width - tx - pad, T.D(18)), T.Dim, T.L);

            int dy = T.D(68);
            using (var pen = new Pen(T.Divider)) g.DrawLine(pen, pad, dy, Width - pad, dy);
            TextRenderer.DrawText(g, "Draws on top of your screen only — never reads or modifies game files or memory.",
                T.Small, new Rectangle(pad, dy + T.D(10), Width - 2 * pad, Height - dy - T.D(18)), T.Dim,
                TextFormatFlags.WordBreak | TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix);
        }
    }

    class LogoBox : DControl
    {
        public LogoBox() { SetRole(Surface.Side); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            int s = T.D(38), y = (Height - s) / 2;
            Logo.Draw(g, new RectangleF(0, y, s, s), true);
            int tx = s + T.D(11);
            T.Txt(g, "Crosshair", T.Logo, new Rectangle(tx, y, Width - tx, T.D(21)), T.Text, T.L);
            Size os = TextRenderer.MeasureText(g, "OVERLAY", T.Micro, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            T.Txt(g, "OVERLAY", T.Micro, new Rectangle(tx, y + T.D(21), os.Width + T.D(4), T.D(16)), T.Accent, T.L);
            T.DrawPill(g, "v" + AppInfo.Version, T.Micro, tx + os.Width + T.D(8), y + T.D(21), T.D(16), T.Field, T.Dim, T.Border);
        }
    }

    class NavItem : DControl
    {
        public IconKind Icon;
        public string Badge;
        public bool Selected;
        public NavItem(IconKind icon, string text) { Icon = icon; Text = text; SetRole(Surface.Side); Cursor = Cursors.Hand; }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            if (Selected)
            {
                T.Fill(g, r, T.D(10), T.AccentSoft);
                T.Stroke(g, r, T.D(10), Color.FromArgb(T.Light ? 110 : 90, T.AccentBorder), 1);
                T.Fill(g, new RectangleF(T.D(1), Height / 2f - T.D(9), T.D(3), T.D(18)), T.D(2), T.Accent);
            }
            else if (Hover)
            {
                T.Fill(g, r, T.D(10), T.CardHi);
            }
            // Soft colored squircle tile + crisp colorful vector icon
            int bs = T.D(28);
            var tile = new RectangleF(T.D(11), (Height - bs) / 2f, bs, bs);
            T.Fill(g, tile, T.D(8), Icons.BadgeTint(Icon, T.Light, Selected || Hover));
            int isz = T.D(17);
            Icons.Draw(g, Icon, new RectangleF(tile.X + (bs - isz) / 2f, tile.Y + (bs - isz) / 2f, isz, isz));

            int rightReserve = T.D(12);
            if (!string.IsNullOrEmpty(Badge))
            {
                Size bsTxt = TextRenderer.MeasureText(g, Badge, T.Micro, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                int bw = Math.Max(T.D(24), bsTxt.Width + T.D(12));
                int bh = T.D(20);
                var br = new Rectangle(Width - bw - T.D(10), (Height - bh) / 2, bw, bh);
                T.Fill(g, br, bh / 2f, Selected ? Color.FromArgb(T.Light ? 45 : 70, T.Accent) : T.Field);
                T.Txt(g, Badge, T.Micro, br, Selected ? T.Accent : T.Dim, T.C);
                rightReserve = bw + T.D(18);
            }
            T.Txt(g, Text, Selected ? T.Semi : T.Body, new Rectangle(T.D(48), 0, Width - T.D(48) - rightReserve, Height),
                Selected ? T.Text : (Hover ? T.Text : T.Dim), T.L);
        }
    }

    // Compact quick theme switcher in the sidebar footer.
    class ThemeSwitch : DControl
    {
        public Action<bool> Changed;
        public ThemeSwitch() { SetRole(Surface.Side); Cursor = Cursors.Hand; }
        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            bool wantLight = M.X < Width / 2;
            if (wantLight != T.Light && Changed != null) Changed(wantLight);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            var track = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            T.Fill(g, track, T.D(10), T.Field);
            T.Stroke(g, track, T.D(10), T.Border, 1);

            int pad = T.D(3);
            int half = (Width - 2 * pad) / 2;
            var rL = new Rectangle(pad, pad, half, Height - 2 * pad);
            var rD = new Rectangle(pad + half, pad, Width - 2 * pad - half, Height - 2 * pad);
            Rectangle active = T.Light ? rL : rD;
            T.DrawShadow(g, new RectangleF(active.X, active.Y, active.Width, active.Height), T.D(7));
            T.Fill(g, active, T.D(7), T.Card);
            T.Stroke(g, new RectangleF(active.X + 0.5f, active.Y + 0.5f, active.Width - 1, active.Height - 1), T.D(7), T.Border, 1);

            DrawSide(g, rL, IconKind.Sun, "Light", T.Light, Hover && rL.Contains(M));
            DrawSide(g, rD, IconKind.Moon, "Dark", !T.Light, Hover && rD.Contains(M));
        }

        void DrawSide(Graphics g, Rectangle r, IconKind icon, string label, bool active, bool hov)
        {
            Color fg = active ? T.Text : (hov ? T.Text : T.Dim);
            Size ts = TextRenderer.MeasureText(g, label, active ? T.SmallSemi : T.Small, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            int iw = T.D(16), total = iw + T.D(6) + ts.Width;
            int x = r.X + (r.Width - total) / 2;
            Icons.Draw(g, icon, new RectangleF(x, r.Y + (r.Height - iw) / 2f, iw, iw));
            T.Txt(g, label, active ? T.SmallSemi : T.Small, new Rectangle(x + iw + T.D(6), r.Y, ts.Width + T.D(4), r.Height), fg, T.L);
        }
    }

    class PowerToggle : DControl
    {
        public Func<bool> IsOn;
        public Func<string> KeyHint;
        public PowerToggle() { SetRole(Surface.Side); Cursor = Cursors.Hand; }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            bool on = IsOn != null && IsOn();
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - T.D(2) - 1);
            T.DrawShadow(g, r, T.D(12));
            T.Fill(g, r, T.D(12), on ? (Hover ? T.AccentSoft : (T.Light ? Color.White : T.Card)) : (Hover ? T.CardHi : T.Card));
            T.Stroke(g, r, T.D(12), on ? T.AccentBorder : (Hover ? T.HoverBorder : T.Border), on ? 1.25f : 1f);

            int p = T.D(13);
            // Status indicator dot
            int ds = T.D(8);
            Color dotC = on ? T.Success : T.Muted;
            if (on) using (var glow = new SolidBrush(Color.FromArgb(45, dotC))) g.FillEllipse(glow, p - T.D(3), T.D(16) - T.D(3), ds + T.D(6), ds + T.D(6));
            using (var b = new SolidBrush(dotC)) g.FillEllipse(b, p, T.D(16), ds, ds);

            T.Txt(g, "Overlay", T.Semi, new Rectangle(p + ds + T.D(8), T.D(10), Width - p - T.D(68), T.D(20)), T.Text, T.L);
            T.Txt(g, on ? "Active on screen" : "Hidden", T.Small, new Rectangle(p, T.D(33), Width - 2 * p, T.D(18)), on ? T.Success : T.Dim, T.L);

            Toggle.DrawSwitch(g, new RectangleF(Width - p - T.D(40), T.D(12), T.D(40), T.D(22)), on);

            int ky = T.D(58);
            string k = KeyHint != null ? KeyHint() : "F8";
            int kw = T.DrawKeycap(g, k, p, ky, T.D(20));
            T.Txt(g, "Show / hide", T.Small, new Rectangle(p + kw + T.D(8), ky, Width - p - kw - T.D(18), T.D(20)), T.Dim, T.L);
        }
    }

    static class Toggle
    {
        public static void DrawSwitch(Graphics g, RectangleF r, bool on)
        {
            Color track = on ? T.Accent : (T.Light ? T.Rgb(0xcbd5e1) : T.Rgb(0x364155));
            T.Fill(g, r, r.Height / 2f, track);
            float pad = T.D(3);
            float d = r.Height - 2 * pad;
            float x = on ? r.Right - d - pad : r.X + pad;
            using (var sh = new SolidBrush(Color.FromArgb(38, 0, 0, 0))) g.FillEllipse(sh, x, r.Y + pad + T.D(1), d, d);
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, x, r.Y + pad, d, d);
        }
    }

    class ToggleRow : DControl
    {
        bool on;
        public string Sub;
        public Action<bool> Changed;
        public ToggleRow(string label) { Text = label; Cursor = Cursors.Hand; }
        public bool Checked { get { return on; } set { on = value; Invalidate(); } }
        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            on = !on;
            Invalidate();
            if (Changed != null) Changed(on);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            if (Hover) T.Fill(g, new RectangleF(0, T.D(2), Width, Height - T.D(4)), T.D(8), T.CardHi);
            int pad = T.D(4);
            if (!string.IsNullOrEmpty(Sub))
            {
                T.Txt(g, Text, T.Body, new Rectangle(pad, T.D(5), Width - T.D(56), T.D(20)), Hover ? T.HoverText : T.Text, T.L);
                T.Txt(g, Sub, T.Small, new Rectangle(pad, T.D(24), Width - T.D(56), T.D(16)), T.Dim, T.L);
            }
            else
            {
                T.Txt(g, Text, T.Body, new Rectangle(pad, 0, Width - T.D(56), Height), Hover ? T.HoverText : T.Text, T.L);
            }
            Toggle.DrawSwitch(g, new RectangleF(Width - T.D(42) - pad, Height / 2f - T.D(11), T.D(40), T.D(22)), on);
        }
    }

    class SliderRow : DControl
    {
        public string Unit = "";
        public int LabelW;
        public Action<int> Changed;
        readonly int min, max;
        int val;
        bool drag;
        int repDir;
        readonly Timer rep = new Timer();

        public SliderRow(string label, int min, int max)
        {
            Text = label; this.min = min; this.max = max; LabelW = T.D(158);
            rep.Tick += delegate { rep.Interval = 45; Commit(val + repDir * StepSize); };
        }
        public int Value { get { return val; } set { val = Math.Max(min, Math.Min(max, value)); Invalidate(); } }

        int Cy { get { return Height / 2; } }
        Rectangle MinusR { get { int s = T.D(24); return new Rectangle(LabelW, Cy - s / 2, s, s); } }
        Rectangle ValR { get { int w = T.D(52), h = T.D(26); return new Rectangle(Width - w - T.D(2), Cy - h / 2, w, h); } }
        Rectangle PlusR { get { int s = T.D(24); return new Rectangle(ValR.Left - T.D(8) - s, Cy - s / 2, s, s); } }
        int TL { get { return MinusR.Right + T.D(12); } }
        int TR { get { return PlusR.Left - T.D(12); } }
        int KnobX { get { return TL + (int)Math.Round((double)(val - min) / Math.Max(1, max - min) * (TR - TL)); } }

        // Step: optional step size (e.g. 2 = even numbers only); null means 1.
        public Func<int> Step;
        int StepSize { get { return Step != null ? Math.Max(1, Step()) : 1; } }

        void Commit(int v)
        {
            int st = StepSize;
            if (st > 1)
            {
                v = (int)Math.Round(v / (double)st, MidpointRounding.AwayFromZero) * st;
                while (v < min) v += st;
                while (v > max) v -= st;
            }
            v = Math.Max(min, Math.Min(max, v));
            if (v == val) return;
            val = v;
            Invalidate();
            if (Changed != null) Changed(v);
        }
        void FromX(int x)
        {
            double t = (double)(x - TL) / Math.Max(1, TR - TL);
            Commit(min + (int)Math.Round(t * (max - min)));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (MinusR.Contains(e.Location)) { repDir = -1; Commit(val - StepSize); rep.Interval = 400; rep.Start(); }
            else if (PlusR.Contains(e.Location)) { repDir = 1; Commit(val + StepSize); rep.Interval = 400; rep.Start(); }
            else if (e.X >= TL - T.D(10) && e.X <= TR + T.D(10)) { drag = true; FromX(e.X); }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (drag) FromX(e.X);
            bool overInteractive = MinusR.Contains(e.Location) || PlusR.Contains(e.Location) || (e.X >= TL - T.D(10) && e.X <= TR + T.D(10));
            Cursor = overInteractive ? Cursors.Hand : Cursors.Default;
        }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); drag = false; rep.Stop(); }
        protected override void Dispose(bool disposing) { if (disposing) rep.Dispose(); base.Dispose(disposing); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            T.Txt(g, Text, T.Body, new Rectangle(T.D(4), 0, LabelW - T.D(12), Height), T.Text, T.L | TextFormatFlags.EndEllipsis);
            Btn(g, MinusR, "");
            Btn(g, PlusR, "");

            float th = T.D(5);
            Color trackBg = T.Light ? T.Rgb(0xe2e8f0) : T.Rgb(0x2a3244);
            T.Fill(g, new RectangleF(TL, Cy - th / 2f, TR - TL, th), th / 2f, trackBg);
            int kx = KnobX;
            if (kx > TL) T.Fill(g, new RectangleF(TL, Cy - th / 2f, kx - TL, th), th / 2f, T.Accent);

            bool near = Hover && Math.Abs(M.X - kx) < T.D(14);
            float kr = (drag || near) ? T.D(8) : T.D(7);
            if (drag || near)
                using (var b = new SolidBrush(Color.FromArgb(42, T.Accent))) g.FillEllipse(b, kx - kr - T.D(5), Cy - kr - T.D(5), 2 * kr + T.D(10), 2 * kr + T.D(10));
            using (var sh = new SolidBrush(Color.FromArgb(35, 0, 0, 0))) g.FillEllipse(sh, kx - kr, Cy - kr + T.D(1), 2 * kr, 2 * kr);
            using (var b = new SolidBrush(T.Knob)) g.FillEllipse(b, kx - kr, Cy - kr, 2 * kr, 2 * kr);
            if (T.KnobBorder != Color.Empty)
                using (var kp = new Pen(T.KnobBorder, T.D(2))) g.DrawEllipse(kp, kx - kr, Cy - kr, 2 * kr, 2 * kr);

            T.FillField(g, ValR, T.D(7), T.Field);
            T.Txt(g, val + Unit, T.Semi, ValR, T.Text, T.C);
        }

        void Btn(Graphics g, Rectangle r, string glyph)
        {
            bool h = Hover && r.Contains(M);
            T.FillField(g, r, T.D(6), h ? T.AccentSoft : T.Field);
            T.Txt(g, glyph, T.IconSmall, r, h ? T.Accent : T.Dim, T.C);
        }
    }

    class ChoiceRow : DControl
    {
        public string[] Items;
        public Action<int> Changed;
        public int LabelW;
        int idx;
        public ChoiceRow(string label, string[] items) { Text = label; Items = items; LabelW = T.D(158); Cursor = Cursors.Hand; }
        public int Index { get { return idx; } set { idx = Math.Max(0, Math.Min(Items.Length - 1, value)); Invalidate(); } }
        Rectangle Box { get { int h = T.D(32); return new Rectangle(LabelW, (Height - h) / 2, Width - LabelW - T.D(2), h); } }
        Rectangle LeftR { get { Rectangle b = Box; return new Rectangle(b.X, b.Y, T.D(34), b.Height); } }
        Rectangle RightR { get { Rectangle b = Box; return new Rectangle(b.Right - T.D(34), b.Y, T.D(34), b.Height); } }
        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (!Box.Contains(M) || Items.Length == 0) return;
            int n = Items.Length;
            idx = LeftR.Contains(M) ? (idx - 1 + n) % n : (idx + 1) % n;
            Invalidate();
            if (Changed != null) Changed(idx);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            T.Txt(g, Text, T.Body, new Rectangle(T.D(4), 0, LabelW - T.D(12), Height), T.Text, T.L);
            Rectangle b = Box;
            bool hBox = Hover && b.Contains(M);
            T.Fill(g, b, T.D(8), hBox ? T.CardHi : T.Field);
            T.Stroke(g, new RectangleF(b.X + 0.5f, b.Y + 0.5f, b.Width - 1, b.Height - 1), T.D(8), hBox ? T.HoverBorder : T.FieldBorder, 1);
            T.Txt(g, "", T.IconSmall, LeftR, LeftR.Contains(M) ? T.Accent : T.Dim, T.C);
            T.Txt(g, "", T.IconSmall, RightR, RightR.Contains(M) ? T.Accent : T.Dim, T.C);
            string s = Items.Length > 0 ? Items[idx] : "";
            T.Txt(g, s, T.Semi, new Rectangle(LeftR.Right, b.Y, RightR.Left - LeftR.Right, b.Height), T.Text, T.C | TextFormatFlags.EndEllipsis);
        }
    }

    // Click-to-bind key recorder: click the box, press any key on the keyboard, or Esc to cancel.
    class HotkeyRow : DControl, IMessageFilter
    {
        static HotkeyRow active;

        public Action<int> Changed;
        public Action<bool> ListeningChanged;
        public int LabelW;
        int keyCode;
        bool listening;
        Form hookedForm;

        public HotkeyRow(string label) { Text = label; LabelW = T.D(158); Cursor = Cursors.Hand; }
        public int KeyCode { get { return keyCode; } set { keyCode = value; Invalidate(); } }
        public bool Listening { get { return listening; } }

        Rectangle Box { get { int h = T.D(34); return new Rectangle(LabelW, (Height - h) / 2, Width - LabelW - T.D(2), h); } }

        public static void CancelActive()
        {
            if (active != null) active.StopListening();
        }

        void StartListening()
        {
            if (active != null && active != this) active.StopListening();
            if (listening) return;
            listening = true;
            active = this;
            Application.AddMessageFilter(this);
            hookedForm = FindForm();
            if (hookedForm != null) hookedForm.Deactivate += OnFormDeactivate;
            if (ListeningChanged != null) ListeningChanged(true);
            Invalidate();
        }

        void StopListening()
        {
            if (!listening) return;
            listening = false;
            if (active == this) active = null;
            Application.RemoveMessageFilter(this);
            if (hookedForm != null) { hookedForm.Deactivate -= OnFormDeactivate; hookedForm = null; }
            if (ListeningChanged != null) ListeningChanged(false);
            Invalidate();
        }

        void OnFormDeactivate(object sender, EventArgs e) { StopListening(); }

        static bool IsModifierOnly(int vk)
        {
            return vk == 0 || vk == 0x10 || vk == 0x11 || vk == 0x12
                || (vk >= 0xA0 && vk <= 0xA5) || vk == 0x5B || vk == 0x5C || vk == 0x5D || vk == 0xE7;
        }

        public bool PreFilterMessage(ref Message m)
        {
            if (!listening) return false;
            const int WM_KEYDOWN = 0x0100, WM_SYSKEYDOWN = 0x0104, WM_LBUTTONDOWN = 0x0201, WM_RBUTTONDOWN = 0x0204;
            if (m.Msg == WM_KEYDOWN || m.Msg == WM_SYSKEYDOWN)
            {
                int vk = m.WParam.ToInt32() & 0xFF;
                if (vk == (int)Keys.Escape) { StopListening(); return true; }
                if (IsModifierOnly(vk)) return true;
                keyCode = vk;
                StopListening();
                if (Changed != null) Changed(vk);
                return true;
            }
            if (m.Msg == WM_LBUTTONDOWN || m.Msg == WM_RBUTTONDOWN)
            {
                Point pt = PointToClient(Cursor.Position);
                if (!Box.Contains(pt)) StopListening();
            }
            return false;
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (!Box.Contains(M)) return;
            if (listening) StopListening();
            else StartListening();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible && listening) StopListening();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) StopListening();
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            T.Txt(g, Text, T.Body, new Rectangle(T.D(4), 0, LabelW - T.D(12), Height), T.Text, T.L);
            Rectangle b = Box;
            var bf = new RectangleF(b.X + 0.5f, b.Y + 0.5f, b.Width - 1, b.Height - 1);
            bool hBox = Hover && b.Contains(M);

            if (listening)
            {
                T.Stroke(g, new RectangleF(b.X - 0.5f, b.Y - 0.5f, b.Width + 1, b.Height + 1), T.D(9), Color.FromArgb(65, T.Accent), T.D(2));
                T.Fill(g, bf, T.D(8), T.AccentSoft);
                T.Stroke(g, bf, T.D(8), T.Accent, 1.5f);

                int ds = T.D(7);
                using (var dot = new SolidBrush(T.Accent)) g.FillEllipse(dot, b.X + T.D(12), b.Y + (b.Height - ds) / 2, ds, ds);
                T.Txt(g, "Press any key...", T.Semi, new Rectangle(b.X + T.D(26), b.Y, b.Width - T.D(82), b.Height), T.Accent, T.L);
                T.Txt(g, "Esc cancel", T.Small, new Rectangle(b.Right - T.D(74), b.Y, T.D(64), b.Height), T.Dim, T.R);
            }
            else
            {
                T.Fill(g, bf, T.D(8), hBox ? T.CardHi : T.Field);
                T.Stroke(g, bf, T.D(8), hBox ? T.HoverBorder : T.FieldBorder, 1);

                string label = T.KeyLabel(keyCode);
                int kh = T.D(22);
                int kw = T.DrawKeycap(g, label, b.X + T.D(8), b.Y + (b.Height - kh) / 2, kh);
                T.Txt(g, "Click to press a key", T.Small, new Rectangle(b.X + T.D(16) + kw, b.Y, b.Width - kw - T.D(26), b.Height),
                    hBox ? T.Accent : T.Dim, T.R);
            }
        }
    }

    class ColorRow : DControl
    {
        public int[] Sw;
        public Action<int> Changed;
        public int LabelW;
        int val;
        public ColorRow(string label, int[] sw) { Text = label; Sw = sw; LabelW = T.D(142); Cursor = Cursors.Hand; }
        public int Value { get { return val; } set { val = value; Invalidate(); } }
        Rectangle SwR(int i) { int s = T.D(24), gp = T.D(7); return new Rectangle(LabelW + i * (s + gp), T.D(8), s, s); }
        Rectangle CustomR { get { return new Rectangle(LabelW, T.D(44), T.D(214), T.D(32)); } }

        void Set(int v) { val = v; Invalidate(); if (Changed != null) Changed(v); }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            for (int i = 0; i < Sw.Length; i++) if (SwR(i).Contains(M)) { Set(Sw[i]); return; }
            if (CustomR.Contains(M))
            {
                using (var d = new ColorDialog { FullOpen = true, Color = T.Rgb(val) })
                    if (d.ShowDialog(FindForm()) == DialogResult.OK) Set(d.Color.ToArgb() & 0xFFFFFF);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            T.Txt(g, Text, T.Body, new Rectangle(T.D(4), 0, LabelW - T.D(12), T.D(38)), T.Text, T.L);
            for (int i = 0; i < Sw.Length; i++)
            {
                Rectangle r = SwR(i);
                bool sel = Sw[i] == val;
                if (sel)
                {
                    RectangleF rr = r;
                    rr.Inflate(T.D(3), T.D(3));
                    T.Stroke(g, rr, T.D(8), T.Accent, T.D(2));
                }
                T.Fill(g, r, T.D(6), T.Rgb(Sw[i]));
                // Always draw a crisp rim on very light or very dark swatches so they never vanish into the card
                if (T.IsLightColor(Sw[i]) || Sw[i] == 0)
                    T.Stroke(g, new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), T.D(6), Color.FromArgb(90, T.Dim), 1);
                if (Hover && r.Contains(M) && !sel)
                {
                    RectangleF rr = r;
                    rr.Inflate(T.D(2), T.D(2));
                    T.Stroke(g, rr, T.D(7), T.Dim, 1);
                }
            }
            Rectangle c = CustomR;
            bool hc = Hover && c.Contains(M);
            T.Fill(g, c, T.D(8), hc ? T.AccentSoft : T.Field);
            T.Stroke(g, new RectangleF(c.X + 0.5f, c.Y + 0.5f, c.Width - 1, c.Height - 1), T.D(8), hc ? T.AccentBorder : T.FieldBorder, 1);
            var sq = new Rectangle(c.X + T.D(9), c.Y + T.D(7), T.D(18), T.D(18));
            T.Fill(g, sq, T.D(5), T.Rgb(val));
            T.Stroke(g, new RectangleF(sq.X + 0.5f, sq.Y + 0.5f, sq.Width - 1, sq.Height - 1), T.D(5), Color.FromArgb(100, T.Dim), 1);
            T.Txt(g, "#" + val.ToString("X6"), T.Semi, new Rectangle(sq.Right + T.D(9), c.Y, T.D(70), c.Height), T.Text, T.L);
            T.Txt(g, "Custom color", T.SmallSemi, new Rectangle(sq.Right + T.D(82), c.Y, c.Right - sq.Right - T.D(90), c.Height), T.Accent, T.R);
        }
    }

    class ButtonX : DControl
    {
        public bool Primary;
        public bool Danger;
        public IconKind Icon;
        public string Glyph;
        public ButtonX(string text, IconKind icon, bool primary) { Text = text; Icon = icon; Primary = primary; Cursor = Cursors.Hand; }
        public ButtonX(string text, string glyph, bool primary) { Text = text; Glyph = glyph; Primary = primary; Cursor = Cursors.Hand; }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - T.D(2) - 1);
            Color bg, fg, bd = Color.Empty;
            if (Primary)
            {
                bg = Down ? T.AccentDown : (Hover ? T.AccentHi : T.Accent);
                fg = T.AccentText;
                if (!Down) T.DrawShadow(g, r, T.D(9));
            }
            else if (Danger)
            {
                bg = Hover ? Color.FromArgb(T.Light ? 24 : 45, T.Danger) : T.Card;
                fg = Hover ? T.Danger : T.Text;
                bd = Hover ? T.Danger : T.FieldBorder;
            }
            else
            {
                bg = Down ? T.Field : (Hover ? T.CardHi : T.Card);
                fg = T.Text;
                bd = Hover ? T.HoverBorder : T.FieldBorder;
                if (!Down) T.DrawShadow(g, r, T.D(9));
            }
            T.Fill(g, r, T.D(9), bg);
            if (bd != Color.Empty) T.Stroke(g, r, T.D(9), bd, 1);

            Size ts = TextRenderer.MeasureText(g, Text, T.Semi, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            bool hasVec = Icon != IconKind.None;
            bool hasGlyph = !hasVec && !string.IsNullOrEmpty(Glyph);
            int gw = (hasVec || hasGlyph) ? T.D(22) : 0;
            int x = (Width - ts.Width - gw) / 2;
            int cy = (int)r.Height;
            if (hasVec)
            {
                int isz = T.D(16);
                Icons.Draw(g, Icon, new RectangleF(x, (cy - isz) / 2f, isz, isz), Primary ? fg : Color.Empty);
            }
            else if (hasGlyph)
            {
                T.Txt(g, Glyph, T.IconSmall, new Rectangle(x, 0, T.D(18), cy), fg, T.C);
            }
            T.Txt(g, Text, T.Semi, new Rectangle(x + gw, 0, ts.Width + T.D(4), cy), fg, T.L);
        }
    }

    class TextField : DControl
    {
        public readonly TextBox Box;
        public IconKind LeadingIcon;
        public bool ShowClear = true;
        readonly string cue;

        public TextField(string cue)
        {
            this.cue = cue;
            Box = new TextBox { BorderStyle = BorderStyle.None, BackColor = T.Card, ForeColor = T.Text, Font = T.Body };
            Box.HandleCreated += delegate { T.SendMessage(Box.Handle, 0x1501, (IntPtr)1, this.cue); };
            Box.GotFocus += delegate { Invalidate(); };
            Box.LostFocus += delegate { Invalidate(); };
            Box.TextChanged += delegate { LayoutBox(); Invalidate(); };
            Controls.Add(Box);
            Cursor = Cursors.IBeam;
        }

        Rectangle ClearR { get { int s = T.D(22); return new Rectangle(Width - s - T.D(8), (Height - s) / 2, s, s); } }
        bool HasClear { get { return ShowClear && !string.IsNullOrEmpty(Box.Text); } }

        public override void OnThemeApplied()
        {
            Box.BackColor = T.Card;
            Box.ForeColor = T.Text;
        }

        void LayoutBox()
        {
            int h = Box.PreferredHeight;
            int left = LeadingIcon == IconKind.None ? T.D(13) : T.D(38);
            int right = HasClear ? T.D(34) : T.D(12);
            Box.SetBounds(left, (Height - h) / 2, Math.Max(T.D(20), Width - left - right), h);
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); LayoutBox(); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Cursor = HasClear && ClearR.Contains(e.Location) ? Cursors.Hand : Cursors.IBeam;
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (HasClear && ClearR.Contains(M))
            {
                Box.Text = "";
                Box.Focus();
                return;
            }
            Box.Focus();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            var r = new RectangleF(1f, 1f, Width - 2, Height - 2);
            if (Box.Focused)
            {
                T.Stroke(g, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), T.D(10), Color.FromArgb(65, T.Accent), T.D(2));
            }
            T.Fill(g, r, T.D(9), T.Card);
            T.Stroke(g, r, T.D(9), Box.Focused ? T.Accent : (Hover ? T.HoverBorder : T.FieldBorder), Box.Focused ? 1.5f : 1f);

            if (LeadingIcon != IconKind.None)
            {
                int isz = T.D(16);
                Icons.Draw(g, LeadingIcon, new RectangleF(T.D(12), (Height - isz) / 2f, isz, isz));
            }

            if (HasClear)
            {
                Rectangle cr = ClearR;
                bool hc = Hover && cr.Contains(M);
                if (hc) T.Fill(g, cr, cr.Height / 2f, T.Field);
                T.Txt(g, "", T.IconSmall, cr, hc ? T.Text : T.Dim, T.C);
            }
        }
    }

    class Segment : DControl
    {
        public string[] Items;
        public Color[] Dots;
        public int Index;
        public Action<int> Changed;
        public Segment(string[] items) { Items = items; Cursor = Cursors.Hand; }
        int SegW { get { return (Width - T.D(8)) / Items.Length; } }
        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            int i = Math.Max(0, Math.Min(Items.Length - 1, (M.X - T.D(4)) / Math.Max(1, SegW)));
            if (i == Index) return;
            Index = i;
            Invalidate();
            if (Changed != null) Changed(i);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            var outer = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            T.Fill(g, outer, T.D(10), T.Field);
            T.Stroke(g, outer, T.D(10), T.Border, 1);
            int w = SegW;
            for (int i = 0; i < Items.Length; i++)
            {
                var r = new Rectangle(T.D(4) + i * w, T.D(4), w, Height - T.D(8));
                bool sel = i == Index;
                bool h = Hover && r.Contains(M);
                if (sel)
                {
                    T.DrawShadow(g, r, T.D(7));
                    T.Fill(g, r, T.D(7), T.Card);
                    T.Stroke(g, new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), T.D(7), T.Border, 1);
                }
                else if (h)
                {
                    T.Fill(g, r, T.D(7), Color.FromArgb(T.Light ? 120 : 80, T.Card));
                }
                Color fg = sel ? T.Text : (h ? T.Text : T.Dim);
                Font f = sel ? T.SmallSemi : T.Small;
                if (Dots != null && i < Dots.Length)
                {
                    Size ts = TextRenderer.MeasureText(g, Items[i], f, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                    int ds = T.D(9), total = ds + T.D(6) + ts.Width;
                    int x = r.X + (r.Width - total) / 2;
                    int dy = r.Y + (r.Height - ds) / 2;
                    using (var b = new SolidBrush(Dots[i])) g.FillEllipse(b, x, dy, ds, ds);
                    using (var pen = new Pen(Color.FromArgb(145, T.Dim))) g.DrawEllipse(pen, x, dy, ds, ds);
                    T.Txt(g, Items[i], f, new Rectangle(x + ds + T.D(6), r.Y, ts.Width + T.D(4), r.Height), fg, T.L);
                }
                else
                {
                    T.Txt(g, Items[i], f, r, fg, T.C);
                }
            }
        }
    }

    class ThumbCard : DControl
    {
        public Func<Settings> Shape;
        public Func<int> Rgb;
        public string Sub;
        public bool Selected, ShowDelete, ShowStatus, StatusOn, Horizontal;
        public bool ShowSwatch;
        public int ThumbH;
        public int Bg = 2;
        public Action Deleted;

        public ThumbCard(string title) { Text = title; Cursor = Cursors.Hand; }
        Rectangle DelR { get { int s = T.D(22); return new Rectangle(Width - s - T.D(10), T.D(10), s, s); } }

        protected override void OnClick(EventArgs e)
        {
            if (ShowDelete && DelR.Contains(M)) { if (Deleted != null) Deleted(); return; }
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - T.D(2) - 1);
            T.DrawShadow(g, r, T.D(11));
            T.Fill(g, r, T.D(11), Selected ? T.AccentSoft : (Hover ? T.CardHi : T.Card));

            int p = T.D(7);
            int cardH = (int)r.Height;
            var thumb = Horizontal ? new Rectangle(p, p, cardH - 2 * p, cardH - 2 * p) : new Rectangle(p, p, Width - 2 * p, ThumbH);
            T.PaintBackdrop(g, thumb, Bg, T.D(7));
            if (Shape != null)
            {
                Settings s = Shape();
                g.SetClip(thumb);
                T.DrawCrosshair(g, s, Rgb != null ? Rgb() : s.MainColor, thumb, 0);
                g.ResetClip();
            }

            int ty = Horizontal ? cardH / 2 - T.D(19) : thumb.Bottom + T.D(6);
            int left = Horizontal ? thumb.Right + T.D(11) : T.D(10);
            int tx = left;
            if (ShowStatus)
            {
                Color dotC = StatusOn ? T.Accent : T.Muted;
                using (var b = new SolidBrush(dotC)) g.FillEllipse(b, tx, ty + T.D(6), T.D(7), T.D(7));
                tx += T.D(12);
            }
            T.Txt(g, Text, T.Semi, new Rectangle(tx, ty, Width - tx - T.D(8), T.D(19)), T.Text, T.L | TextFormatFlags.EndEllipsis);
            if (!string.IsNullOrEmpty(Sub))
            {
                int sx = left;
                if (ShowSwatch && Rgb != null)
                {
                    int col = Rgb();
                    var sq = new Rectangle(sx, ty + T.D(23), T.D(10), T.D(10));
                    T.Fill(g, sq, T.D(3), T.Rgb(col));
                    T.Stroke(g, sq, T.D(3), Color.FromArgb(100, T.Dim), 1);
                    sx += T.D(15);
                }
                Color subC = ShowStatus && StatusOn ? T.Accent : T.Dim;
                T.Txt(g, Sub, T.Small, new Rectangle(sx, ty + T.D(20), Width - sx - T.D(8), T.D(17)), subC, T.L | TextFormatFlags.EndEllipsis);
            }

            if (Selected) T.Stroke(g, new RectangleF(1f, 1f, Width - 2, cardH - 2), T.D(11), T.Accent, T.D(2));
            else T.Stroke(g, r, T.D(11), Hover ? T.HoverBorder : T.Border, 1);

            if (ShowDelete && Hover)
            {
                Rectangle d = DelR;
                using (var b = new SolidBrush(d.Contains(M) ? T.Danger : Color.FromArgb(200, 30, 33, 40))) g.FillEllipse(b, d);
                T.Txt(g, "", T.IconSmall, d, Color.White, T.C);
            }
        }
    }

    class PreviewBox : DControl
    {
        public Func<Settings> Cfg;
        public Func<int> Rgb;
        public Func<string> Label;
        public int Zoom = 4;
        public int Bg;
        public Action ZoomChanged;

        public PreviewBox() { SetRole(Surface.Side); }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int z = Math.Max(1, Math.Min(10, Zoom + (e.Delta > 0 ? 1 : -1)));
            if (z == Zoom) return;
            Zoom = z;
            Invalidate();
            if (ZoomChanged != null) ZoomChanged();
        }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Focus(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            var full = new RectangleF(0.5f, 0.5f, Width - 1, Height - T.D(2) - 1);
            T.DrawShadow(g, full, T.D(14));
            using (GraphicsPath clip = T.Round(full, T.D(14)))
            {
                g.SetClip(clip);
                PaintBg(g);
                PaintPixelGrid(g);
                if (Cfg != null) T.DrawCrosshair(g, Cfg(), Rgb(), new Rectangle(0, 0, Width, (int)full.Height), Zoom);
                PaintCenterMarks(g, (int)full.Height);
                g.ResetClip();
            }

            // Frosted HUD pill: active crosshair name (top-left)
            string nm = Label != null ? Label() : null;
            if (!string.IsNullOrEmpty(nm))
            {
                Size ns = TextRenderer.MeasureText(g, nm, T.SmallSemi, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                int nw = Math.Min(Width - T.D(82), ns.Width + T.D(16));
                var lp = new Rectangle(T.D(10), T.D(10), nw, T.D(22));
                T.Fill(g, lp, T.D(11), Color.FromArgb(165, 15, 23, 42));
                T.Txt(g, nm, T.SmallSemi, new Rectangle(lp.X + T.D(8), lp.Y, lp.Width - T.D(16), lp.Height), Color.White, T.L);
            }

            // Frosted HUD pill: zoom level (top-right)
            var pill = new Rectangle(Width - T.D(50), T.D(10), T.D(40), T.D(22));
            T.Fill(g, pill, T.D(11), Color.FromArgb(165, 15, 23, 42));
            T.Txt(g, Zoom + "×", T.SmallSemi, pill, Color.White, T.C);

            T.Stroke(g, full, T.D(14), T.Border, 1);
        }

        void PaintBg(Graphics g) { T.PaintBackdrop(g, new Rectangle(0, 0, Width, Height), Bg); }

        // One grid cell = one real screen pixel. Lines sit on pixel boundaries, aligned to the screen centre.
        void PaintPixelGrid(Graphics g)
        {
            if (Zoom < 3) return;
            SmoothingMode sm = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;
            int alpha = Bg == 0 ? 16 : 24;
            Color c = Bg == 0 ? Color.FromArgb(alpha, 255, 255, 255) : Color.FromArgb(alpha, 0, 0, 0);
            using (var pen = new Pen(c))
            {
                int cx = Width / 2, cy = (Height - T.D(2)) / 2;
                for (int x = cx % Zoom; x < Width; x += Zoom) g.DrawLine(pen, x, 0, x, Height);
                for (int y = cy % Zoom; y < Height; y += Zoom) g.DrawLine(pen, 0, y, Width, y);
            }
            g.SmoothingMode = sm;
        }

        // Small arrows on the edges pointing at the exact screen-centre lines.
        void PaintCenterMarks(Graphics g, int h)
        {
            float cx = Width / 2f, cy = h / 2f, s = T.D(5), e = T.D(8);
            using (var b = new SolidBrush(Color.FromArgb(220, T.Accent)))
            {
                g.FillPolygon(b, new[] { new PointF(cx - s, 0), new PointF(cx + s, 0), new PointF(cx, e) });
                g.FillPolygon(b, new[] { new PointF(cx - s, h), new PointF(cx + s, h), new PointF(cx, h - e) });
                g.FillPolygon(b, new[] { new PointF(0, cy - s), new PointF(0, cy + s), new PointF(e, cy) });
                g.FillPolygon(b, new[] { new PointF(Width, cy - s), new PointF(Width, cy + s), new PointF(Width - e, cy) });
            }
        }
    }
}
