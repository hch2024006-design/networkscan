// CompareHtml - báo cáo HTML tự chứa (không thư viện ngoài, không tải tài nguyên từ mạng) cho kết quả "So sánh các lần quét".
// Chỉ đọc SnapshotComparison đã có; không quét mạng, không sửa lịch sử. In ra PDF bằng nút "In / Lưu PDF" của trình duyệt.
using System;
using System.Linq;
using System.Net;
using System.Text;
using HachihiNetworkScanner.Engine;
using HachihiNetworkScanner.Models;

namespace HachihiNetworkScanner.UI
{
    public static class CompareHtml
    {
        static string H(string s) { return WebUtility.HtmlEncode(s ?? ""); }

        const string Css =
            "*{box-sizing:border-box}body{margin:0;background:#f3f5f9;color:#1b2430;font:14px/1.5 'Segoe UI',Arial,sans-serif}" +
            ".page{max-width:1100px;margin:0 auto;padding:24px}header{display:flex;justify-content:space-between;align-items:flex-start;gap:16px;margin-bottom:16px}" +
            "h1{margin:0 0 4px;font-size:24px}h2{font-size:16px;margin:24px 0 8px}p{margin:4px 0}.muted{color:#5b6675}" +
            "button{background:#2563eb;color:#fff;border:0;border-radius:6px;padding:8px 14px;font:inherit;cursor:pointer}" +
            ".cmp{display:grid;grid-template-columns:1fr 1fr;gap:12px}.box,.kpi,.warn,.concl{background:#fff;border:1px solid #dde3ec;border-radius:8px;padding:12px 14px}" +
            ".kpis{display:grid;grid-template-columns:repeat(5,1fr);gap:10px;margin:14px 0}.kpi b{display:block;font-size:26px}.kpi span{font-size:12px;color:#5b6675}" +
            ".k-new b{color:#15803d}.k-miss b{color:#c2410c}.k-chg b{color:#1d4ed8}.k-same b{color:#64748b}.k-unm b{color:#a16207}" +
            ".warn{background:#fef9c3;border-color:#eab308;margin:8px 0}table{width:100%;border-collapse:collapse;background:#fff;border:1px solid #dde3ec;font-size:13px}" +
            "th,td{text-align:left;padding:7px 9px;border-bottom:1px solid #e6eaf1;vertical-align:top}th{background:#eef2f8}" +
            ".tag{display:inline-block;border-radius:10px;padding:1px 9px;font-size:11px;font-weight:600;white-space:nowrap}" +
            ".t-new{background:#dcfce7;color:#15803d}.t-miss{background:#ffedd5;color:#c2410c}.t-chg{background:#dbeafe;color:#1d4ed8}.t-same{background:#e2e8f0;color:#475569}.t-unm{background:#fef08a;color:#854d0e}" +
            "footer{margin-top:24px;font-size:12px;color:#5b6675}@media(max-width:700px){.cmp,.kpis{grid-template-columns:1fr 1fr}}" +
            "@media print{body{background:#fff}.noprint{display:none}.page{padding:0}tr{page-break-inside:avoid}}";

        static string Tag(ChangeKind k)
        {
            string c = k == ChangeKind.New ? "t-new" : k == ChangeKind.Missing ? "t-miss" : k == ChangeKind.Changed ? "t-chg" : k == ChangeKind.Unchanged ? "t-same" : "t-unm";
            return "<span class=\"tag " + c + "\">" + H(ComparePanel.KindText(k)) + "</span>";
        }

        static void Kpi(StringBuilder sb, string cls, int n, string label)
        {
            sb.Append("<div class=\"kpi " + cls + "\"><b>" + n + "</b><span>" + H(label) + "</span></div>");
        }

        static void SnapBox(StringBuilder sb, string title, ScanSnapshot s, int total)
        {
            sb.Append("<div class=\"box\"><b>" + H(title) + "</b><p>" + H(ComparePanel.NiceTime(s.Timestamp)) + "</p>");
            sb.Append("<p class=\"muted\">" + total + " thiết bị · Dải mạng " + H(s.Subnet) + (string.IsNullOrEmpty(s.Mode) ? "" : " · Chế độ " + H(s.Mode)) + "</p></div>");
        }

        public static string Build(SnapshotComparison r)
        {
            var sb = new StringBuilder();
            sb.Append("<!doctype html><html lang=\"vi\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">");
            sb.Append("<title>Báo cáo so sánh các lần quét</title><style>" + Css + "</style></head><body><div class=\"page\">");
            sb.Append("<header><div><h1>Báo cáo so sánh các lần quét</h1><p class=\"muted\">HACHIHI Network Scanner · Máy " + H(Environment.MachineName) +
                      " · Xuất lúc " + DateTime.Now.ToString("HH:mm dd/MM/yyyy") + "</p></div><button class=\"noprint\" onclick=\"window.print()\">In / Lưu PDF</button></header>");

            sb.Append("<section class=\"cmp\">");
            SnapBox(sb, "Lần quét cũ", r.OldSnap, r.OldTotal);
            SnapBox(sb, "Lần quét mới", r.NewSnap, r.NewTotal);
            sb.Append("</section>");

            foreach (string w in r.Warnings) sb.Append("<div class=\"warn\">⚠ " + H(w) + "</div>");

            sb.Append("<section class=\"kpis\">");
            Kpi(sb, "k-new", r.NewCount, "Thiết bị mới");
            Kpi(sb, "k-miss", r.MissingCount, "Không còn phát hiện");
            Kpi(sb, "k-chg", r.ChangedCount, "Có thay đổi");
            Kpi(sb, "k-same", r.UnchangedCount, "Không thay đổi");
            Kpi(sb, "k-unm", r.UnmatchedCount, "Chưa xác định");
            sb.Append("</section>");

            sb.Append("<h2>Kết luận</h2><div class=\"concl\"><p>" + H(r.Conclusion) + "</p>");
            if (r.Observations.Count > 0)
            {
                sb.Append("<ul>");
                foreach (string o in r.Observations) sb.Append("<li>" + H(o) + "</li>");
                sb.Append("</ul>");
            }
            sb.Append("</div>");

            sb.Append("<h2>Chi tiết (" + r.Items.Count + " mục)</h2>");
            if (r.Items.Count == 0) sb.Append("<p class=\"muted\">Không có thiết bị nào để so sánh.</p>");
            else
            {
                sb.Append("<table><tr><th>Phân loại</th><th>Thiết bị</th><th>IP cũ → IP mới</th><th>MAC</th><th>Nhà sản xuất</th><th>Thay đổi / diễn giải</th></tr>");
                foreach (DeviceComparison it in r.Items.OrderBy(i => i.Kind == ChangeKind.Unmatched ? 2 : i.Kind == ChangeKind.Unchanged ? 3 : 0).ThenBy(i => ComparePanel.NameOf(i.Any), StringComparer.CurrentCultureIgnoreCase))
                {
                    DeviceInfo d = it.Any;
                    string ip = (it.Old == null ? "—" : H(it.Old.IpAddress)) + " → " + (it.New == null ? "—" : H(it.New.IpAddress));
                    string det = it.Changes.Count > 0
                        ? string.Join("<br>", it.Changes.Select(c => "<b>" + H(c.Label) + ":</b> " + H(c.OldValue) + " → " + H(c.NewValue)).ToArray())
                        : H(it.Summary);
                    if (!string.IsNullOrEmpty(it.Note)) det += "<br><span class=\"muted\">" + H(it.Note) + "</span>";
                    sb.Append("<tr><td>" + Tag(it.Kind) + "</td><td>" + H(ComparePanel.NameOf(d)) + "</td><td>" + ip + "</td><td>" + H(ComparePanel.MacOf(d)) +
                              "</td><td>" + H(ComparePanel.BrandOf(d)) + "</td><td>" + det + "</td></tr>");
                }
                sb.Append("</table>");
            }
            sb.Append("<footer>Báo cáo được dựng từ hai lần quét đã lưu trong lịch sử. “Không còn phát hiện” nghĩa là thiết bị không phản hồi ở lần quét mới (có thể đang tắt), không khẳng định đã rời mạng.</footer>");
            sb.Append("</div></body></html>");
            return sb.ToString();
        }
    }
}
