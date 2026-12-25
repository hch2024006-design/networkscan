using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using HachihiNetworkScanner.Models;

namespace HachihiNetworkScanner.Core
{
    /// <summary>Một thiết bị đã được người quản trị "duyệt" là hợp lệ trong một mạng.</summary>
    public class BaselineEntry
    {
        public string NetKey = "";     // định danh mạng (xem DeviceBaseline.NetworkKey)
        public string DevKey = "";     // DeviceInfo.GetDeviceKey(): "mac:..." hoặc "ip:..."
        public string Ip = "";
        public string Brand = "";
        public string Label = "";      // tên/ghi chú lúc duyệt
        public bool IsGateway;
        public string Approved = "";   // thời điểm duyệt
    }

    public enum RogueKind
    {
        UnknownDevice,       // MAC thật chưa từng được duyệt
        UnknownRandomMac,    // MAC ngẫu nhiên (thường là điện thoại khách) chưa duyệt - mức thấp
        GatewayChanged       // IP gateway nay thuộc MAC khác: thay router hoặc giả mạo ARP
    }

    public class RogueFinding
    {
        public DeviceInfo Device;
        public RogueKind Kind;
        public string Severity;   // "CRITICAL" | "WARNING" | "INFO"
        public string Message;
    }

    /// <summary>
    /// Danh sách thiết bị chuẩn (allow-list) theo từng mạng và phát hiện thiết bị lạ.
    /// Phần Evaluate/NetworkKey là hàm thuần (không đụng file/mạng) nên kiểm thử được.
    /// </summary>
    public static class DeviceBaseline
    {
        private const string FileName = "baseline.txt";

        private static string FilePath
        {
            get { return Path.Combine(NetworkUtils.GetDataDirectory(), FileName); }
        }

        // ---------- định danh mạng ----------
        /// <summary>
        /// Khoá nhận diện mạng. Ưu tiên MAC của gateway (hai WiFi cùng dải 192.168.1.x vẫn tách được),
        /// rồi IP gateway, cuối cùng là dải quét.
        /// </summary>
        public static string NetworkKey(string gatewayIp, IDictionary<string, string> arp, string subnetText)
        {
            string mac;
            if (!string.IsNullOrEmpty(gatewayIp) && arp != null && arp.TryGetValue(gatewayIp, out mac) && !string.IsNullOrEmpty(mac))
                return "gw:" + mac.ToUpperInvariant();
            if (!string.IsNullOrEmpty(gatewayIp)) return "gwip:" + gatewayIp;
            return "net:" + (subnetText ?? "").Trim();
        }

        // ---------- lưu trữ ----------
        public static List<BaselineEntry> Load()
        {
            List<BaselineEntry> list = new List<BaselineEntry>();
            try
            {
                if (!File.Exists(FilePath)) return list;
                foreach (string line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#")) continue;
                    string[] p = line.Split('\t');
                    if (p.Length < 7) continue;
                    list.Add(new BaselineEntry
                    {
                        NetKey = p[0], DevKey = p[1], Ip = p[2], Brand = p[3], Label = p[4],
                        IsGateway = p[5] == "1", Approved = p[6]
                    });
                }
            }
            catch (Exception ex) { Logger.LogError("DeviceBaseline.Load", ex); }
            return list;
        }

        public static void Save(List<BaselineEntry> all)
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("# NetKey\tDevKey\tIp\tBrand\tLabel\tIsGateway\tApproved");
                foreach (BaselineEntry e in all)
                {
                    sb.AppendLine(string.Join("\t", new string[]
                    {
                        Clean(e.NetKey), Clean(e.DevKey), Clean(e.Ip), Clean(e.Brand), Clean(e.Label), e.IsGateway ? "1" : "0", Clean(e.Approved)
                    }));
                }
                File.WriteAllText(FilePath, sb.ToString(), new UTF8Encoding(true));
            }
            catch (Exception ex) { Logger.LogError("DeviceBaseline.Save", ex); }
        }

        private static string Clean(string s)
        {
            return (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
        }

        public static List<BaselineEntry> ForNetwork(List<BaselineEntry> all, string netKey)
        {
            List<BaselineEntry> r = new List<BaselineEntry>();
            foreach (BaselineEntry e in all)
                if (string.Equals(e.NetKey, netKey, StringComparison.OrdinalIgnoreCase)) r.Add(e);
            return r;
        }

        /// <summary>Duyệt thiết bị: thêm mới hoặc cập nhật (theo DevKey) trong mạng netKey.</summary>
        public static void Approve(List<BaselineEntry> all, string netKey, IEnumerable<DeviceInfo> devices, string gatewayIp)
        {
            foreach (DeviceInfo d in devices)
            {
                if (d == null) continue;
                string key = d.GetDeviceKey();
                BaselineEntry existing = null;
                foreach (BaselineEntry e in all)
                    if (e.NetKey == netKey && e.DevKey == key) { existing = e; break; }
                if (existing == null)
                {
                    existing = new BaselineEntry { NetKey = netKey, DevKey = key };
                    all.Add(existing);
                }
                existing.Ip = d.IpAddress ?? "";
                existing.Brand = d.Brand ?? "";
                existing.Label = !string.IsNullOrEmpty(d.Note) ? d.Note : (d.Hostname ?? "");
                existing.IsGateway = !string.IsNullOrEmpty(gatewayIp) && d.IpAddress == gatewayIp;
                existing.Approved = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            }
        }

        public static int Clear(List<BaselineEntry> all, string netKey)
        {
            return all.RemoveAll(delegate(BaselineEntry e) { return string.Equals(e.NetKey, netKey, StringComparison.OrdinalIgnoreCase); });
        }

        // ---------- phát hiện ----------
        private static bool IsOnline(DeviceInfo d)
        {
            string s = d.Status ?? "";
            return !(s.IndexOf("Offline", StringComparison.OrdinalIgnoreCase) >= 0 || s.Contains("Mất mạng"));
        }

        /// <summary>
        /// So kết quả quét hiện tại với danh sách chuẩn của mạng đó (baseline phải là của đúng mạng).
        /// Chỉ xét thiết bị đang online. Thiết bị đã duyệt nhưng đổi IP (DHCP) KHÔNG bị coi là lạ.
        /// </summary>
        public static List<RogueFinding> Evaluate(IList<BaselineEntry> baseline, IEnumerable<DeviceInfo> current, string gatewayIp)
        {
            List<RogueFinding> result = new List<RogueFinding>();
            if (baseline == null || baseline.Count == 0 || current == null) return result;

            HashSet<string> knownKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, BaselineEntry> byIp = new Dictionary<string, BaselineEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (BaselineEntry e in baseline)
            {
                knownKeys.Add(e.DevKey);
                if (!string.IsNullOrEmpty(e.Ip)) byIp[e.Ip] = e;
            }

            foreach (DeviceInfo d in current)
            {
                if (d == null || !IsOnline(d)) continue;
                if (knownKeys.Contains(d.GetDeviceKey())) continue;

                BaselineEntry atIp;
                if (byIp.TryGetValue(d.IpAddress ?? "", out atIp) && atIp.IsGateway && d.IpAddress == gatewayIp)
                {
                    result.Add(new RogueFinding
                    {
                        Device = d, Kind = RogueKind.GatewayChanged, Severity = "CRITICAL",
                        Message = "Gateway " + d.IpAddress + " nay có MAC " + d.MacAddress + " (đã duyệt: " + atIp.DevKey.Replace("mac:", "") +
                                  "). Router bị thay hoặc ai đó đang giả mạo ARP — cần kiểm tra ngay."
                    });
                    continue;
                }

                bool randomMac = d.MacAddress != null && d.MacAddress.Length >= 17 && NetworkUtils.IsLocallyAdministeredMac(d.MacAddress);
                if (randomMac)
                {
                    result.Add(new RogueFinding
                    {
                        Device = d, Kind = RogueKind.UnknownRandomMac, Severity = "INFO",
                        Message = "Thiết bị dùng MAC ngẫu nhiên chưa duyệt (thường là điện thoại khách): " + d.IpAddress
                    });
                }
                else
                {
                    result.Add(new RogueFinding
                    {
                        Device = d, Kind = RogueKind.UnknownDevice, Severity = "WARNING",
                        Message = "Thiết bị lạ chưa có trong danh sách chuẩn: " + d.IpAddress + " (" + d.MacAddress + ", " + d.Brand + ")"
                    });
                }
            }
            return result;
        }
    }
}
