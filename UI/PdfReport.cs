// PdfReport - Xuat bao cao khao sat mang ra file PDF that, khong can thu vien ngoai va khong phu thuoc may in ao.
// Cach lam: ve tung trang A4 (200 dpi) bang GDI+ (ho tro day du tieng Viet), nen JPEG roi ghi vao PDF toi thieu.
// Doi lai chu trong PDF la anh nen khong boi den/copy duoc; can ban co the chon duoc chu thi dung bao cao HTML.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using HachihiNetworkScanner.Core;
using HachihiNetworkScanner.Models;

namespace HachihiNetworkScanner.UI
{
    static class PdfReport
    {
        const int MaxDeviceRows = 400;   // gioi han de file khong qua lon; danh sach day du xuat bang CSV/Excel

        static string N(double v, string f) { return v.ToString(f, CultureInfo.InvariantCulture); }

        public static void Save(string path, List<DeviceInfo> devices, WifiSnapshot snap)
        {
            var risks = RiskAnalyzer.Analyze(devices);
            int score = RiskAnalyzer.Score(risks);
            var speeds = SpeedStore.All();
            var last = speeds.LastOrDefault();
            var alerts = AlertService.History;
            var events = WifiContext.Events;
            bool hasWifi = snap != null && snap.HasAdapter;
            var advice = hasWifi ? ChannelAdvisor.Analyze(snap.Aps) : null;

            var recs = ReportBuilder.Recommendations(risks, snap, advice, last);
            string verdictClass;
            string verdict = ReportBuilder.Verdict(score, snap, recs, out verdictClass);

            using (var pg = new PageWriter())
            {
                // ---------- tieu de ----------
                pg.Header("Báo cáo khảo sát mạng",
                    "Máy: " + Environment.MachineName + "  ·  Người dùng: " + Environment.UserName + "  ·  Thời điểm: " + DateTime.Now.ToString("HH:mm dd/MM/yyyy"));

                // ---------- KPI ----------
                var k = new List<PageWriter.Kpi>();
                k.Add(new PageWriter.Kpi("Đánh giá chung", verdict, verdictClass, recs.Count + " khuyến nghị"));
                k.Add(new PageWriter.Kpi("Thiết bị trong LAN", devices.Count.ToString(), "",
                    devices.Count == 0 ? "chưa quét" : devices.Count(d => d.Status == "Online") + " online"));
                k.Add(new PageWriter.Kpi("Điểm bảo mật", devices.Count == 0 ? "--" : score + "/100",
                    devices.Count == 0 ? "" : (score >= 80 ? "good" : score >= 50 ? "warn" : "bad"),
                    RiskAnalyzer.Critical(risks) + " nghiêm trọng · " + RiskAnalyzer.Warning(risks) + " cảnh báo"));
                bool wifiOn = hasWifi && snap.Connected;
                k.Add(new PageWriter.Kpi("Tín hiệu WiFi", wifiOn ? snap.Rssi + " dBm" : "--",
                    wifiOn ? (snap.Rssi >= -60 ? "good" : snap.Rssi >= -72 ? "warn" : "bad") : "", wifiOn ? snap.Ssid : "không dùng WiFi"));
                k.Add(new PageWriter.Kpi("Tốc độ tải xuống", last != null ? N(last.Down, "0.0") + " Mbps" : "--", "",
                    last != null ? "Tải lên " + N(last.Up, "0.0") + " Mbps · ping " + N(last.Ping, "0") + " ms" : "chưa đo"));
                bool bl = last != null && last.Bloat >= 0;
                k.Add(new PageWriter.Kpi("Bufferbloat", bl ? last.Grade : "--",
                    bl ? (last.Grade.StartsWith("A") ? "good" : last.Grade == "B" ? "" : last.Grade == "C" ? "warn" : "bad") : "",
                    bl ? "+" + N(last.Bloat, "0") + " ms khi tải" : ""));
                pg.Kpis(k);

                // ---------- 1. khuyen nghi ----------
                pg.H2("1. Đánh giá và khuyến nghị");
                foreach (var r in recs) pg.Bullet(r);

                // ---------- 2. WiFi ----------
                pg.H2("2. Kết nối WiFi hiện tại");
                if (!hasWifi) pg.Muted("Máy không có card WiFi hoặc không đọc được thông tin WiFi.");
                else if (!snap.Connected) pg.Muted("Chưa kết nối WiFi (card: " + snap.AdapterName + ").");
                else
                {
                    var kv = new List<string[]>();
                    kv.Add(new[] { "Tên mạng (SSID)", snap.Ssid });
                    kv.Add(new[] { "BSSID (AP)", snap.Bssid + "  —  " + WifiPro.Util.ApVendor(snap.Bssid) });
                    kv.Add(new[] { "Tín hiệu", snap.Rssi + " dBm (" + snap.Quality + "%)" });
                    kv.Add(new[] { "Kênh / Băng tần", snap.Channel + " / " + snap.Band + " GHz (" + snap.FreqMHz + " MHz)" });
                    kv.Add(new[] { "Chuẩn / Bảo mật", snap.Phy + " / " + snap.Security });
                    kv.Add(new[] { "Tốc độ liên kết", "Nhận " + N(snap.RxMbps, "0") + " Mbps · Gửi " + N(snap.TxMbps, "0") + " Mbps" });
                    kv.Add(new[] { "Card WiFi", snap.AdapterName });
                    pg.KeyValues(kv);
                }

                // ---------- 3. xung quanh ----------
                if (hasWifi && snap.Aps.Count > 0)
                {
                    pg.H2("3. Mạng WiFi xung quanh (" + snap.Aps.Count + ")");
                    if (advice != null && advice.Summary.Length > 0) pg.Callout(advice.Summary);
                    var rows = new List<string[]>();
                    foreach (var a in snap.Aps.OrderByDescending(x => x.Rssi).Take(40))
                        rows.Add(new[] { (a.Connected ? "» " : "") + a.Ssid, a.Bssid, WifiPro.Util.ApVendor(a.Bssid), a.Rssi + " dBm", a.Channel.ToString(), a.Band + " GHz", a.Security });
                    pg.Table(new[] { "SSID", "BSSID", "Hãng", "Tín hiệu", "Kênh", "Băng", "Bảo mật" },
                        new float[] { 0.20f, 0.18f, 0.18f, 0.10f, 0.06f, 0.10f, 0.18f }, rows, null);
                }

                // ---------- 4. toc do ----------
                pg.H2("4. Tốc độ Internet");
                if (speeds.Count == 0) pg.Muted("Chưa có lần đo nào. Mở tab SPEED TEST và bấm \"BẮT ĐẦU ĐO\" trước khi xuất báo cáo.");
                else
                {
                    var recent = speeds.Skip(Math.Max(0, speeds.Count - 30)).ToList();
                    pg.SpeedChart(recent);
                    var rows = new List<string[]>();
                    foreach (var s in recent.AsEnumerable().Reverse().Take(15))
                        rows.Add(new[]
                        {
                            s.Time.ToString("dd/MM HH:mm") + (s.Auto ? " (tự động)" : ""),
                            s.Ssid.Length > 0 ? s.Ssid + (s.Rssi < 0 ? " (" + s.Rssi + " dBm)" : "") : "Có dây",
                            N(s.Ping, "0") + " ms", N(s.Jitter, "0.0") + " ms", N(s.Down, "0.0") + " Mbps", N(s.Up, "0.0") + " Mbps",
                            s.Bloat >= 0 ? s.Grade + " (+" + N(s.Bloat, "0") + " ms)" : "--"
                        });
                    pg.Table(new[] { "Thời gian", "Mạng", "Ping", "Jitter", "Tải xuống", "Tải lên", "Bufferbloat" },
                        new float[] { 0.20f, 0.20f, 0.10f, 0.10f, 0.14f, 0.14f, 0.12f }, rows, null);
                }

                // ---------- 5. thiet bi ----------
                pg.H2("5. Thiết bị trong mạng LAN (" + devices.Count + ")");
                if (devices.Count == 0) pg.Muted("Chưa quét mạng LAN. Mở tab SCAN IP và quét trước khi xuất báo cáo.");
                else
                {
                    var rows = new List<string[]>();
                    foreach (var d in devices.Take(MaxDeviceRows))
                        rows.Add(new[]
                        {
                            d.Stt.ToString(), d.IpAddress, d.MacAddress,
                            DeviceClassifier.DisplayBrand(d.Brand, d.MacAddress), d.DeviceType, d.OperatingSystem, d.OpenPorts, d.PingMs
                        });
                    pg.Table(new[] { "#", "IP", "MAC", "Hãng", "Loại", "Hệ điều hành", "Cổng mở", "Ping" },
                        new float[] { 0.04f, 0.11f, 0.14f, 0.13f, 0.16f, 0.16f, 0.18f, 0.08f }, rows, null);
                    if (devices.Count > MaxDeviceRows)
                        pg.Muted("(Chỉ hiển thị " + MaxDeviceRows + " / " + devices.Count + " thiết bị. Dùng chức năng xuất CSV/Excel để lấy danh sách đầy đủ.)");
                }

                // ---------- 6. rui ro ----------
                if (risks.Count > 0)
                {
                    pg.H2("6. Rủi ro bảo mật phát hiện (" + risks.Count + ")");
                    var rows = new List<string[]>();
                    foreach (var r in risks.OrderBy(x => x.Severity == "CRITICAL" ? 0 : x.Severity == "WARNING" ? 1 : 2))
                        rows.Add(new[] { r.Severity == "CRITICAL" ? "Nghiêm trọng" : r.Severity == "WARNING" ? "Cảnh báo" : "Thấp", r.Host, r.Port, r.Title, r.Recommendation });
                    pg.Table(new[] { "Mức", "Thiết bị", "Cổng", "Vấn đề", "Khuyến nghị" },
                        new float[] { 0.11f, 0.12f, 0.07f, 0.25f, 0.45f }, rows, 0);
                }

                // ---------- 7. nhat ky ----------
                if (alerts.Count > 0 || events.Count > 0)
                {
                    pg.H2("7. Nhật ký sự kiện");
                    var all = new List<KeyValuePair<DateTime, string[]>>();
                    foreach (var a in alerts) all.Add(new KeyValuePair<DateTime, string[]>(a.Time, new[] { "", "Cảnh báo", a.Title + " - " + a.Message }));
                    foreach (var e in events) all.Add(new KeyValuePair<DateTime, string[]>(e.Time, new[] { "", "WiFi", e.Kind + ": " + e.Detail + (e.Rssi < 0 ? " (" + e.Rssi + " dBm)" : "") }));
                    var rows = new List<string[]>();
                    foreach (var x in all.OrderByDescending(v => v.Key).Take(40))
                        rows.Add(new[] { x.Key.ToString("dd/MM HH:mm:ss"), x.Value[1], x.Value[2] });
                    pg.Table(new[] { "Thời gian", "Loại", "Nội dung" }, new float[] { 0.17f, 0.11f, 0.72f }, rows, null);
                }

                pg.Muted("Báo cáo được tạo tự động bởi HACHIHI Network Scanner Pro " + AppInfo.FullLabel + " · " + DateTime.Now.ToString("dd/MM/yyyy HH:mm") + " · Số liệu phản ánh thời điểm khảo sát.");
                pg.WritePdf(path);
            }
        }

        // ====================================================================================
        sealed class PageWriter : IDisposable
        {
            public class Kpi
            {
                public string Label, Value, Cls, Sub;
                public Kpi(string l, string v, string c, string s) { Label = l; Value = v; Cls = c; Sub = s; }
            }

            const int W = 1654, H = 2339, M = 100;       // A4 @ 200 dpi, le 100 px (~12.7 mm)
            const int Bottom = H - 150;                   // het vung noi dung (chua cho chan trang)
            const float CW = W - 2 * M;                   // be rong noi dung

            readonly List<byte[]> jpegs = new List<byte[]>();
            Bitmap bmp;
            Graphics g;
            float y;
            int pageNo;

            readonly Font fBody = new Font("Segoe UI", 24f, FontStyle.Regular, GraphicsUnit.Pixel);
            readonly Font fBold = new Font("Segoe UI", 24f, FontStyle.Bold, GraphicsUnit.Pixel);
            readonly Font fTbl = new Font("Segoe UI", 20f, FontStyle.Regular, GraphicsUnit.Pixel);
            readonly Font fTblBold = new Font("Segoe UI", 20f, FontStyle.Bold, GraphicsUnit.Pixel);
            readonly Font fSmall = new Font("Segoe UI", 19f, FontStyle.Regular, GraphicsUnit.Pixel);
            readonly Font fH1 = new Font("Segoe UI", 50f, FontStyle.Bold, GraphicsUnit.Pixel);
            readonly Font fH2 = new Font("Segoe UI", 34f, FontStyle.Bold, GraphicsUnit.Pixel);
            readonly Font fKpi = new Font("Segoe UI", 44f, FontStyle.Bold, GraphicsUnit.Pixel);

            readonly Brush ink = new SolidBrush(Color.FromArgb(15, 23, 42));
            readonly Brush muted = new SolidBrush(Color.FromArgb(100, 116, 139));
            readonly Brush white = Brushes.White;
            readonly Brush headBg = new SolidBrush(Color.FromArgb(15, 23, 42));
            readonly Brush altBg = new SolidBrush(Color.FromArgb(248, 250, 252));
            readonly Brush calloutBg = new SolidBrush(Color.FromArgb(240, 249, 255));
            readonly Pen line = new Pen(Color.FromArgb(226, 232, 240), 2f);
            readonly StringFormat sf;

            public PageWriter()
            {
                sf = new StringFormat(StringFormat.GenericTypographic);
                sf.Trimming = StringTrimming.None;
                NewPage();
            }

            static Color Tone(string cls)
            {
                switch (cls)
                {
                    case "good": return Color.FromArgb(21, 128, 61);
                    case "warn": return Color.FromArgb(180, 83, 9);
                    case "bad": return Color.FromArgb(185, 28, 28);
                    default: return Color.FromArgb(15, 23, 42);
                }
            }

            // ---------- trang ----------
            void NewPage()
            {
                if (bmp != null) FinishPage();
                bmp = new Bitmap(W, H, PixelFormat.Format24bppRgb);
                g = Graphics.FromImage(bmp);
                g.Clear(Color.White);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                pageNo++;
                y = M;
            }

            void FinishPage()
            {
                string foot = AppInfo.ProductName + " " + AppInfo.FullLabel + "   ·   Trang " + pageNo;
                g.DrawLine(line, M, H - 110, W - M, H - 110);
                g.DrawStringT(foot, fSmall, muted, new RectangleF(M, H - 95, CW, 30), sf);

                using (var ms = new MemoryStream())
                {
                    ImageCodecInfo codec = null;
                    foreach (var c in ImageCodecInfo.GetImageEncoders()) if (c.MimeType == "image/jpeg") { codec = c; break; }
                    using (var ep = new EncoderParameters(1))
                    {
                        ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 88L);
                        bmp.Save(ms, codec, ep);
                    }
                    jpegs.Add(ms.ToArray());
                }
                g.Dispose(); g = null;
                bmp.Dispose(); bmp = null;
            }

            void Ensure(float h)
            {
                if (y + h > Bottom) NewPage();
            }

            float Measure(string text, Font f, float width)
            {
                if (string.IsNullOrEmpty(text)) return f.Height;
                return g.MeasureStringT(text, f, (int)width, sf).Height;
            }

            // ve doan van ban co tu xuong dong, tra ve chieu cao
            float DrawText(string text, Font f, Brush b, float x, float yy, float width)
            {
                float h = Measure(text, f, width);
                g.DrawStringT(text ?? "", f, b, new RectangleF(x, yy, width, h + 4), sf);
                return h;
            }

            // ---------- thanh phan ----------
            public void Header(string title, string sub)
            {
                // logo vuong bo goc
                using (var br = new LinearGradientBrush(new RectangleF(M, y, 70, 70), Color.FromArgb(14, 165, 233), Color.FromArgb(99, 102, 241), 45f))
                    g.FillRectangle(br, M, y, 70, 70);
                g.DrawStringT("HACHIHI", fBold, ink, new RectangleF(M + 90, y - 2, 400, 34), sf);
                g.DrawStringT("Network Scanner Pro", fSmall, muted, new RectangleF(M + 90, y + 34, 400, 30), sf);
                float tx = M + 520, tw = W - M - tx;
                float h = DrawText(title, fH1, ink, tx, y - 6, tw);
                float h2 = DrawText(sub, fSmall, muted, tx, y - 6 + h + 2, tw);
                y += Math.Max(80, h + h2 + 4) + 18;
                using (var p = new Pen(Color.FromArgb(15, 23, 42), 5f)) g.DrawLine(p, M, y, W - M, y);
                y += 30;
            }

            public void Kpis(List<Kpi> items)
            {
                const int cols = 3, gap = 20, bh = 160;
                float bw = (CW - gap * (cols - 1)) / cols;
                for (int i = 0; i < items.Count; i++)
                {
                    int row = i / cols, col = i % cols;
                    if (col == 0) Ensure(bh + gap);
                    float x = M + col * (bw + gap);
                    float yy = y + 0;
                    g.FillRectangle(altBg, x, yy, bw, bh);
                    Color tone = Tone(items[i].Cls);
                    using (var tb = new SolidBrush(tone)) g.FillRectangle(tb, x, yy, 8, bh);
                    g.DrawStringT(items[i].Label, fSmall, muted, new RectangleF(x + 24, yy + 12, bw - 36, 28), sf);
                    using (var tb = new SolidBrush(tone)) g.DrawStringT(items[i].Value, fKpi, tb, new RectangleF(x + 24, yy + 42, bw - 36, 62), sf);
                    g.DrawStringT(items[i].Sub ?? "", fSmall, muted, new RectangleF(x + 24, yy + 112, bw - 36, 40), sf);
                    if (col == cols - 1 || i == items.Count - 1) y += bh + gap;
                }
                y += 4;
            }

            public void H2(string text)
            {
                Ensure(130);
                y += 34;
                g.DrawStringT(text, fH2, ink, new RectangleF(M, y, CW, 48), sf);
                y += 52;
                g.DrawLine(line, M, y, W - M, y);
                y += 16;
            }

            public void Muted(string text)
            {
                float h = Measure(text, fBody, CW);
                Ensure(h + 14);
                DrawText(text, fBody, muted, M, y, CW);
                y += h + 14;
            }

            public void Bullet(string text)
            {
                float h = Measure(text, fBody, CW - 40);
                Ensure(h + 12);
                g.DrawStringT("•", fBold, ink, new RectangleF(M + 6, y, 30, 30), sf);
                DrawText(text, fBody, ink, M + 40, y, CW - 40);
                y += h + 12;
            }

            public void Callout(string text)
            {
                float h = Measure(text, fBody, CW - 40);
                Ensure(h + 36);
                g.FillRectangle(calloutBg, M, y, CW, h + 24);
                using (var b = new SolidBrush(Color.FromArgb(14, 165, 233))) g.FillRectangle(b, M, y, 8, h + 24);
                DrawText(text, fBody, ink, M + 24, y + 12, CW - 40);
                y += h + 24 + 14;
            }

            public void KeyValues(List<string[]> kv)
            {
                float kw = 360;
                foreach (var r in kv)
                {
                    float h = Math.Max(Measure(r[0], fBold, kw - 10), Measure(r[1], fBody, CW - kw)) + 12;
                    Ensure(h);
                    DrawText(r[0], fBold, muted, M, y + 6, kw - 10);
                    DrawText(r[1], fBody, ink, M + kw, y + 6, CW - kw);
                    y += h;
                    g.DrawLine(line, M, y, W - M, y);
                }
                y += 10;
            }

            // colorCol: chi so cot hien thi mau theo muc (Nghiem trong/Canh bao) - null neu khong dung
            public void Table(string[] heads, float[] frac, List<string[]> rows, int? colorCol)
            {
                var xs = new float[heads.Length + 1];
                xs[0] = M;
                for (int i = 0; i < heads.Length; i++) xs[i + 1] = xs[i] + frac[i] * CW;
                const float pad = 8;

                Action drawHead = delegate
                {
                    float hh = 0;
                    for (int i = 0; i < heads.Length; i++) hh = Math.Max(hh, Measure(heads[i], fTblBold, xs[i + 1] - xs[i] - 2 * pad));
                    hh += 14;
                    g.FillRectangle(headBg, M, y, CW, hh);
                    for (int i = 0; i < heads.Length; i++)
                        DrawText(heads[i], fTblBold, white, xs[i] + pad, y + 7, xs[i + 1] - xs[i] - 2 * pad);
                    y += hh;
                };

                Ensure(120);
                drawHead();
                for (int r = 0; r < rows.Count; r++)
                {
                    string[] row = rows[r];
                    float rh = 0;
                    for (int i = 0; i < heads.Length; i++)
                        rh = Math.Max(rh, Measure(i < row.Length ? row[i] : "", fTbl, xs[i + 1] - xs[i] - 2 * pad));
                    rh += 14;
                    if (y + rh > Bottom) { NewPage(); drawHead(); }

                    if (r % 2 == 1) g.FillRectangle(altBg, M, y, CW, rh);
                    for (int i = 0; i < heads.Length; i++)
                    {
                        string t = i < row.Length ? row[i] : "";
                        Brush b = ink;
                        Font f = fTbl;
                        SolidBrush tmp = null;
                        if (colorCol.HasValue && i == colorCol.Value)
                        {
                            tmp = new SolidBrush(Tone(t == "Nghiêm trọng" ? "bad" : t == "Cảnh báo" ? "warn" : ""));
                            b = tmp; f = fTblBold;
                        }
                        DrawText(t, f, b, xs[i] + pad, y + 7, xs[i + 1] - xs[i] - 2 * pad);
                        if (tmp != null) tmp.Dispose();
                    }
                    y += rh;
                    g.DrawLine(line, M, y, W - M, y);
                }
                y += 16;
            }

            // bieu do duong: tai xuong (xanh) / tai len (tim)
            public void SpeedChart(List<SpeedResult> d)
            {
                const float ch = 380, L = 90, R = 20, T = 40, B = 50;
                Ensure(ch + 20);

                double max = 10;
                foreach (var r in d) max = Math.Max(max, Math.Max(r.Down, r.Up));
                double[] steps = { 10, 20, 50, 100, 200, 500, 1000, 2000, 5000, 10000 };
                double nice = steps.FirstOrDefault(s => max * 1.1 <= s);
                if (nice == 0) nice = Math.Ceiling(max * 1.1 / 1000) * 1000;

                float x0 = M + L, x1 = W - M - R, yTop = y + T, yBot = y + ch - B;
                for (int i = 0; i <= 4; i++)
                {
                    float yy = yBot - (yBot - yTop) * i / 4f;
                    g.DrawLine(line, x0, yy, x1, yy);
                    g.DrawStringT(N(nice * i / 4, "0"), fSmall, muted, new RectangleF(M, yy - 12, L - 10, 24),
                        new StringFormat(sf) { Alignment = StringAlignment.Far });
                }

                Func<int, float> X = i => d.Count == 1 ? (x0 + x1) / 2f : x0 + (x1 - x0) * i / (float)(d.Count - 1);
                Func<double, float> Y = v => yBot - (yBot - yTop) * (float)Math.Min(1.0, v / nice);

                for (int pass = 0; pass < 2; pass++)
                {
                    Color col = pass == 0 ? Color.FromArgb(14, 165, 233) : Color.FromArgb(139, 92, 246);
                    var pts = new List<PointF>();
                    for (int i = 0; i < d.Count; i++) pts.Add(new PointF(X(i), Y(pass == 0 ? d[i].Down : d[i].Up)));
                    using (var pen = new Pen(col, 4f))
                    using (var br = new SolidBrush(col))
                    {
                        if (pts.Count > 1) g.DrawLines(pen, pts.ToArray());
                        foreach (var p in pts) g.FillEllipse(br, p.X - 6, p.Y - 6, 12, 12);
                    }
                }

                g.DrawStringT(d[0].Time.ToString("dd/MM HH:mm"), fSmall, muted, new RectangleF(x0, yBot + 10, 300, 26), sf);
                if (d.Count > 1)
                    g.DrawStringT(d[d.Count - 1].Time.ToString("dd/MM HH:mm"), fSmall, muted, new RectangleF(x1 - 300, yBot + 10, 300, 26),
                        new StringFormat(sf) { Alignment = StringAlignment.Far });

                using (var b1 = new SolidBrush(Color.FromArgb(14, 165, 233))) g.FillEllipse(b1, x1 - 380, y + 8, 14, 14);
                g.DrawStringT("Tải xuống (Mbps)", fSmall, ink, new RectangleF(x1 - 358, y + 3, 230, 26), sf);
                using (var b2 = new SolidBrush(Color.FromArgb(139, 92, 246))) g.FillEllipse(b2, x1 - 120, y + 8, 14, 14);
                g.DrawStringT("Tải lên", fSmall, ink, new RectangleF(x1 - 98, y + 3, 100, 26), sf);

                y += ch + 10;
            }

            // ---------- ghi file PDF ----------
            public void WritePdf(string path)
            {
                if (bmp != null) FinishPage();
                int n = jpegs.Count;
                var offsets = new Dictionary<int, long>();

                using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
                {
                    Action<string> ascii = s => { byte[] b = Encoding.ASCII.GetBytes(s); fs.Write(b, 0, b.Length); };
                    Action<int> begin = num => { offsets[num] = fs.Position; ascii(num + " 0 obj\n"); };

                    ascii("%PDF-1.4\n");
                    fs.Write(new byte[] { (byte)'%', 0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n' }, 0, 6);

                    // 1 = Catalog, 2 = Pages, 3 = Info, trang i: page = 4+3i, content = 5+3i, image = 6+3i
                    begin(1); ascii("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");

                    var kids = new StringBuilder();
                    for (int i = 0; i < n; i++) kids.Append((4 + 3 * i) + " 0 R ");
                    begin(2); ascii("<< /Type /Pages /Kids [ " + kids + "] /Count " + n + " >>\nendobj\n");

                    begin(3);
                    ascii("<< /Title (Hachihi Network Report) /Producer (Hachihi Network Scanner " + AppInfo.Version + ") /CreationDate (D:" +
                          DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + ") >>\nendobj\n");

                    const string pw = "595.28", ph = "841.89";
                    for (int i = 0; i < n; i++)
                    {
                        int pageObj = 4 + 3 * i, contObj = 5 + 3 * i, imgObj = 6 + 3 * i;

                        begin(pageObj);
                        ascii("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + pw + " " + ph + "] /Resources << /XObject << /Im0 " + imgObj +
                              " 0 R >> >> /Contents " + contObj + " 0 R >>\nendobj\n");

                        string content = "q " + pw + " 0 0 " + ph + " 0 0 cm /Im0 Do Q\n";
                        begin(contObj);
                        ascii("<< /Length " + content.Length + " >>\nstream\n" + content + "endstream\nendobj\n");

                        begin(imgObj);
                        ascii("<< /Type /XObject /Subtype /Image /Width " + W + " /Height " + H +
                              " /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length " + jpegs[i].Length + " >>\nstream\n");
                        fs.Write(jpegs[i], 0, jpegs[i].Length);
                        ascii("\nendstream\nendobj\n");
                    }

                    int total = 3 + 3 * n;
                    long xref = fs.Position;
                    ascii("xref\n0 " + (total + 1) + "\n0000000000 65535 f \n");
                    for (int num = 1; num <= total; num++)
                        ascii(offsets[num].ToString("D10", CultureInfo.InvariantCulture) + " 00000 n \n");
                    ascii("trailer\n<< /Size " + (total + 1) + " /Root 1 0 R /Info 3 0 R >>\nstartxref\n" + xref + "\n%%EOF\n");
                }
            }

            public void Dispose()
            {
                if (g != null) g.Dispose();
                if (bmp != null) bmp.Dispose();
                fBody.Dispose(); fBold.Dispose(); fTbl.Dispose(); fTblBold.Dispose(); fSmall.Dispose();
                fH1.Dispose(); fH2.Dispose(); fKpi.Dispose();
                ink.Dispose(); muted.Dispose(); headBg.Dispose(); altBg.Dispose(); calloutBg.Dispose();
                line.Dispose(); sf.Dispose();
            }
        }
    }
}
