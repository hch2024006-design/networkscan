using System;
using System.Drawing;
using System.Windows.Forms;

namespace HachihiNetworkScanner.UI
{
    // Giao diện thương hiệu: (1) IP LAN + WAN luôn nằm góc phải trên cùng, (2) tab "Về HACHIHI" thiết kế lại.
    public partial class MainForm
    {
        private void InitializeBranding()
        {
            // ---- 0. Tiêu đề / phiên bản lấy từ AppInfo (nguồn duy nhất) ----
            Text = HachihiNetworkScanner.Core.AppInfo.WindowTitle;
            lblAppTitle.Text = "🛡️ " + HachihiNetworkScanner.Core.AppInfo.HeaderTitle;

            // ---- 1. Tab giới thiệu: thay toàn bộ giao diện cũ bằng AboutView ----
            panelAboutMain.Controls.Clear();
            panelAboutMain.BackColor = Color.FromArgb(15, 23, 42);
            panelAboutMain.Controls.Add(new AboutView { Dock = DockStyle.Fill });

            // ---- 2. Góc phải trên cùng: IP Máy (LAN) + WAN IP, luôn hiển thị dù cửa sổ rộng hay hẹp ----
            lblLocalIp.Text = "🖥 IP Máy (LAN): Đang dò...";
            StyleIpChip(lblLocalIp);
            StyleIpChip(lblMyWan);
            // ---- 3. Nút chuyển ngôn ngữ VI | EN ở góc phải trên cùng ----
            langToggle = new LangToggle();
            langToggle.Picked += OnLanguagePicked;
            headerPanel.Controls.Add(langToggle);
            headerPanel.SizeChanged += delegate { LayoutHeaderRight(); };
            LayoutHeaderRight();
        }

        private LangToggle langToggle;

        private void OnLanguagePicked(string lang)
        {
            if (lang == I18n.Lang) return;
            I18n.Switch(lang);      // đổi ngay, không cần khởi động lại
            langToggle.Invalidate();
            try { LayoutHeaderRight(); } catch { }
        }

        private void StyleIpChip(Label l)
        {
            Color tint = l.ForeColor;
            l.Anchor = AnchorStyles.Top | AnchorStyles.Left; // vị trí do LayoutHeaderRight() tự tính
            l.AutoSize = true;
            l.Padding = new Padding(10, 4, 10, 4);
            l.BackColor = Color.FromArgb(30, 41, 59);
            l.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            l.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Color.FromArgb(110, tint)))
                    e.Graphics.DrawRectangle(pen, 0, 0, l.Width - 1, l.Height - 1);
            };
            l.SizeChanged += delegate { LayoutHeaderRight(); };
        }

        private void LayoutHeaderRight()
        {
            if (headerPanel == null || lblMyWan == null || lblLocalIp == null) return;
            int right = headerPanel.ClientSize.Width - 20;
            if (langToggle != null)
            {
                langToggle.Location = new Point(right - langToggle.Width, 7);
                right = langToggle.Left - 10;
            }

            // hàng 1: [IP Máy (LAN)] [WAN IP] sát mép phải
            lblMyWan.Location = new Point(right - lblMyWan.Width, 7);
            lblLocalIp.Location = new Point(lblMyWan.Left - 10 - lblLocalIp.Width, 7);

            // hàng 2: Chi nhánh
            //cmbSite.Location = new Point(right - cmbSite.Width, 35);
            //lblSite.Location = new Point(cmbSite.Left - lblSite.Width - 6, 35 + (cmbSite.Height - lblSite.Height) / 2);
        }
    }

    /// <summary>Công tắc ngôn ngữ nhỏ "VI | EN": ngôn ngữ đang dùng được tô xanh; bấm nửa kia để đổi.</summary>
    public sealed class LangToggle : Control
    {
        public event Action<string> Picked;
        public LangToggle()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(84, 28);
            Cursor = Cursors.Hand;
            Anchor = AnchorStyles.Top | AnchorStyles.Left;
            new ToolTip().SetToolTip(this, "Ngôn ngữ / Language: VI | EN");
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(Color.FromArgb(30, 41, 59));
            bool en = I18n.IsEn; int half = Width / 2;
            using (var b = new SolidBrush(Color.FromArgb(37, 99, 235)))
                g.FillRectangle(b, en ? half : 0, 0, half, Height);
            using (var pen = new Pen(Color.FromArgb(110, 148, 163, 184)))
                g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            using (var f = new Font("Segoe UI", 9.5f, FontStyle.Bold))
            {
                var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                using (var on = new SolidBrush(Color.White)) using (var off = new SolidBrush(Color.FromArgb(148, 163, 184)))
                {
                    g.DrawString("VI", f, en ? off : on, new RectangleF(0, 0, half, Height), sf);
                    g.DrawString("EN", f, en ? on : off, new RectangleF(half, 0, half, Height), sf);
                }
            }
        }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            var h = Picked; if (h != null) h(e.X < Width / 2 ? I18n.Vi : I18n.En);
        }
    }
}
