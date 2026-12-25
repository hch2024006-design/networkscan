// ToastForm - thong bao noi goc phai duoi man hinh (khong cuop focus), tu dong tat.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace HachihiNetworkScanner.UI
{
    class ToastForm : Form
    {
        static readonly List<ToastForm> Open = new List<ToastForm>();
        readonly AlertLevel level;
        readonly string title, message;
        readonly System.Windows.Forms.Timer life = new System.Windows.Forms.Timer();
        Font fTitle, fMsg;

        public static void Show(AlertLevel level, string title, string message)
        {
            var t = new ToastForm(level, title, message);
            lock (Open) Open.Add(t);
            t.Reposition();
            t.Show();
        }

        ToastForm(AlertLevel level, string title, string message)
        {
            this.level = level; this.title = title ?? ""; this.message = message ?? "";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = AppTheme.Panel;
            DoubleBuffered = true;
            fTitle = new Font("Segoe UI", 10f, FontStyle.Bold);
            fMsg = new Font("Segoe UI", 9f);

            int textW = 300;
            Size ts = I18n.MeasureText(this.title, fTitle, new Size(textW, 200), TextFormatFlags.WordBreak);
            Size ms = I18n.MeasureText(this.message, fMsg, new Size(textW, 400), TextFormatFlags.WordBreak);
            Size = new Size(textW + 62, Math.Min(220, 20 + ts.Height + 4 + ms.Height + 8));

            life.Interval = level == AlertLevel.Critical ? 12000 : 7000;
            life.Tick += delegate { Close(); };
            life.Start();
            Click += delegate { Close(); };
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 | 0x00000080; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
                return cp;
            }
        }

        static void RepositionAll()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int y = wa.Bottom - 12;
            ToastForm[] list;
            lock (Open) list = Open.ToArray();
            foreach (var t in list.Reverse())
            {
                y -= t.Height;
                t.Location = new Point(wa.Right - t.Width - 14, y);
                y -= 8;
            }
        }

        void Reposition() { RepositionAll(); }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            lock (Open) Open.Remove(this);
            life.Stop(); life.Dispose(); fTitle.Dispose(); fMsg.Dispose();
            base.OnFormClosed(e);
            try { RepositionAll(); } catch { }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color c = AppTheme.ForLevel(level);
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var b = new SolidBrush(AppTheme.Panel)) g.FillRectangle(b, r);
            using (var p = new Pen(AppTheme.Border)) g.DrawRectangle(p, r);
            using (var b = new SolidBrush(c)) g.FillRectangle(b, 0, 0, 5, Height);
            string icon = level == AlertLevel.Success ? "shield" : (level == AlertLevel.Info ? "info" : "bell");
            Icons.Draw(g, icon, new RectangleF(16, 14, 24, 24), c, 1.9f);
            I18n.DrawText(g, title, fTitle, new Rectangle(50, 10, Width - 60, Height - 14), AppTheme.Text,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            Size ts = I18n.MeasureText(title, fTitle, new Size(Width - 60, 200), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            I18n.DrawText(g, message, fMsg, new Rectangle(50, 10 + ts.Height + 4, Width - 60, Height - 20 - ts.Height), AppTheme.Muted,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }
    }
}
