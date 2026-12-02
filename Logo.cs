// App logo, drawn as vectors so it is sharp at every size (used for the .ico file and inside the app).
using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace CrosshairOverlay
{
    public static class Logo
    {
        // 1 = Aurora (gradient tile, white focus brackets)
        // 2 = Ring   (dark tile, gradient open ring, red dot)
        // 3 = Glass  (deep teal glass tile, four bars and a glowing dot)
        public static int Style = 2;

        static Color C(int rgb, int a) { return Color.FromArgb(a, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }
        static Color C(int rgb) { return C(rgb, 255); }

        // superellipse ("squircle") tile, the soft rounded square used by modern app icons
        static GraphicsPath Squircle(RectangleF r, double n)
        {
            var p = new GraphicsPath();
            int steps = 96;
            var pts = new PointF[steps];
            double a = r.Width / 2, b = r.Height / 2, cx = r.X + a, cy = r.Y + b;
            for (int i = 0; i < steps; i++)
            {
                double t = 2 * Math.PI * i / steps, ct = Math.Cos(t), st = Math.Sin(t);
                double x = Math.Pow(Math.Abs(ct), 2 / n) * a * Math.Sign(ct);
                double y = Math.Pow(Math.Abs(st), 2 / n) * b * Math.Sign(st);
                pts[i] = new PointF((float)(cx + x), (float)(cy + y));
            }
            p.AddPolygon(pts);
            return p;
        }

        static void Clipped(Graphics g, GraphicsPath clip, Action draw)
        {
            Region old = g.Clip;
            g.SetClip(clip, CombineMode.Intersect);
            draw();
            g.Clip = old;
        }

        static void Glow(Graphics g, float cx, float cy, float r, Color c)
        {
            using (var gp = new GraphicsPath())
            {
                gp.AddEllipse(cx - r, cy - r, 2 * r, 2 * r);
                using (var b = new PathGradientBrush(gp))
                {
                    b.CenterColor = c;
                    b.SurroundColors = new[] { Color.FromArgb(0, c) };
                    g.FillPath(b, gp);
                }
            }
        }

        static void Highlight(Graphics g, GraphicsPath tile, int alpha)
        {
            Clipped(g, tile, delegate
            {
                using (var hl = new LinearGradientBrush(new RectangleF(0, 0, 256, 128), C(0xffffff, alpha), C(0xffffff, 0), 90f))
                    g.FillRectangle(hl, 0, 0, 256, 128);
            });
        }

        // Draws the logo into the square `box`. `tile` = draw the app tile behind the mark.
        public static void Draw(Graphics g, RectangleF box, bool tile)
        {
            GraphicsState st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TranslateTransform(box.X, box.Y);
            float k = box.Width / 256f;
            g.ScaleTransform(k, k);
            float px = box.Width;
            // small icons need bolder strokes to stay readable
            float bold = px <= 20 ? 1.6f : px <= 32 ? 1.3f : px <= 48 ? 1.12f : 1f;

            if (Style == 2) DrawRing(g, tile, bold, px);
            else if (Style == 3) DrawGlass(g, tile, bold, px);
            else DrawAurora(g, tile, bold, px);
            g.Restore(st);
        }

        // 1: vivid mint -> cyan -> indigo gradient, white "focus" corner brackets and a dot
        static void DrawAurora(Graphics g, bool tile, float bold, float px)
        {
            if (tile)
                using (GraphicsPath tp = Squircle(new RectangleF(8, 8, 240, 240), 5))
                {
                    using (var bg = new LinearGradientBrush(new RectangleF(8, 8, 240, 240), C(0x34d399), C(0x4f46e5), 50f))
                    {
                        var blend = new ColorBlend
                        {
                            Colors = new[] { C(0x34d399), C(0x06b6d4), C(0x4f46e5) },
                            Positions = new[] { 0f, 0.48f, 1f }
                        };
                        bg.InterpolationColors = blend;
                        g.FillPath(bg, tp);
                    }
                    Highlight(g, tp, 40);
                }

            float lo = px <= 20 ? 60 : 66, hi = 256 - lo, arm = px <= 20 ? 46 : 42, w = 18 * bold;
            Color ink = tile ? Color.White : C(0x2dd4bf);
            using (var shadow = new Pen(C(0x0b1f3a, 60), w + 6))
            using (var pen = new Pen(ink, w))
            {
                shadow.LineJoin = pen.LineJoin = LineJoin.Round;
                shadow.StartCap = shadow.EndCap = pen.StartCap = pen.EndCap = LineCap.Round;
                PointF[][] corners =
                {
                    new[] { new PointF(lo, lo + arm), new PointF(lo, lo), new PointF(lo + arm, lo) },
                    new[] { new PointF(hi - arm, lo), new PointF(hi, lo), new PointF(hi, lo + arm) },
                    new[] { new PointF(hi, hi - arm), new PointF(hi, hi), new PointF(hi - arm, hi) },
                    new[] { new PointF(lo + arm, hi), new PointF(lo, hi), new PointF(lo, hi - arm) },
                };
                if (tile && px > 24)
                {
                    g.TranslateTransform(0, 4);
                    foreach (PointF[] c in corners) g.DrawLines(shadow, c);
                    g.TranslateTransform(0, -4);
                }
                foreach (PointF[] c in corners) g.DrawLines(pen, c);
            }
            float dr = 17 * bold;
            if (px > 24) Glow(g, 128, 128, dr * 2.6f, Color.FromArgb(120, 255, 255, 255));
            using (var dot = new SolidBrush(ink)) g.FillEllipse(dot, 128 - dr, 128 - dr, 2 * dr, 2 * dr);
        }

        // 2: near-black tile, thick gradient ring open at the top-right, red dot
        static void DrawRing(Graphics g, bool tile, float bold, float px)
        {
            if (tile)
                using (GraphicsPath tp = Squircle(new RectangleF(8, 8, 240, 240), 5))
                {
                    using (var bg = new LinearGradientBrush(new RectangleF(8, 8, 240, 240), C(0x1f2937), C(0x030712), 70f))
                        g.FillPath(bg, tp);
                    Clipped(g, tp, delegate { Glow(g, 128, 128, 120, C(0x14b8a6, 60)); });
                    Highlight(g, tp, 22);
                    if (px > 24) using (var border = new Pen(C(0xffffff, 28), 2.5f)) g.DrawPath(border, tp);
                }

            float r = 64, w = 30 * Math.Min(bold, 1.25f);
            var rr = new RectangleF(128 - r, 128 - r, 2 * r, 2 * r);
            using (var grad = new LinearGradientBrush(new RectangleF(128 - r - w, 128 - r - w, 2 * (r + w), 2 * (r + w)), C(0x5eead4), C(0x6366f1), 45f))
            using (var pen = new Pen(grad, w))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                g.DrawArc(pen, rr, -40, 310); // open gap at the top-right
            }
            float dr = 19 * bold;
            if (px > 24) Glow(g, 128, 128, dr * 2.8f, C(0xff4d6d, 150));
            using (var dot = new SolidBrush(C(0xff4d6d))) g.FillEllipse(dot, 128 - dr, 128 - dr, 2 * dr, 2 * dr);
        }

        // 3: deep teal glass tile, four rounded bars and a glowing cyan dot
        static void DrawGlass(Graphics g, bool tile, float bold, float px)
        {
            if (tile)
                using (GraphicsPath tp = Squircle(new RectangleF(8, 8, 240, 240), 5))
                {
                    using (var bg = new LinearGradientBrush(new RectangleF(8, 8, 240, 240), C(0x115e59), C(0x042f2e), 60f))
                        g.FillPath(bg, tp);
                    Clipped(g, tp, delegate
                    {
                        Glow(g, 70, 60, 150, C(0x5eead4, 70));
                        Glow(g, 200, 210, 120, C(0x0891b2, 60));
                    });
                    Highlight(g, tp, 45);
                    if (px > 24) using (var border = new Pen(C(0xffffff, 45), 2.5f)) g.DrawPath(border, tp);
                }

            float inner = px <= 20 ? 34 : 38, outer = px <= 20 ? 104 : 98, w = 22 * bold;
            using (var pen = new Pen(C(0xf0fdfa), w))
            using (var shadow = new Pen(C(0x022c22, 90), w + 6))
            {
                pen.StartCap = pen.EndCap = shadow.StartCap = shadow.EndCap = LineCap.Round;
                PointF[][] seg =
                {
                    new[] { new PointF(128, 128 - outer), new PointF(128, 128 - inner) },
                    new[] { new PointF(128, 128 + inner), new PointF(128, 128 + outer) },
                    new[] { new PointF(128 - outer, 128), new PointF(128 - inner, 128) },
                    new[] { new PointF(128 + inner, 128), new PointF(128 + outer, 128) },
                };
                if (px > 24)
                {
                    g.TranslateTransform(0, 4);
                    foreach (PointF[] s in seg) g.DrawLine(shadow, s[0], s[1]);
                    g.TranslateTransform(0, -4);
                }
                foreach (PointF[] s in seg) g.DrawLine(pen, s[0], s[1]);
            }
            float dr = 15 * bold;
            if (px > 24) Glow(g, 128, 128, dr * 3f, C(0x22d3ee, 170));
            using (var dot = new SolidBrush(C(0x67e8f9))) g.FillEllipse(dot, 128 - dr, 128 - dr, 2 * dr, 2 * dr);
        }

        public static Bitmap Render(int size, bool tile)
        {
            var b = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.Clear(Color.Transparent);
                Draw(g, new RectangleF(0, 0, size, size), tile);
            }
            return b;
        }
    }
}
