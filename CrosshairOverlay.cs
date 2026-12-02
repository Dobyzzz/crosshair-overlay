// Crosshair Overlay - transparent, click-through crosshair overlay for Windows.
// Build: build.ps1 (uses the .NET Framework C# compiler that ships with Windows)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace CrosshairOverlay
{
    public class Settings
    {
        // general
        public bool Visible = true;
        public bool OnlyValorant = false; // no longer used (kept so older settings files still load)
        public int Monitor = 0;
        public int OffsetX = 0;
        public int OffsetY = 0;
        public int ToggleKey = (int)Keys.F8;
        public int MenuKey = (int)Keys.F9;
        // color / shape
        public int MainColor = 0x00FF00;
        public bool Rainbow = false;
        public int RainbowSpeed = 5;
        public bool AntiAlias = false;
        public int Rotation = 0;
        // outline
        public bool Outline = true;
        public int OutlineThickness = 1;
        public int OutlineOpacity = 50;
        public int OutlineColor = 0x000000;
        // center dot
        public bool Dot = false;
        public int DotSize = 2;
        public int DotOpacity = 100;
        public bool DotRound = false;
        // inner lines
        public bool Inner = true;
        public int InnerLength = 6;
        public bool InnerSplit = false;
        public int InnerLengthV = 6;
        public int InnerThickness = 2;
        public int InnerGap = 3;
        public int InnerOpacity = 80;
        public bool TStyle = false;
        // outer lines
        public bool Outer = true;
        public int OuterLength = 2;
        public int OuterThickness = 2;
        public int OuterGap = 10;
        public int OuterOpacity = 35;
        public bool OuterSplit = false;
        // keep line thickness and dot size on even numbers so every part is centred on the screen centre
        public bool EvenLock = true;
        // app look: true = white + orange, false = dark + teal
        public bool LightTheme = true;
        // background behind crosshair previews and cards: 0 dark, 1 light, 2 game wall
        public int ViewBg = 2;
        public int OuterLengthV = 2;
        // circle
        public bool Circle = false;
        public int CircleRadius = 12;
        public int CircleThickness = 1;
        public int CircleOpacity = 100;

        public Settings Clone() { return (Settings)MemberwiseClone(); }

        public string Serialize(char sep)
        {
            var sb = new StringBuilder();
            foreach (FieldInfo f in typeof(Settings).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                object v = f.GetValue(this);
                sb.Append(f.Name).Append('=');
                if (v is bool) sb.Append((bool)v ? "1" : "0"); else sb.Append(v.ToString());
                sb.Append(sep);
            }
            return sb.ToString();
        }

        public static Settings Parse(string text)
        {
            var s = new Settings();
            foreach (string raw in text.Split('\n', ';'))
            {
                string line = raw.Trim();
                int i = line.IndexOf('=');
                if (i <= 0) continue;
                FieldInfo f = typeof(Settings).GetField(line.Substring(0, i).Trim());
                if (f == null) continue;
                int n;
                if (!int.TryParse(line.Substring(i + 1).Trim(), out n)) continue;
                if (f.FieldType == typeof(bool)) f.SetValue(s, n != 0);
                else if (f.FieldType == typeof(int)) f.SetValue(s, n);
            }
            return s;
        }

        public string ToShareCode()
        {
            return "CH1:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(Serialize(';')));
        }

        public static Settings FromShareCode(string code)
        {
            code = code.Trim();
            if (ValorantCode.Looks(code)) return ValorantCode.Parse(code);
            if (code.StartsWith("CH1:")) code = code.Substring(4);
            return Parse(Encoding.UTF8.GetString(Convert.FromBase64String(code)));
        }
    }

    // Converts a Valorant crosshair profile code (e.g. "0;P;c;5;h;0;0l;4;0o;2;0a;1;0f;0;1b;0")
    // into Settings. Only the primary crosshair section ("P") is used.
    public static class ValorantCode
    {
        static readonly int[] Colors = { 0xFFFFFF, 0x00FF00, 0x7FFF00, 0xDFFF00, 0xFFFF00, 0x00FFFF, 0xFF00FF, 0xFF0000 };

        public static bool Looks(string code)
        {
            code = code.Trim();
            return code.StartsWith("0;") && code.Contains(";P");
        }

        public static Settings Parse(string code)
        {
            string[] t = code.Trim().Split(';');
            var kv = new Dictionary<string, string>();
            string section = "";
            int i = 0;
            while (i < t.Length)
            {
                string tok = t[i].Trim();
                if ((i == 0 && tok == "0") || tok == "P" || tok == "A" || tok == "S") { section = tok; i++; continue; }
                if (i + 1 >= t.Length) break;
                if (section == "P") kv[tok] = t[i + 1].Trim();
                i += 2;
            }

            var s = new Settings();
            int c = (int)Num(kv, "c", 0);
            s.MainColor = c >= 0 && c < Colors.Length ? Colors[c] : 0xFFFFFF;
            string u;
            if (c == 8 && kv.TryGetValue("u", out u) && u.Length >= 6)
            {
                int rgb;
                if (int.TryParse(u.Substring(0, 6), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out rgb)) s.MainColor = rgb;
            }
            s.Outline = Num(kv, "h", 1) != 0;
            s.OutlineThickness = Math.Max(1, Px(kv, "t", 1));
            s.OutlineOpacity = Pct(kv, "o", 0.5);
            s.Dot = Num(kv, "d", 0) != 0;
            s.DotSize = Math.Max(1, Px(kv, "z", 2));
            s.DotOpacity = Pct(kv, "a", 1);

            // Lines with "firing error" on (the default) are drawn 4 px further out,
            // unless "override firing error with crosshair offset" (m) is on.
            bool overrideFe = Num(kv, "m", 0) != 0;

            s.Inner = Num(kv, "0b", 1) != 0;
            s.InnerThickness = Px(kv, "0t", 2);
            s.InnerLength = Px(kv, "0l", 6);
            s.InnerSplit = Num(kv, "0g", 0) != 0;
            s.InnerLengthV = s.InnerSplit ? Px(kv, "0v", 6) : s.InnerLength;
            s.InnerGap = Px(kv, "0o", 3) + (Num(kv, "0f", 1) != 0 && !overrideFe ? 4 : 0);
            s.InnerOpacity = Pct(kv, "0a", 0.8);
            if (s.InnerThickness <= 0 || (s.InnerLength <= 0 && (!s.InnerSplit || s.InnerLengthV <= 0))) s.Inner = false;

            s.Outer = Num(kv, "1b", 1) != 0;
            s.OuterThickness = Px(kv, "1t", 2);
            s.OuterLength = Px(kv, "1l", 2);
            s.OuterSplit = Num(kv, "1g", 0) != 0;
            s.OuterLengthV = s.OuterSplit ? Px(kv, "1v", 2) : s.OuterLength;
            s.OuterGap = Px(kv, "1o", 10) + (Num(kv, "1f", 1) != 0 && !overrideFe ? 4 : 0);
            s.OuterOpacity = Pct(kv, "1a", 0.35);
            if (s.OuterThickness <= 0 || (s.OuterLength <= 0 && (!s.OuterSplit || s.OuterLengthV <= 0))) s.Outer = false;
            return s;
        }

        // Exports Settings into a valid Valorant crosshair profile code ("0;P;...") ready to import in-game.
        public static string Format(Settings s)
        {
            var sb = new StringBuilder("0;P");
            int ci = Array.IndexOf(Colors, s.MainColor);
            if (ci > 0) sb.Append(";c;").Append(ci);
            else if (ci < 0) sb.Append(";c;8;u;").Append(s.MainColor.ToString("X6")).Append("FF;b;1");

            if (!s.Outline) sb.Append(";h;0");
            else
            {
                if (s.OutlineThickness != 1) sb.Append(";t;").Append(Clamp(s.OutlineThickness, 1, 6));
                if (s.OutlineOpacity != 50) sb.Append(";o;").Append(FmtPct(s.OutlineOpacity));
            }

            if (s.Dot)
            {
                sb.Append(";d;1");
                if (s.DotSize != 2) sb.Append(";z;").Append(Clamp(s.DotSize, 1, 6));
                if (s.DotOpacity != 100) sb.Append(";a;").Append(FmtPct(s.DotOpacity));
            }

            if (!s.Inner) sb.Append(";0b;0");
            else
            {
                if (s.InnerThickness != 2) sb.Append(";0t;").Append(Clamp(s.InnerThickness, 0, 10));
                if (s.InnerLength != 6) sb.Append(";0l;").Append(Clamp(s.InnerLength, 0, 20));
                if (s.InnerSplit) sb.Append(";0v;").Append(Clamp(s.InnerLengthV, 0, 20)).Append(";0g;1");
                if (s.InnerGap != 3) sb.Append(";0o;").Append(Clamp(s.InnerGap, 0, 20));
                if (s.InnerOpacity != 80) sb.Append(";0a;").Append(FmtPct(s.InnerOpacity));
                sb.Append(";0f;0");
            }

            if (!s.Outer) sb.Append(";1b;0");
            else
            {
                if (s.OuterThickness != 2) sb.Append(";1t;").Append(Clamp(s.OuterThickness, 0, 10));
                if (s.OuterLength != 2) sb.Append(";1l;").Append(Clamp(s.OuterLength, 0, 10));
                if (s.OuterSplit) sb.Append(";1v;").Append(Clamp(s.OuterLengthV, 0, 10)).Append(";1g;1");
                if (s.OuterGap != 10) sb.Append(";1o;").Append(Clamp(s.OuterGap, 0, 40));
                if (s.OuterOpacity != 35) sb.Append(";1a;").Append(FmtPct(s.OuterOpacity));
                sb.Append(";1m;0;1f;0");
            }

            return sb.ToString();
        }

        static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }
        static string FmtPct(int pct)
        {
            double v = Math.Max(0, Math.Min(100, pct)) / 100.0;
            return v.ToString("0.###", CultureInfo.InvariantCulture);
        }

        static double Num(Dictionary<string, string> kv, string k, double def)
        {
            string v;
            double d;
            if (kv.TryGetValue(k, out v) && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return d;
            return def;
        }
        static int Px(Dictionary<string, string> kv, string k, int def) { return Math.Max(0, (int)Math.Round(Num(kv, k, def))); }
        static int Pct(Dictionary<string, string> kv, string k, double def) { return Math.Max(0, Math.Min(100, (int)Math.Round(Num(kv, k, def) * 100))); }
    }

    // Pixel rules follow the Valorant crosshair model:
    //  - pixel 0 is the centre pixel (placed on screen pixel Width/2, Height/2), so even sizes are centred
    //    on the exact screen centre and odd sizes sit on pixel -1 (one pixel left/up), like the game preview;
    //  - each part is filled, then its outline is drawn around it, in the order inner lines, dot, outer lines,
    //    so a later outline may cover an earlier part exactly like the reference.
    public static class Renderer
    {
        public static int Extent(Settings s)
        {
            int e = 2;
            if (s.Inner) e = Math.Max(e, s.InnerGap + Math.Max(s.InnerLength, s.InnerSplit ? s.InnerLengthV : 0) + s.InnerThickness + 1);
            if (s.Outer) e = Math.Max(e, s.OuterGap + Math.Max(s.OuterLength, s.OuterSplit ? s.OuterLengthV : 0) + s.OuterThickness + 1);
            if (s.Circle) e = Math.Max(e, s.CircleRadius + s.CircleThickness + 2);
            if (s.Dot) e = Math.Max(e, s.DotSize + 1);
            e += (s.Outline ? s.OutlineThickness : 0) + 3;
            if (s.Rotation != 0) e = (int)Math.Ceiling(e * 1.42) + 2;
            return e;
        }

        public static Color WithA(int rgb, int opacity)
        {
            int a = Math.Max(0, Math.Min(255, (int)Math.Round(opacity * 255 / 100.0)));
            return Color.FromArgb(a, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
        }

        // centre point of the shape in local coordinates (used for rotation and the circle)
        static float CenterOf(Settings s)
        {
            int t;
            if (s.Inner && s.InnerThickness > 0) t = s.InnerThickness;
            else if (s.Outer && s.OuterThickness > 0) t = s.OuterThickness;
            else if (s.Dot && s.DotSize > 0) t = s.DotSize;
            else t = 2;
            return (t % 2 == 1) ? -0.5f : 0f;
        }

        class Ctx
        {
            public Graphics G;
            public Brush Fill;
            public Brush Outline;
            public int O;
        }

        // fill a w*h box at floor(x), floor(y), then draw its outline ring around it
        static void Box(Ctx c, float x, float y, int w, int h, bool round)
        {
            int fx = (int)Math.Floor(x), fy = (int)Math.Floor(y);
            Graphics g = c.G;
            if (round)
            {
                SmoothingMode sm = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillEllipse(c.Fill, fx, fy, w, h);
                if (c.Outline != null)
                    using (var ring = new GraphicsPath(FillMode.Alternate))
                    {
                        ring.AddEllipse(fx - c.O, fy - c.O, w + 2 * c.O, h + 2 * c.O);
                        ring.AddEllipse(fx, fy, w, h);
                        g.FillPath(c.Outline, ring);
                    }
                g.SmoothingMode = sm;
                return;
            }
            g.FillRectangle(c.Fill, fx, fy, w, h);
            if (c.Outline != null)
            {
                int o = c.O;
                g.FillRectangle(c.Outline, fx - o, fy - o, w + 2 * o, o);
                g.FillRectangle(c.Outline, fx - o, fy + h, w + 2 * o, o);
                g.FillRectangle(c.Outline, fx - o, fy, o, h);
                g.FillRectangle(c.Outline, fx + w, fy, o, h);
            }
        }

        static void Lines(Ctx c, bool tStyle, int s, int lenX, int lenY, int e)
        {
            if (e <= 0) return;
            bool even = e % 2 == 0;
            if (lenX > 0)
            {
                Box(c, s, -e / 2f, lenX, e, false);
                Box(c, even ? -s - lenX : -s - lenX - 1, -e / 2f, lenX, e, false);
            }
            if (lenY > 0)
            {
                Box(c, -e / 2f, s, e, lenY, false);
                if (!tStyle) Box(c, -e / 2f, even ? -s - lenY : -s - lenY - 1, e, lenY, false);
            }
        }

        // Draws the crosshair with its centre pixel at (cx, cy).
        public static void Draw(Graphics g, Settings s, int cx, int cy, int rgb)
        {
            GraphicsState st = g.Save();
            float cc = CenterOf(s);
            g.SmoothingMode = s.Rotation % 90 != 0 ? SmoothingMode.AntiAlias : SmoothingMode.None;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.CompositingMode = CompositingMode.SourceOver;
            g.TranslateTransform(cx, cy);
            if (s.Rotation != 0)
            {
                g.TranslateTransform(cc + 0.5f, cc + 0.5f);
                g.RotateTransform(s.Rotation);
                g.TranslateTransform(-cc - 0.5f, -cc - 0.5f);
            }

            bool outline = s.Outline && s.OutlineThickness > 0;
            using (var ob = new SolidBrush(WithA(s.OutlineColor, s.OutlineOpacity)))
            {
                var c = new Ctx { G = g, Outline = outline ? ob : null, O = s.OutlineThickness };

                if (s.Circle && s.CircleThickness > 0 && s.CircleRadius > 0)
                {
                    SmoothingMode sm = g.SmoothingMode;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    float r = s.CircleRadius, ct = s.CircleThickness, p = cc + 0.5f;
                    if (outline)
                        using (var ring = new GraphicsPath(FillMode.Alternate))
                        {
                            float ro = r + ct / 2f + s.OutlineThickness, ri = r - ct / 2f - s.OutlineThickness;
                            ring.AddEllipse(p - ro, p - ro, 2 * ro, 2 * ro);
                            ring.AddEllipse(p - r - ct / 2f, p - r - ct / 2f, 2 * r + ct, 2 * r + ct);
                            if (r - ct / 2f > 0) ring.AddEllipse(p - r + ct / 2f, p - r + ct / 2f, 2 * r - ct, 2 * r - ct);
                            if (ri > 0) ring.AddEllipse(p - ri, p - ri, 2 * ri, 2 * ri);
                            g.FillPath(ob, ring);
                        }
                    using (var pen = new Pen(WithA(rgb, s.CircleOpacity), ct))
                        g.DrawEllipse(pen, p - r, p - r, 2 * r, 2 * r);
                    g.SmoothingMode = sm;
                }

                if (s.Inner)
                    using (var b = new SolidBrush(WithA(rgb, s.InnerOpacity)))
                    {
                        c.Fill = b;
                        Lines(c, s.TStyle, s.InnerGap, s.InnerLength, s.InnerSplit ? s.InnerLengthV : s.InnerLength, s.InnerThickness);
                    }
                if (s.Dot && s.DotSize > 0)
                    using (var b = new SolidBrush(WithA(rgb, s.DotOpacity)))
                    {
                        c.Fill = b;
                        Box(c, -s.DotSize / 2f, -s.DotSize / 2f, s.DotSize, s.DotSize, s.DotRound);
                    }
                if (s.Outer)
                    using (var b = new SolidBrush(WithA(rgb, s.OuterOpacity)))
                    {
                        c.Fill = b;
                        Lines(c, s.TStyle, s.OuterGap, s.OuterLength, s.OuterSplit ? s.OuterLengthV : s.OuterLength, s.OuterThickness);
                    }
            }
            g.Restore(st);
        }
    }

    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int x, y; }
        [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int cx, cy; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize,
            IntPtr hdcSrc, ref POINT pprSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr hDC);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr hObject);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr hWnd, StringBuilder name, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int max);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string name);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wp, IntPtr lp);
    }

    public class OverlayForm : Form
    {
        public OverlayForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Size = new Size(1, 1);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                // LAYERED | TRANSPARENT (click-through) | TOOLWINDOW | NOACTIVATE | TOPMOST
                cp.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x08000000 | 0x8;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        public void Render(Settings s, int rgb)
        {
            Screen[] screens = Screen.AllScreens;
            Screen scr = screens[Math.Max(0, Math.Min(screens.Length - 1, s.Monitor))];
            Rectangle mb = scr.Bounds;
            int e = Renderer.Extent(s);
            int size = 2 * e + 2;
            int cx = mb.X + mb.Width / 2 + s.OffsetX;
            int cy = mb.Y + mb.Height / 2 + s.OffsetY;
            using (var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    Renderer.Draw(g, s, e, e, rgb);
                }
                SetBitmap(bmp, cx - e, cy - e);
            }
        }

        void SetBitmap(Bitmap bmp, int x, int y)
        {
            IntPtr screenDc = Native.GetDC(IntPtr.Zero);
            IntPtr memDc = Native.CreateCompatibleDC(screenDc);
            IntPtr hBmp = bmp.GetHbitmap(Color.FromArgb(0));
            IntPtr old = Native.SelectObject(memDc, hBmp);
            try
            {
                var size = new Native.SIZE { cx = bmp.Width, cy = bmp.Height };
                var src = new Native.POINT { x = 0, y = 0 };
                var dst = new Native.POINT { x = x, y = y };
                var bf = new Native.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
                Native.UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref bf, 2);
            }
            finally
            {
                Native.SelectObject(memDc, old);
                Native.DeleteObject(hBmp);
                Native.DeleteDC(memDc);
                Native.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        public void BringToTop()
        {
            // HWND_TOPMOST, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE
            Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        }
    }

}
