// OverviewPanel - Trang "TONG QUAN": suc khoe mang trong 1 man hinh (thiet bi, bao mat, WiFi, ping, toc do, canh bao).
// C# 5, .NET Framework 4.5+.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using HachihiNetworkScanner.Core;
using HachihiNetworkScanner.Models;

namespace HachihiNetworkScanner.UI
{
    class OverviewActions
    {
        public Action ScanLan, RunSpeed, OpenWifi, Report, Settings;
    }

    // ---------------- banner tinh trang ----------------
    class HealthBanner : Control
    {
        public Color Tint = AppTheme.Good;
        public string Title = "Đang kiểm tra...";
        public string Detail = "";

        public HealthBanner()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = AppTheme.Bg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(4, 4, Width - 9, Height - 9);
            using (var path = AppTheme.RoundRect(r, 12))
            {
                using (var b = new SolidBrush(Color.FromArgb(34, Tint))) g.FillPath(b, path);
                using (var p = new Pen(Color.FromArgb(120, Tint))) g.DrawPath(p, path);
            }
            using (var b = new SolidBrush(Tint)) g.FillEllipse(b, r.Left + 18, r.Top + r.Height / 2 - 7, 14, 14);
            using (var p = new Pen(Color.FromArgb(90, Tint), 5f)) g.DrawEllipse(p, r.Left + 16, r.Top + r.Height / 2 - 9, 18, 18);
            using (var f = new Font("Segoe UI", 14f, FontStyle.Bold))
                I18n.DrawText(g, Title, f, new Rectangle(r.Left + 48, r.Top + 6, r.Width - 60, 28), AppTheme.Text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            using (var f = new Font("Segoe UI", 9.5f))
                I18n.DrawText(g, Detail, f, new Rectangle(r.Left + 48, r.Top + 34, r.Width - 60, r.Height - 38), AppTheme.Muted,
                    TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }

    // ---------------- bieu do ping ----------------
    class PingSpark : Control
    {
        public PingSpark()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = AppTheme.Bg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            var frame = new Rectangle(4, 4, Width - 9, Height - 9);
            using (var path = AppTheme.RoundRect(frame, 12))
            {
                using (var b = new SolidBrush(AppTheme.Panel)) g.FillPath(b, path);
                using (var p = new Pen(AppTheme.Border)) g.DrawPath(p, path);
            }
            using (var f = new Font("Segoe UI", 10f, FontStyle.Bold))
                I18n.DrawText(g, "Độ trễ mạng theo thời gian thực", f, new Point(18, 14), AppTheme.Text);

            var inet = NetProbe.InternetHistory;
            var gw = NetProbe.GatewayHistory;
            int n = Math.Max(inet.Count, gw.Count);

            // chu thich
            using (var f = new Font("Segoe UI", 8.5f))
            {
                int x = Width - 24;
                string[] names = { "Router (gateway)", "Internet (1.1.1.1)" };
                Color[] cols = { AppTheme.Good, AppTheme.Accent };
                for (int i = 0; i < 2; i++)
                {
                    int w = I18n.MeasureText(names[i], f).Width;
                    x -= w + 18;
                    using (var b = new SolidBrush(cols[i])) g.FillEllipse(b, x, 18, 8, 8);
                    I18n.DrawText(g, names[i], f, new Point(x + 12, 13), AppTheme.Muted);
                }
            }

            var plot = new Rectangle(54, 44, Width - 54 - 26, Height - 44 - 34);
            if (plot.Width < 60 || plot.Height < 40) return;
            if (n < 2)
            {
                I18n.DrawText(g, "Đang thu thập dữ liệu...", Font, plot, AppTheme.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            double max = 20;
            foreach (double v in inet) max = Math.Max(max, v);
            foreach (double v in gw) max = Math.Max(max, v);
            max = max <= 20 ? 20 : max <= 50 ? 50 : max <= 100 ? 100 : max <= 200 ? 200 : Math.Ceiling(max / 100) * 100;

            using (var pg = new Pen(AppTheme.Border))
            using (var f = new Font("Segoe UI", 8f))
            {
                for (int i = 0; i <= 4; i++)
                {
                    int y = plot.Bottom - (int)(plot.Height * i / 4.0);
                    g.DrawLine(pg, plot.Left, y, plot.Right, y);
                    string t = (max * i / 4).ToString("0") + " ms";
                    I18n.DrawText(g, t, f, new Rectangle(0, y - 8, plot.Left - 6, 16), AppTheme.Muted,
                        TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
                I18n.DrawText(g, "cách đây " + (n * 3 / 60) + " phút", f, new Point(plot.Left, plot.Bottom + 6), AppTheme.Muted);
                I18n.DrawText(g, "bây giờ", f, new Point(plot.Right - 36, plot.Bottom + 6), AppTheme.Muted);
            }

            DrawSeries(g, plot, gw, n, max, AppTheme.Good);
            DrawSeries(g, plot, inet, n, max, AppTheme.Accent);

            // gia tri hien tai
            using (var f = new Font("Segoe UI", 9f, FontStyle.Bold))
            {
                string a = NetProbe.InternetMs >= 0 ? NetProbe.InternetMs.ToString("0") + " ms" : "mất kết nối";
                I18n.DrawText(g, "Internet: " + a, f, new Point(plot.Left + 8, plot.Top + 2),
                    NetProbe.InternetMs >= 0 ? AppTheme.Accent : AppTheme.Bad);
            }
        }

        static void DrawSeries(Graphics g, Rectangle plot, List<double> d, int n, double max, Color c)
        {
            if (d.Count == 0) return;
            var seg = new List<PointF>();
            int offset = n - d.Count;
            for (int i = 0; i < d.Count; i++)
            {
                float x = plot.Left + plot.Width * (offset + i) / (float)(n - 1);
                if (d[i] < 0)
                {
                    // mat goi -> cham do o day bieu do, ngat duong
                    if (seg.Count >= 2) { using (var p = new Pen(c, 2f)) g.DrawLines(p, seg.ToArray()); }
                    seg.Clear();
                    using (var b = new SolidBrush(AppTheme.Bad)) g.FillRectangle(b, x - 2, plot.Bottom - 6, 4, 6);
                    continue;
                }
                seg.Add(new PointF(x, plot.Bottom - (float)(plot.Height * Math.Min(1.0, d[i] / max))));
            }
            if (seg.Count >= 2)
            {
                var area = new List<PointF>(seg);
                area.Add(new PointF(seg[seg.Count - 1].X, plot.Bottom));
                area.Add(new PointF(seg[0].X, plot.Bottom));
                using (var b = new SolidBrush(Color.FromArgb(28, c))) g.FillPolygon(b, area.ToArray());
                using (var p = new Pen(c, 2f) { LineJoin = LineJoin.Round }) g.DrawLines(p, seg.ToArray());
            }
            else if (seg.Count == 1)
                using (var b = new SolidBrush(c)) g.FillEllipse(b, seg[0].X - 3, seg[0].Y - 3, 6, 6);
        }
    }

    // =====================================================================
    //  PANEL TONG QUAN
    // =====================================================================
    class OverviewPanel : UserControl
    {
        readonly Func<List<DeviceInfo>> getDevices;
        readonly HealthBanner banner = new HealthBanner { Dock = DockStyle.Top, Height = 74 };
        readonly StatCard cDev, cSec, cWifi, cPing, cSpeed, cBloat;
        readonly PingSpark spark = new PingSpark { Dock = DockStyle.Fill };
        readonly ListView lvAlerts;
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 2000 };

        public OverviewPanel(Func<List<DeviceInfo>> getDevices, OverviewActions actions)
        {
            this.getDevices = getDevices;
            BackColor = AppTheme.Bg;
            ForeColor = AppTheme.Text;
            Font = new Font("Segoe UI", 9f);

            // ---- hang nut hanh dong (duoi cung) ----
            var bar = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom, Height = 64, BackColor = AppTheme.Bg, Padding = new Padding(8, 10, 8, 8),
                FlowDirection = FlowDirection.LeftToRight, WrapContents = false
            };
            bar.Controls.Add(MakeAction("Quét mạng LAN", "lan", AppTheme.Blue, actions.ScanLan));
            bar.Controls.Add(MakeAction("Đo tốc độ ngay", "speed", AppTheme.Panel, actions.RunSpeed));
            bar.Controls.Add(MakeAction("Mở WiFi Meter", "wifi", AppTheme.Panel, actions.OpenWifi));
            bar.Controls.Add(MakeAction("Xuất báo cáo", "report", AppTheme.Panel, actions.Report));
            bar.Controls.Add(MakeAction("Cài đặt", "gear", AppTheme.Panel, actions.Settings));

            // ---- giua: do thi ping + canh bao ----
            lvAlerts = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false,
                HideSelection = false, OwnerDraw = true, BorderStyle = BorderStyle.None,
                BackColor = AppTheme.Panel, ForeColor = AppTheme.Text, Font = new Font("Segoe UI", 9.5f)
            };
            lvAlerts.Columns.Add("Giờ", 62);
            lvAlerts.Columns.Add("Cảnh báo", 360);
            lvAlerts.DrawColumnHeader += (s, e) =>
            {
                using (var b = new SolidBrush(AppTheme.Panel)) e.Graphics.FillRectangle(b, e.Bounds);
                I18n.DrawText(e.Graphics, e.Header.Text, lvAlerts.Font, e.Bounds, AppTheme.Muted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            };
            lvAlerts.DrawItem += (s, e) => { e.DrawDefault = true; };
            lvAlerts.DrawSubItem += (s, e) => { e.DrawDefault = true; };
            lvAlerts.SizeChanged += (s, e) => { if (lvAlerts.Columns.Count == 2) lvAlerts.Columns[1].Width = Math.Max(120, lvAlerts.ClientSize.Width - 62); };

            var alertBox = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Panel, Padding = new Padding(1, 40, 1, 8) };
            var alertTitle = new Label
            {
                Text = "Cảnh báo gần đây", Left = 16, Top = 11, AutoSize = true, ForeColor = AppTheme.Text,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold)
            };
            alertBox.Controls.Add(lvAlerts);
            alertBox.Controls.Add(alertTitle);
            alertTitle.BringToFront();
            var alertHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(4), BackColor = AppTheme.Bg };
            alertHost.Controls.Add(alertBox);

            var mid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = AppTheme.Bg };
            mid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
            mid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
            mid.Controls.Add(spark, 0, 0);
            mid.Controls.Add(alertHost, 1, 0);

            // ---- the so lieu ----
            cDev = new StatCard { Title = "THIẾT BỊ TRONG LAN", Unit = "thiết bị", Tint = AppTheme.Accent, Dock = DockStyle.Fill };
            cSec = new StatCard { Title = "ĐIỂM BẢO MẬT", Unit = "/ 100", Tint = AppTheme.Good, Dock = DockStyle.Fill };
            cWifi = new StatCard { Title = "TÍN HIỆU WIFI", Unit = "dBm", Tint = AppTheme.Purple, Dock = DockStyle.Fill };
            cPing = new StatCard { Title = "PING INTERNET", Unit = "ms", Tint = AppTheme.Amber, Dock = DockStyle.Fill };
            cSpeed = new StatCard { Title = "TỐC ĐỘ GẦN NHẤT", Unit = "Mbps ↓", Tint = AppTheme.Accent, Dock = DockStyle.Fill };
            cBloat = new StatCard { Title = "BUFFERBLOAT", Unit = "", Tint = AppTheme.Muted, Dock = DockStyle.Fill };
            var cards = new TableLayoutPanel { Dock = DockStyle.Top, Height = 108, ColumnCount = 6, RowCount = 1, BackColor = AppTheme.Bg };
            for (int i = 0; i < 6; i++) cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 6));
            cards.Controls.Add(cDev, 0, 0);
            cards.Controls.Add(cSec, 1, 0);
            cards.Controls.Add(cWifi, 2, 0);
            cards.Controls.Add(cPing, 3, 0);
            cards.Controls.Add(cSpeed, 4, 0);
            cards.Controls.Add(cBloat, 5, 0);

            // thu tu add: control add sau se dock truoc
            Controls.Add(mid);
            Controls.Add(bar);
            Controls.Add(cards);
            Controls.Add(banner);

            NetProbe.Updated += OnData;
            AlertService.Changed += OnData;
            SpeedStore.Changed += OnData;
            WifiContext.Changed += OnWifi;
            timer.Tick += delegate { Refresh2(); };
            timer.Start();
            Refresh2();
        }

        static Button MakeAction(string text, string icon, Color back, Action run)
        {
            var b = new Button
            {
                Text = "  " + text, Width = 170, Height = 40, FlatStyle = FlatStyle.Flat, BackColor = back,
                ForeColor = Color.White, Cursor = Cursors.Hand, Margin = new Padding(4, 0, 4, 0),
                Image = Icons.ToBitmap(icon, 18, Color.White), ImageAlign = ContentAlignment.MiddleLeft,
                TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };
            b.FlatAppearance.BorderColor = AppTheme.Border;
            b.Click += (s, e) => { if (run != null) run(); };
            return b;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                NetProbe.Updated -= OnData;
                AlertService.Changed -= OnData;
                SpeedStore.Changed -= OnData;
                WifiContext.Changed -= OnWifi;
                timer.Stop(); timer.Dispose();
            }
            base.Dispose(disposing);
        }

        void OnData() { Marshal(Refresh2); }
        void OnWifi() { Marshal(Refresh2); }

        void Marshal(Action a)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { if (InvokeRequired) BeginInvoke(a); else a(); } catch { }
        }

        // ---------- cap nhat toan bo ----------
        void Refresh2()
        {
            if (IsDisposed) return;
            if (!Visible && IsHandleCreated && Parent != null && !Parent.Visible) return; // tab dang an: bo qua cho nhe

            // thiet bi + bao mat
            List<DeviceInfo> devs = getDevices();
            var risks = RiskAnalyzer.Analyze(devs);
            if (devs.Count == 0)
            {
                cDev.Set("--", "thiết bị", AppTheme.Muted); cDev.Sub = "Chưa quét - bấm \"Quét mạng LAN\"";
                cSec.Set("--", "/ 100", AppTheme.Muted); cSec.Sub = "Cần quét LAN trước";
            }
            else
            {
                cDev.Set(devs.Count.ToString(), "thiết bị", AppTheme.Accent);
                cDev.Sub = devs.Count(d => d.Status == "Online") + " online";
                int score = RiskAnalyzer.Score(risks);
                cSec.Set(score.ToString(), "/ 100", score >= 80 ? AppTheme.Good : score >= 50 ? AppTheme.Amber : AppTheme.Bad);
                cSec.Sub = RiskAnalyzer.Critical(risks) + " nghiêm trọng · " + RiskAnalyzer.Warning(risks) + " cảnh báo";
            }

            // wifi
            if (WifiContext.Connected && WifiContext.Rssi < 0)
            {
                int r = WifiContext.Rssi;
                cWifi.Set(r.ToString(), "dBm", r >= -60 ? AppTheme.Good : r >= -72 ? AppTheme.Amber : AppTheme.Bad);
                cWifi.Sub = WifiContext.Ssid + (WifiContext.Channel > 0 ? " · kênh " + WifiContext.Channel : "");
            }
            else { cWifi.Set("--", "dBm", AppTheme.Muted); cWifi.Sub = WifiContext.Connected ? WifiContext.Ssid : "Không dùng WiFi (có dây)"; }

            // ping
            double ms = NetProbe.InternetMs;
            if (ms >= 0) cPing.Set(ms.ToString("0"), "ms", ms < 60 ? AppTheme.Good : ms < 150 ? AppTheme.Amber : AppTheme.Bad);
            else cPing.Set(NetProbe.GatewayIp.Length == 0 && NetProbe.InternetHistory.Count == 0 ? "--" : "Mất", "", AppTheme.Bad);
            cPing.Sub = NetProbe.GatewayMs >= 0 ? "Router " + NetProbe.GatewayMs.ToString("0") + " ms" : (NetProbe.GatewayIp.Length > 0 ? "Router không phản hồi" : "");

            // toc do
            var sp = SpeedStore.Latest;
            if (sp != null)
            {
                cSpeed.Set(sp.Down.ToString("0"), "Mbps ↓", AppTheme.Accent);
                cSpeed.Sub = "↑ " + sp.Up.ToString("0") + " Mbps · " + sp.Time.ToString("HH:mm dd/MM");
                if (sp.Bloat >= 0) { cBloat.Set(sp.Grade, "", SpeedTheme.GradeColor(sp.Grade)); cBloat.Sub = "+" + sp.Bloat.ToString("0") + " ms khi tải"; }
                else { cBloat.Set("--", "", AppTheme.Muted); cBloat.Sub = ""; }
            }
            else
            {
                cSpeed.Set("--", "Mbps ↓", AppTheme.Muted); cSpeed.Sub = "Chưa đo - mở tab SPEED TEST";
                cBloat.Set("--", "", AppTheme.Muted); cBloat.Sub = "";
            }

            UpdateBanner(risks, sp);
            FillAlerts();
            spark.Invalidate();
        }

        void UpdateBanner(List<RiskItem> risks, SpeedResult sp)
        {
            var bad = new List<string>();
            var warn = new List<string>();

            var inet = NetProbe.InternetHistory;
            var recent = inet.Skip(Math.Max(0, inet.Count - 3)).ToList();
            if (NetProbe.GatewayIp.Length > 0 && NetProbe.GatewayMs < 0 && NetProbe.GatewayHistory.Skip(Math.Max(0, NetProbe.GatewayHistory.Count - 3)).All(v => v < 0) && NetProbe.GatewayHistory.Count >= 3)
                bad.Add("không ping được router");
            else if (recent.Count >= 3 && recent.All(v => v < 0))
                bad.Add("mất kết nối Internet");
            else
            {
                var ok = inet.Skip(Math.Max(0, inet.Count - 20)).ToList();
                if (ok.Count >= 8)
                {
                    double loss = ok.Count(v => v < 0) * 100.0 / ok.Count;
                    if (loss >= 10) warn.Add("rớt gói " + loss.ToString("0") + "%");
                    var good = ok.Where(v => v >= 0).ToList();
                    if (good.Count > 0 && good.Average() > 150) warn.Add("ping cao (" + good.Average().ToString("0") + " ms)");
                }
            }
            if (WifiContext.Connected && WifiContext.Rssi < -75 && WifiContext.Rssi < 0) warn.Add("WiFi yếu (" + WifiContext.Rssi + " dBm)");
            if (sp != null && (sp.Grade == "D" || sp.Grade == "F")) warn.Add("mạng nghẽn khi tải (bufferbloat " + sp.Grade + ")");
            int crit = risks != null ? RiskAnalyzer.Critical(risks) : 0;
            if (crit > 0) warn.Add(crit + " rủi ro bảo mật nghiêm trọng trong LAN");

            if (bad.Count > 0)
            {
                banner.Tint = AppTheme.Bad; banner.Title = "Có sự cố mạng";
                banner.Detail = char.ToUpper(bad[0][0]) + bad[0].Substring(1) + (warn.Count > 0 ? "  ·  " + string.Join("  ·  ", warn) : "");
            }
            else if (warn.Count > 0)
            {
                banner.Tint = AppTheme.Amber; banner.Title = "Cần chú ý";
                banner.Detail = char.ToUpper(warn[0][0]) + warn[0].Substring(1) + (warn.Count > 1 ? "  ·  " + string.Join("  ·  ", warn.Skip(1)) : "");
            }
            else
            {
                banner.Tint = AppTheme.Good; banner.Title = "Mạng đang ổn định";
                banner.Detail = NetProbe.InternetHistory.Count < 3 ? "Đang thu thập dữ liệu..." : "Internet và router phản hồi tốt, không có cảnh báo nào cần xử lý.";
            }
            banner.Invalidate();
        }

        void FillAlerts()
        {
            var list = AlertService.History;
            list.Reverse();
            lvAlerts.BeginUpdate();
            lvAlerts.Items.Clear();
            foreach (var a in list.Take(40))
            {
                var it = new ListViewItem(a.Time.ToString("HH:mm:ss"));
                it.SubItems.Add(a.Title + " - " + a.Message);
                it.ForeColor = AppTheme.ForLevel(a.Level);
                lvAlerts.Items.Add(it);
            }
            if (lvAlerts.Items.Count == 0)
            {
                var it = new ListViewItem("");
                it.SubItems.Add("Chưa có cảnh báo nào. Mọi thứ đang bình thường.");
                it.ForeColor = AppTheme.Muted;
                lvAlerts.Items.Add(it);
            }
            lvAlerts.EndUpdate();
        }
    }
}
