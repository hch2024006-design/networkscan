// SpeedTestPanel - Tab "SPEED TEST": do toc do duong truyen (Ping / Jitter / Download / Upload)
// giong speedtest.net. Chi dung System.* (C# 5, .NET Framework 4.5+), khong can thu vien ngoai.
//
// Nguon do:
//   * speedtest.net / Ookla (mac dinh): lan dau mo tab se tu tim may chu Ookla gan nhat o Viet Nam
//     (do ping toi vai may chu gan nhat, chon may thap nhat). Nut "Tim may chu speedtest.net" de chon lai.
//   * Cloudflare (du phong): https://speed.cloudflare.com  - __down?bytes=N, __up (POST), /meta
// Cach do: nhieu ket noi song song (HTTP), bo qua giai doan khoi dong (slow-start), chia thanh cac "lat"
// 0.5 giay, bo lat cham nhat va nhanh nhat roi lay trung binh (giong cach speedtest.net tinh).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using HachihiNetworkScanner.Core;
using System.Net;
using System.Net.Cache;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace HachihiNetworkScanner.UI
{
    // =====================================================================
    //  MODEL
    // =====================================================================
    class SpeedServer
    {
        public string Name;       // ten hien thi
        public string DownUrl;    // URL tai xuong (cloudflare: co {0} = so byte)
        public string UpUrl;      // URL upload (POST)
        public string PingUrl;    // URL nho de do ping
        public bool IsCloudflare;
        public string Country = "", CountryCode = "";
        public double DistanceKm;
        public double PingMs = -1;   // ping do luc chon may chu (-1 = chua do)
        public override string ToString() { return Name; }
    }

    class SpeedResult
    {
        public DateTime Time;
        public string Server;
        public double Ping, Jitter, Down, Up;
        public double Bloat = -1;          // ms tang them khi mang dang tai (-1 = khong do duoc)
        public string Grade = "--";        // A+ .. F
        public string Ssid = "", Bssid = "", Band = "";
        public int Rssi, Channel;          // Rssi = 0: khong co WiFi / chua biet
        public bool Auto;
    }

    static class SpeedTheme
    {
        public static readonly Color Bg = AppTheme.Bg;
        public static readonly Color Panel = AppTheme.Panel;
        public static readonly Color Border = AppTheme.Border;
        public static readonly Color Text = AppTheme.Text;
        public static readonly Color Muted = AppTheme.Muted;
        public static readonly Color Accent = AppTheme.Accent;   // download
        public static readonly Color Upload = AppTheme.Purple;   // upload
        public static readonly Color Ping = AppTheme.Amber;      // ping / jitter
        public static readonly Color Blue = AppTheme.Blue;
        public static readonly Color Good = AppTheme.Good;
        public static readonly Color Bad = AppTheme.Bad;

        public static string GradeOf(double bloatMs)
        {
            if (bloatMs < 0) return "--";
            if (bloatMs < 5) return "A+";
            if (bloatMs < 30) return "A";
            if (bloatMs < 60) return "B";
            if (bloatMs < 200) return "C";
            if (bloatMs < 400) return "D";
            return "F";
        }

        public static Color GradeColor(string g)
        {
            switch (g)
            {
                case "A+": case "A": return AppTheme.Good;
                case "B": return AppTheme.Accent;
                case "C": return AppTheme.Amber;
                case "D": return AppTheme.Orange;
                case "F": return AppTheme.Bad;
                default: return AppTheme.Muted;
            }
        }
    }

    // =====================================================================
    //  DONG HO TOC DO (gauge)
    // =====================================================================
    class SpeedGauge : Control
    {
        static readonly double[] Marks = { 0, 5, 10, 25, 50, 100, 250, 500, 1000 };
        double target, shown;
        public string Phase = "Sẵn sàng";
        public Color ArcColor = SpeedTheme.Accent;
        readonly System.Windows.Forms.Timer anim = new System.Windows.Forms.Timer { Interval = 30 };

        public SpeedGauge()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = SpeedTheme.Bg;
            anim.Tick += (s, e) =>
            {
                double d = target - shown;
                if (Math.Abs(d) < 0.02) { shown = target; anim.Stop(); }
                else shown += d * 0.25;
                Invalidate();
            };
        }

        public double Value
        {
            get { return target; }
            set { target = Math.Max(0, value); if (!anim.Enabled) anim.Start(); }
        }

        public void SetImmediate(double v) { target = shown = Math.Max(0, v); anim.Stop(); Invalidate(); }

        protected override void Dispose(bool disposing)
        {
            if (disposing) anim.Dispose();
            base.Dispose(disposing);
        }

        static double Frac(double v)
        {
            if (v <= 0) return 0;
            for (int i = 0; i < Marks.Length - 1; i++)
                if (v < Marks[i + 1])
                    return (i + (v - Marks[i]) / (Marks[i + 1] - Marks[i])) / (Marks.Length - 1);
            return 1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            int s = Math.Min(Width, Height) - 80;
            if (s < 100) return;
            float pw = Math.Max(10f, s / 20f);
            var arc = new Rectangle((Width - s) / 2, (Height - s) / 2, s, s);
            float cx = arc.Left + s / 2f, cy = arc.Top + s / 2f;

            using (var pen = new Pen(SpeedTheme.Panel, pw) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(pen, arc, 135, 270);

            double f = Frac(shown);
            if (f > 0.002)
                using (var pen = new Pen(ArcColor, pw) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(pen, arc, 135, (float)(270 * f));

            // nhan thang do
            using (var font = new Font("Segoe UI", Math.Max(8f, s / 38f)))
            using (var br = new SolidBrush(SpeedTheme.Muted))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                float rr = s / 2f + pw / 2f + 16f;
                for (int i = 0; i < Marks.Length; i++)
                {
                    double ang = (135 + 270.0 * i / (Marks.Length - 1)) * Math.PI / 180.0;
                    g.DrawStringT(Marks[i].ToString("0"), font, br,
                        cx + (float)(rr * Math.Cos(ang)), cy + (float)(rr * Math.Sin(ang)), sf);
                }
            }

            // so lon o giua
            string val = shown < 10 ? shown.ToString("0.00") : shown < 100 ? shown.ToString("0.0") : shown.ToString("0");
            using (var fBig = new Font("Segoe UI", Math.Max(16f, s / 6.5f), FontStyle.Bold))
            using (var fSm = new Font("Segoe UI", Math.Max(9f, s / 22f)))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (var bText = new SolidBrush(SpeedTheme.Text))
            using (var bMuted = new SolidBrush(SpeedTheme.Muted))
            using (var bAcc = new SolidBrush(ArcColor))
            {
                g.DrawStringT(val, fBig, bText, cx, cy - s * 0.04f, sf);
                g.DrawStringT("Mbps", fSm, bMuted, cx, cy + s * 0.15f, sf);
                g.DrawStringT(Phase, fSm, bAcc, cx, cy + s * 0.31f, sf);
            }
        }
    }

    // =====================================================================
    //  THE SO LIEU (Ping / Jitter / Download / Upload)
    // =====================================================================
    class StatCard : Control
    {
        public string Title = "";
        public string Value = "--";
        public string Unit = "";
        public string Sub = "";
        public Color Tint = SpeedTheme.Accent;

        public StatCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = SpeedTheme.Bg;
        }

        public void Set(string value) { Value = value; Invalidate(); }
        public void Set(string value, string unit, Color tint) { Value = value; Unit = unit; Tint = tint; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            var r = new Rectangle(4, 4, Width - 9, Height - 9);
            using (var path = RoundRect(r, 10))
            {
                using (var b = new SolidBrush(SpeedTheme.Panel)) g.FillPath(b, path);
                using (var p = new Pen(SpeedTheme.Border)) g.DrawPath(p, path);
            }
            using (var b = new SolidBrush(Tint)) g.FillRectangle(b, r.Left + 14, r.Top + 12, 4, 14);
            using (var f = new Font("Segoe UI", 8.5f, FontStyle.Bold))
            using (var b = new SolidBrush(SpeedTheme.Muted))
                g.DrawStringT(Title, f, b, r.Left + 24, r.Top + 10);
            using (var f = new Font("Segoe UI", 20f, FontStyle.Bold))
            using (var b = new SolidBrush(SpeedTheme.Text))
                g.DrawStringT(Value, f, b, r.Left + 12, r.Top + 28);
            SizeF sz;
            using (var f = new Font("Segoe UI", 20f, FontStyle.Bold)) sz = g.MeasureStringT(Value, f);
            using (var f = new Font("Segoe UI", 9f))
            using (var b = new SolidBrush(SpeedTheme.Muted))
                g.DrawStringT(Unit, f, b, r.Left + 12 + sz.Width - 4, r.Top + 28 + 14);
            if (!string.IsNullOrEmpty(Sub))
                using (var f = new Font("Segoe UI", 8.5f))
                    I18n.DrawText(g, Sub, f, new Rectangle(r.Left + 12, r.Bottom - 24, r.Width - 20, 18), SpeedTheme.Muted,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }

        static GraphicsPath RoundRect(Rectangle r, int d)
        {
            var p = new GraphicsPath();
            p.AddArc(r.Left, r.Top, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    // =====================================================================
    //  BIEU DO TOC DO THEO THOI GIAN
    // =====================================================================
    class SpeedGraph : Control
    {
        public List<double> Down = new List<double>();
        public List<double> Up = new List<double>();
        public int SamplesPerPhase = 50;

        public SpeedGraph()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = SpeedTheme.Bg;
        }

        public void Clear() { Down = new List<double>(); Up = new List<double>(); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            var plot = new Rectangle(52, 28, Width - 52 - 14, Height - 28 - 24);
            if (plot.Width < 40 || plot.Height < 40) return;

            double max = 10;
            foreach (double v in Down) if (v > max) max = v;
            foreach (double v in Up) if (v > max) max = v;
            max = NiceMax(max * 1.1);

            using (var pg = new Pen(SpeedTheme.Border))
            using (var fl = new Font("Segoe UI", 8f))
            using (var bm = new SolidBrush(SpeedTheme.Muted))
            using (var sfR = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
            {
                for (int i = 0; i <= 4; i++)
                {
                    int y = plot.Bottom - (int)(plot.Height * i / 4.0);
                    g.DrawLine(pg, plot.Left, y, plot.Right, y);
                    g.DrawStringT((max * i / 4).ToString("0"), fl, bm, new RectangleF(0, y - 10, plot.Left - 6, 20), sfR);
                }
                g.DrawLine(pg, plot.Left + plot.Width / 2, plot.Top, plot.Left + plot.Width / 2, plot.Bottom);
                g.DrawStringT("Tải xuống", fl, bm, plot.Left + 4, plot.Bottom + 4);
                g.DrawStringT("Tải lên", fl, bm, plot.Left + plot.Width / 2 + 4, plot.Bottom + 4);
                g.DrawStringT("Mbps", fl, bm, 6, 6);
            }

            DrawSeries(g, plot, Down, 0, max, SpeedTheme.Accent);
            DrawSeries(g, plot, Up, 1, max, SpeedTheme.Upload);
        }

        void DrawSeries(Graphics g, Rectangle plot, List<double> data, int half, double max, Color c)
        {
            if (data.Count < 2) return;
            var pts = new List<PointF>();
            float w = plot.Width / 2f;
            for (int i = 0; i < data.Count; i++)
            {
                float x = plot.Left + half * w + w * Math.Min(1f, i / (float)Math.Max(1, SamplesPerPhase - 1));
                float y = plot.Bottom - (float)(plot.Height * Math.Min(1.0, data[i] / max));
                pts.Add(new PointF(x, y));
            }
            var area = new List<PointF>(pts);
            area.Add(new PointF(pts[pts.Count - 1].X, plot.Bottom));
            area.Add(new PointF(pts[0].X, plot.Bottom));
            using (var b = new SolidBrush(Color.FromArgb(50, c))) g.FillPolygon(b, area.ToArray());
            using (var p = new Pen(c, 2f) { LineJoin = LineJoin.Round }) g.DrawLines(p, pts.ToArray());
        }

        static double NiceMax(double v)
        {
            double[] steps = { 10, 20, 50, 100, 200, 500, 1000, 2000, 5000, 10000 };
            foreach (double s in steps) if (v <= s) return s;
            return Math.Ceiling(v / 1000) * 1000;
        }
    }

    // =====================================================================
    //  BIEU DO LICH SU: xu huong theo thoi gian + tuong quan tin hieu WiFi <-> toc do
    // =====================================================================
    class SpeedHistoryChart : Control
    {
        public int Mode;   // 0 = xu huong, 1 = tuong quan RSSI/toc do

        public SpeedHistoryChart()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = SpeedTheme.Bg;
            SpeedStore.Changed += OnStore;
        }

        void OnStore()
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke((Action)Invalidate); } catch { } }
            else Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) SpeedStore.Changed -= OnStore;
            base.Dispose(disposing);
        }

        static double NiceMax(double v)
        {
            double[] steps = { 10, 20, 50, 100, 200, 500, 1000, 2000, 5000, 10000 };
            foreach (double s in steps) if (v <= s) return s;
            return Math.Ceiling(v / 1000) * 1000;
        }

        void Message(Graphics g, string text)
        {
            I18n.DrawText(g, text, new Font("Segoe UI", 10f), ClientRectangle, SpeedTheme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            var plot = new Rectangle(52, 30, Width - 52 - 16, Height - 30 - 28);
            if (plot.Width < 60 || plot.Height < 50) return;

            List<SpeedResult> all = SpeedStore.All();
            if (Mode == 0) PaintTrend(g, plot, all.Skip(Math.Max(0, all.Count - 30)).ToList());
            else PaintScatter(g, plot, all.Where(r => r.Rssi < 0).ToList());
        }

        void Grid(Graphics g, Rectangle plot, double max, string unit)
        {
            using (var pg = new Pen(SpeedTheme.Border))
            using (var fl = new Font("Segoe UI", 8f))
            using (var bm = new SolidBrush(SpeedTheme.Muted))
            using (var sfR = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
            {
                for (int i = 0; i <= 4; i++)
                {
                    int y = plot.Bottom - (int)(plot.Height * i / 4.0);
                    g.DrawLine(pg, plot.Left, y, plot.Right, y);
                    g.DrawStringT((max * i / 4).ToString("0"), fl, bm, new RectangleF(0, y - 10, plot.Left - 6, 20), sfR);
                }
                g.DrawStringT(unit, fl, bm, 6, 8);
            }
        }

        void Legend(Graphics g, int right, params object[] items)
        {
            using (var f = new Font("Segoe UI", 8.5f))
            {
                int x = right;
                for (int i = items.Length - 2; i >= 0; i -= 2)
                {
                    string t = (string)items[i]; Color c = (Color)items[i + 1];
                    int w = I18n.MeasureText(t, f).Width;
                    x -= w + 18;
                    using (var b = new SolidBrush(c)) g.FillEllipse(b, x, 12, 8, 8);
                    I18n.DrawText(g, t, f, new Point(x + 12, 8), SpeedTheme.Muted);
                }
            }
        }

        void PaintTrend(Graphics g, Rectangle plot, List<SpeedResult> d)
        {
            if (d.Count == 0) { Message(g, "Chưa có dữ liệu. Hãy đo ít nhất 1 lần (hoặc bật \"Đo tự động\" để theo dõi theo thời gian)."); return; }
            double max = 10;
            foreach (var r in d) { max = Math.Max(max, Math.Max(r.Down, r.Up)); }
            max = NiceMax(max * 1.1);
            Grid(g, plot, max, "Mbps");
            Legend(g, Width - 14, "Tải xuống", SpeedTheme.Accent, "Tải lên", SpeedTheme.Upload);

            Func<int, float> X = i => d.Count == 1 ? plot.Left + plot.Width / 2f : plot.Left + plot.Width * i / (float)(d.Count - 1);
            Func<double, float> Y = v => plot.Bottom - (float)(plot.Height * Math.Min(1.0, v / max));

            for (int pass = 0; pass < 2; pass++)
            {
                Color c = pass == 0 ? SpeedTheme.Accent : SpeedTheme.Upload;
                var pts = new List<PointF>();
                for (int i = 0; i < d.Count; i++) pts.Add(new PointF(X(i), Y(pass == 0 ? d[i].Down : d[i].Up)));
                if (pts.Count >= 2)
                {
                    var area = new List<PointF>(pts);
                    area.Add(new PointF(pts[pts.Count - 1].X, plot.Bottom));
                    area.Add(new PointF(pts[0].X, plot.Bottom));
                    using (var b = new SolidBrush(Color.FromArgb(36, c))) g.FillPolygon(b, area.ToArray());
                    using (var p = new Pen(c, 2f) { LineJoin = LineJoin.Round }) g.DrawLines(p, pts.ToArray());
                }
                using (var b = new SolidBrush(c)) foreach (var pt in pts) g.FillEllipse(b, pt.X - 3, pt.Y - 3, 6, 6);
            }
            using (var f = new Font("Segoe UI", 8f))
            {
                I18n.DrawText(g, d[0].Time.ToString("dd/MM HH:mm"), f, new Point(plot.Left - 10, plot.Bottom + 6), SpeedTheme.Muted);
                if (d.Count > 1)
                {
                    string last = d[d.Count - 1].Time.ToString("dd/MM HH:mm");
                    I18n.DrawText(g, last, f, new Point(plot.Right - I18n.MeasureText(last, f).Width + 8, plot.Bottom + 6), SpeedTheme.Muted);
                }
            }
        }

        void PaintScatter(Graphics g, Rectangle plot, List<SpeedResult> d)
        {
            if (d.Count < 2)
            {
                Message(g, "Cần ít nhất 2 lần đo khi đang dùng WiFi.\nHãy đo ở nhiều vị trí (gần / xa router) để thấy tín hiệu ảnh hưởng tốc độ thế nào.");
                return;
            }
            double max = 10;
            foreach (var r in d) max = Math.Max(max, Math.Max(r.Down, r.Up));
            max = NiceMax(max * 1.1);
            const double x0 = -95, x1 = -35;
            Grid(g, plot, max, "Mbps");
            Legend(g, Width - 14, "Tải xuống", SpeedTheme.Accent, "Tải lên", SpeedTheme.Upload);

            Func<double, float> X = v => plot.Left + (float)(plot.Width * (Math.Max(x0, Math.Min(x1, v)) - x0) / (x1 - x0));
            Func<double, float> Y = v => plot.Bottom - (float)(plot.Height * Math.Min(1.0, v / max));

            using (var pg = new Pen(Color.FromArgb(60, SpeedTheme.Border)))
            using (var f = new Font("Segoe UI", 8f))
            {
                for (int dbm = -90; dbm <= -40; dbm += 10)
                {
                    float x = X(dbm);
                    g.DrawLine(pg, x, plot.Top, x, plot.Bottom);
                    string t = dbm.ToString();
                    I18n.DrawText(g, t, f, new Point((int)x - I18n.MeasureText(t, f).Width / 2, plot.Bottom + 6), SpeedTheme.Muted);
                }
                I18n.DrawText(g, "Tín hiệu WiFi (dBm)  →  mạnh hơn", f, new Point(plot.Left + plot.Width / 2 - 80, plot.Bottom + 18), AppTheme.Dim);
            }

            // duong xu huong (hoi quy tuyen tinh) cho Download
            if (d.Count >= 3)
            {
                double n = d.Count, sx = 0, sy = 0, sxx = 0, sxy = 0;
                foreach (var r in d) { sx += r.Rssi; sy += r.Down; sxx += r.Rssi * (double)r.Rssi; sxy += r.Rssi * r.Down; }
                double den = n * sxx - sx * sx;
                if (Math.Abs(den) > 1e-6)
                {
                    double m = (n * sxy - sx * sy) / den, c0 = (sy - m * sx) / n;
                    using (var p = new Pen(Color.FromArgb(160, SpeedTheme.Accent), 1.5f) { DashStyle = DashStyle.Dash })
                        g.DrawLine(p, X(x0), Y(Math.Max(0, m * x0 + c0)), X(x1), Y(Math.Max(0, m * x1 + c0)));
                }
            }
            foreach (var r in d)
            {
                using (var b = new SolidBrush(Color.FromArgb(210, SpeedTheme.Accent))) g.FillEllipse(b, X(r.Rssi) - 5, Y(r.Down) - 5, 10, 10);
                using (var p = new Pen(SpeedTheme.Upload, 2f)) g.DrawEllipse(p, X(r.Rssi) - 4, Y(r.Up) - 4, 8, 8);
            }
        }
    }

    // =====================================================================
    //  PANEL CHINH
    // =====================================================================
    public class SpeedTestPanel : UserControl
    {
        // ---- thong so do ----
        const int PingCount = 12;
        const double PhaseSec = 10.0;      // thoi gian moi giai doan (download / upload)
        const double WarmupSec = 2.0;      // bo qua giai doan khoi dong khi tinh ket qua
        const int DownThreads = 6;
        const int UpThreads = 4;
        const long UpReqBytes = 32L * 1024 * 1024;   // moi goi upload ~32 MB (du lon de luong khong bi can giua phien do)
        const double SliceSec = 0.5;       // do dai moi "lat" khi tinh trung binh cat bo
        const int TrimSlices = 1;          // bo bao nhieu lat cham nhat va nhanh nhat moi phia
        const int SampleMs = 200;
        static readonly int[] AutoMinutes = { 0, 15, 30, 60, 180 };

        // ---- UI ----
        ComboBox cbServer, cbAuto;
        Button btnStart, btnStop, btnServers, btnExport, btnClearHist;
        Button[] modeBtns;
        StatCard cPing, cJitter, cDown, cUp, cBloat;
        SpeedGauge gauge;
        SpeedGraph graph;
        SpeedHistoryChart histChart;
        Label lblInfo, lblStatus, lblNext;
        ListView lv;
        System.Windows.Forms.Timer autoTimer;

        // ---- trang thai ----
        bool running, autoRun, shownOnce, loadingServers, autoSelectFailed;
        int autoSelectRetries;
        volatile bool cancel;
        volatile bool stopPhase;
        long bytes;
        readonly List<HttpWebRequest> active = new List<HttpWebRequest>();
        // BUG-07: System.Random không an toàn đa luồng -> mỗi luồng một Random riêng, seed khác nhau.
        static int rndSeed = Environment.TickCount;
        static readonly System.Threading.ThreadLocal<Random> tlRnd =
            new System.Threading.ThreadLocal<Random>(() => new Random(System.Threading.Interlocked.Increment(ref rndSeed)));
        static int NextRnd() { return tlRnd.Value.Next(); }

        // BUG-08: thay Thread.Sleep bằng chờ theo lát 25 ms, thoát ngay khi người dùng hủy (cancel)
        // hoặc khi giai đoạn đo kết thúc (stopPhase, nếu honorStopPhase = true).
        void Nap(int ms, bool honorStopPhase)
        {
            var w = Stopwatch.StartNew();
            while (w.ElapsedMilliseconds < ms)
            {
                if (cancel || (honorStopPhase && stopPhase)) return;
                System.Threading.Thread.Sleep((int)Math.Min(25, Math.Max(1, ms - w.ElapsedMilliseconds)));
            }
        }
        byte[] upChunk;
        string metaText = "";
        bool metaLoaded;
        string cfColo = "", cfCity = "", cfText = "";
        DateTime nextAuto = DateTime.MaxValue;
        double idleMedian;
        readonly List<double> probeSamples = new List<double>();
        readonly string histPath;

        // cho phep ben ngoai (Tong quan / lenh nhanh) kich hoat do
        public bool IsRunning { get { return running; } }
        public void RunNow() { if (!IsDisposed && IsHandleCreated) StartTest(false); }

        public SpeedTestPanel()
        {
            Font = new Font("Segoe UI", 9f);
            Size = new Size(1000, 700);
            BackColor = SpeedTheme.Bg;
            ForeColor = SpeedTheme.Text;
            histPath = Path.Combine(AppSettings.Dir, "speedtest_history.csv");

            // ---- lich su ----
            lv = new ListView
            {
                Dock = DockStyle.Bottom, Height = 150, View = View.Details, FullRowSelect = true,
                MultiSelect = false, HideSelection = false, OwnerDraw = true, BorderStyle = BorderStyle.None,
                BackColor = SpeedTheme.Bg, ForeColor = SpeedTheme.Text, Font = new Font("Segoe UI", 9.5f)
            };
            lv.Columns.Add("Thời gian", 135);
            lv.Columns.Add("Máy chủ", 210);
            lv.Columns.Add("Ping", 55);
            lv.Columns.Add("Jitter", 60);
            lv.Columns.Add("Tải xuống", 95);
            lv.Columns.Add("Tải lên", 85);
            lv.Columns.Add("Bufferbloat", 95);
            lv.Columns.Add("Mạng", 150);
            lv.Columns.Add("Tín hiệu", 80);
            lv.DrawColumnHeader += (s, e) =>
            {
                using (var b = new SolidBrush(SpeedTheme.Panel)) e.Graphics.FillRectangle(b, e.Bounds);
                using (var p = new Pen(SpeedTheme.Border)) e.Graphics.DrawRectangle(p, e.Bounds.X, e.Bounds.Y, e.Bounds.Width - 1, e.Bounds.Height - 1);
                I18n.DrawText(e.Graphics, e.Header.Text, lv.Font, e.Bounds, SpeedTheme.Muted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            };
            lv.DrawItem += (s, e) => { e.DrawDefault = true; };
            lv.DrawSubItem += (s, e) => { e.DrawDefault = true; };

            // ---- status ----
            lblStatus = new Label
            {
                Dock = DockStyle.Bottom, Height = 26, TextAlign = ContentAlignment.MiddleLeft,
                BackColor = SpeedTheme.Panel, ForeColor = SpeedTheme.Muted, Padding = new Padding(8, 0, 0, 0),
                Text = "Sẵn sàng. Bấm \"BẮT ĐẦU ĐO\" để đo ping, tải xuống, tải lên và độ trễ khi tải (bufferbloat)."
            };

            // ---- vung giua: gauge + (do thi thoi gian thuc | xu huong | tuong quan) ----
            gauge = new SpeedGauge { Dock = DockStyle.Fill };
            graph = new SpeedGraph { Dock = DockStyle.Fill, SamplesPerPhase = (int)(PhaseSec * 1000 / SampleMs) };
            histChart = new SpeedHistoryChart { Dock = DockStyle.Fill, Mode = 0, Visible = false };
            var modeBar = new Panel { Dock = DockStyle.Top, Height = 34, BackColor = SpeedTheme.Bg };
            string[] modeNames = { "Thời gian thực", "Xu hướng", "Tín hiệu ↔ Tốc độ" };
            modeBtns = new Button[3];
            int mx = 6;
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var b = new Button
                {
                    Text = modeNames[i], Left = mx, Top = 4, Height = 26, Width = I18n.MeasureText(modeNames[i], Font).Width + 26,
                    FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Font = new Font("Segoe UI", 9f, FontStyle.Bold)
                };
                b.FlatAppearance.BorderColor = SpeedTheme.Border;
                b.Click += (s, e) => SetMode(idx);
                mx += b.Width + 4;
                modeBtns[i] = b;
                modeBar.Controls.Add(b);
            }
            var host = new Panel { Dock = DockStyle.Fill, BackColor = SpeedTheme.Bg };
            host.Controls.Add(graph);
            host.Controls.Add(histChart);
            host.Controls.Add(modeBar);
            var center = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = SpeedTheme.Bg };
            center.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
            center.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
            center.Controls.Add(gauge, 0, 0);
            center.Controls.Add(host, 1, 0);
            SetMode(0);

            // ---- the so lieu ----
            cPing = new StatCard { Title = "PING", Unit = "ms", Tint = SpeedTheme.Ping, Dock = DockStyle.Fill };
            cJitter = new StatCard { Title = "JITTER", Unit = "ms", Tint = SpeedTheme.Ping, Dock = DockStyle.Fill };
            cDown = new StatCard { Title = "TẢI XUỐNG", Unit = "Mbps", Tint = SpeedTheme.Accent, Dock = DockStyle.Fill };
            cUp = new StatCard { Title = "TẢI LÊN", Unit = "Mbps", Tint = SpeedTheme.Upload, Dock = DockStyle.Fill };
            cBloat = new StatCard { Title = "BUFFERBLOAT (ĐỘ TRỄ KHI TẢI)", Unit = "", Tint = AppTheme.Muted, Dock = DockStyle.Fill };
            var cards = new TableLayoutPanel { Dock = DockStyle.Top, Height = 88, ColumnCount = 5, RowCount = 1, BackColor = SpeedTheme.Bg };
            for (int i = 0; i < 5; i++) cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
            cards.Controls.Add(cPing, 0, 0);
            cards.Controls.Add(cJitter, 1, 0);
            cards.Controls.Add(cDown, 2, 0);
            cards.Controls.Add(cUp, 3, 0);
            cards.Controls.Add(cBloat, 4, 0);

            // ---- thong tin mang ----
            lblInfo = new Label
            {
                Dock = DockStyle.Top, Height = 28, TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = SpeedTheme.Accent, Padding = new Padding(10, 0, 0, 0),
                Text = "Nhà mạng / IP: (hiện sau khi đo)"
            };

            // ---- thanh dieu khien (2 hang) ----
            var bar = new Panel { Dock = DockStyle.Top, Height = 92, BackColor = SpeedTheme.Panel };
            var lbl = new Label { Text = "Máy chủ:", AutoSize = true, ForeColor = SpeedTheme.Muted, Left = 14, Top = 20 };
            cbServer = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList, Left = 84, Top = 16, Width = 330,
                BackColor = SpeedTheme.Bg, ForeColor = SpeedTheme.Text, FlatStyle = FlatStyle.Flat
            };
            cbServer.Items.Add(new SpeedServer
            {
                Name = "Cloudflare (dự phòng)",
                IsCloudflare = true,
                DownUrl = "https://speed.cloudflare.com/__down?bytes={0}",
                UpUrl = "https://speed.cloudflare.com/__up",
                PingUrl = "https://speed.cloudflare.com/__down?bytes=0"
            });
            cbServer.SelectedIndex = 0;

            btnServers = MakeButton("Tìm máy chủ speedtest.net", 424, 13, 200, SpeedTheme.Border, null);
            btnServers.Click += OnLoadServers;
            btnStart = MakeButton("BẮT ĐẦU ĐO", 636, 10, 170, SpeedTheme.Blue, "play");
            btnStart.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            btnStart.Height = 38;
            btnStart.Click += (s, e) => StartTest(false);
            btnStop = MakeButton("Dừng", 816, 13, 88, SpeedTheme.Border, "stop");
            btnStop.Enabled = false;
            btnStop.Click += (s, e) => CancelTest();

            var lbl2 = new Label { Text = "Đo tự động:", AutoSize = true, ForeColor = SpeedTheme.Muted, Left = 14, Top = 62 };
            cbAuto = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList, Left = 100, Top = 58, Width = 120,
                BackColor = SpeedTheme.Bg, ForeColor = SpeedTheme.Text, FlatStyle = FlatStyle.Flat
            };
            cbAuto.Items.AddRange(new object[] { "Tắt", "Mỗi 15 phút", "Mỗi 30 phút", "Mỗi 1 giờ", "Mỗi 3 giờ" });
            int ai = AppSettings.GetInt("speed.auto", 0);
            cbAuto.SelectedIndex = ai >= 0 && ai < AutoMinutes.Length ? ai : 0;
            cbAuto.SelectedIndexChanged += (s, e) =>
            {
                AppSettings.SetInt("speed.auto", cbAuto.SelectedIndex);
                ScheduleNext();
            };
            lblNext = new Label { AutoSize = true, ForeColor = SpeedTheme.Muted, Left = 230, Top = 62, Text = "" };
            btnExport = MakeButton("Xuất CSV", 636, 54, 100, SpeedTheme.Border, null);
            btnExport.Click += OnExport;
            btnClearHist = MakeButton("Xóa lịch sử", 744, 54, 110, SpeedTheme.Border, null);
            btnClearHist.Click += OnClearHistory;
            bar.Controls.AddRange(new Control[] { lbl, cbServer, btnServers, btnStart, btnStop, lbl2, cbAuto, lblNext, btnExport, btnClearHist });

            // thu tu add: control add sau se dock truoc
            Controls.Add(center);
            Controls.Add(lv);
            Controls.Add(lblStatus);
            Controls.Add(lblInfo);
            Controls.Add(cards);
            Controls.Add(bar);

            autoTimer = new System.Windows.Forms.Timer { Interval = 20000 };
            autoTimer.Tick += (s, e) => AutoTick();
            autoTimer.Start();
            ScheduleNext();
            VisibleChanged += OnFirstShow;

            LoadHistory();
        }

        Button MakeButton(string text, int x, int y, int w, Color back, string icon)
        {
            var b = new Button
            {
                Text = text, Left = x, Top = y, Width = w, Height = 32, FlatStyle = FlatStyle.Flat,
                BackColor = back, ForeColor = Color.White, Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = SpeedTheme.Border;
            if (icon != null)
            {
                b.Image = Icons.ToBitmap(icon, 16, Color.White);
                b.ImageAlign = ContentAlignment.MiddleLeft;
                b.TextAlign = ContentAlignment.MiddleCenter;
                b.Padding = new Padding(8, 0, 0, 0);
            }
            return b;
        }

        void SetMode(int m)
        {
            graph.Visible = m == 0;
            histChart.Visible = m != 0;
            if (m != 0) { histChart.Mode = m - 1; histChart.Invalidate(); }
            for (int i = 0; i < modeBtns.Length; i++)
            {
                bool on = i == m;
                modeBtns[i].BackColor = on ? SpeedTheme.Accent : SpeedTheme.Panel;
                modeBtns[i].ForeColor = on ? Color.FromArgb(8, 15, 30) : SpeedTheme.Muted;
            }
        }

        // tab hien lan dau -> lay thong tin nha mang (khong goi mang luc khoi dong ung dung)
        void OnFirstShow(object sender, EventArgs e)
        {
            if (!Visible || shownOnce) return;
            shownOnce = true;
            Task.Run(() =>
            {
                try { PrepareNetwork(); if (!metaLoaded) FetchMeta(); } catch { }
                Post(() => { if (metaText.Length > 0) lblInfo.Text = InfoLine(cbServer.SelectedItem as SpeedServer); });
            });
            AutoSelectOokla();
        }

        // dong thong tin: nha mang / IP + may chu dang dung + WiFi
        string InfoLine(SpeedServer srv)
        {
            var parts = new List<string>();
            if (metaText.Length > 0) parts.Add(metaText);
            if (srv != null)
            {
                if (srv.IsCloudflare) { if (cfText.Length > 0) parts.Add(cfText); }
                else parts.Add("Máy chủ: " + srv.Name);
            }
            parts.Add(WifiText());
            return string.Join("   |   ", parts.ToArray());
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                cancel = true; stopPhase = true;
                if (autoTimer != null) autoTimer.Stop();
                AbortAll();
            }
            base.Dispose(disposing);
        }

        static string WifiText()
        {
            if (!WifiContext.Connected) return "Kết nối: có dây / không dùng WiFi";
            return "WiFi: " + WifiContext.Ssid + " (" + WifiContext.Rssi + " dBm"
                + (WifiContext.Channel > 0 ? ", kênh " + WifiContext.Channel : "") + ")";
        }

        // =====================================================================
        //  DIEU KHIEN
        // =====================================================================
        void CancelTest()
        {
            cancel = true;
            AbortAll();
            lblStatus.Text = "Đang dừng...";
        }

        void SetRunning(bool on)
        {
            running = on;
            btnStart.Enabled = !on && !loadingServers;
            btnStop.Enabled = on;
            btnServers.Enabled = !on && !loadingServers;
            cbServer.Enabled = !on;
        }

        void ScheduleNext()
        {
            int mins = AutoMinutes[Math.Max(0, Math.Min(AutoMinutes.Length - 1, cbAuto.SelectedIndex))];
            if (mins <= 0) { nextAuto = DateTime.MaxValue; lblNext.Text = "Không tự động đo."; }
            else
            {
                nextAuto = DateTime.Now.AddMinutes(mins);
                lblNext.Text = "Lần đo kế tiếp: " + nextAuto.ToString("HH:mm");
            }
        }

        void AutoTick()
        {
            if (running || IsDisposed || DateTime.Now < nextAuto) return;
            if (NetProbe.InternetMs < 0 && NetProbe.GatewayMs < 0 && NetProbe.GatewayIp.Length == 0)
            {
                nextAuto = DateTime.Now.AddMinutes(2); // dang offline -> thu lai sau
                return;
            }
            StartTest(true);
        }

        async void StartTest(bool auto)
        {
            if (running) return;
            if (loadingServers)
            {
                lblStatus.ForeColor = SpeedTheme.Muted;
                lblStatus.Text = "Đang chọn máy chủ Ookla gần nhất, vui lòng đợi vài giây rồi bấm lại...";
                return;
            }
            // Lần chọn máy chủ Ookla tự động trước đó thất bại (mạng chưa sẵn sàng lúc mở tab): thử lại đúng một lần
            if (autoSelectFailed && cbServer.SelectedIndex == 0 && autoSelectRetries < 1)
            {
                autoSelectRetries++;
                AutoSelectOokla();
                lblStatus.ForeColor = SpeedTheme.Muted;
                lblStatus.Text = "Đang thử chọn lại máy chủ Ookla gần nhất, bấm BẮT ĐẦU ĐO lần nữa sau vài giây...";
                return;
            }
            var srv = cbServer.SelectedItem as SpeedServer;
            if (srv == null) return;

            cancel = false; stopPhase = false; autoRun = auto;
            SetRunning(true);
            cPing.Set("--"); cJitter.Set("--"); cDown.Set("--"); cUp.Set("--");
            cBloat.Set("--", "", AppTheme.Muted); cBloat.Sub = "";
            graph.Clear();
            SetMode(0);
            gauge.SetImmediate(0);
            gauge.Phase = auto ? "Đo tự động..." : "Đang chuẩn bị...";
            gauge.ArcColor = SpeedTheme.Ping;
            lblStatus.ForeColor = SpeedTheme.Muted;

            try
            {
                SpeedResult res = await Task.Run(() => RunTest(srv, auto));
                if (IsDisposed) return;
                gauge.SetImmediate(0);
                gauge.Phase = "Hoàn tất";
                gauge.ArcColor = SpeedTheme.Good;
                lblStatus.ForeColor = SpeedTheme.Good;
                lblStatus.Text = string.Format("Hoàn tất lúc {0:HH:mm:ss}:  Ping {1:0} ms  |  Jitter {2:0.0} ms  |  Tải xuống {3:0.0} Mbps (≈ {4:0.0} MB/s)  |  Tải lên {5:0.0} Mbps (≈ {6:0.0} MB/s)  |  Bufferbloat {7}",
                    res.Time, res.Ping, res.Jitter, res.Down, res.Down / 8, res.Up, res.Up / 8, res.Bloat >= 0 ? res.Grade + " (+" + res.Bloat.ToString("0") + " ms)" : "không đo được");
                AddHistory(res, true);
                SpeedStore.Add(res);
                RaiseAlertsFor(res);
            }
            catch (OperationCanceledException)
            {
                if (IsDisposed) return;
                gauge.SetImmediate(0);
                gauge.Phase = "Đã dừng";
                gauge.ArcColor = SpeedTheme.Muted;
                lblStatus.ForeColor = SpeedTheme.Muted;
                lblStatus.Text = "Đã dừng đo.";
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                gauge.SetImmediate(0);
                gauge.Phase = "Lỗi";
                gauge.ArcColor = SpeedTheme.Bad;
                lblStatus.ForeColor = SpeedTheme.Bad;
                lblStatus.Text = "Lỗi: " + ex.Message;
                if (auto)
                    AlertService.Raise(AlertLevel.Warning, "Đo tốc độ tự động thất bại", ex.Message, "speed", "speed.fail", 1800);
            }
            finally
            {
                if (!IsDisposed) { SetRunning(false); ScheduleNext(); }
            }
        }

        // canh bao khi toc do giam dot ngot / mang bi nghen khi tai
        void RaiseAlertsFor(SpeedResult res)
        {
            var prev = SpeedStore.All().Where(r => r != res && r.Down > 0).ToList();
            prev = prev.Skip(Math.Max(0, prev.Count - 10)).ToList();
            if (prev.Count >= 3)
            {
                var sorted = prev.Select(r => r.Down).OrderBy(v => v).ToList();
                double median = sorted[sorted.Count / 2];
                if (median > 1 && res.Down < median * 0.6)
                    AlertService.Raise(AlertLevel.Warning, "Tốc độ Internet giảm mạnh",
                        string.Format("Tải xuống chỉ {0:0.0} Mbps, thấp hơn nhiều so với mức thường thấy (~{1:0.0} Mbps).", res.Down, median),
                        "speed", "speed.drop", 1800);
            }
            if (res.Grade == "D" || res.Grade == "F")
                AlertService.Raise(AlertLevel.Warning, "Mạng bị nghẽn khi có tải (bufferbloat " + res.Grade + ")",
                    string.Format("Độ trễ tăng thêm {0:0} ms khi đường truyền đầy. Video call / game sẽ giật khi có người tải file. Nên bật QoS/SQM trên router.", res.Bloat),
                    "speed", "speed.bloat", 3600);
        }

        // chay tren thread nen; cap nhat UI qua Post()
        SpeedResult RunTest(SpeedServer srv, bool auto)
        {
            PrepareNetwork();
            var res = new SpeedResult { Server = srv.Name, Auto = auto };

            // ngu canh WiFi tai thoi diem do
            if (WifiContext.Connected)
            {
                res.Ssid = WifiContext.Ssid; res.Bssid = WifiContext.Bssid; res.Rssi = WifiContext.Rssi;
                res.Channel = WifiContext.Channel; res.Band = WifiContext.Band;
            }

            // 0) thong tin nha mang / IP
            if (!metaLoaded) FetchMeta();
            Post(() => { lblInfo.Text = InfoLine(srv); });
            if (srv.IsCloudflare && (cfCity.Length > 0 || cfColo.Length > 0))
                res.Server = srv.Name.Replace(" (gần nhất)", "") + " [" + (cfCity.Length > 0 ? cfCity : cfColo) + "]";

            // 1) ping + jitter
            Post(() => { gauge.Phase = "Đang đo ping..."; gauge.ArcColor = SpeedTheme.Ping; lblStatus.Text = "Đang đo ping và jitter..."; });
            double ping, jitter;
            MeasureLatency(srv, out ping, out jitter);
            res.Ping = ping; res.Jitter = jitter;
            Post(() => { cPing.Set(ping.ToString("0")); cJitter.Set(jitter.ToString("0.0")); });
            ThrowIfCancelled();

            // 2) download (+ do do tre khi tai)
            Post(() => { gauge.Phase = "Đang tải xuống..."; gauge.ArcColor = SpeedTheme.Accent; lblStatus.Text = "Đang đo tốc độ tải xuống (" + DownThreads + " luồng) và độ trễ khi tải..."; });
            double loadedDown;
            res.Down = RunTransfer(srv, false, delegate(double inst)
            {
                Post(() => { gauge.Value = inst; cDown.Set(inst.ToString("0.0")); graph.Down.Add(inst); graph.Invalidate(); });
            }, out loadedDown);
            Post(() => { cDown.Set(res.Down.ToString("0.0")); gauge.Value = 0; });
            ThrowIfCancelled();

            // 3) upload
            Post(() => { gauge.Phase = "Đang tải lên..."; gauge.ArcColor = SpeedTheme.Upload; lblStatus.Text = "Đang đo tốc độ tải lên (" + UpThreads + " luồng) và độ trễ khi tải..."; });
            double loadedUp;
            res.Up = RunTransfer(srv, true, delegate(double inst)
            {
                Post(() => { gauge.Value = inst; cUp.Set(inst.ToString("0.0")); graph.Up.Add(inst); graph.Invalidate(); });
            }, out loadedUp);
            Post(() => { cUp.Set(res.Up.ToString("0.0")); });
            ThrowIfCancelled();

            // 4) bufferbloat = do tre khi tai - do tre luc nghi
            double loaded = Math.Max(loadedDown, loadedUp);
            if (loaded > 0 && idleMedian > 0)
            {
                res.Bloat = Math.Max(0, loaded - idleMedian);
                res.Grade = SpeedTheme.GradeOf(res.Bloat);
                string sub = string.Format("nghỉ {0:0} → tải {1:0} ms", idleMedian, loaded);
                Post(() => { cBloat.Sub = sub; cBloat.Set(res.Grade, "+" + res.Bloat.ToString("0") + " ms", SpeedTheme.GradeColor(res.Grade)); });
            }
            else Post(() => { cBloat.Set("--", "", AppTheme.Muted); });

            res.Time = DateTime.Now;
            return res;
        }

        void ThrowIfCancelled()
        {
            if (cancel) throw new OperationCanceledException();
        }

        void Post(Action a)
        {
            try
            {
                if (IsDisposed || !IsHandleCreated) return;
                BeginInvoke(a);
            }
            catch { }
        }

        // =====================================================================
        //  MANG
        // =====================================================================
        static bool netReady;
        static void PrepareNetwork()
        {
            if (netReady) return;
            try
            {
                // TLS 1.2 (3072) / 1.1 (768) cho .NET 4.5; chi bo sung, khong bo giao thuc cu
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072 | (SecurityProtocolType)768;
            }
            catch { }
            ServicePointManager.Expect100Continue = false;
            if (ServicePointManager.DefaultConnectionLimit < 32) ServicePointManager.DefaultConnectionLimit = 32;
            netReady = true;
        }

        HttpWebRequest MakeRequest(string url, int timeoutMs, string group)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) HachihiSpeedTest/" + HachihiNetworkScanner.Core.AppInfo.ShortVersion;
            req.KeepAlive = true;
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.AllowAutoRedirect = true;
            req.CachePolicy = new RequestCachePolicy(RequestCacheLevel.BypassCache);
            req.Headers.Add("Cache-Control", "no-cache");
            req.ServicePoint.ConnectionLimit = 32;
            req.ServicePoint.Expect100Continue = false;
            if (group != null) req.ConnectionGroupName = group;
            lock (active) active.Add(req);
            return req;
        }

        HttpWebRequest MakeRequest(string url, int timeoutMs) { return MakeRequest(url, timeoutMs, null); }

        void Release(HttpWebRequest req)
        {
            lock (active) active.Remove(req);
        }

        void AbortAll()
        {
            HttpWebRequest[] list;
            lock (active) list = active.ToArray();
            foreach (var r in list) { try { r.Abort(); } catch { } }
        }

        static string Sep(string url) { return url.IndexOf('?') >= 0 ? "&" : "?"; }

        string DownUrlFor(SpeedServer srv)
        {
            string u = srv.IsCloudflare ? string.Format(srv.DownUrl, 50000000) : srv.DownUrl;
            return u + Sep(u) + "r=" + NextRnd();
        }

        // ---------- ping / jitter ----------
        void MeasureLatency(SpeedServer srv, out double ping, out double jitter)
        {
            var samples = new List<double>();
            var buf = new byte[4096];
            for (int i = 0; i < PingCount; i++)
            {
                ThrowIfCancelled();
                string url = srv.PingUrl + Sep(srv.PingUrl) + "r=" + NextRnd();
                var sw = Stopwatch.StartNew();
                HttpWebRequest req = null;
                try
                {
                    req = MakeRequest(url, 6000, "probe");
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var st = resp.GetResponseStream())
                        while (st.Read(buf, 0, buf.Length) > 0) { }
                    sw.Stop();
                    if (i > 0) // mau dau gom ca thoi gian bat tay TLS -> bo
                    {
                        double ms = sw.Elapsed.TotalMilliseconds;
                        samples.Add(ms);
                        Post(() => { gauge.Phase = "Ping " + ms.ToString("0") + " ms"; });
                    }
                }
                catch
                {
                    if (cancel) throw new OperationCanceledException();
                }
                finally { if (req != null) Release(req); }
                Nap(60, false);
            }
            if (samples.Count == 0)
                throw new Exception("Không kết nối được tới máy chủ đo (" + srv.Name + "). Kiểm tra mạng/tường lửa hoặc chọn máy chủ khác.");

            ping = samples.Min();
            var sorted = samples.OrderBy(v => v).ToList();
            idleMedian = sorted[sorted.Count / 2];
            double sum = 0;
            for (int i = 1; i < samples.Count; i++) sum += Math.Abs(samples[i] - samples[i - 1]);
            jitter = samples.Count > 1 ? sum / (samples.Count - 1) : 0;
        }

        // ---------- do tre trong luc dang tai (bufferbloat) ----------
        void ProbeLoop(SpeedServer srv)
        {
            var buf = new byte[2048];
            var clock = Stopwatch.StartNew();
            while (!stopPhase && !cancel)
            {
                string url = srv.PingUrl + Sep(srv.PingUrl) + "r=" + NextRnd();
                var sw = Stopwatch.StartNew();
                HttpWebRequest req = null;
                try
                {
                    req = MakeRequest(url, 5000, "probe");
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var st = resp.GetResponseStream())
                        while (st.Read(buf, 0, buf.Length) > 0) { }
                    sw.Stop();
                    if (clock.Elapsed.TotalSeconds > 2.0) // bo giai doan khoi dong
                        lock (probeSamples) probeSamples.Add(sw.Elapsed.TotalMilliseconds);
                }
                catch { if (stopPhase || cancel) break; }
                finally { if (req != null) Release(req); }
                Nap(100, true);
            }
        }

        // ---------- download / upload ----------
        // Tra ve toc do trung binh (Mbps) sau giai doan khoi dong. onSample goi moi SampleMs voi toc do tuc thoi.
        // loadedMedian: do tre trung vi (ms) do duoc trong luc dang tai (0 neu khong du mau).
        double RunTransfer(SpeedServer srv, bool upload, Action<double> onSample, out double loadedMedian)
        {
            if (upload && upChunk == null)
            {
                upChunk = new byte[256 * 1024];
                tlRnd.Value.NextBytes(upChunk);
            }
            System.Threading.Interlocked.Exchange(ref bytes, 0);
            stopPhase = false;
            lock (probeSamples) probeSamples.Clear();
            int threads = upload ? UpThreads : DownThreads;
            string upUrl = srv.UpUrl;

            var tasks = new Task[threads];
            for (int i = 0; i < threads; i++)
            {
                if (upload) tasks[i] = Task.Factory.StartNew(() => UploadWorker(upUrl), TaskCreationOptions.LongRunning);
                else tasks[i] = Task.Factory.StartNew(() => DownloadWorker(srv), TaskCreationOptions.LongRunning);
                Nap(40, false); // vao tuan tu de tranh nghen luc dau
            }
            Task probe = Task.Factory.StartNew(() => ProbeLoop(srv), TaskCreationOptions.LongRunning);

            var times = new List<double>();
            var counts = new List<long>();
            var sw = Stopwatch.StartNew();
            double finalMbps = 0;
            bool anyData = false;

            while (true)
            {
                Nap(SampleMs, false);
                double t = sw.Elapsed.TotalSeconds;
                long b = System.Threading.Interlocked.Read(ref bytes);
                times.Add(t); counts.Add(b);
                if (b > 0) anyData = true;

                // toc do tuc thoi: cua so truot ~1 giay
                int j = times.Count - 1;
                while (j > 0 && t - times[j - 1] < 1.0) j--;
                double dt = t - times[j];
                double inst = dt > 0.05 ? (b - counts[j]) * 8.0 / dt / 1e6 : 0;
                onSample(inst);

                if (cancel) break;
                if (t >= PhaseSec) break;
                if (t > 4 && !anyData) break; // khong nhan duoc byte nao
                if (t > 2 && tasks.All(x => x.IsCompleted)) break; // tat ca luong da that bai
            }

            stopPhase = true;
            AbortAll();
            try { Task.WaitAll(tasks, 3000); } catch { }
            try { probe.Wait(1500); } catch { }

            double[] ps;
            lock (probeSamples) ps = probeSamples.OrderBy(v => v).ToArray();
            loadedMedian = ps.Length >= 5 ? ps[ps.Length / 2] : 0;

            if (cancel) throw new OperationCanceledException();
            if (!anyData)
                throw new Exception(upload
                    ? "Không tải lên được dữ liệu (máy chủ từ chối hoặc bị chặn). Thử máy chủ khác."
                    : "Không tải xuống được dữ liệu. Kiểm tra kết nối mạng hoặc chọn máy chủ khác.");

            // trung binh sau warm-up
            int k = 0;
            while (k < times.Count - 1 && times[k] < WarmupSec) k++;
            double span = times[times.Count - 1] - times[k];
            if (span < 1.0) { k = 0; span = times[times.Count - 1]; }
            finalMbps = span > 0 ? (counts[counts.Count - 1] - counts[k]) * 8.0 / span / 1e6 : 0;

            // cach tinh giong speedtest.net: chia thanh cac lat, bo lat cham nhat + nhanh nhat, lay trung binh
            double trimmed = SpeedMath.TrimmedSliceMean(times, counts, WarmupSec, SliceSec, TrimSlices);
            if (trimmed > 0) finalMbps = trimmed;
            return finalMbps;
        }

        void DownloadWorker(SpeedServer srv)
        {
            var buf = new byte[65536];
            int fails = 0;
            while (!stopPhase && !cancel)
            {
                HttpWebRequest req = null;
                try
                {
                    req = MakeRequest(DownUrlFor(srv), 15000);
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var st = resp.GetResponseStream())
                    {
                        int n;
                        while (!stopPhase && !cancel && (n = st.Read(buf, 0, buf.Length)) > 0)
                            System.Threading.Interlocked.Add(ref bytes, n);
                    }
                }
                catch
                {
                    if (stopPhase || cancel) break;
                    if (++fails > 4) break;
                    Nap(250, true);
                }
                finally { if (req != null) Release(req); }
            }
        }

        void UploadWorker(string url)
        {
            int fails = 0;
            while (!stopPhase && !cancel)
            {
                HttpWebRequest req = null;
                try
                {
                    req = MakeRequest(url + Sep(url) + "r=" + NextRnd(), 20000);
                    req.Method = "POST";
                    req.ContentType = "application/octet-stream";
                    req.ContentLength = UpReqBytes;
                    req.AllowWriteStreamBuffering = false;
                    using (var os = req.GetRequestStream())
                    {
                        long sent = 0;
                        while (sent < UpReqBytes && !stopPhase && !cancel)
                        {
                            int n = (int)Math.Min(upChunk.Length, UpReqBytes - sent);
                            os.Write(upChunk, 0, n);
                            sent += n;
                            System.Threading.Interlocked.Add(ref bytes, n);
                        }
                    }
                    if (!stopPhase && !cancel)
                        using (var resp = (HttpWebResponse)req.GetResponse()) { }
                }
                catch
                {
                    if (stopPhase || cancel) break;
                    if (++fails > 4) break;
                    Nap(250, true);
                }
                finally { if (req != null) Release(req); }
            }
        }

        // ---------- thong tin nha mang (Cloudflare /meta) ----------
        void FetchMeta()
        {
            metaLoaded = true;
            try
            {
                var req = MakeRequest("https://speed.cloudflare.com/meta", 5000);
                string json;
                try
                {
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                        json = sr.ReadToEnd();
                }
                finally { Release(req); }

                string ip = JsonStr(json, "clientIp");
                string isp = JsonStr(json, "asOrganization");
                string country = JsonStr(json, "country");
                cfCity = JsonStr(json, "city");
                cfColo = JsonStr(json, "colo");
                var parts = new List<string>();
                if (isp.Length > 0) parts.Add("Nhà mạng: " + isp);
                if (ip.Length > 0) parts.Add("IP: " + ip);
                if (country.Length > 0) parts.Add("Quốc gia: " + country);
                cfText = "Cloudflare: " + (cfCity.Length > 0 ? cfCity : "?") + (cfColo.Length > 0 ? " (" + cfColo + ")" : "");
                metaText = string.Join("   |   ", parts.ToArray());
            }
            catch { /* khong co thong tin cung khong sao */ }
        }

        static string JsonStr(string json, string key)
        {
            var m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
            if (!m.Success) return "";
            string v = m.Groups[1].Value;
            try { v = Regex.Unescape(v); } catch { }
            return v;
        }

        // =====================================================================
        //  MAY CHU speedtest.net (Ookla)
        // =====================================================================
        async void OnLoadServers(object sender, EventArgs e)
        {
            if (running || loadingServers) return;
            loadingServers = true;
            btnServers.Enabled = false; btnStart.Enabled = false;
            lblStatus.ForeColor = SpeedTheme.Muted;
            lblStatus.Text = "Đang tải danh sách máy chủ speedtest.net...";
            try
            {
                List<SpeedServer> list = await Task.Run(() => FetchOoklaServers());
                if (IsDisposed) return;
                SpeedServer best = await Task.Run(() => PickNearestServer(list));
                if (IsDisposed) return;
                ApplyServerList(list, best);
                lblStatus.Text = list.Count == 0
                    ? "Không có máy chủ nào trả về."
                    : "Đã tải " + list.Count + " máy chủ speedtest.net gần nhất. Đang chọn: " + (cbServer.SelectedItem as SpeedServer).Name + ". Bấm BẮT ĐẦU ĐO.";
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                lblStatus.ForeColor = SpeedTheme.Bad;
                lblStatus.Text = "Không tải được danh sách speedtest.net: " + ex.Message + "  (dùng Cloudflare thay thế)";
            }
            finally
            {
                loadingServers = false;
                if (!IsDisposed) { btnServers.Enabled = !running; btnStart.Enabled = !running; }
            }
        }

        // lan dau mo tab: tu dong tim va chon may chu Ookla gan nhat o Viet Nam (that bai -> giu Cloudflare)
        async void AutoSelectOokla()
        {
            if (running || loadingServers || IsDisposed) return;
            loadingServers = true;
            btnServers.Enabled = false; btnStart.Enabled = false;
            lblStatus.ForeColor = SpeedTheme.Muted;
            lblStatus.Text = "Đang tìm máy chủ speedtest.net (Ookla) gần nhất ở Việt Nam...";
            try
            {
                List<SpeedServer> list = await Task.Run(() => FetchOoklaServers());
                if (IsDisposed) return;
                SpeedServer best = await Task.Run(() => PickNearestServer(list));
                if (IsDisposed) return;
                if (best != null)
                {
                    autoSelectFailed = false;
                    ApplyServerList(list, best);
                    lblStatus.Text = "Máy chủ mặc định: " + best.Name + ". Bấm BẮT ĐẦU ĐO.";
                }
                else
                {
                    autoSelectFailed = true;
                    lblStatus.Text = "Không chọn được máy chủ Ookla, dùng Cloudflare. Có thể bấm \"Tìm máy chủ speedtest.net\" để thử lại.";
                }
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                autoSelectFailed = true;
                lblStatus.Text = "Không lấy được danh sách Ookla (" + ex.Message + "), dùng Cloudflare.";
            }
            finally
            {
                loadingServers = false;
                if (!IsDisposed) { btnServers.Enabled = !running; btnStart.Enabled = !running; }
            }
        }

        // dat danh sach vao combobox (giu muc 0 = Cloudflare du phong) va chon may chu tot nhat
        void ApplyServerList(List<SpeedServer> list, SpeedServer best)
        {
            for (int i = cbServer.Items.Count - 1; i >= 1; i--) cbServer.Items.RemoveAt(i);
            foreach (var sv in list) cbServer.Items.Add(sv);
            int idx = best != null ? cbServer.Items.IndexOf(best) : -1;
            if (idx < 0) idx = list.Count > 0 ? 1 : 0;
            cbServer.SelectedIndex = idx;
            lblInfo.Text = InfoLine(cbServer.SelectedItem as SpeedServer);
        }

        static bool IsVietnam(SpeedServer s)
        {
            if (string.Equals(s.CountryCode, "VN", StringComparison.OrdinalIgnoreCase)) return true;
            string c = (s.Country ?? "").ToLowerInvariant();
            return c.Contains("vietnam") || c.Contains("viet nam") || c.Contains("việt nam");
        }

        // Chon may chu Ookla "gan nhat" theo mang: lay toi da 4 may o Viet Nam (danh sach da sap theo khoang cach),
        // do ping song song va chon may co ping thap nhat. Khong co may VN -> xet 3 may gan nhat bat ky.
        // Tra ve null neu khong may nao phan hoi.
        SpeedServer PickNearestServer(List<SpeedServer> list)
        {
            if (list == null || list.Count == 0) return null;
            var cands = list.Where(IsVietnam).Take(4).ToList();
            if (cands.Count == 0) cands = list.Take(3).ToList();

            var tasks = new List<Task>();
            foreach (var c in cands)
            {
                SpeedServer cc = c;
                tasks.Add(Task.Run(() => { cc.PingMs = QuickPing(cc); }));
            }
            try { Task.WaitAll(tasks.ToArray(), 20000); } catch { }

            SpeedServer best = null;
            foreach (var c in cands)
                if (c.PingMs > 0 && (best == null || c.PingMs < best.PingMs)) best = c;
            if (best != null) best.Name += " - ping " + best.PingMs.ToString("0") + " ms";
            return best;
        }

        // ping HTTP nhanh toi may chu: 4 lan, bo lan dau (bat tay ket noi), lay gia tri nho nhat; -1 neu loi
        double QuickPing(SpeedServer s)
        {
            var buf = new byte[1024];
            double best = -1;
            for (int i = 0; i < 4; i++)
            {
                HttpWebRequest req = null;
                try
                {
                    string url = s.PingUrl + Sep(s.PingUrl) + "r=" + Guid.NewGuid().ToString("N");
                    var sw = Stopwatch.StartNew();
                    req = MakeRequest(url, 4000, "pick");
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var st = resp.GetResponseStream())
                        while (st.Read(buf, 0, buf.Length) > 0) { }
                    sw.Stop();
                    if (i > 0)
                    {
                        double ms = sw.Elapsed.TotalMilliseconds;
                        if (best < 0 || ms < best) best = ms;
                    }
                }
                catch { }
                finally { if (req != null) Release(req); }
            }
            return best;
        }

        List<SpeedServer> FetchOoklaServers()
        {
            PrepareNetwork();
            var req = MakeRequest("https://www.speedtest.net/api/js/servers?engine=js&limit=20", 10000);
            string json;
            try
            {
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    json = sr.ReadToEnd();
            }
            finally { Release(req); }

            var list = new List<SpeedServer>();
            foreach (Match m in Regex.Matches(json, "\\{[^{}]*\"url\"[^{}]*\\}"))
            {
                string obj = m.Value;
                string url = JsonStr(obj, "url");
                if (url.Length == 0) continue;
                string sponsor = JsonStr(obj, "sponsor");
                string name = JsonStr(obj, "name");
                string country = JsonStr(obj, "country");
                string cc = JsonStr(obj, "cc");
                var dm = Regex.Match(obj, "\"distance\"\\s*:\\s*([0-9.]+)");
                string dist = dm.Success ? " - " + dm.Groups[1].Value.Split('.')[0] + " km" : "";

                int slash = url.LastIndexOf('/');
                string baseUrl = slash > 0 ? url.Substring(0, slash + 1) : url;
                list.Add(new SpeedServer
                {
                    Name = (sponsor.Length > 0 ? sponsor : "Máy chủ") + " - " + name + (country.Length > 0 ? ", " + country : "") + dist,
                    DownUrl = baseUrl + "random4000x4000.jpg",
                    UpUrl = url,
                    PingUrl = baseUrl + "latency.txt",
                    IsCloudflare = false,
                    Country = country,
                    CountryCode = cc
                });
            }
            return list;
        }

        // =====================================================================
        //  LICH SU
        // =====================================================================
        const string CsvHeader = "Time,Server,Ping_ms,Jitter_ms,Download_Mbps,Upload_Mbps,Bufferbloat_ms,Grade,SSID,BSSID,RSSI_dBm,Channel,Band,Auto";

        void AddHistory(SpeedResult r, bool save)
        {
            var it = new ListViewItem(r.Time.ToString("dd/MM/yyyy HH:mm:ss") + (r.Auto ? " (tự động)" : ""));
            it.SubItems.Add(r.Server);
            it.SubItems.Add(r.Ping.ToString("0"));
            it.SubItems.Add(r.Jitter.ToString("0.0"));
            it.SubItems.Add(r.Down.ToString("0.0"));
            it.SubItems.Add(r.Up.ToString("0.0"));
            it.SubItems.Add(r.Bloat >= 0 ? r.Grade + " (+" + r.Bloat.ToString("0") + " ms)" : "--");
            it.SubItems.Add(r.Ssid.Length > 0 ? r.Ssid : "Có dây / không rõ");
            it.SubItems.Add(r.Rssi < 0 ? r.Rssi + " dBm" : "--");
            lv.Items.Insert(0, it);
            if (save) AppendCsv(r);
        }

        static string Clean(string s) { return (s ?? "").Replace(',', ' ').Replace('"', ' ').Replace('\r', ' ').Replace('\n', ' '); }

        static string CsvLine(SpeedResult r)
        {
            CultureInfo ic = CultureInfo.InvariantCulture;
            return string.Join(",", new string[] {
                r.Time.ToString("yyyy-MM-dd HH:mm:ss", ic), Clean(r.Server),
                r.Ping.ToString("0.0", ic), r.Jitter.ToString("0.0", ic),
                r.Down.ToString("0.00", ic), r.Up.ToString("0.00", ic),
                r.Bloat.ToString("0.0", ic), r.Grade, Clean(r.Ssid), Clean(r.Bssid),
                r.Rssi.ToString(), r.Channel.ToString(), Clean(r.Band), r.Auto ? "1" : "0" });
        }

        void AppendCsv(SpeedResult r)
        {
            try
            {
                bool isNew = !File.Exists(histPath);
                using (var sw = new StreamWriter(histPath, true, new UTF8Encoding(true)))
                {
                    if (isNew) sw.WriteLine(CsvHeader);
                    sw.WriteLine(CsvLine(r));
                }
            }
            catch { }
        }

        static SpeedResult ParseLine(string line)
        {
            var p = line.Split(',');
            if (p.Length < 6) return null;
            CultureInfo ic = CultureInfo.InvariantCulture;
            try
            {
                var r = new SpeedResult
                {
                    Time = DateTime.ParseExact(p[0], "yyyy-MM-dd HH:mm:ss", ic),
                    Server = p[1],
                    Ping = double.Parse(p[2], ic),
                    Jitter = double.Parse(p[3], ic),
                    Down = double.Parse(p[4], ic),
                    Up = double.Parse(p[5], ic)
                };
                if (p.Length >= 14)
                {
                    r.Bloat = double.Parse(p[6], ic); r.Grade = p[7]; r.Ssid = p[8]; r.Bssid = p[9];
                    int v; if (int.TryParse(p[10], out v)) r.Rssi = v;
                    if (int.TryParse(p[11], out v)) r.Channel = v;
                    r.Band = p[12]; r.Auto = p[13] == "1";
                }
                return r;
            }
            catch { return null; }
        }

        void LoadHistory()
        {
            if (!File.Exists(histPath)) return;
            try
            {
                var lines = File.ReadAllLines(histPath, Encoding.UTF8);
                var all = new List<SpeedResult>();
                for (int i = 1; i < lines.Length; i++)
                {
                    var r = ParseLine(lines[i]);
                    if (r != null) all.Add(r);
                }
                // nang cap file cu (6 cot) len dinh dang moi
                if (lines.Length > 0 && lines[0].Trim() != CsvHeader)
                {
                    var sb = new StringBuilder();
                    sb.AppendLine(CsvHeader);
                    foreach (var r in all) sb.AppendLine(CsvLine(r));
                    File.WriteAllText(histPath, sb.ToString(), new UTF8Encoding(true));
                }
                var recent = all.Skip(Math.Max(0, all.Count - 200)).ToList();
                foreach (var r in recent.Skip(Math.Max(0, recent.Count - 100))) AddHistory(r, false);
                SpeedStore.Replace(recent);
            }
            catch { }
        }

        void OnClearHistory(object sender, EventArgs e)
        {
            if (lv.Items.Count == 0) return;
            if (I18n.Box("Xóa toàn bộ lịch sử đo tốc độ?", "Speed Test", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            lv.Items.Clear();
            SpeedStore.Clear();
            try { if (File.Exists(histPath)) File.Delete(histPath); } catch { }
        }

        void OnExport(object sender, EventArgs e)
        {
            var all = SpeedStore.All();
            if (all.Count == 0) { I18n.Box("Chưa có kết quả nào để xuất.", "Speed Test"); return; }
            using (var dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "speedtest_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var sb = new StringBuilder();
                    sb.AppendLine(CsvHeader);
                    foreach (var r in all) sb.AppendLine(CsvLine(r));
                    File.WriteAllText(dlg.FileName, I18n.TranslateDoc(sb.ToString()), new UTF8Encoding(true));
                    lblStatus.ForeColor = SpeedTheme.Muted;
                    lblStatus.Text = "Đã xuất: " + dlg.FileName;
                }
                catch (Exception ex) { I18n.Box(ex.Message, "Speed Test", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }
    }
}
