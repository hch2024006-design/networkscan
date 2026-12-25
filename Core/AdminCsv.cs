// AdminCsv - tạo nội dung CSV từ dữ liệu quét đang có (dùng chung cho nút "Xuất CSV" và "Gửi báo cáo quản trị" lên Slack).
// Hàm thuần (không đụng UI/mạng/đĩa) nên kiểm thử được. Không chứa token, mật khẩu hay cấu hình bí mật.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using HachihiNetworkScanner.Models;

namespace HachihiNetworkScanner.Core
{
    public class CsvAttachment
    {
        public string Name;
        public byte[] Content;   // UTF-8 có BOM để Excel hiển thị đúng tiếng Việt
        public int Rows;         // số dòng dữ liệu (không tính tiêu đề)
    }

    public static class AdminCsv
    {
        /// <summary>Bọc dấu nháy kép, nhân đôi nháy bên trong. Chặn "CSV injection": ô bắt đầu bằng = + @ (hoặc - không phải số) được thêm ' phía trước.</summary>
        public static string Q(string s)
        {
            s = s ?? "";
            if (s.Length > 0)
            {
                char c = s[0];
                double dummy;
                bool risky = c == '=' || c == '+' || c == '@' || c == '\t' || c == '\r' ||
                             (c == '-' && !double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out dummy));
                if (risky) s = "'" + s;
            }
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        /// <summary>Danh sách thiết bị - cùng cột với chức năng "Xuất CSV" hiện có của tab Quét LAN.</summary>
        public static string DevicesCsv(IList<DeviceInfo> devs)
        {
            var sb = new StringBuilder();
            sb.AppendLine("STT,TrangThai,IP,MAC,Hang,LoaiThietBi,HDH,CongMo,WebTitle,Hostname,PingMs,GhiChu");
            if (devs == null) return sb.ToString();
            foreach (DeviceInfo d in devs)
            {
                sb.AppendLine(string.Join(",", new string[]
                {
                    Q(d.Stt.ToString(CultureInfo.InvariantCulture)), Q(d.Status), Q(d.IpAddress), Q(d.MacAddress), Q(d.Brand),
                    Q(d.DeviceType), Q(d.OperatingSystem), Q(d.OpenPorts), Q(d.WebTitle), Q(d.Hostname), Q(d.PingMs), Q(d.Note)
                }));
            }
            return sb.ToString();
        }

        /// <summary>Mỗi dòng = một cổng đang mở trên một thiết bị (tách từ chuỗi "80(HTTP), 443(HTTPS)").</summary>
        public static string OpenPortsCsv(IList<DeviceInfo> devs, out int rows)
        {
            rows = 0;
            var sb = new StringBuilder();
            sb.AppendLine("IP,Hostname,MAC,Cong,DichVu");
            if (devs == null) return sb.ToString();
            foreach (DeviceInfo d in devs)
            {
                foreach (Match m in Regex.Matches(d.OpenPorts ?? "", @"(\d{1,5})\s*\(([^)]*)\)"))
                {
                    sb.AppendLine(string.Join(",", new string[] { Q(d.IpAddress), Q(d.Hostname), Q(d.MacAddress), Q(m.Groups[1].Value), Q(m.Groups[2].Value.Trim()) }));
                    rows++;
                }
            }
            return sb.ToString();
        }

        /// <summary>Phát hiện rủi ro - dùng chính RiskAnalyzer của Tổng quan/Báo cáo.</summary>
        public static string SecurityCsv(IList<DeviceInfo> devs, out int rows)
        {
            rows = 0;
            var sb = new StringBuilder();
            sb.AppendLine("MucDo,IP,ThietBi,Cong,PhatHien,KhuyenNghi");
            foreach (RiskItem r in RiskAnalyzer.Analyze(devs))
            {
                sb.AppendLine(string.Join(",", new string[] { Q(r.Severity), Q(r.Ip), Q(r.Host), Q(r.Port), Q(r.Title), Q(r.Recommendation) }));
                rows++;
            }
            return sb.ToString();
        }

        public static byte[] ToBytesWithBom(string text)
        {
            byte[] body = new UTF8Encoding(false).GetBytes(text ?? "");
            byte[] all = new byte[body.Length + 3];
            all[0] = 0xEF; all[1] = 0xBB; all[2] = 0xBF;
            Buffer.BlockCopy(body, 0, all, 3, body.Length);
            return all;
        }

        /// <summary>
        /// Tạo các tệp đính kèm báo cáo. Chỉ trả về tệp THỰC SỰ có dữ liệu (không có tệp rỗng, không trùng tên);
        /// tên tệp có thời điểm xuất.
        /// </summary>
        public static List<CsvAttachment> BuildAttachments(IList<DeviceInfo> devs, DateTime when) { return BuildAttachments(devs, when, null); }

        /// <summary>tr: (tuỳ chọn) hàm dịch nội dung CSV theo ngôn ngữ giao diện; null = giữ nguyên.</summary>
        public static List<CsvAttachment> BuildAttachments(IList<DeviceInfo> devs, DateTime when, Func<string, string> tr)
        {
            if (tr == null) tr = delegate(string x) { return x; };
            var list = new List<CsvAttachment>();
            if (devs == null || devs.Count == 0) return list;
            string stamp = when.ToString("yyyyMMdd_HHmm", CultureInfo.InvariantCulture);

            list.Add(new CsvAttachment { Name = "network_devices_" + stamp + ".csv", Content = ToBytesWithBom(tr(DevicesCsv(devs))), Rows = devs.Count });

            int portRows;
            string ports = OpenPortsCsv(devs, out portRows);
            if (portRows > 0)
                list.Add(new CsvAttachment { Name = "open_ports_" + stamp + ".csv", Content = ToBytesWithBom(tr(ports)), Rows = portRows });

            int riskRows;
            string risks = SecurityCsv(devs, out riskRows);
            if (riskRows > 0)
                list.Add(new CsvAttachment { Name = "security_findings_" + stamp + ".csv", Content = ToBytesWithBom(tr(risks)), Rows = riskRows });

            return list;
        }
    }
}
