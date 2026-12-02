// App logo ("Prism Wings"), drawn as vectors so it is sharp at every size (used for the .ico file and inside the app).
using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace CrosshairOverlay
{
    public static class Logo
    {
        static Color C(int rgb, int a) { return Color.FromArgb(a, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }
        static Color C(int rgb) { return C(rgb, 255); }

        // Superellipse ("squircle") tile, the soft rounded square used by modern app icons.
        static GraphicsPath Squircle(RectangleF r, double n)
        {
            var p = new GraphicsPath();
            int steps = 128;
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

        // Draws the Prism Wings logo into the square `box`. `tile` = draw the app squircle tile behind the mark.
        public static void Draw(Graphics g, RectangleF box, bool tile)
        {
            GraphicsState st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TranslateTransform(box.X, box.Y);
            float k = box.Width / 256f;
            g.ScaleTransform(k, k);
            DrawPrismWings(g, tile, box.Width);
            g.Restore(st);
        }

        // Sculpted 3D faceted origami X-wings in 4 luminous hues converging on a bright center core.
        static void DrawPrismWings(Graphics g, bool tile, float px)
        {
            if (tile)
            {
                using (GraphicsPath tp = Squircle(new RectangleF(8, 8, 240, 240), 5))
                {
                    using (var bg = new LinearGradientBrush(new RectangleF(8, 8, 240, 240), C(0x181533), C(0x080914), 50f))
                        g.FillPath(bg, tp);
                    Clipped(g, tp, delegate
                    {
                        Glow(g, 128, 108, 145, C(0x6366f1, 70));
                        Glow(g, 128, 178, 120, C(0x14b8a6, 56));
                    });
                    Highlight(g, tp, 24);
                    if (px > 24) using (var border = new Pen(C(0xffffff, 34), 2.5f)) g.DrawPath(border, tp);
                }
            }

            Color[][] wingCols = {
                new[] { C(0x5eead4), C(0x0ea5e9), C(0x0369a1) }, // top-left: mint -> sky
                new[] { C(0x38bdf8), C(0x6366f1), C(0x4338ca) }, // top-right: sky -> indigo
                new[] { C(0xa78bfa), C(0xec4899), C(0xbe185d) }, // bottom-right: violet -> magenta
                new[] { C(0xfb7185), C(0xf97316), C(0xc2410c) }  // bottom-left: rose -> orange
            };

            float outer = px <= 20 ? 90f : 84f;
            for (int i = 0; i < 4; i++)
            {
                GraphicsState st = g.Save();
                g.TranslateTransform(128, 128);
                g.RotateTransform(i * 90f);

                PointF[] f1 = {
                    new PointF(-outer, -outer),
                    new PointF(-36, -74),
                    new PointF(-14, -22),
                    new PointF(-28, -28)
                };
                PointF[] f2 = {
                    new PointF(-outer, -outer),
                    new PointF(-28, -28),
                    new PointF(-22, -14),
                    new PointF(-74, -36)
                };

                using (var b1 = new LinearGradientBrush(new PointF(-outer, -outer), new PointF(-14, -22), wingCols[i][0], wingCols[i][1]))
                    g.FillPolygon(b1, f1);
                using (var b2 = new LinearGradientBrush(new PointF(-outer, -outer), new PointF(-22, -14), wingCols[i][1], wingCols[i][2]))
                    g.FillPolygon(b2, f2);

                if (px > 24)
                {
                    using (var pen = new Pen(C(0xffffff, 120), 2.0f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawLine(pen, -outer + 2, -outer + 2, -28, -28);
                }
                g.Restore(st);
            }

            float r = px <= 20 ? 19f : px <= 32 ? 16.5f : 14.5f;
            if (px > 24) Glow(g, 128, 128, 42, C(0x38bdf8, 155));
            using (var b = new SolidBrush(Color.White))
                g.FillEllipse(b, 128 - r, 128 - r, 2 * r, 2 * r);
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
