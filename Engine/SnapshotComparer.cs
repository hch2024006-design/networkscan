// SnapshotComparer - Logic "So sánh các lần quét" (thuần dữ liệu, KHÔNG phụ thuộc giao diện, KHÔNG quét mạng, KHÔNG sửa lịch sử).
// Nhận diện cùng một thiết bị theo thứ tự: MAC hợp lệ & duy nhất -> hostname (có đối chiếu) -> IP (chỉ khi có bằng chứng thêm).
// Không đủ căn cứ thì xếp vào nhóm "Chưa xác định được thiết bị tương ứng", tuyệt đối không tự ghép.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using HachihiNetworkScanner.Models;

namespace HachihiNetworkScanner.Engine
{
    public enum ChangeKind
    {
        New,         // có ở lần quét mới, không thấy ở lần quét cũ
        Missing,     // có ở lần quét cũ, không thấy ở lần quét mới ("không còn phát hiện", KHÔNG khẳng định đã rời mạng)
        Changed,     // cùng thiết bị nhưng thông tin khác
        Unchanged,   // cùng thiết bị, không khác ở các trường so sánh
        Unmatched    // thiếu/trùng thông tin định danh: không thể kết luận
    }

    /// <summary>Một trường thay đổi (đã diễn giải tiếng Việt).</summary>
    public class FieldChange
    {
        public string Key;        // ip | name | mac | brand | os | status | ports
        public string Label;      // "Địa chỉ IP", "Tên thiết bị"...
        public string OldValue;
        public string NewValue;
    }

    public class DeviceComparison
    {
        public ChangeKind Kind;
        public DeviceInfo Old;    // null nếu thiết bị mới
        public DeviceInfo New;    // null nếu không còn phát hiện
        public List<FieldChange> Changes = new List<FieldChange>();
        public string MatchBasis = "";     // "MAC", "Tên máy", "IP (có đối chiếu)" - cơ sở ghép cặp
        public string Note = "";           // ghi chú/diễn giải thêm (ví dụ IP trước đây thuộc thiết bị khác)
        public string Summary = "";        // diễn giải 1 câu cho người dùng

        public DeviceInfo Any { get { return New ?? Old; } }
    }

    public class SnapshotComparison
    {
        public ScanSnapshot OldSnap, NewSnap;
        public List<DeviceComparison> Items = new List<DeviceComparison>();
        public int NewCount, MissingCount, ChangedCount, UnchangedCount, UnmatchedCount;
        public int OldTotal, NewTotal;
        public List<string> Warnings = new List<string>();       // cảnh báo phạm vi/dữ liệu (hiển thị nổi bật)
        public List<string> Observations = new List<string>();   // diễn giải thông minh (chỉ khi dữ liệu thực tế đáp ứng)
        public string Conclusion = "";
        public bool RangeDiffers;
        /// <summary>false khi hai lần quét dùng chế độ quét khác nhau (Fast/Deep): quét nhanh dò ít cổng hơn nên KHÔNG so sánh danh sách cổng mở (tránh báo sai).</summary>
        public bool PortsComparable = true;
        public bool HasNoChange { get { return NewCount + MissingCount + ChangedCount + UnmatchedCount == 0; } }

        public IEnumerable<DeviceComparison> Of(ChangeKind k) { return Items.Where(i => i.Kind == k); }
    }

    public static class SnapshotComparer
    {
        static readonly Regex PortRe = new Regex(@"(\d{1,5})\s*\(", RegexOptions.Compiled);
        static readonly string[] UnknownValues = { "", "không rõ", "không xác định", "n/a", "--", "xem arp", "unknown", "chưa kết nối cổng" };

        // ================= Kiểm tra trước khi so sánh =================
        /// <summary>Trả về lý do KHÔNG cho so sánh (null = hợp lệ).</summary>
        public static string ValidatePair(ScanSnapshot oldS, ScanSnapshot newS)
        {
            if (oldS == null || newS == null) return "Hãy chọn đủ hai lần quét để so sánh.";
            if (ReferenceEquals(oldS, newS) || (!string.IsNullOrEmpty(oldS.Id) && oldS.Id == newS.Id))
                return "Hai vị trí đang chọn cùng một lần quét. Hãy chọn hai lần quét khác nhau.";
            if (!HasValidData(oldS)) return "Lần quét cũ không có dữ liệu thiết bị hợp lệ nên không thể so sánh.";
            if (!HasValidData(newS)) return "Lần quét mới không có dữ liệu thiết bị hợp lệ nên không thể so sánh.";
            DateTime a, b;
            if (TryParseTime(oldS.Timestamp, out a) && TryParseTime(newS.Timestamp, out b) && a == b && SameSubnet(oldS, newS))
                return "Hai lần quét có cùng thời điểm và cùng dải mạng nên được xem là một bản ghi. Hãy chọn hai lần quét khác nhau.";
            return null;
        }

        public static bool HasValidData(ScanSnapshot s)
        {
            return s != null && s.Devices != null && s.Devices.Count > 0;
        }

        /// <summary>Lần quét không đầy đủ: số thiết bị đã ghi khác số bản ghi thực tế.</summary>
        public static bool IsIncomplete(ScanSnapshot s)
        {
            return s != null && s.Devices != null && s.DeviceCount != s.Devices.Count;
        }

        public static bool SameSubnet(ScanSnapshot a, ScanSnapshot b)
        {
            return string.Equals(NormSubnet(a.Subnet), NormSubnet(b.Subnet), StringComparison.OrdinalIgnoreCase);
        }

        static string NormSubnet(string s) { return (s ?? "").Replace(" ", "").Trim(); }

        public static bool TryParseTime(string text, out DateTime t)
        {
            return DateTime.TryParseExact(text ?? "", new[] { "dd/MM/yyyy HH:mm:ss", "yyyy-MM-dd HH:mm:ss", "dd/MM/yyyy HH:mm" },
                CultureInfo.InvariantCulture, DateTimeStyles.None, out t);
        }

        // ================= Chuẩn hoá =================
        public static string NormalizeMac(string mac)
        {
            if (string.IsNullOrEmpty(mac)) return null;
            string hex = Regex.Replace(mac, @"[^0-9A-Fa-f]", "").ToUpperInvariant();
            if (hex.Length != 12) return null;
            if (hex == "000000000000" || hex == "FFFFFFFFFFFF") return null;
            var sb = new StringBuilder();
            for (int i = 0; i < 12; i += 2) { if (i > 0) sb.Append(':'); sb.Append(hex, i, 2); }
            return sb.ToString();
        }

        static bool IsKnown(string v)
        {
            if (v == null) return false;
            string t = v.Trim().ToLowerInvariant();
            foreach (string u in UnknownValues) if (t == u) return false;
            return true;
        }

        static string NormHost(string h)
        {
            if (!IsKnown(h)) return null;
            string t = h.Trim().ToLowerInvariant();
            int dot = t.IndexOf('.');
            if (dot > 0 && !Regex.IsMatch(t, @"^\d+\.\d+\.\d+\.\d+$")) t = t.Substring(0, dot);   // bỏ hậu tố miền (pc.local -> pc)
            return t.Length == 0 ? null : t;
        }

        static string NormIp(string ip) { return (ip ?? "").Trim(); }

        public static SortedSet<int> ParsePorts(string openPorts)
        {
            var set = new SortedSet<int>();
            foreach (Match m in PortRe.Matches(openPorts ?? ""))
            {
                int p;
                if (int.TryParse(m.Groups[1].Value, out p) && p >= 1 && p <= 65535) set.Add(p);
            }
            return set;
        }

        /// <summary>Có dữ liệu cổng đáng tin không ("Chưa kết nối cổng" = chưa đo được, không phải "không có cổng").</summary>
        static bool HasPortData(DeviceInfo d)
        {
            string p = d.OpenPorts ?? "";
            if (p.Trim().Length == 0) return false;
            if (p.IndexOf("Chưa kết nối", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            return true;
        }

        public static bool IsOnline(string status)
        {
            // Cùng quy tắc với báo cáo quản trị / thẻ KPI
            return !string.IsNullOrEmpty(status) &&
                   (status.StartsWith("Online", StringComparison.OrdinalIgnoreCase) || status.Contains("Trực tuyến") ||
                    (!status.Contains("Offline") && !status.Contains("Mất mạng")));
        }

        // ================= Nhận diện =================
        class Rec
        {
            public DeviceInfo D;
            public string Mac;          // MAC hợp lệ (đã chuẩn hoá) hoặc null
            public bool MacUnique;      // MAC hợp lệ và không trùng với thiết bị khác cùng lần quét
            public string Host;         // hostname chuẩn hoá hoặc null
            public bool HostUnique;
            public string Ip;
            public bool Used;
        }

        static List<Rec> Index(ScanSnapshot s)
        {
            var recs = new List<Rec>();
            var seenExact = new HashSet<string>(StringComparer.Ordinal);
            foreach (DeviceInfo d in s.Devices)
            {
                if (d == null) continue;
                var r = new Rec { D = d, Mac = NormalizeMac(d.MacAddress), Host = NormHost(d.Hostname), Ip = NormIp(d.IpAddress) };
                // Bản ghi lặp hoàn toàn (cùng MAC + IP, hoặc cùng IP khi không có MAC) -> chỉ giữ một
                string exact = (r.Mac ?? "-") + "|" + r.Ip + (r.Mac == null ? "|" + (r.Host ?? "") : "");
                if (!seenExact.Add(exact)) continue;
                recs.Add(r);
            }
            var macCount = new Dictionary<string, int>(StringComparer.Ordinal);
            var hostCount = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (Rec r in recs)
            {
                if (r.Mac != null) macCount[r.Mac] = macCount.ContainsKey(r.Mac) ? macCount[r.Mac] + 1 : 1;
                if (r.Host != null) hostCount[r.Host] = hostCount.ContainsKey(r.Host) ? hostCount[r.Host] + 1 : 1;
            }
            foreach (Rec r in recs)
            {
                r.MacUnique = r.Mac != null && macCount[r.Mac] == 1;
                r.HostUnique = r.Host != null && hostCount[r.Host] == 1;
            }
            return recs;
        }

        // ================= So sánh =================
        public static SnapshotComparison Compare(ScanSnapshot oldS, ScanSnapshot newS)
        {
            string invalid = ValidatePair(oldS, newS);
            if (invalid != null) throw new ArgumentException(invalid);

            var res = new SnapshotComparison { OldSnap = oldS, NewSnap = newS };
            List<Rec> olds = Index(oldS), news = Index(newS);
            res.OldTotal = olds.Count; res.NewTotal = news.Count;

            // --- Cảnh báo phạm vi / dữ liệu ---
            res.RangeDiffers = !SameSubnet(oldS, newS);
            if (res.RangeDiffers)
                res.Warnings.Add("Hai lần quét thuộc hai dải mạng khác nhau (" + ShowSubnet(oldS.Subnet) + " và " + ShowSubnet(newS.Subnet) +
                                 "). Kết quả có thể không phản ánh thay đổi thực tế của cùng một mạng.");
            string mo = (oldS.Mode ?? "").Trim(), mn = (newS.Mode ?? "").Trim();
            if (mo.Length > 0 && mn.Length > 0 && !string.Equals(mo, mn, StringComparison.OrdinalIgnoreCase))
            {
                res.PortsComparable = false;
                res.Warnings.Add("Hai lần quét dùng chế độ quét khác nhau (" + mo + " và " + mn + ") nên danh sách cổng đang mở không được so sánh, để tránh báo thay đổi sai.");
            }
            if (IsIncomplete(oldS)) res.Warnings.Add("Dữ liệu lần quét cũ không đầy đủ (ghi nhận " + oldS.DeviceCount + " thiết bị nhưng chỉ đọc được " + oldS.Devices.Count + " bản ghi).");
            if (IsIncomplete(newS)) res.Warnings.Add("Dữ liệu lần quét mới không đầy đủ (ghi nhận " + newS.DeviceCount + " thiết bị nhưng chỉ đọc được " + newS.Devices.Count + " bản ghi).");
            DateTime ta, tb;
            if (TryParseTime(oldS.Timestamp, out ta) && TryParseTime(newS.Timestamp, out tb) && ta > tb)
                res.Warnings.Add("Lần quét \"cũ\" đang có thời điểm MỚI hơn lần quét \"mới\". Kết quả được hiểu theo chiều bạn đã chọn.");

            // --- Pass 1: MAC hợp lệ & duy nhất ở cả hai phía ---
            var newByMac = new Dictionary<string, Rec>(StringComparer.Ordinal);
            foreach (Rec n in news) if (n.MacUnique) newByMac[n.Mac] = n;
            foreach (Rec o in olds)
            {
                Rec n;
                if (o.MacUnique && newByMac.TryGetValue(o.Mac, out n) && !n.Used)
                {
                    o.Used = true; n.Used = true;
                    res.Items.Add(Pair(o, n, "MAC"));
                }
            }

            // --- Pass 2: tên máy (hostname) duy nhất + không mâu thuẫn MAC + có đối chiếu thêm ---
            var newByHost = new Dictionary<string, Rec>(StringComparer.Ordinal);
            foreach (Rec n in news) if (!n.Used && n.HostUnique) newByHost[n.Host] = n;
            foreach (Rec o in olds)
            {
                if (o.Used || !o.HostUnique) continue;
                Rec n;
                if (!newByHost.TryGetValue(o.Host, out n) || n.Used) continue;
                if (MacConflict(o, n)) continue;
                if (!Corroborated(o.D, n.D, true)) continue;
                o.Used = true; n.Used = true;
                res.Items.Add(Pair(o, n, "Tên máy"));
            }

            // --- Pass 3: IP, chỉ khi không mâu thuẫn MAC/tên và có bằng chứng khác trùng khớp ---
            var newByIp = new Dictionary<string, List<Rec>>(StringComparer.Ordinal);
            foreach (Rec n in news)
            {
                if (n.Used || n.Ip.Length == 0) continue;
                List<Rec> l; if (!newByIp.TryGetValue(n.Ip, out l)) { l = new List<Rec>(); newByIp[n.Ip] = l; }
                l.Add(n);
            }
            foreach (Rec o in olds)
            {
                if (o.Used || o.Ip.Length == 0) continue;
                List<Rec> cands;
                if (!newByIp.TryGetValue(o.Ip, out cands)) continue;
                var ok = cands.Where(n => !n.Used && !HostConflict(o, n) &&
                    ((!MacConflict(o, n) && Corroborated(o.D, n.D, false)) ||                    // bằng chứng phải KHÁC IP
                     (o.Mac != null && o.Mac == n.Mac && (!o.MacUnique || !n.MacUnique)))).ToList(); // MAC dùng chung (vd. proxy-ARP): MAC trùng + IP trùng
                if (ok.Count != 1) continue;   // 0 = không đủ căn cứ, >1 = mơ hồ
                o.Used = true; ok[0].Used = true;
                res.Items.Add(Pair(o, ok[0], o.Mac != null && o.Mac == ok[0].Mac && (!o.MacUnique || !ok[0].MacUnique) ? "IP (MAC dùng chung)" : "IP (có đối chiếu thêm)"));
            }

            // --- Phần còn lại: mới / không còn phát hiện / chưa xác định ---
            var oldIpOwner = new Dictionary<string, Rec>(StringComparer.Ordinal);
            foreach (Rec o in olds) if (o.Ip.Length > 0 && !oldIpOwner.ContainsKey(o.Ip)) oldIpOwner[o.Ip] = o;
            var newIpOwner = new Dictionary<string, Rec>(StringComparer.Ordinal);
            foreach (Rec n in news) if (n.Ip.Length > 0 && !newIpOwner.ContainsKey(n.Ip)) newIpOwner[n.Ip] = n;

            // Tên máy còn sót ở mỗi phía: nếu cùng một tên mà không ghép được thì không đủ căn cứ để kết luận
            var oldLeftHost = new Dictionary<string, Rec>(StringComparer.Ordinal);
            foreach (Rec o in olds) if (!o.Used && o.Host != null && !oldLeftHost.ContainsKey(o.Host)) oldLeftHost[o.Host] = o;
            var newLeftHost = new Dictionary<string, Rec>(StringComparer.Ordinal);
            foreach (Rec n in news) if (!n.Used && n.Host != null && !newLeftHost.ContainsKey(n.Host)) newLeftHost[n.Host] = n;

            var oldMacs = new HashSet<string>(olds.Where(x => x.Mac != null).Select(x => x.Mac), StringComparer.Ordinal);
            var newMacs = new HashSet<string>(news.Where(x => x.Mac != null).Select(x => x.Mac), StringComparer.Ordinal);

            foreach (Rec n in news.Where(x => !x.Used))
            {
                var it = new DeviceComparison { New = n.D };
                Rec sameName = null;
                if (n.Host != null) oldLeftHost.TryGetValue(n.Host, out sameName);
                bool macDiffers = sameName != null && sameName.Mac != null && n.Mac != null && sameName.Mac != n.Mac;
                Rec ipPeer; bool ambiguousIp = n.Ip.Length > 0 && oldIpOwner.TryGetValue(n.Ip, out ipPeer) && !ipPeer.Used && !Identifiable(ipPeer) && !MacConflict(ipPeer, n);
                if (!ambiguousIp && Identifiable(n) && !(n.Mac != null && oldMacs.Contains(n.Mac)) && (sameName == null || (macDiffers && n.MacUnique && sameName.MacUnique)))
                {
                    it.Kind = ChangeKind.New;
                    it.Summary = "Thiết bị này có ở lần quét mới nhưng không thấy ở lần quét cũ.";
                    Rec prev;
                    if (macDiffers)
                        it.Note = "Có thiết bị cùng tên máy ở lần quét cũ nhưng MAC khác (" + sameName.Mac + "); có thể đã thay card mạng nên không được tự ghép.";
                    else if (n.Ip.Length > 0 && oldIpOwner.TryGetValue(n.Ip, out prev) && prev.Mac != null && n.Mac != null && prev.Mac != n.Mac)
                        it.Note = "Địa chỉ IP " + n.Ip + " ở lần quét cũ thuộc về thiết bị khác (MAC " + prev.Mac + "), nên không được ghép chung.";
                }
                else
                {
                    it.Kind = ChangeKind.Unmatched;
                    it.Summary = "Chưa xác định được thiết bị tương ứng ở lần quét cũ (thiếu hoặc trùng thông tin định danh như MAC / tên máy).";
                }
                res.Items.Add(it);
            }
            foreach (Rec o in olds.Where(x => !x.Used))
            {
                var it = new DeviceComparison { Old = o.D };
                Rec sameNameN = null;
                if (o.Host != null) newLeftHost.TryGetValue(o.Host, out sameNameN);
                bool macDiffersO = sameNameN != null && sameNameN.Mac != null && o.Mac != null && sameNameN.Mac != o.Mac;
                Rec ipPeerN; bool ambiguousIpO = o.Ip.Length > 0 && newIpOwner.TryGetValue(o.Ip, out ipPeerN) && !ipPeerN.Used && !Identifiable(ipPeerN) && !MacConflict(o, ipPeerN);
                if (!ambiguousIpO && Identifiable(o) && !(o.Mac != null && newMacs.Contains(o.Mac)) && (sameNameN == null || (macDiffersO && o.MacUnique && sameNameN.MacUnique)))
                {
                    it.Kind = ChangeKind.Missing;
                    it.Summary = "Thiết bị này có ở lần quét cũ nhưng không thấy ở lần quét mới. Có thể thiết bị đang tắt, không phản hồi lúc quét hoặc đã rời mạng.";
                    Rec cur;
                    if (macDiffersO)
                        it.Note = "Có thiết bị cùng tên máy ở lần quét mới nhưng MAC khác (" + sameNameN.Mac + "); có thể đã thay card mạng nên không được tự ghép.";
                    else if (o.Ip.Length > 0 && newIpOwner.TryGetValue(o.Ip, out cur) && cur.Mac != null && o.Mac != null && cur.Mac != o.Mac)
                        it.Note = "Địa chỉ IP " + o.Ip + " ở lần quét mới đang thuộc về thiết bị khác (MAC " + cur.Mac + ").";
                }
                else
                {
                    it.Kind = ChangeKind.Unmatched;
                    it.Summary = "Chưa xác định được thiết bị tương ứng ở lần quét mới (thiếu hoặc trùng thông tin định danh như MAC / tên máy).";
                }
                res.Items.Add(it);
            }

            if (!res.PortsComparable)
                foreach (DeviceComparison it in res.Items)
                    if (it.Changes.RemoveAll(c => c.Key == "ports") > 0 && it.Old != null && it.New != null)
                    {
                        it.Kind = it.Changes.Count > 0 ? ChangeKind.Changed : ChangeKind.Unchanged;
                        it.Summary = it.Changes.Count > 0 ? DescribeChanges(it) : "Thiết bị được nhận diện ở cả hai lần quét và không có thay đổi ở các thông tin được so sánh.";
                    }

            foreach (DeviceComparison it in res.Items)
            {
                switch (it.Kind)
                {
                    case ChangeKind.New: res.NewCount++; break;
                    case ChangeKind.Missing: res.MissingCount++; break;
                    case ChangeKind.Changed: res.ChangedCount++; break;
                    case ChangeKind.Unchanged: res.UnchangedCount++; break;
                    default: res.UnmatchedCount++; break;
                }
            }
            if (res.UnmatchedCount > 0)
                res.Warnings.Add(res.UnmatchedCount + " thiết bị thiếu hoặc trùng thông tin định danh nên chưa xác định được thiết bị tương ứng. Ứng dụng không tự ghép - bạn nên kiểm tra thủ công.");

            BuildObservations(res);
            res.Conclusion = BuildConclusion(res);
            return res;
        }

        static string ShowSubnet(string s) { return string.IsNullOrWhiteSpace(s) ? "không rõ" : s.Trim(); }

        // Có đủ căn cứ để biết đây là một thiết bị cụ thể: MAC hợp lệ duy nhất, hoặc tên máy duy nhất
        static bool Identifiable(Rec r) { return r.MacUnique || r.HostUnique; }

        // Hai MAC hợp lệ khác nhau -> chắc chắn là hai thiết bị khác. MAC trùng lặp trong cùng lần quét cũng không đủ tin cậy.
        static bool MacConflict(Rec o, Rec n)
        {
            if (o.Mac != null && n.Mac != null) return o.Mac != n.Mac || !o.MacUnique || !n.MacUnique;
            return false;
        }

        static bool HostConflict(Rec o, Rec n)
        {
            return o.Host != null && n.Host != null && o.Host != n.Host;
        }

        // Bằng chứng khớp thêm: cùng IP (chỉ tính khi ipCounts), hoặc cùng hãng (đã biết), hoặc cùng loại thiết bị cụ thể
        static bool Corroborated(DeviceInfo a, DeviceInfo b, bool ipCounts)
        {
            if (ipCounts && NormIp(a.IpAddress).Length > 0 && NormIp(a.IpAddress) == NormIp(b.IpAddress)) return true;
            if (IsKnown(a.Brand) && IsKnown(b.Brand) && string.Equals(a.Brand.Trim(), b.Brand.Trim(), StringComparison.OrdinalIgnoreCase)) return true;
            if (IsKnown(a.DeviceType) && IsKnown(b.DeviceType) && !a.DeviceType.Contains("Khác") && !b.DeviceType.Contains("Khác") &&
                string.Equals(a.DeviceType.Trim(), b.DeviceType.Trim(), StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        // ================= So sánh trường của một cặp =================
        static DeviceComparison Pair(Rec o, Rec n, string basis)
        {
            var it = new DeviceComparison { Old = o.D, New = n.D, MatchBasis = basis };
            DeviceInfo a = o.D, b = n.D;

            if (NormIp(a.IpAddress) != NormIp(b.IpAddress))
                it.Changes.Add(new FieldChange { Key = "ip", Label = "Địa chỉ IP", OldValue = a.IpAddress, NewValue = b.IpAddress });
            if (IsKnown(a.Hostname) && IsKnown(b.Hostname) && !string.Equals(a.Hostname.Trim(), b.Hostname.Trim(), StringComparison.OrdinalIgnoreCase))
                it.Changes.Add(new FieldChange { Key = "name", Label = "Tên thiết bị", OldValue = a.Hostname.Trim(), NewValue = b.Hostname.Trim() });
            if (o.Mac != null && n.Mac != null && o.Mac != n.Mac)
                it.Changes.Add(new FieldChange { Key = "mac", Label = "Địa chỉ MAC", OldValue = o.Mac, NewValue = n.Mac });
            if (IsKnown(a.Brand) && IsKnown(b.Brand) && !string.Equals(a.Brand.Trim(), b.Brand.Trim(), StringComparison.OrdinalIgnoreCase))
                it.Changes.Add(new FieldChange { Key = "brand", Label = "Nhà sản xuất", OldValue = a.Brand.Trim(), NewValue = b.Brand.Trim() });
            if (IsKnown(a.OperatingSystem) && IsKnown(b.OperatingSystem) && !string.Equals(a.OperatingSystem.Trim(), b.OperatingSystem.Trim(), StringComparison.OrdinalIgnoreCase))
                it.Changes.Add(new FieldChange { Key = "os", Label = "Hệ điều hành", OldValue = a.OperatingSystem.Trim(), NewValue = b.OperatingSystem.Trim() });
            if (!string.IsNullOrWhiteSpace(a.Status) && !string.IsNullOrWhiteSpace(b.Status) && IsOnline(a.Status) != IsOnline(b.Status))
                it.Changes.Add(new FieldChange { Key = "status", Label = "Trạng thái", OldValue = IsOnline(a.Status) ? "Online" : "Offline", NewValue = IsOnline(b.Status) ? "Online" : "Offline" });
            if (HasPortData(a) && HasPortData(b))
            {
                SortedSet<int> pa = ParsePorts(a.OpenPorts), pb = ParsePorts(b.OpenPorts);
                if (!pa.SetEquals(pb))
                    it.Changes.Add(new FieldChange { Key = "ports", Label = "Cổng đang mở", OldValue = PortText(pa), NewValue = PortText(pb) });
            }

            it.Kind = it.Changes.Count > 0 ? ChangeKind.Changed : ChangeKind.Unchanged;
            it.Summary = it.Changes.Count > 0 ? DescribeChanges(it) : "Thiết bị được nhận diện ở cả hai lần quét và không có thay đổi ở các thông tin được so sánh.";
            return it;
        }

        static string PortText(SortedSet<int> p) { return p.Count == 0 ? "Không có cổng mở" : string.Join(", ", p.Select(x => x.ToString()).ToArray()); }

        static string DescribeChanges(DeviceComparison it)
        {
            var parts = new List<string>();
            foreach (FieldChange c in it.Changes)
            {
                switch (c.Key)
                {
                    case "name": parts.Add("tên máy"); break;
                    case "ip": parts.Add("địa chỉ IP"); break;
                    case "mac": parts.Add("địa chỉ MAC"); break;
                    case "brand": parts.Add("nhà sản xuất"); break;
                    case "os": parts.Add("hệ điều hành"); break;
                    case "status": parts.Add("trạng thái online"); break;
                    case "ports": parts.Add("danh sách cổng đang mở"); break;
                }
            }
            return "Thiết bị vẫn được nhận diện, nhưng đã thay đổi " + JoinVi(parts) + ".";
        }

        static string JoinVi(List<string> parts)
        {
            if (parts.Count == 0) return "";
            if (parts.Count == 1) return parts[0];
            return string.Join(", ", parts.Take(parts.Count - 1).ToArray()) + " và " + parts[parts.Count - 1];
        }

        // ================= Diễn giải =================
        static void BuildObservations(SnapshotComparison r)
        {
            if (r.NewCount > 0) r.Observations.Add("Có thiết bị mới xuất hiện trong mạng.");
            if (r.MissingCount > 0) r.Observations.Add("Một số thiết bị không còn được phát hiện trong lần quét mới (có thể chỉ đang tắt hoặc không phản hồi lúc quét).");
            int ipCh = r.Of(ChangeKind.Changed).Count(i => i.Changes.Any(c => c.Key == "ip"));
            if (ipCh == 1) r.Observations.Add("Một thiết bị đã đổi địa chỉ IP.");
            else if (ipCh > 1) r.Observations.Add(ipCh + " thiết bị đã đổi địa chỉ IP.");
            int nameCh = r.Of(ChangeKind.Changed).Count(i => i.Changes.Any(c => c.Key == "name"));
            if (nameCh > 0) r.Observations.Add(nameCh == 1 ? "Một thiết bị đã đổi tên máy." : nameCh + " thiết bị đã đổi tên máy.");
            int portCh = r.Of(ChangeKind.Changed).Count(i => i.Changes.Any(c => c.Key == "ports"));
            if (portCh > 0) r.Observations.Add("Có thiết bị thay đổi danh sách cổng đang mở (chỉ là thay đổi kỹ thuật giữa hai lần quét, cần xem xét nếu không có chủ đích).");
            if (r.HasNoChange) r.Observations.Add("Không phát hiện thay đổi đáng chú ý.");
        }

        static string BuildConclusion(SnapshotComparison r)
        {
            if (r.HasNoChange)
                return "Không phát hiện thay đổi giữa hai lần quét. Cả " + r.UnchangedCount + " thiết bị đều giữ nguyên các thông tin được so sánh.";

            var sb = new StringBuilder();
            int diff = r.NewTotal - r.OldTotal;
            if (diff > 0) sb.Append("Lần quét mới phát hiện nhiều hơn " + diff + " thiết bị so với lần trước. ");
            else if (diff < 0) sb.Append("Lần quét mới phát hiện ít hơn " + (-diff) + " thiết bị so với lần trước. ");
            else sb.Append("Số thiết bị phát hiện giữa hai lần quét bằng nhau (" + r.NewTotal + "). ");

            var parts = new List<string>();
            if (r.NewCount > 0) parts.Add(r.NewCount + " thiết bị mới xuất hiện");
            if (r.MissingCount > 0) parts.Add(r.MissingCount + " thiết bị không còn được phát hiện");
            if (r.ChangedCount > 0) parts.Add(r.ChangedCount + " thiết bị có thay đổi thông tin");
            if (r.UnmatchedCount > 0) parts.Add(r.UnmatchedCount + " thiết bị chưa xác định được thiết bị tương ứng");
            if (parts.Count > 0) sb.Append("Có " + JoinVi(parts) + ". ");

            var todo = new List<string>();
            if (r.NewCount > 0) todo.Add("các thiết bị mới");
            if (r.ChangedCount > 0) todo.Add("các thay đổi bất thường");
            if (r.UnmatchedCount > 0) todo.Add("các thiết bị chưa xác định");
            if (todo.Count > 0) sb.Append("Bạn nên kiểm tra " + JoinVi(todo) + ".");
            else if (r.MissingCount > 0) sb.Append("Hãy kiểm tra xem các thiết bị đó có chủ ý tắt hay không.");
            return sb.ToString().Trim();
        }

        // ================= Tìm kiếm / sắp xếp (dùng cho giao diện) =================
        public static bool Matches(DeviceComparison it, string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return true;
            string q = query.Trim().ToLowerInvariant();
            string qMac = Regex.Replace(q, @"[^0-9a-f]", "");
            foreach (DeviceInfo d in new[] { it.Old, it.New })
            {
                if (d == null) continue;
                if ((d.Hostname ?? "").ToLowerInvariant().Contains(q)) return true;
                if ((d.IpAddress ?? "").Contains(q)) return true;
                if ((d.Brand ?? "").ToLowerInvariant().Contains(q)) return true;
                string mac = Regex.Replace((d.MacAddress ?? "").ToLowerInvariant(), @"[^0-9a-f]", "");
                if (qMac.Length >= 2 && mac.Contains(qMac)) return true;
            }
            return false;
        }

        /// <summary>Mức độ quan tâm khi sắp xếp "theo mức độ thay đổi": thay đổi nhiều trường/ cổng/ thiết bị mới lên trước.</summary>
        public static int Severity(DeviceComparison it)
        {
            switch (it.Kind)
            {
                case ChangeKind.New: return 100;
                case ChangeKind.Unmatched: return 90;
                case ChangeKind.Changed: return 50 + it.Changes.Count * 5 + (it.Changes.Any(c => c.Key == "ports") ? 10 : 0);
                case ChangeKind.Missing: return 40;
                default: return 0;
            }
        }
    }
}
