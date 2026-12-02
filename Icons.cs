// Crisp multi-color vector UI icons drawn on a normalized 24x24 grid so they stay sharp at any DPI.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace CrosshairOverlay
{
    public enum IconKind
    {
        None,
        Library,
        Saved,
        Editor,
        Settings,
        Sun,
        Moon,
        Search,
        Paste,
        Import,
        Copy,
        Save,
        Folder,
        Reset,
        Recenter,
        Update,
        Monitor,
        Warning,
        Tray,
        Trash,
        Check
    }

    public static class Icons
    {
        static Color C(int rgb, int a) { return Color.FromArgb(a, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }
        static Color C(int rgb) { return C(rgb, 255); }

        public static Color BadgeTint(IconKind kind, bool light, bool selected)
        {
            int a = light ? (selected ? 40 : 24) : (selected ? 55 : 32);
            switch (kind)
            {
                case IconKind.Library:  return C(0x0ea5e9, a);
                case IconKind.Saved:    return C(0xf59e0b, a);
                case IconKind.Editor:   return C(0xf43f5e, a);
                case IconKind.Settings: return C(0x6366f1, a);
                default:                return Color.Transparent;
            }
        }

        // monoColor != Color.Empty renders a crisp high-contrast single-color icon (used on solid primary buttons).
        public static void Draw(Graphics g, IconKind kind, RectangleF box, Color monoColor)
        {
            if (kind == IconKind.None || box.Width <= 0 || box.Height <= 0) return;
            GraphicsState st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TranslateTransform(box.X, box.Y);
            g.ScaleTransform(box.Width / 24f, box.Height / 24f);

            bool mono = monoColor != Color.Empty;
            switch (kind)
            {
                case IconKind.Library:  DrawLibrary(g); break;
                case IconKind.Saved:    DrawSaved(g); break;
                case IconKind.Editor:   DrawEditor(g); break;
                case IconKind.Settings: DrawSettings(g); break;
                case IconKind.Sun:      DrawSun(g); break;
                case IconKind.Moon:     DrawMoon(g); break;
                case IconKind.Search:   DrawSearch(g); break;
                case IconKind.Paste:    DrawPaste(g); break;
                case IconKind.Import:   DrawImport(g, mono ? monoColor : C(0x0ea5e9)); break;
                case IconKind.Copy:     DrawCopy(g, mono, monoColor); break;
                case IconKind.Save:     DrawSave(g, mono, monoColor); break;
                case IconKind.Folder:   DrawFolder(g); break;
                case IconKind.Reset:    DrawReset(g, mono, monoColor); break;
                case IconKind.Recenter: DrawRecenter(g); break;
                case IconKind.Update:   DrawUpdate(g, mono, monoColor); break;
                case IconKind.Monitor:  DrawMonitor(g); break;
                case IconKind.Warning:  DrawWarning(g); break;
                case IconKind.Tray:     DrawTray(g); break;
                case IconKind.Trash:    DrawTrash(g, mono ? monoColor : Color.White); break;
                case IconKind.Check:    DrawCheck(g, mono ? monoColor : Color.White); break;
            }
            g.Restore(st);
        }

        public static void Draw(Graphics g, IconKind kind, RectangleF box)
        {
            Draw(g, kind, box, Color.Empty);
        }

        static GraphicsPath RRect(float x, float y, float w, float h, float r)
        {
            var p = new GraphicsPath();
            float d = Math.Min(r * 2f, Math.Min(w, h));
            if (d <= 0.1f) { p.AddRectangle(new RectangleF(x, y, w, h)); return p; }
            p.AddArc(x, y, d, d, 180, 90);
            p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        static void FillGrad(Graphics g, GraphicsPath p, RectangleF bounds, Color c1, Color c2, float angle)
        {
            using (var b = new LinearGradientBrush(bounds, c1, c2, angle))
                g.FillPath(b, p);
        }

        // 4 vibrant rounded tiles (sky, emerald, violet, warm orange)
        static void DrawLibrary(Graphics g)
        {
            var r1 = new RectangleF(2.5f, 2.5f, 8.2f, 8.2f);
            var r2 = new RectangleF(13.3f, 2.5f, 8.2f, 8.2f);
            var r3 = new RectangleF(2.5f, 13.3f, 8.2f, 8.2f);
            var r4 = new RectangleF(13.3f, 13.3f, 8.2f, 8.2f);

            using (var p = RRect(r1.X, r1.Y, r1.Width, r1.Height, 2.4f))
                FillGrad(g, p, r1, C(0x38bdf8), C(0x0284c7), 135f);
            using (var p = RRect(r2.X, r2.Y, r2.Width, r2.Height, 2.4f))
                FillGrad(g, p, r2, C(0x34d399), C(0x059669), 135f);
            using (var p = RRect(r3.X, r3.Y, r3.Width, r3.Height, 2.4f))
                FillGrad(g, p, r3, C(0xa78bfa), C(0x6366f1), 135f);
            using (var p = RRect(r4.X, r4.Y, r4.Width, r4.Height, 2.4f))
                FillGrad(g, p, r4, C(0xfbbf24), C(0xea580c), 135f);

            // subtle top-left glossy dots on tiles
            using (var b = new SolidBrush(C(0xffffff, 80)))
            {
                g.FillEllipse(b, 4.3f, 4.1f, 2.2f, 1.5f);
                g.FillEllipse(b, 15.1f, 4.1f, 2.2f, 1.5f);
                g.FillEllipse(b, 4.3f, 14.9f, 2.2f, 1.5f);
                g.FillEllipse(b, 15.1f, 14.9f, 2.2f, 1.5f);
            }
        }

        // Lush golden-amber 5-point star with glossy highlight
        static void DrawSaved(Graphics g)
        {
            var pts = new PointF[10];
            double cx = 12.0, cy = 12.4, rOut = 9.8, rIn = 4.6;
            for (int i = 0; i < 10; i++)
            {
                double ang = -Math.PI / 2.0 + i * Math.PI / 5.0;
                double r = (i % 2 == 0) ? rOut : rIn;
                pts[i] = new PointF((float)(cx + Math.Cos(ang) * r), (float)(cy + Math.Sin(ang) * r));
            }
            using (var p = new GraphicsPath())
            {
                p.AddPolygon(pts);
                FillGrad(g, p, new RectangleF(2, 2, 20, 20), C(0xfef08a), C(0xf59e0b), 120f);
                using (var pen = new Pen(C(0xd97706, 170), 1.1f) { LineJoin = LineJoin.Round })
                    g.DrawPath(pen, p);
            }
            // warm inner shine
            using (var b = new SolidBrush(C(0xffffff, 110)))
                g.FillEllipse(b, 9.6f, 7.2f, 3.2f, 2.2f);
        }

        // Designer tilted pencil with coral-rose body, gold tip, silver ferrule & pink eraser
        static void DrawEditor(Graphics g)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(12f, 12f);
            g.RotateTransform(45f);
            g.TranslateTransform(-12f, -12f);

            // eraser cap
            var er = new RectangleF(9.1f, 2.2f, 5.8f, 3.5f);
            using (var p = RRect(er.X, er.Y, er.Width, er.Height, 1.8f))
                FillGrad(g, p, er, C(0xfda4af), C(0xf43f5e), 90f);

            // silver ferrule
            using (var b = new LinearGradientBrush(new RectangleF(9.1f, 5.0f, 5.8f, 2.2f), C(0xe2e8f0), C(0x94a3b8), 0f))
                g.FillRectangle(b, 9.1f, 5.0f, 5.8f, 2.1f);

            // vibrant coral-to-orange pencil body
            var body = new RectangleF(9.1f, 7.1f, 5.8f, 9.6f);
            using (var b = new LinearGradientBrush(body, C(0xfb923c), C(0xea580c), 0f))
                g.FillRectangle(b, body);
            using (var hl = new SolidBrush(C(0xffffff, 65)))
                g.FillRectangle(hl, 10.1f, 7.1f, 1.4f, 9.6f);

            // wood cone
            var cone = new[] { new PointF(9.1f, 16.7f), new PointF(14.9f, 16.7f), new PointF(12f, 21.8f) };
            using (var b = new SolidBrush(C(0xfde68a))) g.FillPolygon(b, cone);

            // dark graphite tip
            var tip = new[] { new PointF(10.8f, 19.7f), new PointF(13.2f, 19.7f), new PointF(12f, 22.0f) };
            using (var b = new SolidBrush(C(0x1e293b))) g.FillPolygon(b, tip);

            g.Restore(st);
        }

        // Precision metallic indigo-blue gear with glowing core
        static void DrawSettings(Graphics g)
        {
            const float cx = 12f, cy = 12f;
            using (var gear = new GraphicsPath(FillMode.Alternate))
            {
                int teeth = 8;
                var pts = new PointF[teeth * 4];
                float rIn = 6.9f, rOut = 9.7f;
                for (int i = 0; i < teeth; i++)
                {
                    double a0 = i * 2.0 * Math.PI / teeth;
                    double step = 2.0 * Math.PI / teeth;
                    double[] angs = { a0 - step * 0.22, a0 - step * 0.12, a0 + step * 0.12, a0 + step * 0.22 };
                    float[] rads = { rIn, rOut, rOut, rIn };
                    for (int k = 0; k < 4; k++)
                        pts[i * 4 + k] = new PointF(cx + (float)Math.Cos(angs[k]) * rads[k], cy + (float)Math.Sin(angs[k]) * rads[k]);
                }
                gear.AddPolygon(pts);
                gear.AddEllipse(cx - 3.6f, cy - 3.6f, 7.2f, 7.2f);
                FillGrad(g, gear, new RectangleF(2, 2, 20, 20), C(0x818cf8), C(0x4f46e5), 135f);
                using (var pen = new Pen(C(0x4338ca, 140), 0.9f) { LineJoin = LineJoin.Round })
                    g.DrawPath(pen, gear);
            }
            // inner bright cyan-silver ring
            using (var pen = new Pen(C(0x38bdf8), 1.4f))
                g.DrawEllipse(pen, cx - 3.5f, cy - 3.5f, 7.0f, 7.0f);
        }

        // Warm golden sun with crisp rays
        static void DrawSun(Graphics g)
        {
            using (var glow = new SolidBrush(C(0xfbbf24, 55)))
                g.FillEllipse(glow, 5.2f, 5.2f, 13.6f, 13.6f);

            using (var pen = new Pen(C(0xf59e0b), 2.1f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                for (int i = 0; i < 8; i++)
                {
                    double a = i * Math.PI / 4.0;
                    float x1 = 12f + (float)Math.Cos(a) * 7.6f, y1 = 12f + (float)Math.Sin(a) * 7.6f;
                    float x2 = 12f + (float)Math.Cos(a) * 9.8f, y2 = 12f + (float)Math.Sin(a) * 9.8f;
                    g.DrawLine(pen, x1, y1, x2, y2);
                }
            }
            using (var p = new GraphicsPath())
            {
                p.AddEllipse(6.8f, 6.8f, 10.4f, 10.4f);
                FillGrad(g, p, new RectangleF(6.8f, 6.8f, 10.4f, 10.4f), C(0xfef08a), C(0xf97316), 135f);
            }
        }

        // Indigo-violet crescent moon + two twinkling golden stars
        static void DrawMoon(Graphics g)
        {
            using (var moon = new GraphicsPath())
            {
                // crescent built from two overlapping arcs via region/clip
                moon.AddEllipse(3.8f, 3.8f, 15.6f, 15.6f);
                using (var cut = new GraphicsPath())
                {
                    cut.AddEllipse(9.2f, 2.2f, 13.2f, 13.2f);
                    using (var reg = new Region(moon))
                    {
                        reg.Exclude(cut);
                        using (var b = new LinearGradientBrush(new RectangleF(3, 3, 17, 17), C(0xc4b5fd), C(0x6366f1), 135f))
                            g.FillRegion(b, reg);
                    }
                }
            }
            // twinkling golden stars
            DrawSpark(g, 18.2f, 6.4f, 2.6f, C(0xfde047));
            DrawSpark(g, 19.8f, 12.2f, 1.7f, C(0xfbbf24));
        }

        static void DrawSpark(Graphics g, float cx, float cy, float r, Color c)
        {
            float m = r * 0.32f;
            var pts = new[]
            {
                new PointF(cx, cy - r), new PointF(cx + m, cy - m),
                new PointF(cx + r, cy), new PointF(cx + m, cy + m),
                new PointF(cx, cy + r), new PointF(cx - m, cy + m),
                new PointF(cx - r, cy), new PointF(cx - m, cy - m)
            };
            using (var b = new SolidBrush(c)) g.FillPolygon(b, pts);
        }

        // Sky-blue magnifying glass
        static void DrawSearch(Graphics g)
        {
            using (var b = new SolidBrush(C(0x38bdf8, 55)))
                g.FillEllipse(b, 3.8f, 3.8f, 12.4f, 12.4f);
            using (var pen = new Pen(C(0x0284c7), 2.3f))
                g.DrawEllipse(pen, 3.8f, 3.8f, 12.4f, 12.4f);
            using (var pen = new Pen(C(0x6366f1), 2.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLine(pen, 14.8f, 14.8f, 20.2f, 20.2f);
            using (var hl = new Pen(C(0xffffff, 180), 1.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(hl, 6.0f, 6.0f, 8.0f, 8.0f, 200, 70);
        }

        // Colorful clipboard / code paste icon
        static void DrawPaste(Graphics g)
        {
            var board = new RectangleF(4.5f, 4.6f, 15.0f, 17.2f);
            using (var p = RRect(board.X, board.Y, board.Width, board.Height, 2.8f))
                FillGrad(g, p, board, C(0x38bdf8), C(0x2563eb), 135f);
            using (var p = RRect(7.0f, 7.6f, 10.0f, 11.8f, 1.5f))
                using (var b = new SolidBrush(C(0xffffff, 225))) g.FillPath(b, p);
            using (var p = RRect(8.4f, 2.4f, 7.2f, 3.8f, 1.6f))
                FillGrad(g, p, new RectangleF(8.4f, 2.4f, 7.2f, 3.8f), C(0xfbbf24), C(0xf59e0b), 90f);
            using (var pen = new Pen(C(0x64748b), 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(pen, 9.2f, 11.4f, 14.8f, 11.4f);
                g.DrawLine(pen, 9.2f, 14.6f, 13.4f, 14.6f);
            }
        }

        // Download / Import arrow into tray
        static void DrawImport(Graphics g, Color col)
        {
            using (var pen = new Pen(col, 2.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                g.DrawLine(pen, 12f, 3.8f, 12f, 15.0f);
                g.DrawLines(pen, new[] { new PointF(7.6f, 11.0f), new PointF(12f, 15.4f), new PointF(16.4f, 11.0f) });
                g.DrawLines(pen, new[] { new PointF(4.2f, 16.0f), new PointF(4.2f, 19.6f), new PointF(19.8f, 19.6f), new PointF(19.8f, 16.0f) });
            }
        }

        // Overlapping colorful sheets for Copy code
        static void DrawCopy(Graphics g, bool mono, Color mc)
        {
            if (mono)
            {
                using (var pen = new Pen(mc, 2.0f))
                {
                    using (var p = RRect(8.2f, 7.5f, 11.5f, 13.0f, 2.2f)) g.DrawPath(pen, p);
                    using (var p = RRect(4.2f, 3.5f, 11.5f, 13.0f, 2.2f)) g.DrawPath(pen, p);
                }
                return;
            }
            var back = new RectangleF(4.0f, 3.2f, 11.2f, 13.2f);
            using (var p = RRect(back.X, back.Y, back.Width, back.Height, 2.4f))
                FillGrad(g, p, back, C(0x93c5fd), C(0x3b82f6), 135f);

            var front = new RectangleF(8.6f, 7.4f, 11.4f, 13.4f);
            using (var p = RRect(front.X, front.Y, front.Width, front.Height, 2.4f))
            {
                FillGrad(g, p, front, C(0x38bdf8), C(0x0284c7), 135f);
                using (var pen = new Pen(C(0xffffff, 180), 1.1f)) g.DrawPath(pen, p);
            }
            using (var pen = new Pen(C(0xffffff, 220), 1.4f) { StartCap = LineCap.Round })
            {
                g.DrawLine(pen, 11.4f, 12.0f, 17.2f, 12.0f);
                g.DrawLine(pen, 11.4f, 15.4f, 15.8f, 15.4f);
            }
        }

        // Save floppy / card icon
        static void DrawSave(Graphics g, bool mono, Color mc)
        {
            if (mono)
            {
                using (var p = RRect(4.0f, 4.0f, 16.0f, 16.0f, 2.6f))
                using (var pen = new Pen(mc, 2.0f)) g.DrawPath(pen, p);
                using (var b = new SolidBrush(mc))
                {
                    g.FillRectangle(b, 8.2f, 4.6f, 7.6f, 4.4f);
                    g.FillRectangle(b, 7.4f, 13.0f, 9.2f, 6.2f);
                }
                return;
            }
            var r = new RectangleF(3.5f, 3.5f, 17.0f, 17.0f);
            using (var p = RRect(r.X, r.Y, r.Width, r.Height, 3.0f))
                FillGrad(g, p, r, C(0x6366f1), C(0x4338ca), 135f);
            using (var p = RRect(7.4f, 3.8f, 9.2f, 5.4f, 1.2f))
                using (var b = new SolidBrush(C(0xe2e8f0))) g.FillPath(b, p);
            using (var p = RRect(6.8f, 12.4f, 10.4f, 7.4f, 1.4f))
                using (var b = new SolidBrush(C(0xffffff, 235))) g.FillPath(b, p);
        }

        // Rich golden Windows folder
        static void DrawFolder(Graphics g)
        {
            using (var tab = new GraphicsPath())
            {
                tab.AddArc(2.5f, 4.2f, 4f, 4f, 180, 90);
                tab.AddLine(4.5f, 4.2f, 9.2f, 4.2f);
                tab.AddLine(11.4f, 6.8f, 19.5f, 6.8f);
                tab.AddArc(17.5f, 6.8f, 4f, 4f, 270, 90);
                tab.AddLine(21.5f, 18.8f, 2.5f, 18.8f);
                tab.CloseFigure();
                FillGrad(g, tab, new RectangleF(2, 4, 20, 15), C(0xf59e0b), C(0xd97706), 90f);
            }
            var front = new RectangleF(2.5f, 8.2f, 19.0f, 11.4f);
            using (var p = RRect(front.X, front.Y, front.Width, front.Height, 2.4f))
                FillGrad(g, p, front, C(0xfde047), C(0xf59e0b), 120f);
        }

        // Coral-red circular reset arrow
        static void DrawReset(Graphics g, bool mono, Color mc)
        {
            Color col = mono ? mc : C(0xf43f5e);
            using (var pen = new Pen(col, 2.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                g.DrawArc(pen, 4.4f, 4.4f, 15.2f, 15.2f, -35, 290);
                g.DrawLines(pen, new[] { new PointF(4.2f, 4.8f), new PointF(4.6f, 9.8f), new PointF(9.6f, 9.2f) });
            }
        }

        // Emerald-cyan precision crosshair target for Re-center
        static void DrawRecenter(Graphics g)
        {
            using (var pen = new Pen(C(0x06b6d4), 2.0f) { StartCap = LineCap.Round })
            {
                g.DrawEllipse(pen, 5.2f, 5.2f, 13.6f, 13.6f);
                g.DrawLine(pen, 12f, 2.4f, 12f, 6.4f);
                g.DrawLine(pen, 12f, 17.6f, 12f, 21.6f);
                g.DrawLine(pen, 2.4f, 12f, 6.4f, 12f);
                g.DrawLine(pen, 17.6f, 12f, 21.6f, 12f);
            }
            using (var b = new SolidBrush(C(0x10b981)))
                g.FillEllipse(b, 9.8f, 9.8f, 4.4f, 4.4f);
        }

        // Dual emerald + sky sync arrows for Updates
        static void DrawUpdate(Graphics g, bool mono, Color mc)
        {
            Color c1 = mono ? mc : C(0x10b981);
            Color c2 = mono ? mc : C(0x0ea5e9);
            using (var p1 = new Pen(c1, 2.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                g.DrawArc(p1, 4.2f, 4.2f, 15.6f, 15.6f, 200, 135);
                g.DrawLines(p1, new[] { new PointF(15.6f, 4.2f), new PointF(19.2f, 7.2f), new PointF(15.2f, 9.4f) });
            }
            using (var p2 = new Pen(c2, 2.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                g.DrawArc(p2, 4.2f, 4.2f, 15.6f, 15.6f, 20, 135);
                g.DrawLines(p2, new[] { new PointF(8.4f, 19.8f), new PointF(4.8f, 16.8f), new PointF(8.8f, 14.6f) });
            }
        }

        // Sleek gaming monitor with glowing cyan-to-indigo screen
        static void DrawMonitor(Graphics g)
        {
            var scr = new RectangleF(2.8f, 3.6f, 18.4f, 12.6f);
            using (var p = RRect(scr.X, scr.Y, scr.Width, scr.Height, 2.4f))
            {
                FillGrad(g, p, scr, C(0x38bdf8), C(0x6366f1), 135f);
                using (var pen = new Pen(C(0x334155, 160), 1.2f)) g.DrawPath(pen, p);
            }
            // mini crosshair inside monitor
            using (var pen = new Pen(C(0xffffff, 220), 1.4f) { StartCap = LineCap.Round })
            {
                g.DrawLine(pen, 12f, 7.4f, 12f, 12.4f);
                g.DrawLine(pen, 9.5f, 9.9f, 14.5f, 9.9f);
            }
            // stand
            using (var pen = new Pen(C(0x64748b), 2.1f) { StartCap = LineCap.Round })
            {
                g.DrawLine(pen, 12f, 16.5f, 12f, 19.6f);
                g.DrawLine(pen, 7.8f, 20.0f, 16.2f, 20.0f);
            }
        }

        // Amber warning triangle
        static void DrawWarning(Graphics g)
        {
            var pts = new[] { new PointF(12f, 3.0f), new PointF(21.2f, 19.8f), new PointF(2.8f, 19.8f) };
            using (var p = new GraphicsPath())
            {
                p.AddPolygon(pts);
                FillGrad(g, p, new RectangleF(2, 3, 20, 18), C(0xfde047), C(0xf59e0b), 120f);
                using (var pen = new Pen(C(0xd97706), 1.4f) { LineJoin = LineJoin.Round }) g.DrawPath(pen, p);
            }
            using (var pen = new Pen(C(0x451a03), 2.2f) { StartCap = LineCap.Round })
                g.DrawLine(pen, 12f, 9.2f, 12f, 14.0f);
            using (var b = new SolidBrush(C(0x451a03)))
                g.FillEllipse(b, 10.8f, 16.0f, 2.4f, 2.4f);
        }

        // Minimize to tray icon (window + colorful downward arrow)
        static void DrawTray(Graphics g)
        {
            var r = new RectangleF(3.2f, 4.0f, 17.6f, 15.8f);
            using (var p = RRect(r.X, r.Y, r.Width, r.Height, 2.8f))
            {
                using (var b = new SolidBrush(C(0x6366f1, 40))) g.FillPath(b, p);
                using (var pen = new Pen(C(0x6366f1), 1.8f)) g.DrawPath(pen, p);
            }
            using (var pen = new Pen(C(0x0ea5e9), 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                g.DrawLine(pen, 12f, 7.2f, 12f, 14.2f);
                g.DrawLines(pen, new[] { new PointF(8.6f, 11.2f), new PointF(12f, 14.6f), new PointF(15.4f, 11.2f) });
            }
            using (var pen = new Pen(C(0xf97316), 2.3f) { StartCap = LineCap.Round })
                g.DrawLine(pen, 7.6f, 17.0f, 16.4f, 17.0f);
        }

        // Crisp trash bin
        static void DrawTrash(Graphics g, Color col)
        {
            using (var pen = new Pen(col, 2.0f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                g.DrawLine(pen, 4.8f, 6.8f, 19.2f, 6.8f);
                g.DrawLine(pen, 9.2f, 4.2f, 14.8f, 4.2f);
                g.DrawLines(pen, new[] { new PointF(6.8f, 7.0f), new PointF(7.8f, 19.6f), new PointF(16.2f, 19.6f), new PointF(17.2f, 7.0f) });
                g.DrawLine(pen, 10.2f, 10.6f, 10.4f, 16.2f);
                g.DrawLine(pen, 13.8f, 10.6f, 13.6f, 16.2f);
            }
        }

        // Crisp checkmark
        static void DrawCheck(Graphics g, Color col)
        {
            using (var pen = new Pen(col, 2.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(pen, new[] { new PointF(5.0f, 12.6f), new PointF(9.8f, 17.4f), new PointF(19.0f, 7.2f) });
        }
    }
}
