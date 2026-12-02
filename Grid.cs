// Preset data model, heart icon, category chips and the virtualised preset grid.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace CrosshairOverlay
{
    class Preset
    {
        public string Name, Desc, Key, Code, LegacyKey;
        public string[] Tags = new string[0];
        public int Rank, ShownRank;
        public Settings S;
        public Preset(string name, string desc, Settings s) { Name = name; Desc = desc; S = s; Key = "app:" + name; }
        public bool HasTag(string t) { return Array.IndexOf(Tags, t) >= 0; }
    }

    static class Heart
    {
        public static readonly Color Pink = T.Rgb(0xf43f5e);

        public static GraphicsPath Path(RectangleF r)
        {
            var p = new GraphicsPath();
            float w = r.Width, h = r.Height, x = r.X, y = r.Y;
            p.StartFigure();
            p.AddBezier(x + w / 2, y + h * 0.95f, x - w * 0.05f, y + h * 0.55f, x + w * 0.05f, y - h * 0.05f, x + w / 2, y + h * 0.28f);
            p.AddBezier(x + w / 2, y + h * 0.28f, x + w * 0.95f, y - h * 0.05f, x + w * 1.05f, y + h * 0.55f, x + w / 2, y + h * 0.95f);
            p.CloseFigure();
            return p;
        }

        public static void Draw(Graphics g, RectangleF r, bool filled, Color outline)
        {
            using (GraphicsPath p = Path(r))
            {
                if (filled) { using (var b = new SolidBrush(Pink)) g.FillPath(b, p); }
                else { using (var pen = new Pen(outline, Math.Max(1.5f, T.S * 1.6f))) g.DrawPath(pen, p); }
            }
        }
    }

    // Row of category chips with widths fitted to their text.
    class ChipBar : DControl
    {
        public string[] Items;
        public int Index;
        public int HeartIndex = -1;
        public Action<int> Changed;
        public ChipBar(string[] items) { Items = items; Cursor = Cursors.Hand; }

        List<Rectangle> ChipRects(Graphics g)
        {
            var list = new List<Rectangle>();
            int x = 0, pad = T.D(9), gap = T.D(5);
            for (int i = 0; i < Items.Length; i++)
            {
                int w = TextRenderer.MeasureText(g, Items[i], T.Bold, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + 2 * pad;
                if (i == HeartIndex) w += T.D(18);
                list.Add(new Rectangle(x, 0, w, Height - 1));
                x += w + gap;
            }
            return list;
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            using (Graphics g = CreateGraphics())
            {
                List<Rectangle> l = ChipRects(g);
                for (int i = 0; i < l.Count; i++)
                    if (l[i].Contains(M)) { Index = i; Invalidate(); if (Changed != null) Changed(i); return; }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            List<Rectangle> l = ChipRects(g);
            for (int i = 0; i < l.Count; i++)
            {
                Rectangle r = l[i];
                bool sel = i == Index, h = Hover && r.Contains(M);
                T.Fill(g, r, r.Height / 2f, sel ? T.Accent : (h ? T.CardHi : T.Card));
                if (!sel) T.Stroke(g, r, r.Height / 2f, T.Border, 1);
                Color fg = sel ? T.AccentText : (h ? T.Text : T.Dim);
                int tx = r.X + T.D(9);
                if (i == HeartIndex)
                {
                    Heart.Draw(g, new RectangleF(tx, r.Y + r.Height / 2f - T.D(6), T.D(13), T.D(12)), true, fg);
                    tx += T.D(18);
                }
                T.Txt(g, Items[i], T.Bold, new Rectangle(tx, r.Y, r.Right - tx, r.Height), fg, T.L);
            }
        }
    }

    class TextLabel : DControl
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            T.Txt(g, Text, T.Small, new Rectangle(0, 0, Width, Height), ForeColor == T.Text ? T.Dim : ForeColor, T.L);
        }
    }

    // Virtualised grid of crosshair cards: draws only visible cards and scrolls itself.
    class PresetGrid : DControl
    {
        public List<Preset> Items = new List<Preset>();
        public Func<Preset, bool> IsFav;
        public Action<Preset> FavToggled, Picked;
        public string SelectedKey;
        public bool ShowRank;
        public string EmptyText = "";
        public int Bg = 2; // backdrop behind crosshairs: 0 dark, 1 light, 2 wall

        readonly Dictionary<Preset, Bitmap> cache = new Dictionary<Preset, Bitmap>();
        int scroll, hoverIdx = -1;
        bool dragBar;
        int dragOffset;
        const int Cols = 3;

        int Gap { get { return T.D(12); } }
        int BarW { get { return T.D(12); } }
        int CardW { get { return (Width - BarW - Gap * (Cols - 1)) / Cols; } }
        int CardH { get { return T.D(152); } }
        int ThumbH { get { return T.D(98); } }
        int Rows { get { return (Items.Count + Cols - 1) / Cols; } }
        int ContentH { get { return Math.Max(0, Rows * (CardH + Gap) - Gap); } }
        int MaxScroll { get { return Math.Max(0, ContentH - Height); } }

        public void SetItems(List<Preset> items, bool keepScroll)
        {
            Items = items;
            if (!keepScroll) scroll = 0;
            scroll = Math.Max(0, Math.Min(MaxScroll, scroll));
            hoverIdx = -1;
            Invalidate();
        }

        public void ScrollTo(int s) { scroll = Math.Max(0, Math.Min(MaxScroll, s)); Invalidate(); }

        Rectangle CardRect(int i)
        {
            return new Rectangle((i % Cols) * (CardW + Gap), (i / Cols) * (CardH + Gap) - scroll, CardW, CardH);
        }

        Rectangle HeartRect(Rectangle card)
        {
            int s = T.D(30);
            return new Rectangle(card.Right - s - T.D(10), card.Y + T.D(10), s, s);
        }

        int HitIndex(Point p)
        {
            if (p.X < 0 || p.X >= Width - BarW || p.Y < 0) return -1;
            int col = p.X / (CardW + Gap), row = (p.Y + scroll) / (CardH + Gap);
            if (col >= Cols) return -1;
            int i = row * Cols + col;
            if (i < 0 || i >= Items.Count) return -1;
            return CardRect(i).Contains(p) ? i : -1;
        }

        Rectangle BarThumb
        {
            get
            {
                if (MaxScroll <= 0) return Rectangle.Empty;
                int h = Math.Max(T.D(40), (int)((long)Height * Height / Math.Max(1, ContentH)));
                int y = (int)((long)(Height - h) * scroll / MaxScroll);
                return new Rectangle(Width - BarW + T.D(3), y, BarW - T.D(6), h);
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            ScrollTo(scroll - Math.Sign(e.Delta) * (CardH + Gap) / 2);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            Form f = FindForm();
            if (f != null && !(f.ActiveControl is TextBox)) Focus();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.X >= Width - BarW && MaxScroll > 0)
            {
                Rectangle b = BarThumb;
                dragBar = true;
                dragOffset = b.Contains(e.Location) ? e.Y - b.Y : b.Height / 2;
                DragTo(e.Y);
            }
        }

        void DragTo(int y)
        {
            int range = Height - BarThumb.Height;
            if (range <= 0) return;
            ScrollTo((int)((long)(y - dragOffset) * MaxScroll / range));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragBar) { DragTo(e.Y); return; }
            hoverIdx = HitIndex(e.Location);
            Cursor = hoverIdx >= 0 ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); dragBar = false; }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hoverIdx = -1; }
        protected override void OnResize(EventArgs e) { base.OnResize(e); ScrollTo(scroll); }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (dragBar || M.X >= Width - BarW) return;
            int i = HitIndex(M);
            if (i < 0) return;
            Preset p = Items[i];
            if (HeartRect(CardRect(i)).Contains(M)) { if (FavToggled != null) FavToggled(p); }
            else if (Picked != null) Picked(p);
            Invalidate();
        }

        Bitmap Thumb(Preset p)
        {
            Bitmap b;
            if (cache.TryGetValue(p, out b)) return b;
            int ext = Renderer.Extent(p.S);
            int size = 2 * ext + 2;
            b = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.Clear(Color.Transparent);
                Renderer.Draw(g, p.S, ext, ext, p.S.MainColor);
            }
            cache[p] = b;
            return b;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            if (Items.Count == 0)
            {
                TextRenderer.DrawText(g, EmptyText, T.Body, new Rectangle(T.D(20), T.D(30), Width - T.D(40), T.D(80)), T.Dim,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                return;
            }
            int first = Math.Max(0, scroll / (CardH + Gap) * Cols);
            int last = Math.Min(Items.Count - 1, ((scroll + Height) / (CardH + Gap) + 1) * Cols - 1);
            for (int i = first; i <= last; i++) DrawCard(g, i);

            Rectangle bt = BarThumb;
            if (!bt.IsEmpty)
            {
                T.Fill(g, new RectangleF(bt.X, 0, bt.Width, Height), bt.Width / 2f, T.Card);
                T.Fill(g, bt, bt.Width / 2f, dragBar || (Hover && M.X >= Width - BarW) ? T.Dim : T.Border);
            }
        }

        void DrawCard(Graphics g, int i)
        {
            Preset p = Items[i];
            Rectangle r = CardRect(i);
            bool hov = i == hoverIdx;
            bool sel = p.Key == SelectedKey;
            var rf = new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1);
            T.Fill(g, rf, T.D(10), hov ? T.CardHi : T.Card);
            int pd = T.D(6);
            var thumb = new Rectangle(r.X + pd, r.Y + pd, r.Width - 2 * pd, ThumbH);
            T.PaintBackdrop(g, thumb, Bg, T.D(7));

            Bitmap b = Thumb(p);
            int zoom = Math.Max(1, Math.Min(5, (int)(Math.Min(thumb.Width, thumb.Height) * 0.85 / b.Width)));
            g.SetClip(thumb);
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            int ext = (b.Width - 2) / 2;
            int cx = thumb.X + thumb.Width / 2, cy = thumb.Y + thumb.Height / 2;
            g.DrawImage(b, new Rectangle(cx - ext * zoom, cy - ext * zoom, b.Width * zoom, b.Height * zoom));
            g.ResetClip();
            g.PixelOffsetMode = PixelOffsetMode.Default;

            if (ShowRank && p.ShownRank > 0)
            {
                string rk = "#" + p.ShownRank;
                int w = TextRenderer.MeasureText(g, rk, T.Small, Size.Empty, TextFormatFlags.NoPadding).Width + T.D(12);
                var rr = new Rectangle(thumb.X + T.D(6), thumb.Y + T.D(6), w, T.D(20));
                bool top = p.ShownRank <= 10;
                T.Fill(g, rr, T.D(10), top ? Color.FromArgb(235, 245, 158, 11) : Color.FromArgb(170, 0, 0, 0));
                T.Txt(g, rk, T.Small, rr, top ? Color.Black : Color.White, T.C);
            }

            bool fav = IsFav != null && IsFav(p);
            Rectangle hr = HeartRect(r);
            if (fav || hov)
            {
                bool hh = hov && hr.Contains(M);
                using (var bg = new SolidBrush(Color.FromArgb(hh ? 220 : 160, 0, 0, 0))) g.FillEllipse(bg, hr);
                var hi = new RectangleF(hr.X + hr.Width * 0.24f, hr.Y + hr.Height * 0.27f, hr.Width * 0.52f, hr.Height * 0.48f);
                Heart.Draw(g, hi, fav, hh ? Heart.Pink : Color.White);
            }

            int ty = thumb.Bottom + T.D(6);
            T.Txt(g, p.Name, T.Bold, new Rectangle(r.X + T.D(10), ty, r.Width - T.D(16), T.D(20)), T.Text, T.L | TextFormatFlags.EndEllipsis);
            T.Txt(g, p.Desc, T.Small, new Rectangle(r.X + T.D(10), ty + T.D(21), r.Width - T.D(16), T.D(18)), T.Dim, T.L | TextFormatFlags.EndEllipsis);

            if (sel) T.Stroke(g, new RectangleF(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2), T.D(10), T.Accent, T.D(2));
            else T.Stroke(g, rf, T.D(10), hov ? T.HoverBorder : T.Border, 1);
        }
    }
}
