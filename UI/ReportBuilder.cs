// ReportBuilder - Sinh bao cao khao sat mang (HTML tu chua, in ra PDF bang Ctrl+P). Khong can thu vien ngoai.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using HachihiNetworkScanner.Core;
using HachihiNetworkScanner.Models;

namespace HachihiNetworkScanner.UI
{
    static class ReportBuilder
    {
        static string H(string s) { return WebUtility.HtmlEncode(s ?? ""); }
        static string N(double v, string f) { return v.ToString(f, CultureInfo.InvariantCulture); }

        public static string Build(List<DeviceInfo> devices, WifiSnapshot snap)
        {
            var ic = CultureInfo.InvariantCulture;
            var risks = RiskAnalyzer.Analyze(devices);
            int score = RiskAnalyzer.Score(risks);
            var speeds = SpeedStore.All();
            var last = speeds.LastOrDefault();
            var alerts = AlertService.History;
            var events = WifiContext.Events;
            bool hasWifi = snap != null && snap.HasAdapter;
            var advice = hasWifi ? ChannelAdvisor.Analyze(snap.Aps) : null;

            // ---------- khuyen nghi (rule-based) ----------
            var recs = Recommendations(risks, snap, advice, last);
            string verdictClass;
            string verdict = Verdict(score, snap, recs, out verdictClass);

            var sb = new StringBuilder();
            sb.Append("<!doctype html><html lang=\"vi\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">");
            sb.Append("<title>Báo cáo khảo sát mạng - " + H(Environment.MachineName) + " - " + DateTime.Now.ToString("dd/MM/yyyy") + "</title><style>");
            sb.Append(Css);
            sb.Append("</style></head><body><div class=\"page\">");

            // ---------- tieu de ----------
            sb.Append("<header><div class=\"brand\"><span class=\"mark\"></span><div><b>HACHIHI</b><small>Network Scanner Pro</small></div></div>");
            sb.Append("<div class=\"title\"><h1>Báo cáo khảo sát mạng</h1><p>Máy: <b>" + H(Environment.MachineName) + "</b> · Người dùng: " + H(Environment.UserName)
                + " · Thời điểm: " + DateTime.Now.ToString("HH:mm dd/MM/yyyy") + "</p></div>");
            sb.Append("<button class=\"noprint\" onclick=\"window.print()\">In / Lưu PDF</button></header>");

            // ---------- KPI ----------
            sb.Append("<section class=\"kpis\">");
            Kpi(sb, "Đánh giá chung", verdict, verdictClass, recs.Count + " khuyến nghị");
            Kpi(sb, "Thiết bị trong LAN", devices.Count.ToString(), "", devices.Count == 0 ? "chưa quét" : devices.Count(d => d.Status == "Online") + " online");
            Kpi(sb, "Điểm bảo mật", devices.Count == 0 ? "--" : score + "/100", devices.Count == 0 ? "" : (score >= 80 ? "good" : score >= 50 ? "warn" : "bad"),
                RiskAnalyzer.Critical(risks) + " nghiêm trọng · " + RiskAnalyzer.Warning(risks) + " cảnh báo");
            Kpi(sb, "Tín hiệu WiFi", hasWifi && snap.Connected ? snap.Rssi + " dBm" : "--", hasWifi && snap.Connected ? (snap.Rssi >= -60 ? "good" : snap.Rssi >= -72 ? "warn" : "bad") : "",
                hasWifi && snap.Connected ? snap.Ssid : "không dùng WiFi");
            Kpi(sb, "Tốc độ tải xuống", last != null ? N(last.Down, "0.0") + " Mbps" : "--", "", last != null ? "↑ " + N(last.Up, "0.0") + " Mbps · ping " + N(last.Ping, "0") + " ms" : "chưa đo");
            Kpi(sb, "Bufferbloat", last != null && last.Bloat >= 0 ? last.Grade : "--", last != null && last.Bloat >= 0 ? (last.Grade.StartsWith("A") ? "good" : last.Grade == "B" ? "" : last.Grade == "C" ? "warn" : "bad") : "",
                last != null && last.Bloat >= 0 ? "+" + N(last.Bloat, "0") + " ms khi tải" : "");
            sb.Append("</section>");

            // ---------- 1. khuyen nghi ----------
            sb.Append("<h2>1. Đánh giá và khuyến nghị</h2><ul class=\"recs\">");
            foreach (var r in recs) sb.Append("<li>" + H(r) + "</li>");
            sb.Append("</ul>");

            // ---------- 2. WiFi ----------
            sb.Append("<h2>2. Kết nối WiFi hiện tại</h2>");
            if (!hasWifi) sb.Append("<p class=\"muted\">Máy không có card WiFi hoặc không đọc được thông tin WiFi.</p>");
            else if (!snap.Connected) sb.Append("<p class=\"muted\">Chưa kết nối WiFi (card: " + H(snap.AdapterName) + ").</p>");
            else
            {
                sb.Append("<table class=\"kv\">");
                KV(sb, "Tên mạng (SSID)", snap.Ssid); KV(sb, "BSSID (AP)", snap.Bssid);
                KV(sb, "Tín hiệu", snap.Rssi + " dBm (" + snap.Quality + "%)");
                KV(sb, "Kênh / Băng tần", snap.Channel + " / " + snap.Band + " GHz (" + snap.FreqMHz + " MHz)");
                KV(sb, "Chuẩn / Bảo mật", snap.Phy + " / " + snap.Security);
                KV(sb, "Tốc độ liên kết", "Nhận " + N(snap.RxMbps, "0") + " Mbps · Gửi " + N(snap.TxMbps, "0") + " Mbps");
                KV(sb, "Card WiFi", snap.AdapterName);
                sb.Append("</table>");
            }

            // ---------- 3. xung quanh ----------
            if (hasWifi && snap.Aps.Count > 0)
            {
                sb.Append("<h2>3. Mạng WiFi xung quanh (" + snap.Aps.Count + ")</h2>");
                if (advice != null && advice.Summary.Length > 0) sb.Append("<p class=\"callout\">" + H(advice.Summary) + "</p>");
                sb.Append("<table><thead><tr><th>SSID</th><th>BSSID</th><th>Hãng</th><th>Tín hiệu</th><th>Kênh</th><th>Băng</th><th>Chuẩn</th><th>Bảo mật</th></tr></thead><tbody>");
                foreach (var a in snap.Aps.OrderByDescending(x => x.Rssi).Take(40))
                    sb.Append("<tr" + (a.Connected ? " class=\"me\"" : "") + "><td>" + (a.Connected ? "★ " : "") + H(a.Ssid) + "</td><td class=\"mono\">" + H(a.Bssid) + "</td><td>" + H(WifiPro.Util.ApVendor(a.Bssid)) + "</td><td>" + a.Rssi
                        + " dBm</td><td>" + a.Channel + "</td><td>" + H(a.Band) + " GHz</td><td>" + H(a.Phy) + "</td><td>" + H(a.Security) + "</td></tr>");
                sb.Append("</tbody></table>");
            }

            // ---------- 4. toc do ----------
            sb.Append("<h2>4. Tốc độ Internet</h2>");
            if (speeds.Count == 0) sb.Append("<p class=\"muted\">Chưa có lần đo nào. Mở tab SPEED TEST và bấm \"BẮT ĐẦU ĐO\" trước khi xuất báo cáo.</p>");
            else
            {
                var recent = speeds.Skip(Math.Max(0, speeds.Count - 30)).ToList();
                sb.Append(Chart(recent));
                sb.Append("<table><thead><tr><th>Thời gian</th><th>Mạng</th><th>Ping</th><th>Jitter</th><th>Tải xuống</th><th>Tải lên</th><th>Bufferbloat</th></tr></thead><tbody>");
                foreach (var s in recent.AsEnumerable().Reverse().Take(15))
                    sb.Append("<tr><td>" + s.Time.ToString("dd/MM HH:mm") + (s.Auto ? " (tự động)" : "") + "</td><td>" + H(s.Ssid.Length > 0 ? s.Ssid + (s.Rssi < 0 ? " (" + s.Rssi + " dBm)" : "") : "Có dây")
                        + "</td><td>" + N(s.Ping, "0") + " ms</td><td>" + N(s.Jitter, "0.0") + " ms</td><td>" + N(s.Down, "0.0") + " Mbps</td><td>" + N(s.Up, "0.0")
                        + " Mbps</td><td>" + (s.Bloat >= 0 ? H(s.Grade) + " (+" + N(s.Bloat, "0") + " ms)" : "--") + "</td></tr>");
                sb.Append("</tbody></table>");
            }

            // ---------- 5. thiet bi ----------
            sb.Append("<h2>5. Thiết bị trong mạng LAN (" + devices.Count + ")</h2>");
            if (devices.Count == 0) sb.Append("<p class=\"muted\">Chưa quét mạng LAN. Mở tab SCAN IP và quét trước khi xuất báo cáo.</p>");
            else
            {
                sb.Append("<table><thead><tr><th>#</th><th>IP</th><th>MAC</th><th>Hãng</th><th>Loại</th><th>Hệ điều hành</th><th>Cổng mở</th><th>Ping</th></tr></thead><tbody>");
                foreach (var d in devices)
                    sb.Append("<tr><td>" + d.Stt + "</td><td class=\"mono\">" + H(d.IpAddress) + "</td><td class=\"mono\">" + H(d.MacAddress) + "</td><td>" + H(HachihiNetworkScanner.Core.DeviceClassifier.DisplayBrand(d.Brand, d.MacAddress)) + "</td><td>" + H(d.DeviceType)
                        + "</td><td>" + H(d.OperatingSystem) + "</td><td>" + H(d.OpenPorts) + "</td><td>" + H(d.PingMs) + "</td></tr>");
                sb.Append("</tbody></table>");
            }

            // ---------- 6. rui ro ----------
            if (risks.Count > 0)
            {
                sb.Append("<h2>6. Rủi ro bảo mật phát hiện (" + risks.Count + ")</h2><table><thead><tr><th>Mức</th><th>Thiết bị</th><th>Cổng</th><th>Vấn đề</th><th>Khuyến nghị</th></tr></thead><tbody>");
                foreach (var r in risks.OrderBy(x => x.Severity == "CRITICAL" ? 0 : x.Severity == "WARNING" ? 1 : 2))
                    sb.Append("<tr><td><span class=\"tag " + (r.Severity == "CRITICAL" ? "bad" : r.Severity == "WARNING" ? "warn" : "") + "\">" + (r.Severity == "CRITICAL" ? "Nghiêm trọng" : r.Severity == "WARNING" ? "Cảnh báo" : "Thấp")
                        + "</span></td><td>" + H(r.Host) + "</td><td>" + H(r.Port) + "</td><td>" + H(r.Title) + "</td><td>" + H(r.Recommendation) + "</td></tr>");
                sb.Append("</tbody></table>");
            }

            // ---------- 7. nhat ky ----------
            if (alerts.Count > 0 || events.Count > 0)
            {
                sb.Append("<h2>7. Nhật ký sự kiện</h2><table><thead><tr><th>Thời gian</th><th>Loại</th><th>Nội dung</th></tr></thead><tbody>");
                var rows = new List<KeyValuePair<DateTime, string>>();
                foreach (var a in alerts) rows.Add(new KeyValuePair<DateTime, string>(a.Time, "<td><span class=\"tag " + (a.Level == AlertLevel.Critical ? "bad" : a.Level == AlertLevel.Warning ? "warn" : "") + "\">Cảnh báo</span></td><td>" + H(a.Title + " - " + a.Message) + "</td>"));
                foreach (var e in events) rows.Add(new KeyValuePair<DateTime, string>(e.Time, "<td><span class=\"tag\">WiFi</span></td><td>" + H(e.Kind + ": " + e.Detail + (e.Rssi < 0 ? " (" + e.Rssi + " dBm)" : "")) + "</td>"));
                foreach (var r in rows.OrderByDescending(x => x.Key).Take(40))
                    sb.Append("<tr><td>" + r.Key.ToString("dd/MM HH:mm:ss") + "</td>" + r.Value + "</tr>");
                sb.Append("</tbody></table>");
            }

            sb.Append("<footer>Báo cáo được tạo tự động bởi HACHIHI Network Scanner Pro " + AppInfo.FullLabel + " · " + DateTime.Now.ToString("dd/MM/yyyy HH:mm")
                + " · Số liệu phản ánh thời điểm khảo sát.</footer></div></body></html>");
            return sb.ToString();
        }

        // Dung chung cho bao cao HTML va PDF
        internal static List<string> Recommendations(List<RiskItem> risks, WifiSnapshot snap, ChannelAdvice advice, SpeedResult last)
        {
            bool hasWifi = snap != null && snap.HasAdapter;
            var recs = new List<string>();
            if (hasWifi && snap.Connected && snap.Rssi < -75) recs.Add("Tín hiệu WiFi yếu (" + snap.Rssi + " dBm): đặt router/AP gần hơn hoặc bổ sung thiết bị phát sóng.");
            if (advice != null && advice.Current.Contains("nên đổi")) recs.Add(advice.Current);
            if (last != null && (last.Grade == "D" || last.Grade == "F")) recs.Add("Bufferbloat hạng " + last.Grade + ": bật QoS/SQM (Smart Queue) trên router để tránh giật lag khi đường truyền đầy.");
            if (last != null && last.Ping > 100) recs.Add("Ping tới máy chủ đo cao (" + N(last.Ping, "0") + " ms): kiểm tra đường truyền / nhà mạng.");
            foreach (var g in risks.Where(x => x.Severity == "CRITICAL" || x.Severity == "WARNING").GroupBy(x => x.Title).Take(5))
                recs.Add(g.Count() + " thiết bị: " + g.Key + ". " + g.First().Recommendation);
            if (recs.Count == 0) recs.Add("Không phát hiện vấn đề đáng kể tại thời điểm khảo sát.");
            return recs;
        }

        internal static string Verdict(int score, WifiSnapshot snap, List<string> recs, out string verdictClass)
        {
            bool hasWifi = snap != null && snap.HasAdapter;
            verdictClass = score < 50 || (hasWifi && snap.Connected && snap.Rssi < -80) ? "bad" : (recs.Count > 1 || recs[0].StartsWith("Tín") ? "warn" : "good");
            return verdictClass == "bad" ? "Cần xử lý" : verdictClass == "warn" ? "Cần chú ý" : "Tốt";
        }

        static void Kpi(StringBuilder sb, string label, string value, string cls, string sub)
        {
            sb.Append("<div class=\"kpi " + cls + "\"><span>" + H(label) + "</span><b>" + H(value) + "</b><small>" + H(sub) + "</small></div>");
        }

        static void KV(StringBuilder sb, string k, string v) { sb.Append("<tr><th>" + H(k) + "</th><td>" + H(v) + "</td></tr>"); }

        // bieu do duong SVG (tai xuong / tai len)
        static string Chart(List<SpeedResult> d)
        {
            const int W = 760, Ht = 200, L = 46, R = 12, T = 14, B = 26;
            double max = 10;
            foreach (var r in d) max = Math.Max(max, Math.Max(r.Down, r.Up));
            double[] steps = { 10, 20, 50, 100, 200, 500, 1000, 2000, 5000, 10000 };
            double nice = steps.FirstOrDefault(s => max * 1.1 <= s); if (nice == 0) nice = Math.Ceiling(max * 1.1 / 1000) * 1000;
            var sb = new StringBuilder();
            sb.Append("<svg viewBox=\"0 0 " + W + " " + Ht + "\" class=\"chart\" xmlns=\"http://www.w3.org/2000/svg\">");
            for (int i = 0; i <= 4; i++)
            {
                double y = Ht - B - (Ht - T - B) * i / 4.0;
                sb.Append("<line x1=\"" + L + "\" x2=\"" + (W - R) + "\" y1=\"" + N(y, "0.#") + "\" y2=\"" + N(y, "0.#") + "\" stroke=\"#e2e8f0\"/>");
                sb.Append("<text x=\"" + (L - 6) + "\" y=\"" + N(y + 4, "0.#") + "\" text-anchor=\"end\" font-size=\"10\" fill=\"#64748b\">" + N(nice * i / 4, "0") + "</text>");
            }
            Func<int, double> X = i => d.Count == 1 ? (L + W - R) / 2.0 : L + (W - L - R) * i / (double)(d.Count - 1);
            Func<double, double> Y = v => Ht - B - (Ht - T - B) * Math.Min(1.0, v / nice);
            for (int pass = 0; pass < 2; pass++)
            {
                string col = pass == 0 ? "#0ea5e9" : "#8b5cf6";
                var pts = new List<string>();
                for (int i = 0; i < d.Count; i++) pts.Add(N(X(i), "0.#") + "," + N(Y(pass == 0 ? d[i].Down : d[i].Up), "0.#"));
                if (d.Count > 1) sb.Append("<polyline fill=\"none\" stroke=\"" + col + "\" stroke-width=\"2\" points=\"" + string.Join(" ", pts.ToArray()) + "\"/>");
                foreach (var p in pts) { var xy = p.Split(','); sb.Append("<circle cx=\"" + xy[0] + "\" cy=\"" + xy[1] + "\" r=\"3\" fill=\"" + col + "\"/>"); }
            }
            sb.Append("<text x=\"" + L + "\" y=\"" + (Ht - 8) + "\" font-size=\"10\" fill=\"#64748b\">" + d[0].Time.ToString("dd/MM HH:mm") + "</text>");
            if (d.Count > 1) sb.Append("<text x=\"" + (W - R) + "\" y=\"" + (Ht - 8) + "\" text-anchor=\"end\" font-size=\"10\" fill=\"#64748b\">" + d[d.Count - 1].Time.ToString("dd/MM HH:mm") + "</text>");
            sb.Append("<circle cx=\"" + (W - 150) + "\" cy=\"8\" r=\"4\" fill=\"#0ea5e9\"/><text x=\"" + (W - 142) + "\" y=\"12\" font-size=\"11\" fill=\"#334155\">Tải xuống (Mbps)</text>");
            sb.Append("<circle cx=\"" + (W - 40) + "\" cy=\"8\" r=\"4\" fill=\"#8b5cf6\"/><text x=\"" + (W - 32) + "\" y=\"12\" font-size=\"11\" fill=\"#334155\">Tải lên</text>");
            sb.Append("</svg>");
            return sb.ToString();
        }

        const string Css =
            "*{box-sizing:border-box}body{margin:0;background:#f1f5f9;color:#0f172a;font:14px/1.5 'Segoe UI',Arial,sans-serif}" +
            ".page{max-width:980px;margin:0 auto;padding:28px 32px;background:#fff;min-height:100vh}" +
            "header{display:flex;align-items:center;gap:20px;border-bottom:3px solid #0f172a;padding-bottom:16px;margin-bottom:20px}" +
            ".brand{display:flex;align-items:center;gap:10px}.brand b{display:block;font-size:18px;letter-spacing:1px}.brand small{color:#64748b}" +
            ".mark{width:34px;height:34px;border-radius:9px;background:linear-gradient(135deg,#0ea5e9,#2563eb)}" +
            ".title{flex:1}.title h1{margin:0;font-size:22px}.title p{margin:2px 0 0;color:#64748b;font-size:13px}" +
            "button{background:#0f172a;color:#fff;border:0;border-radius:8px;padding:9px 16px;font:600 13px 'Segoe UI';cursor:pointer}" +
            ".kpis{display:grid;grid-template-columns:repeat(3,1fr);gap:12px;margin-bottom:8px}" +
            ".kpi{border:1px solid #e2e8f0;border-radius:10px;padding:12px 14px;border-left:4px solid #0ea5e9}" +
            ".kpi span{display:block;color:#64748b;font-size:12px}.kpi b{display:block;font-size:22px}.kpi small{color:#64748b}" +
            ".kpi.good{border-left-color:#22c55e}.kpi.warn{border-left-color:#f59e0b}.kpi.bad{border-left-color:#ef4444}" +
            ".kpi.good b{color:#15803d}.kpi.warn b{color:#b45309}.kpi.bad b{color:#b91c1c}" +
            "h2{font-size:16px;margin:26px 0 10px;padding-bottom:6px;border-bottom:1px solid #e2e8f0;color:#0f172a}" +
            "table{width:100%;border-collapse:collapse;font-size:12.5px;margin:6px 0}th,td{padding:6px 8px;border-bottom:1px solid #e2e8f0;text-align:left;vertical-align:top}" +
            "thead th{background:#0f172a;color:#fff;font-weight:600}tr{page-break-inside:avoid}tr.me td{background:#e0f2fe;font-weight:600}" +
            "table.kv th{width:200px;background:#f8fafc;color:#475569}.mono{font-family:Consolas,monospace;font-size:12px}" +
            ".muted{color:#64748b}.callout{background:#f0f9ff;border-left:4px solid #0ea5e9;padding:8px 12px;border-radius:4px}" +
            ".recs li{margin:4px 0}.chart{width:100%;height:auto;margin:6px 0}" +
            ".tag{display:inline-block;padding:1px 8px;border-radius:99px;background:#e2e8f0;font-size:11px;font-weight:600}" +
            ".tag.bad{background:#fee2e2;color:#b91c1c}.tag.warn{background:#fef3c7;color:#b45309}" +
            "footer{margin-top:30px;padding-top:12px;border-top:1px solid #e2e8f0;color:#64748b;font-size:12px}" +
            "@media print{body{background:#fff}.page{padding:0}.noprint{display:none}h2{page-break-after:avoid}}";
    }
}
