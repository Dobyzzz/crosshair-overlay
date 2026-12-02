// Build tool: writes CrosshairOverlay.ico (16-256 px) and a preview PNG from Logo.cs.
// Used by build.ps1; not part of the app itself.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace CrosshairOverlay
{
    static class IconBuilder
    {
        static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };

        static byte[] Dib(Bitmap b)
        {
            int w = b.Width, h = b.Height;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(40); bw.Write(w); bw.Write(h * 2); bw.Write((short)1); bw.Write((short)32);
                bw.Write(0); bw.Write(0); bw.Write(0); bw.Write(0); bw.Write(0); bw.Write(0);
                for (int y = h - 1; y >= 0; y--)
                    for (int x = 0; x < w; x++)
                    {
                        Color c = b.GetPixel(x, y);
                        bw.Write(c.B); bw.Write(c.G); bw.Write(c.R); bw.Write(c.A);
                    }
                int maskRow = ((w + 31) / 32) * 4;
                bw.Write(new byte[maskRow * h]); // AND mask unused with 32-bit alpha
                return ms.ToArray();
            }
        }

        static byte[] Png(Bitmap b)
        {
            using (var ms = new MemoryStream()) { b.Save(ms, ImageFormat.Png); return ms.ToArray(); }
        }

        static void Main(string[] args)
        {
            string ico = args[0], preview = args[1];
            var images = new List<byte[]>();
            foreach (int s in Sizes)
                using (Bitmap b = Logo.Render(s, true))
                    images.Add(s >= 256 ? Png(b) : Dib(b));

            using (var fs = new FileStream(ico, FileMode.Create))
            using (var bw = new BinaryWriter(fs))
            {
                bw.Write((short)0); bw.Write((short)1); bw.Write((short)Sizes.Length);
                int offset = 6 + 16 * Sizes.Length;
                for (int i = 0; i < Sizes.Length; i++)
                {
                    int s = Sizes[i];
                    bw.Write((byte)(s >= 256 ? 0 : s)); bw.Write((byte)(s >= 256 ? 0 : s));
                    bw.Write((byte)0); bw.Write((byte)0); bw.Write((short)1); bw.Write((short)32);
                    bw.Write(images[i].Length); bw.Write(offset);
                    offset += images[i].Length;
                }
                foreach (byte[] img in images) bw.Write(img);
            }

            // preview sheet: every size on a dark and a light strip
            int[] show = { 256, 128, 64, 48, 32, 24, 16 };
            using (var sheet = new Bitmap(760, 560, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(24, 26, 32));
                using (var light = new SolidBrush(Color.FromArgb(236, 238, 242))) g.FillRectangle(light, 0, 290, 760, 270);
                foreach (int row in new[] { 0, 1 })
                {
                    int x = 16, y0 = row == 0 ? 16 : 300;
                    foreach (int s in show)
                        using (Bitmap b = Logo.Render(s, true))
                        {
                            g.DrawImageUnscaled(b, x, y0 + (256 - s) / 2);
                            x += s + 16;
                        }
                }
                sheet.Save(preview, ImageFormat.Png);
            }
            Console.WriteLine("icon written: " + ico);
        }
    }
}
