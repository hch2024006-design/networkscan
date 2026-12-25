using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace HachihiNetworkScanner.UI
{
    /// <summary>
    /// Tab "Về HACHIHI": logo + giới thiệu ngắn + tính năng nổi bật + liên hệ.
    /// Tự vẽ bằng GDI+, tự co giãn theo kích thước cửa sổ.
    /// </summary>
    public class AboutView : Control
    {
        private class Feat
        {
            public string Icon, Title, Desc;
            public Color Tint;
            public Feat(string icon, string title, string desc, Color tint)
            {
                Icon = icon; Title = title; Desc = desc; Tint = tint;
            }
        }

        private static readonly Color CardBg = Color.FromArgb(30, 41, 59);
        private static readonly Color Line = Color.FromArgb(51, 65, 85);
        private static readonly Color TextMain = Color.FromArgb(241, 245, 249);
        private static readonly Color Muted = Color.FromArgb(148, 163, 184);
        private static readonly Color Sky = Color.FromArgb(56, 189, 248);
        private static readonly Color Blue = Color.FromArgb(37, 99, 235);

        private const TextFormatFlags TfLeft = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        private const TextFormatFlags TfCenter = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        private const TextFormatFlags TfWrap = TextFormatFlags.Left | TextFormatFlags.Top |
            TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

        private readonly Feat[] _feats;
        private readonly HachihiLogoControl _logo;
        private readonly Button _btnWeb, _btnSupport, _btnFeedback;
        private readonly Font _fTitle, _fChip, _fTag, _fFeatTitle, _fFeatDesc, _fSection, _fEmoji, _fContact, _fFoot;
        private Rectangle _card, _right;

        public AboutView()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(15, 23, 42);

            _fTitle = new Font("Segoe UI", 22f, FontStyle.Bold);
            _fChip = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            _fTag = new Font("Segoe UI", 10.5f);
            _fFeatTitle = new Font("Segoe UI", 10f, FontStyle.Bold);
            _fFeatDesc = new Font("Segoe UI", 8.75f);
            _fSection = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            _fEmoji = new Font("Segoe UI Emoji", 12f);
            _fContact = new Font("Segoe UI", 9f);
            _fFoot = new Font("Segoe UI", 8.5f);

            _feats = new Feat[]
            {
                new Feat("📋", "Quét IP / LAN", "Ping, ARP, mDNS, SSDP, SNMP, cổng mở", Color.FromArgb(37, 99, 235)),
                new Feat("🗺", "Sơ đồ mạng", "Topology trực quan, mở nhanh thiết bị", Color.FromArgb(139, 92, 246)),
                new Feat("🎥", "Camera an ninh", "Nhận diện Hikvision, Dahua, ONVIF", Color.FromArgb(217, 119, 6)),
                new Feat("🛡", "Đánh giá an ninh", "Chấm điểm rủi ro, cảnh báo cổng nguy hiểm", Color.FromArgb(5, 150, 105)),
                new Feat("📝", "Tài sản IT", "Ghi chú, phân loại, xuất Excel / CSV / HTML", Color.FromArgb(13, 148, 136)),
                new Feat("📈", "So sánh các lần quét", "Cho biết thiết bị mới, không còn phát hiện hoặc đã thay đổi", Color.FromArgb(79, 70, 229)),
                new Feat("🌐", "Check Port", "Kiểm tra cổng dịch vụ từ phía WAN", Color.FromArgb(2, 132, 199)),
                new Feat("⚡", "Giám sát IP", "Ping liên tục, biểu đồ RTT, đếm downtime", Color.FromArgb(234, 88, 12)),
                new Feat("📶", "WiFi Meter", "Đo dBm thật, kênh, heatmap theo vị trí", Color.FromArgb(14, 116, 144)),
                new Feat("🔌", "Bật máy từ xa", "Wake-on-LAN (WOL) cho máy trạm", Color.FromArgb(219, 39, 119))
            };

            _logo = new HachihiLogoControl();
            _btnWeb = MakeButton("🌐  Truy cập Hachihi.vn", Blue, Color.White, Blue, "https://hachihi.vn");
            _btnSupport = MakeButton("💬  Hỗ trợ kỹ thuật", CardBg, Sky, Sky, "https://support.hachihi.vn");

            Controls.Add(_logo);
            Controls.Add(_btnWeb);
            _btnFeedback = MakeButton("📝  Góp ý", CardBg, Color.FromArgb(52, 211, 153), Color.FromArgb(52, 211, 153), "https://forms.gle/oxzHNchN4s2ucKKh6");
            Controls.Add(_btnSupport);
            Controls.Add(_btnFeedback);
        }

        private static Button MakeButton(string text, Color back, Color fore, Color border, string url)
        {
            Button b = new Button();
            b.Text = text;
            b.Size = new Size(214, 38);
            b.FlatStyle = FlatStyle.Flat;
            b.UseVisualStyleBackColor = false;
            b.BackColor = back;
            b.ForeColor = fore;
            b.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            b.Cursor = Cursors.Hand;
            b.FlatAppearance.BorderColor = border;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(59, 130, 246);
            b.FlatAppearance.MouseDownBackColor = Color.FromArgb(29, 78, 216);
            b.Click += delegate { try { Process.Start(url); } catch { } };
            return b;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            RelayoutAll();
        }

        private void RelayoutAll()
        {
            int w = ClientSize.Width, h = ClientSize.Height;
            if (w < 50 || h < 50) return;

            int cw = Math.Min(1080, w - 40);
            int ch = Math.Min(530, h - 56);
            if (cw < 300) cw = Math.Max(100, w - 10);
            if (ch < 300) ch = Math.Max(100, h - 30);
            _card = new Rectangle((w - cw) / 2, Math.Max(10, (h - 30 - ch) / 2), cw, ch);

            int lh = Math.Max(120, Math.Min(380, _card.Height - 60));
            int lw = (int)(lh * 0.70);
            _logo.Bounds = new Rectangle(_card.Left + 36, _card.Top + (_card.Height - lh) / 2, lw, lh);

            int rx = _logo.Right + 44;
            _right = new Rectangle(rx, _card.Top + 26, Math.Max(100, _card.Right - 36 - rx), _card.Height - 52);

            _btnWeb.Location = new Point(_right.Left, _card.Bottom - 26 - _btnWeb.Height);
            _btnSupport.Location = new Point(_btnWeb.Right + 12, _btnWeb.Top);
            _btnFeedback.Location = new Point(_btnSupport.Right + 12, _btnWeb.Top);
            Invalidate();
        }

        private static GraphicsPath Round(Rectangle r, int radius)
        {
            int d = radius * 2;
            GraphicsPath p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private int DrawChip(Graphics g, int x, int y, string text, Color back, Color fore)
        {
            Size ts = I18n.MeasureText(text, _fChip, new Size(1000, 30), TfCenter);
            Rectangle r = new Rectangle(x, y, ts.Width + 22, 24);
            using (GraphicsPath p = Round(r, 12))
            using (SolidBrush b = new SolidBrush(back))
                g.FillPath(b, p);
            I18n.DrawText(g, text, _fChip, r, fore, TfCenter);
            return r.Right;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle cr = ClientRectangle;
            if (cr.Width < 50 || cr.Height < 50 || _card.Width < 50) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (LinearGradientBrush bg = new LinearGradientBrush(cr, Color.FromArgb(15, 23, 42), Color.FromArgb(8, 14, 30), 90f))
                g.FillRectangle(bg, cr);

            // bóng đổ
            for (int i = 7; i >= 1; i--)
            {
                Rectangle sr = new Rectangle(_card.X - i, _card.Y - i + 6, _card.Width + 2 * i, _card.Height + 2 * i);
                using (GraphicsPath sp = Round(sr, 18 + i))
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(10, 0, 0, 0)))
                    g.FillPath(sb, sp);
            }

            // thẻ chính
            using (GraphicsPath cp = Round(_card, 18))
            {
                using (SolidBrush b = new SolidBrush(CardBg)) g.FillPath(b, cp);
                g.SetClip(cp);
                using (LinearGradientBrush bar = new LinearGradientBrush(new Rectangle(_card.X, _card.Y, _card.Width, 5), Blue, Sky, 0f))
                    g.FillRectangle(bar, _card.X, _card.Y, _card.Width, 5);
                g.ResetClip();
                using (Pen pen = new Pen(Line))
                    g.DrawPath(pen, cp);
            }

            int x = _right.Left;
            int y0 = _right.Top;

            // tiêu đề + nhãn phiên bản
            I18n.DrawText(g, "HACHIHI NETWORK SCANNER", _fTitle, new Rectangle(x, y0, _right.Width, 40), TextMain, TfLeft);
            int cx = x;
            cx = DrawChip(g, cx, y0 + 46, "ENTERPRISE", Color.FromArgb(30, 58, 138), Color.FromArgb(191, 219, 254)) + 8;
            cx = DrawChip(g, cx, y0 + 46, HachihiNetworkScanner.Core.AppInfo.ShortLabel, Color.FromArgb(22, 101, 52), Color.FromArgb(187, 247, 208)) + 8;
            DrawChip(g, cx, y0 + 46, "Windows 7 – 11", Color.FromArgb(51, 65, 85), Color.FromArgb(203, 213, 225));

            I18n.DrawText(g,
                "Giám sát hạ tầng mạng, camera và an ninh thông tin dành cho doanh nghiệp. Phát triển bởi HACHIHI.VN.",
                _fTag, new Rectangle(x, y0 + 82, _right.Width, 42), Muted, TfWrap);

            using (Pen lp = new Pen(Line))
                g.DrawLine(lp, x, y0 + 130, _right.Right, y0 + 130);

            I18n.DrawText(g, "TÍNH NĂNG NỔI BẬT", _fSection, new Rectangle(x, y0 + 140, _right.Width, 16), Sky, TfLeft);

            // lưới tính năng 2 cột x 5 hàng
            int fy0 = y0 + 164;
            int contactY = _btnWeb.Top - 30;
            int avail = contactY - 6 - fy0;
            int rowH = Math.Max(38, Math.Min(50, avail / 5));
            int colW = (_right.Width - 20) / 2;
            for (int i = 0; i < _feats.Length; i++)
            {
                Feat f = _feats[i];
                int fx = x + (i % 2) * (colW + 20);
                int fy = fy0 + (i / 2) * rowH;
                Rectangle tile = new Rectangle(fx, fy + 2, 34, 34);
                using (GraphicsPath tp = Round(tile, 9))
                using (SolidBrush tb = new SolidBrush(f.Tint))
                    g.FillPath(tb, tp);
                I18n.DrawText(g, f.Icon, _fEmoji, tile, Color.White, TfCenter);
                I18n.DrawText(g, f.Title, _fFeatTitle, new Rectangle(fx + 44, fy, colW - 44, 19), TextMain, TfLeft);
                I18n.DrawText(g, f.Desc, _fFeatDesc, new Rectangle(fx + 44, fy + 19, colW - 44, 18), Muted, TfLeft);
            }

            // liên hệ
            I18n.DrawText(g,
                "🌐 hachihi.vn      📞 Hotline 0938 136 236      ☎ Support 09-1800-1944      ✉ support.hachihi.vn",
                _fContact, new Rectangle(x, contactY, _right.Width, 22), Color.FromArgb(203, 213, 225), TfLeft);

            // bản quyền
            I18n.DrawText(g, "© 2026 HACHIHI.VN  ·  Bảo lưu mọi quyền.", _fFoot,
                new Rectangle(_card.X, _card.Bottom + 8, _card.Width, 20), Muted, TfCenter);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Font[] fs = new Font[] { _fTitle, _fChip, _fTag, _fFeatTitle, _fFeatDesc, _fSection, _fEmoji, _fContact, _fFoot };
                foreach (Font f in fs) { if (f != null) f.Dispose(); }
            }
            base.Dispose(disposing);
        }
    }
}
