// AppStatusBar - thanh trang thai duoi cung: WiFi, Internet, WAN IP, toc do gan nhat, giam sat. Bam vao de chuyen tab.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace HachihiNetworkScanner.UI
{
    class AppStatusBar : Control
    {
        class Seg { public string Key, Glyph, Text; public Color Dot; public Rectangle Rect; }

        readonly List<Seg> segs = new List<Seg>();
        readonly Font fText = new Font("Segoe UI", 9f);
        int hover = -1;

        public event Action<string> SegmentClicked;
        public string Hint = "Ctrl+K: lệnh nhanh";

        public AppStatusBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Dock = DockStyle.Bottom;
            Height = 30;
            BackColor = AppTheme.SidebarBg;
            Set("wifi", "wifi", "WiFi: đang dò...", AppTheme.Dim);
            Set("internet", "globe", "Internet: đang dò...", AppTheme.Dim);
            Set("wan", "ethernet", "WAN: ...", AppTheme.Dim);
            Set("speed", "bolt", "Chưa đo tốc độ", AppTheme.Dim);
            Set("monitor", "pulse", "Giám sát: tắt", AppTheme.Dim);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { fText.Dispose(); }
            base.Dispose(disposing);
        }

        public void Set(string key, string glyph, string text, Color dot)
        {
            Seg s = null;
            foreach (var x in segs) if (x.Key == key) { s = x; break; }
            if (s == null) { s = new Seg { Key = key }; segs.Add(s); }
            s.Glyph = glyph; s.Text = text; s.Dot = dot;
            Invalidate();
        }

        public void Update(string key, string text, Color dot)
        {
            foreach (var x in segs) if (x.Key == key) { Set(key, x.Glyph, text, dot); return; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(AppTheme.Border)) g.DrawLine(pen, 0, 0, Width, 0);

            int x = 10;
            for (int i = 0; i < segs.Count; i++)
            {
                var s = segs[i];
                Size ts = I18n.MeasureText(g, s.Text, fText, new Size(1000, 30), TextFormatFlags.NoPadding);
                int w = 22 + ts.Width + 18;
                s.Rect = new Rectangle(x, 3, w, Height - 6);
                if (i == hover)
                    using (var b = new SolidBrush(AppTheme.Panel)) g.FillRectangle(b, s.Rect);

                if (!string.IsNullOrEmpty(s.Glyph))
                    Icons.Draw(g, s.Glyph, new RectangleF(s.Rect.Left + 6, s.Rect.Top + (s.Rect.Height - 15) / 2f, 15, 15), s.Dot, 1.7f);
                else
                    using (var b = new SolidBrush(s.Dot)) g.FillEllipse(b, s.Rect.Left + 9, s.Rect.Top + s.Rect.Height / 2 - 4, 8, 8);

                I18n.DrawText(g, s.Text, fText, new Rectangle(s.Rect.Left + 24, s.Rect.Top, ts.Width + 4, s.Rect.Height),
                    AppTheme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                x += w + 2;
                if (i < segs.Count - 1)
                    using (var pen = new Pen(AppTheme.Border)) g.DrawLine(pen, x - 1, 8, x - 1, Height - 8);
            }

            if (!string.IsNullOrEmpty(Hint))
                I18n.DrawText(g, Hint, fText, new Rectangle(0, 0, Width - 12, Height), AppTheme.Dim,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        int Hit(Point p)
        {
            for (int i = 0; i < segs.Count; i++) if (segs[i].Rect.Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = Hit(e.Location);
            if (h != hover) { hover = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hover != -1) { hover = -1; Invalidate(); }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            int h = Hit(e.Location);
            if (h >= 0 && SegmentClicked != null) SegmentClicked(segs[h].Key);
        }
    }
}
