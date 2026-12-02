// Custom-drawn dark UI controls.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CrosshairOverlay
{
    static class T
    {
        public static float S = 1f;
        public static int D(int v) { return (int)Math.Round(v * S); }

        public static Color Rgb(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }

        // Theme. true = white with orange accent, false = the original dark teal look.
        public static bool Light = true;

        public static Color Side, Main, Card, CardHi, Border, Text, Dim, Accent, AccentHi, AccentText, Danger, Thumb;
        // Field: small input surfaces (sliders' +/- and value boxes, text boxes, info boxes)
        // HoverBorder: card outline on hover; Knob*: slider handle; Ring: selected colour swatch; HoverText: row text on hover
        public static Color Field, FieldBorder, HoverBorder, Knob, KnobBorder, Ring, HoverText;
        public static bool DarkTitleBar;
        public static int CaptionBgr;            // title bar colour as COLORREF (0x00BBGGRR)
        public static string ScrollTheme;        // visual style for scroll bars

        static void ApplyTheme()
        {
            Danger = Rgb(0xef4444);
            if (Light)
            {
                // grey page, white panels and cards with clear outlines, darker text, deeper orange
                Side = Rgb(0xffffff); Main = Rgb(0xe8ebf0); Card = Rgb(0xffffff); CardHi = Rgb(0xffedd5);
                Border = Rgb(0xcfd5de); Text = Rgb(0x111827); Dim = Rgb(0x4b5563);
                Accent = Rgb(0xea580c); AccentHi = Rgb(0xf97316); AccentText = Rgb(0xffffff);
                Thumb = Rgb(0x1c1f26); Field = Rgb(0xffffff); FieldBorder = Border; HoverBorder = Rgb(0xfb923c);
                Knob = Rgb(0xffffff); KnobBorder = Accent; Ring = Text; HoverText = Rgb(0x000000);
                DarkTitleBar = false; CaptionBgr = 0xffffff; ScrollTheme = "Explorer";
            }
            else
            {
                Side = Rgb(0x111318); Main = Rgb(0x171a20); Card = Rgb(0x1f232b); CardHi = Rgb(0x2a2f3a);
                Border = Rgb(0x323844); Text = Rgb(0xe8eaef); Dim = Rgb(0x8b93a1);
                Accent = Rgb(0x2dd4bf); AccentHi = Rgb(0x5eead4); AccentText = Rgb(0x04211e);
                Thumb = Rgb(0x0d0f13); Field = Card; FieldBorder = Color.Empty; HoverBorder = Rgb(0x3d4452);
                Knob = Color.White; KnobBorder = Color.Empty; Ring = Color.White; HoverText = Color.White;
                DarkTitleBar = true; CaptionBgr = 0x181311; ScrollTheme = "DarkMode_Explorer";
            }
        }

        // Order matters when two colours are equal: Field before Card, Side before Card.
        static Color[] Palette() { return new[] { Side, Main, Field, Card, CardHi, Border, Text, Dim, Accent, Thumb }; }

        // Switch theme while the app is open: swaps the colours of every control under `root`.
        public static void SetTheme(bool light, Control root)
        {
            Color[] from = Palette();
            Light = light;
            ApplyTheme();
            Color[] to = Palette();
            Recolor(root, from, to);
        }

        static Color Map(Color c, Color[] from, Color[] to)
        {
            for (int i = 0; i < from.Length; i++) if (from[i].ToArgb() == c.ToArgb()) return to[i];
            return c;
        }

        static void Recolor(Control c, Color[] from, Color[] to)
        {
            c.BackColor = Map(c.BackColor, from, to);
            c.ForeColor = Map(c.ForeColor, from, to);
            foreach (Control child in c.Controls) Recolor(child, from, to);
            c.Invalidate();
        }

        // title bar colours for any window of the app
        public static void StyleTitleBar(IntPtr hwnd)
        {
            try
            {
                int dark = DarkTitleBar ? 1 : 0;
                if (DwmSetWindowAttribute(hwnd, 20, ref dark, 4) != 0) DwmSetWindowAttribute(hwnd, 19, ref dark, 4);
                int caption = CaptionBgr;
                DwmSetWindowAttribute(hwnd, 35, ref caption, 4);
            }
            catch { }
        }

        public static Font Body, Small, Bold, Title, Logo, Icon, IconSmall;

        public static void Init(float scale)
        {
            S = scale;
            ApplyTheme();
            const string fam = "Segoe UI";
            Body = new Font(fam, 9.5f);
            Small = new Font(fam, 8.5f);
            Bold = new Font(fam, 9.5f, FontStyle.Bold);
            Title = new Font(fam, 16f, FontStyle.Bold);
            Logo = new Font("Segoe UI", 12.5f, FontStyle.Bold);
            string ic = IconFamily();
            Icon = new Font(ic, 11f);
            IconSmall = new Font(ic, 8f);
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

        // input-like surface (value boxes, +/- buttons, dropdowns): outlined in the white theme
        public static void FillField(Graphics g, RectangleF r, float rad, Color c)
        {
            Fill(g, r, rad, c);
            if (FieldBorder != Color.Empty)
                Stroke(g, new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), rad, FieldBorder, 1);
        }

        // ---- backgrounds behind crosshair previews: 0 = dark, 1 = light, 2 = game wall ----
        static Bitmap wall;

        // a plaster-like wall texture in mid tones, so both light and dark crosshairs stay visible
        static Bitmap Wall()
        {
            if (wall != null) return wall;
            const int n = 320;
            var rnd = new Random(1234);
            // smooth "value noise" at two scales (soft cloudy plaster) + fine grain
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
                tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty); // smoothstep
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
                    float shade = 1f - fy * 0.10f; // slightly darker towards the bottom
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
                using (var b = new LinearGradientBrush(r, Rgb(0xe9ecf0), Rgb(0xb8bfc9), 90f)) g.FillRectangle(b, r);
            }
            else if (mode == 2)
            {
                InterpolationMode im = g.InterpolationMode;
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                Bitmap w = Wall();
                // keep the texture at its own scale (crop instead of stretching), so cards and preview match
                int sw = Math.Min(w.Width, r.Width), sh = Math.Min(w.Height, r.Height);
                g.DrawImage(w, r, new Rectangle((w.Width - sw) / 2, (w.Height - sh) / 2, sw, sh), GraphicsUnit.Pixel);
                g.InterpolationMode = im;
            }
            else
            {
                using (var b = new LinearGradientBrush(r, Rgb(0x222731), Rgb(0x0c0e12), 90f)) g.FillRectangle(b, r);
            }
        }

        // fill a rounded preview area with the chosen backdrop
        public static void PaintBackdrop(Graphics g, Rectangle r, int mode, float radius)
        {
            using (GraphicsPath p = Round(r, radius))
            {
                Region old = g.Clip;
                g.SetClip(p, CombineMode.Intersect);
                PaintBackdrop(g, r, mode);
                g.Clip = old;
            }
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
                // (cx, cy) is the screen-centre line: bitmap pixel `ext` is the screen pixel just right/below it,
                // exactly like the overlay (which puts pixel `ext` on screen pixel Width/2, Height/2).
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

    class Stacker
    {
        readonly Control host;
        public int X, Y, W;
        public Stacker(Control host, int x, int y, int w) { this.host = host; X = x; Y = y; W = w; }
        public TC Add<TC>(TC c, int h, int gap) where TC : Control
        {
            c.SetBounds(X, Y, W, h);
            host.Controls.Add(c);
            Y += h + gap;
            return c;
        }
        public TC Add<TC>(TC c, int h) where TC : Control { return Add(c, h, T.D(4)); }
        public TC Place<TC>(TC c, int x, int w, int h) where TC : Control
        {
            c.SetBounds(X + x, Y, w, h);
            host.Controls.Add(c);
            return c;
        }
        public void Gap(int g) { Y += g; }
    }

    class DControl : Control
    {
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
            T.Txt(g, Text, T.Title, new Rectangle(0, 0, Width, T.D(34)), T.Text, T.L);
            T.Txt(g, Sub, T.Body, new Rectangle(0, T.D(36), Width, T.D(22)), T.Dim, T.L);
        }
    }

    class SectionLabel : DControl
    {
        public SectionLabel(string text) { Text = text; }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            Size sz = TextRenderer.MeasureText(g, Text, T.Bold, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            T.Txt(g, Text, T.Bold, new Rectangle(0, 0, Width, Height), T.Dim, T.L);
            using (var pen = new Pen(T.Border)) g.DrawLine(pen, sz.Width + T.D(10), Height / 2, Width, Height / 2);
        }
    }

    class InfoBox : DControl
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            T.FillField(g, new RectangleF(0, 0, Width, Height), T.D(10), T.Field);
            int p = T.D(14);
            TextRenderer.DrawText(g, Text, T.Body, new Rectangle(p, p, Width - 2 * p, Height - 2 * p), T.Dim,
                TextFormatFlags.WordBreak | TextFormatFlags.Left | TextFormatFlags.Top);
        }
    }

    class LogoBox : DControl
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            int s = T.D(38), y = (Height - s) / 2;
            Logo.Draw(g, new RectangleF(0, y, s, s), true);
            T.Txt(g, "CROSSHAIR", T.Logo, new Rectangle(s + T.D(10), 0, Width, Height / 2 + T.D(2)), T.Text, T.L);
            T.Txt(g, "OVERLAY", T.Small, new Rectangle(s + T.D(11), Height / 2 + T.D(2), Width, Height / 2 - T.D(4)), T.Accent, T.L);
        }
    }

    class NavItem : DControl
    {
        public string Glyph;
        public bool Selected;
        public NavItem(string glyph, string text) { Glyph = glyph; Text = text; BackColor = T.Side; Cursor = Cursors.Hand; }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            var r = new RectangleF(0, 0, Width - 1, Height - 1);
            if (Selected) T.Fill(g, r, T.D(8), T.CardHi);
            else if (Hover) T.Fill(g, r, T.D(8), T.Field);
            if (Selected) T.Fill(g, new RectangleF(0, Height / 2 - T.D(9), T.D(3), T.D(18)), T.D(2), T.Accent);
            T.Txt(g, Glyph, T.Icon, new Rectangle(T.D(14), 0, T.D(24), Height), Selected ? T.Accent : T.Dim, T.C);
            T.Txt(g, Text, Selected ? T.Bold : T.Body, new Rectangle(T.D(48), 0, Width - T.D(52), Height), Selected || Hover ? T.Text : T.Dim, T.L);
        }
    }

    class PowerToggle : DControl
    {
        public Func<bool> IsOn;
        public Func<string> KeyHint;
        public PowerToggle() { BackColor = T.Side; Cursor = Cursors.Hand; }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            bool on = IsOn != null && IsOn();
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            T.Fill(g, r, T.D(12), Hover ? T.CardHi : T.Card);
            T.Stroke(g, r, T.D(12), on ? Color.FromArgb(120, T.Accent) : T.Border, 1);
            int p = T.D(14);
            T.Txt(g, "Crosshair", T.Bold, new Rectangle(p, T.D(10), Width, T.D(22)), T.Text, T.L);
            T.Txt(g, on ? "Showing" : "Hidden", T.Body, new Rectangle(p, T.D(32), Width, T.D(20)), on ? T.Accent : T.Dim, T.L);
            T.Txt(g, "Press " + (KeyHint != null ? KeyHint() : "") + " to show / hide", T.Small, new Rectangle(p, T.D(54), Width, T.D(20)), T.Dim, T.L);
            Toggle.DrawSwitch(g, new RectangleF(Width - p - T.D(42), T.D(14), T.D(42), T.D(22)), on);
        }
    }

    static class Toggle
    {
        public static void DrawSwitch(Graphics g, RectangleF r, bool on)
        {
            T.Fill(g, r, r.Height / 2, on ? T.Accent : T.Border);
            float d = r.Height - T.D(6);
            float x = on ? r.Right - d - T.D(3) : r.X + T.D(3);
            using (var b = new SolidBrush(on ? Color.White : T.Dim)) g.FillEllipse(b, x, r.Y + T.D(3), d, d);
        }
    }

    class ToggleRow : DControl
    {
        bool on;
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
            T.Txt(g, Text, T.Body, new Rectangle(0, 0, Width - T.D(60), Height), Hover ? T.HoverText : T.Text, T.L);
            Toggle.DrawSwitch(g, new RectangleF(Width - T.D(42), Height / 2 - T.D(11), T.D(42), T.D(22)), on);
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
            Text = label; this.min = min; this.max = max; LabelW = T.D(150);
            rep.Tick += delegate { rep.Interval = 45; Commit(val + repDir * StepSize); };
        }
        public int Value { get { return val; } set { val = Math.Max(min, Math.Min(max, value)); Invalidate(); } }

        int Cy { get { return Height / 2; } }
        Rectangle MinusR { get { int s = T.D(24); return new Rectangle(LabelW, Cy - s / 2, s, s); } }
        Rectangle ValR { get { int w = T.D(52), h = T.D(26); return new Rectangle(Width - w - 1, Cy - h / 2, w, h); } }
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
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (drag) FromX(e.X); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); drag = false; rep.Stop(); }
        protected override void Dispose(bool disposing) { if (disposing) rep.Dispose(); base.Dispose(disposing); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            T.Txt(g, Text, T.Body, new Rectangle(0, 0, LabelW - T.D(8), Height), T.Text, T.L | TextFormatFlags.EndEllipsis);
            Btn(g, MinusR, "");
            Btn(g, PlusR, "");
            float th = T.D(4);
            T.Fill(g, new RectangleF(TL, Cy - th / 2, TR - TL, th), th / 2, T.Border);
            int kx = KnobX;
            if (kx > TL) T.Fill(g, new RectangleF(TL, Cy - th / 2, kx - TL, th), th / 2, T.Accent);
            bool near = Hover && Math.Abs(M.X - kx) < T.D(14);
            float kr = (drag || near) ? T.D(8) : T.D(7);
            if (drag || near)
                using (var b = new SolidBrush(Color.FromArgb(55, T.Accent))) g.FillEllipse(b, kx - kr - T.D(5), Cy - kr - T.D(5), 2 * kr + T.D(10), 2 * kr + T.D(10));
            using (var b = new SolidBrush(T.Knob)) g.FillEllipse(b, kx - kr, Cy - kr, 2 * kr, 2 * kr);
            if (T.KnobBorder != Color.Empty) using (var kp = new Pen(T.KnobBorder, T.D(2))) g.DrawEllipse(kp, kx - kr, Cy - kr, 2 * kr, 2 * kr);
            T.FillField(g, ValR, T.D(7), T.Field);
            T.Txt(g, val + Unit, T.Bold, ValR, T.Text, T.C);
        }

        void Btn(Graphics g, Rectangle r, string glyph)
        {
            bool h = Hover && r.Contains(M);
            T.FillField(g, r, T.D(6), h ? T.CardHi : T.Field);
            T.Txt(g, glyph, T.IconSmall, r, h ? T.Accent : T.Dim, T.C);
        }
    }

    class ChoiceRow : DControl
    {
        public string[] Items;
        public Action<int> Changed;
        public int LabelW;
        int idx;
        public ChoiceRow(string label, string[] items) { Text = label; Items = items; LabelW = T.D(150); Cursor = Cursors.Hand; }
        public int Index { get { return idx; } set { idx = Math.Max(0, Math.Min(Items.Length - 1, value)); Invalidate(); } }
        Rectangle Box { get { int h = T.D(32); return new Rectangle(LabelW, (Height - h) / 2, Width - LabelW - 1, h); } }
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
            T.Txt(g, Text, T.Body, new Rectangle(0, 0, LabelW - T.D(8), Height), T.Text, T.L);
            Rectangle b = Box;
            T.FillField(g, b, T.D(8), Hover && b.Contains(M) ? T.CardHi : T.Field);
            T.Txt(g, "", T.IconSmall, LeftR, LeftR.Contains(M) ? T.Accent : T.Dim, T.C);
            T.Txt(g, "", T.IconSmall, RightR, RightR.Contains(M) ? T.Accent : T.Dim, T.C);
            string s = Items.Length > 0 ? Items[idx] : "";
            T.Txt(g, s, T.Bold, new Rectangle(LeftR.Right, b.Y, RightR.Left - LeftR.Right, b.Height), T.Text, T.C | TextFormatFlags.EndEllipsis);
        }
    }

    class ColorRow : DControl
    {
        public int[] Sw;
        public Action<int> Changed;
        public int LabelW;
        int val;
        public ColorRow(string label, int[] sw) { Text = label; Sw = sw; LabelW = T.D(150); Cursor = Cursors.Hand; }
        public int Value { get { return val; } set { val = value; Invalidate(); } }
        Rectangle SwR(int i) { int s = T.D(24), gp = T.D(7); return new Rectangle(LabelW + i * (s + gp), T.D(6), s, s); }
        Rectangle CustomR { get { return new Rectangle(LabelW, T.D(42), T.D(200), T.D(30)); } }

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
            T.Txt(g, Text, T.Body, new Rectangle(0, 0, LabelW - T.D(8), T.D(36)), T.Text, T.L);
            for (int i = 0; i < Sw.Length; i++)
            {
                Rectangle r = SwR(i);
                if (Sw[i] == val) { RectangleF rr = r; rr.Inflate(T.D(3), T.D(3)); T.Stroke(g, rr, T.D(8), T.Ring, T.D(2)); }
                T.Fill(g, r, T.D(6), T.Rgb(Sw[i]));
                if (Sw[i] == 0) T.Stroke(g, r, T.D(6), T.Border, 1);
                if (Hover && r.Contains(M) && Sw[i] != val) T.Stroke(g, r, T.D(6), T.Dim, 1);
            }
            Rectangle c = CustomR;
            T.FillField(g, c, T.D(8), Hover && c.Contains(M) ? T.CardHi : T.Field);
            var sq = new Rectangle(c.X + T.D(8), c.Y + T.D(7), T.D(16), T.D(16));
            T.Fill(g, sq, T.D(4), T.Rgb(val));
            T.Stroke(g, sq, T.D(4), T.Border, 1);
            T.Txt(g, "#" + val.ToString("X6"), T.Bold, new Rectangle(sq.Right + T.D(8), c.Y, T.D(70), c.Height), T.Text, T.L);
            T.Txt(g, "Custom color...", T.Body, new Rectangle(sq.Right + T.D(80), c.Y, c.Right - sq.Right - T.D(86), c.Height), T.Accent, T.L);
        }
    }

    class ButtonX : DControl
    {
        public bool Primary;
        public string Glyph;
        public bool HeartIcon;
        public ButtonX(string text, string glyph, bool primary) { Text = text; Glyph = glyph; Primary = primary; Cursor = Cursors.Hand; }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            Color bg = Primary ? (Down ? T.Accent : Hover ? T.AccentHi : T.Accent) : (Hover ? T.CardHi : T.Card);
            Color fg = Primary ? T.AccentText : T.Text;
            T.Fill(g, r, T.D(8), bg);
            if (!Primary) T.Stroke(g, r, T.D(8), T.Border, 1);
            Size ts = TextRenderer.MeasureText(g, Text, T.Bold, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            int gw = (HeartIcon || !string.IsNullOrEmpty(Glyph)) ? T.D(24) : 0;
            int x = (Width - ts.Width - gw) / 2;
            if (HeartIcon) Heart.Draw(g, new RectangleF(x + T.D(1), Height / 2f - T.D(6), T.D(15), T.D(13)), true, fg);
            else if (gw > 0) T.Txt(g, Glyph, T.IconSmall, new Rectangle(x, 0, T.D(18), Height), fg, T.C);
            T.Txt(g, Text, T.Bold, new Rectangle(x + gw, 0, ts.Width + T.D(4), Height), fg, T.L);
        }
    }

    class TextField : DControl
    {
        public readonly TextBox Box;
        readonly string cue;
        public TextField(string cue)
        {
            this.cue = cue;
            Box = new TextBox { BorderStyle = BorderStyle.None, BackColor = T.Field, ForeColor = T.Text, Font = T.Body };
            Box.HandleCreated += delegate { T.SendMessage(Box.Handle, 0x1501, (IntPtr)1, this.cue); };
            Box.GotFocus += delegate { Invalidate(); };
            Box.LostFocus += delegate { Invalidate(); };
            Controls.Add(Box);
            Cursor = Cursors.IBeam;
        }
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            int h = Box.PreferredHeight;
            Box.SetBounds(T.D(12), (Height - h) / 2, Width - T.D(24), h);
        }
        protected override void OnClick(EventArgs e) { base.OnClick(e); Box.Focus(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            T.Fill(g, r, T.D(8), T.Field);
            T.Stroke(g, r, T.D(8), Box.Focused ? T.Accent : T.Border, 1);
        }
    }

    class Segment : DControl
    {
        public string[] Items;
        public int Index;
        public Action<int> Changed;
        public Segment(string[] items) { Items = items; Cursor = Cursors.Hand; }
        int SegW { get { return (Width - T.D(8)) / Items.Length; } }
        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            int i = Math.Max(0, Math.Min(Items.Length - 1, (M.X - T.D(4)) / Math.Max(1, SegW)));
            Index = i;
            Invalidate();
            if (Changed != null) Changed(i);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            T.FillField(g, new RectangleF(0, 0, Width, Height), T.D(9), T.Field);
            int w = SegW;
            for (int i = 0; i < Items.Length; i++)
            {
                var r = new Rectangle(T.D(4) + i * w, T.D(4), w, Height - T.D(8));
                if (i == Index) T.Fill(g, r, T.D(7), T.CardHi);
                bool h = Hover && r.Contains(M);
                T.Txt(g, Items[i], i == Index ? T.Bold : T.Body, r, i == Index ? T.Accent : (h ? T.Text : T.Dim), T.C);
            }
        }
    }

    class ThumbCard : DControl
    {
        public Func<Settings> Shape;
        public Func<int> Rgb;
        public string Sub;
        public bool Selected, ShowDelete, ShowStatus, StatusOn, Horizontal;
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
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            T.Fill(g, r, T.D(10), Hover ? T.CardHi : T.Card);
            int p = T.D(6);
            var thumb = Horizontal ? new Rectangle(p, p, Height - 2 * p, Height - 2 * p) : new Rectangle(p, p, Width - 2 * p, ThumbH);
            T.PaintBackdrop(g, thumb, Bg, T.D(7));
            if (Shape != null)
            {
                Settings s = Shape();
                g.SetClip(thumb);
                T.DrawCrosshair(g, s, Rgb != null ? Rgb() : s.MainColor, thumb, 0);
                g.ResetClip();
            }
            int ty = Horizontal ? Height / 2 - T.D(20) : thumb.Bottom + T.D(6);
            int left = Horizontal ? thumb.Right + T.D(10) : T.D(10);
            int tx = left;
            if (ShowStatus)
            {
                using (var b = new SolidBrush(StatusOn ? T.Accent : T.Border)) g.FillEllipse(b, tx, ty + T.D(7), T.D(7), T.D(7));
                tx += T.D(12);
            }
            T.Txt(g, Text, T.Bold, new Rectangle(tx, ty, Width - tx - T.D(6), T.D(20)), T.Text, T.L | TextFormatFlags.EndEllipsis);
            if (!string.IsNullOrEmpty(Sub))
                T.Txt(g, Sub, T.Small, new Rectangle(left, ty + T.D(20), Width - left - T.D(6), T.D(18)), T.Dim, T.L | TextFormatFlags.EndEllipsis);
            if (Selected) T.Stroke(g, new RectangleF(1, 1, Width - 2, Height - 2), T.D(10), T.Accent, T.D(2));
            else T.Stroke(g, r, T.D(10), Hover ? T.HoverBorder : T.Border, 1);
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
        public int Zoom = 4;
        public int Bg;
        public Action ZoomChanged;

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
            var full = new RectangleF(0, 0, Width - 1, Height - 1);
            using (GraphicsPath clip = T.Round(full, T.D(12)))
            {
                g.SetClip(clip);
                PaintBg(g);
                PaintPixelGrid(g);
                if (Cfg != null) T.DrawCrosshair(g, Cfg(), Rgb(), new Rectangle(0, 0, Width, Height), Zoom);
                PaintCenterMarks(g);
                g.ResetClip();
            }
            var pill = new Rectangle(Width - T.D(52), T.D(10), T.D(42), T.D(22));
            T.Fill(g, pill, T.D(11), Color.FromArgb(170, 0, 0, 0));
            T.Txt(g, "x" + Zoom, T.Bold, pill, Color.White, T.C);
            T.Stroke(g, full, T.D(12), T.Border, 1);
        }

        void PaintBg(Graphics g) { T.PaintBackdrop(g, new Rectangle(0, 0, Width, Height), Bg); }

        // One grid cell = one real screen pixel. Lines sit on pixel boundaries, aligned to the screen centre.
        void PaintPixelGrid(Graphics g)
        {
            if (Zoom < 3) return;
            SmoothingMode sm = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;
            int alpha = Bg == 0 ? 18 : 26;
            Color c = Bg == 0 ? Color.FromArgb(alpha, 255, 255, 255) : Color.FromArgb(alpha, 0, 0, 0);
            using (var pen = new Pen(c))
            {
                int cx = Width / 2, cy = Height / 2;
                for (int x = cx % Zoom; x < Width; x += Zoom) g.DrawLine(pen, x, 0, x, Height);
                for (int y = cy % Zoom; y < Height; y += Zoom) g.DrawLine(pen, 0, y, Width, y);
            }
            g.SmoothingMode = sm;
        }

        // Small arrows on the edges pointing at the exact screen-centre lines.
        void PaintCenterMarks(Graphics g)
        {
            float cx = Width / 2, cy = Height / 2, s = T.D(6), e = T.D(9);
            using (var b = new SolidBrush(Color.FromArgb(220, T.Accent)))
            {
                g.FillPolygon(b, new[] { new PointF(cx - s, 0), new PointF(cx + s, 0), new PointF(cx, e) });
                g.FillPolygon(b, new[] { new PointF(cx - s, Height), new PointF(cx + s, Height), new PointF(cx, Height - e) });
                g.FillPolygon(b, new[] { new PointF(0, cy - s), new PointF(0, cy + s), new PointF(e, cy) });
                g.FillPolygon(b, new[] { new PointF(Width, cy - s), new PointF(Width, cy + s), new PointF(Width - e, cy) });
            }
        }
    }
}
