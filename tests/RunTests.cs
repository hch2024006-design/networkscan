// Bộ kiểm thử không cần NUnit: biên dịch cùng các file nguồn Core/Models rồi chạy (xem tests\run-tests.bat).
// Thoát mã 1 nếu có test hỏng.
#if HACHIHI_TESTS
using System;
using System.Collections.Generic;
using System.Linq;
using HachihiNetworkScanner.Core;
using HachihiNetworkScanner.Engine;
using HachihiNetworkScanner.Models;

static class RunTests
{
    static int passed, failed;

    static void Check(bool ok, string name)
    {
        if (ok) { passed++; return; }
        failed++;
        Console.WriteLine("  [FAIL] " + name);
    }

    static void Eq<T>(T expected, T actual, string name)
    {
        bool ok = EqualityComparer<T>.Default.Equals(expected, actual);
        if (!ok) name += "  (mong đợi: " + expected + ", thực tế: " + actual + ")";
        Check(ok, name);
    }

    static void Near(double expected, double actual, double tol, string name)
    {
        bool ok = Math.Abs(expected - actual) <= tol;
        if (!ok) name += "  (mong đợi ≈ " + expected + ", thực tế: " + actual + ")";
        Check(ok, name);
    }

    static int Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Section("Subnet / CIDR", SubnetTests);
        Section("Speed trung bình cắt", SpeedTests);
        Section("Suy đoán hãng (MAC ngẫu nhiên)", VendorTests);
        Section("Danh sách chuẩn / thiết bị lạ", BaselineTests);
        Section("Hồi quy bản vá V1 (BUG-10, BUG-12)", PatchV1Tests);
        Section("So sánh các lần quét (SnapshotComparer)", CompareTests);
        Section("So sánh: chế độ quét / định danh mơ hồ", CompareEdgeTests);
        Section("CSV báo cáo quản trị (Slack)", CsvTests);

        Console.WriteLine();
        Console.WriteLine("Kết quả: " + passed + " đạt, " + failed + " hỏng.");
        return failed == 0 ? 0 : 1;
    }

    static void Section(string name, Action a)
    {
        Console.WriteLine("== " + name);
        try { a(); }
        catch (Exception ex) { failed++; Console.WriteLine("  [LỖI NGOẠI LỆ] " + ex); }
    }

    // ---------------------------------------------------------------------
    // So sánh các lần quét: tiêu chí nghiệm thu 3-12 trong đặc tả
    static DeviceInfo Dev(string ip, string mac, string host, string ports)
    {
        return new DeviceInfo { IpAddress = ip, MacAddress = mac, Hostname = host, OpenPorts = ports ?? "Không có cổng mở" };
    }

    static ScanSnapshot Snap(string ts, string subnet, params DeviceInfo[] d)
    {
        return new ScanSnapshot { Id = Guid.NewGuid().ToString().Substring(0, 8), Timestamp = ts, Subnet = subnet, DeviceCount = d.Length, Devices = d.ToList() };
    }

    static void CompareEdgeTests()
    {
        // Fast vs Deep: không so sánh danh sách cổng (quét nhanh dò ít cổng hơn)
        var fo = Snap("02/12/2026 09:00:00", "192.168.1.", Dev("192.168.1.5", "AA:BB:CC:00:00:05", "SRV", "80 (HTTP)")); fo.Mode = "Fast";
        var fn = Snap("03/12/2026 09:00:00", "192.168.1.", Dev("192.168.1.5", "AA:BB:CC:00:00:05", "SRV", "80 (HTTP), 3389 (RDP)")); fn.Mode = "Deep";
        var rm = SnapshotComparer.Compare(fo, fn);
        Check(!rm.PortsComparable && rm.ChangedCount == 0 && rm.UnchangedCount == 1 && rm.Warnings.Count > 0, "khác chế độ quét -> không báo đổi cổng, có cảnh báo");
        fn.Mode = "Fast";
        Check(SnapshotComparer.Compare(fo, fn).ChangedCount == 1, "cùng chế độ -> vẫn báo đổi cổng");

        // Cùng IP, chỉ một bên có MAC -> chưa xác định (không kết luận mới/mất)
        var r5 = SnapshotComparer.Compare(Snap("02/12/2026 09:00:00", "192.168.1.", Dev("192.168.1.80", "AA:BB:CC:00:00:01", null, null)),
                                          Snap("03/12/2026 09:00:00", "192.168.1.", Dev("192.168.1.80", null, null, null)));
        Check(r5.UnmatchedCount == 2 && r5.NewCount == 0 && r5.MissingCount == 0, "thiếu MAC một bên -> chưa xác định, không báo mới/mất");

        // MAC dùng chung (hai thiết bị cùng MAC) nhưng IP giữ nguyên -> ghép theo IP
        var r7 = SnapshotComparer.Compare(
            Snap("02/12/2026 09:00:00", "192.168.1.", Dev("192.168.1.2", "AA:BB:CC:00:00:01", null, null), Dev("192.168.1.3", "AA:BB:CC:00:00:01", null, null)),
            Snap("03/12/2026 09:00:00", "192.168.1.", Dev("192.168.1.2", "AA:BB:CC:00:00:01", null, null), Dev("192.168.1.3", "AA:BB:CC:00:00:01", null, null)));
        Check(r7.UnchangedCount == 2 && r7.UnmatchedCount == 0, "MAC dùng chung + IP giữ nguyên -> ghép theo IP");

        // Không MAC, cùng tên, đổi IP -> thận trọng: chưa xác định
        var r6 = SnapshotComparer.Compare(Snap("02/12/2026 09:00:00", "192.168.1.", Dev("192.168.1.90", null, "NAS-01", null)),
                                          Snap("03/12/2026 09:00:00", "192.168.1.", Dev("192.168.1.91", null, "NAS-01", null)));
        Check(r6.UnmatchedCount == 2, "chỉ trùng tên, đổi IP -> chưa xác định (thận trọng)");
    }

    static void CsvTests()
    {
        var devs = new List<DeviceInfo>
        {
            new DeviceInfo { IpAddress = "192.168.1.2", MacAddress = "AA:BB:CC:11:22:33", Hostname = "PC", Brand = "Dell", OpenPorts = "80 (HTTP), 3389 (RDP)", Stt = 1 },
            new DeviceInfo { IpAddress = "192.168.1.3", MacAddress = "AA:BB:CC:11:22:34", Hostname = "=cmd|calc", Brand = "HP", OpenPorts = "Không có cổng mở", Stt = 2 }
        };
        string dev = AdminCsv.DevicesCsv(devs);
        Check(dev.StartsWith("STT,TrangThai,IP,MAC,Hang,LoaiThietBi,HDH,CongMo,WebTitle,Hostname,PingMs,GhiChu"), "CSV thiết bị giữ nguyên cột như xuất CSV hiện có");
        Check(dev.Contains("\"'=cmd|calc\""), "chặn CSV injection");
        Eq("\"a\"\"b\"", AdminCsv.Q("a\"b"), "nhân đôi dấu nháy kép");
        var files = AdminCsv.BuildAttachments(devs, new DateTime(2026, 12, 3, 13, 30, 0));
        Check(files.Count >= 2 && files.All(f => f.Rows > 0), "không có tệp rỗng");
        Check(files.Select(f => f.Name).Distinct().Count() == files.Count, "không trùng tên tệp");
        Eq("network_devices_20261203_1330.csv", files[0].Name, "tên tệp có thời gian xuất");
        Check(files.All(f => f.Content[0] == 0xEF && f.Content[1] == 0xBB && f.Content[2] == 0xBF), "CSV là UTF-8 có BOM");
        var noPorts = new List<DeviceInfo> { new DeviceInfo { IpAddress = "192.168.1.9", MacAddress = "AA:BB:CC:11:22:35", Hostname = "X", Brand = "HP", OpenPorts = "Không có cổng mở", Stt = 1 } };
        Check(AdminCsv.BuildAttachments(noPorts, DateTime.Now).All(f => f.Rows > 0), "không gửi tệp rỗng");
        Eq(0, AdminCsv.BuildAttachments(new List<DeviceInfo>(), DateTime.Now).Count, "không có thiết bị -> không có tệp CSV");
        string txt = System.Text.Encoding.UTF8.GetString(files[0].Content).ToLowerInvariant();
        Check(!txt.Contains("xoxb") && !txt.Contains("token"), "CSV không chứa token");
    }

    static void CompareTests()
    {
        var o = Snap("02/12/2026 09:00:00", "192.168.1.",
            Dev("192.168.1.20", "AA:BB:CC:11:22:33", "PC-KETOAN", "80 (HTTP)"),
            Dev("192.168.1.30", "AA:BB:CC:11:22:44", "MAYIN", null),
            Dev("192.168.1.40", "AA:BB:CC:11:22:55", "CU", null));
        var n = Snap("03/12/2026 09:00:00", "192.168.1.",
            Dev("192.168.1.25", "aa-bb-cc-11-22-33", "PC-KETOAN-02", "80 (HTTP), 3389 (RDP)"),
            Dev("192.168.1.30", "AA:BB:CC:11:22:44", "MAYIN", null),
            Dev("192.168.1.70", "AA:BB:CC:11:22:77", "MOI", null));
        SnapshotComparison r = SnapshotComparer.Compare(o, n);
        Eq(1, r.NewCount, "#3 thiết bị mới");
        Eq(1, r.MissingCount, "#4 không còn phát hiện");
        Eq(1, r.ChangedCount, "#5 đổi IP nhưng MAC không đổi = cùng thiết bị, có thay đổi");
        Eq(1, r.UnchangedCount, "không thay đổi");
        DeviceComparison ch = r.Items.First(x => x.Kind == ChangeKind.Changed);
        Check(ch.Changes.Any(c => c.Key == "ip" && c.OldValue == "192.168.1.20" && c.NewValue == "192.168.1.25"), "#5 ghi nhận IP cũ/mới");
        Check(ch.Changes.Any(c => c.Key == "name" && c.OldValue == "PC-KETOAN" && c.NewValue == "PC-KETOAN-02"), "#7 tên cũ/mới");
        Check(ch.Changes.Any(c => c.Key == "ports"), "#8 cổng mở thay đổi");
        Check(r.Conclusion.Length > 0 && r.Items.All(i => (i.Summary ?? "").IndexOf("đã xóa", StringComparison.OrdinalIgnoreCase) < 0 && (i.Summary ?? "").IndexOf("đã mất", StringComparison.OrdinalIgnoreCase) < 0), "không dùng từ 'đã xóa/đã mất'");

        var r2 = SnapshotComparer.Compare(Snap("02/12/2026 09:00:00", "192.168.1.", Dev("192.168.1.60", "AA:BB:CC:00:00:01", "X", null)),
                                          Snap("03/12/2026 09:00:00", "192.168.1.", Dev("192.168.1.60", "AA:BB:CC:00:00:02", "Y", null)));
        Check(r2.ChangedCount == 0 && r2.UnchangedCount == 0 && r2.NewCount == 1 && r2.MissingCount == 1, "#6 cùng IP khác MAC không ghép nhầm");

        var r3 = SnapshotComparer.Compare(Snap("02/12/2026 09:00:00", "192.168.1.", Dev("192.168.1.80", "Không rõ", "Không xác định", null)),
                                          Snap("03/12/2026 09:00:00", "192.168.1.", Dev("192.168.1.81", "Không rõ", "Không xác định", null)));
        Check(r3.UnmatchedCount == 2 && r3.NewCount == 0 && r3.MissingCount == 0, "#9 thiếu định danh -> chưa xác định");

        var r4 = SnapshotComparer.Compare(Snap("02/12/2026 09:00:00", "192.168.1.", Dev("192.168.1.30", "AA:BB:CC:11:22:44", "A", null)),
                                          Snap("03/12/2026 09:00:00", "192.168.1.", Dev("192.168.1.30", "AA:BB:CC:11:22:44", "A", null)));
        Check(r4.HasNoChange && r4.Conclusion.Length > 0, "#10 không thay đổi có kết luận");

        var r5 = SnapshotComparer.Compare(Snap("02/12/2026 09:00:00", "192.168.1.", Dev("192.168.1.30", "AA:BB:CC:11:22:44", "A", null)),
                                          Snap("03/12/2026 09:00:00", "10.0.0.", Dev("10.0.0.30", "AA:BB:CC:11:22:44", "A", null)));
        Check(r5.RangeDiffers && r5.Warnings.Count > 0, "#11 khác dải mạng -> cảnh báo");

        Check(SnapshotComparer.ValidatePair(o, o) != null, "cùng một bản ghi bị chặn");
        Check(SnapshotComparer.ValidatePair(o, Snap("03/12/2026 09:00:00", "192.168.1.")) != null, "lần quét rỗng bị chặn");

        var b1 = new List<DeviceInfo>(); var b2 = new List<DeviceInfo>();
        for (int i = 0; i < 5000; i++)
        {
            string mac = "AA:BB:CC:" + ((i >> 8) & 255).ToString("X2") + ":" + (i & 255).ToString("X2") + ":01";
            b1.Add(Dev("10.0." + (i / 250) + "." + (i % 250 + 1), mac, "H" + i, null));
            if (i % 7 != 0) b2.Add(Dev("10.0." + (i / 250) + "." + ((i + 1) % 250 + 1), mac, "H" + i, null));
        }
        var sw = System.Diagnostics.Stopwatch.StartNew();
        SnapshotComparer.Compare(new ScanSnapshot { Id = "a", Timestamp = "02/12/2026 09:00:00", Subnet = "10.0.", DeviceCount = b1.Count, Devices = b1 },
                                 new ScanSnapshot { Id = "b", Timestamp = "03/12/2026 09:00:00", Subnet = "10.0.", DeviceCount = b2.Count, Devices = b2 });
        Check(sw.ElapsedMilliseconds < 3000, "#12 5000 thiết bị so sánh < 3 giây (thực tế " + sw.ElapsedMilliseconds + " ms)");
    }

    // ---------------------------------------------------------------------
    static void SubnetTests()
    {
        var a = NetworkUtils.ExpandSubnet("192.168.1.");
        Eq(254, a.Count, "dạng prefix = 254 host");
        Eq("192.168.1.1", a[0], "prefix: host đầu");
        Eq("192.168.1.254", a[253], "prefix: host cuối");

        var b = NetworkUtils.ExpandSubnet("10.0.0.0/22");
        Eq(1022, b.Count, "/22 = 1022 host");
        Eq("10.0.0.1", b[0], "/22 host đầu");
        Eq("10.0.3.254", b[b.Count - 1], "/22 host cuối");

        Eq(254, NetworkUtils.ExpandSubnet("192.168.5.0/24").Count, "/24 = 254");
        Eq(510, NetworkUtils.ExpandSubnet("192.168.4.0/23").Count, "/23 = 510");

        var c = NetworkUtils.ExpandSubnet("172.16.0.0/16");
        Eq(65534, c.Count, "/16 = 65534");
        Eq("172.16.255.254", c[c.Count - 1], "/16 host cuối");

        var d = NetworkUtils.ExpandSubnet("10.0.0.0/8");
        Eq(Constants.MaxScanHosts, d.Count, "/8 bị cắt về giới hạn");
        Eq("10.0.0.1", d[0], "/8 bị cắt: vẫn bắt đầu từ host đầu");

        Eq(1, NetworkUtils.ExpandSubnet("192.168.1.7/32").Count, "/32 = 1 host");
        Eq(2, NetworkUtils.ExpandSubnet("192.168.1.8/31").Count, "/31 = 2 host");
        Eq(0, NetworkUtils.ExpandSubnet("10.0.0.0/33").Count, "CIDR sai (/33) → rỗng");
        Eq(0, NetworkUtils.ExpandSubnet("abc/24").Count, "CIDR sai (không phải IP) → rỗng");
        Eq(0, NetworkUtils.ExpandSubnet("").Count, "chuỗi rỗng → rỗng");

        // IP đầu vào không nằm ở địa chỉ mạng vẫn được chuẩn hoá
        var e = NetworkUtils.ExpandSubnet("10.0.1.57/22");
        Eq("10.0.0.1", e[0], "10.0.1.57/22 chuẩn hoá về 10.0.0.0/22");

        uint net, bc; int plen;
        Check(NetworkUtils.TryParseCidr("192.168.10.77/26", out net, out bc, out plen), "TryParseCidr hợp lệ");
        Eq("192.168.10.64", NetworkUtils.UIntToIp(net), "network /26");
        Eq("192.168.10.127", NetworkUtils.UIntToIp(bc), "broadcast /26");
        Eq(26, plen, "độ dài prefix");
        Check(!NetworkUtils.TryParseCidr("192.168.10.0", out net, out bc, out plen), "thiếu /n → false");

        Check(NetworkUtils.SubnetContainsIp("10.0.0.0/22", "10.0.3.9"), "IP trong /22");
        Check(!NetworkUtils.SubnetContainsIp("10.0.0.0/22", "10.0.4.1"), "IP ngoài /22");
        Check(NetworkUtils.SubnetContainsIp("192.168.1.", "192.168.1.50"), "IP trong dạng prefix");
        Check(!NetworkUtils.SubnetContainsIp("192.168.1.", "192.168.2.50"), "IP ngoài dạng prefix");

        Eq(1022L, NetworkUtils.CountHosts("10.0.0.0/22"), "CountHosts /22");
        Eq(254L, NetworkUtils.CountHosts("192.168.1."), "CountHosts prefix");
        Check(NetworkUtils.IsOversizedSubnet("10.0.0.0/8"), "/8 vượt giới hạn");
        Check(!NetworkUtils.IsOversizedSubnet("10.0.0.0/16"), "/16 nằm trong giới hạn");

        string prefix, gw;
        Check(NetworkUtils.ParseSubnetPrefixAndGateway("10.0.4.0/22", out prefix, out gw), "ParseSubnetPrefixAndGateway CIDR");
        Eq("10.0.4.1", gw, "gateway giả định = host đầu");
        Eq("10.0.4.", prefix, "prefix 3 octet đầu");
    }

    // ---------------------------------------------------------------------
    // dựng chuỗi mẫu: tốc độ mbps(t) tại mỗi mốc 0.2s đến endSec
    static void Build(Func<double, double> mbpsAt, double endSec, out List<double> times, out List<long> counts)
    {
        times = new List<double>(); counts = new List<long>();
        double bytes = 0, prev = 0;
        for (double t = 0.2; t <= endSec + 1e-9; t += 0.2)
        {
            bytes += mbpsAt((prev + t) / 2) * 1e6 / 8.0 * (t - prev);
            prev = t;
            times.Add(t); counts.Add((long)bytes);
        }
    }

    static void SpeedTests()
    {
        List<double> t; List<long> c;

        Build(x => 100.0, 10.0, out t, out c);
        Near(100.0, SpeedMath.TrimmedSliceMean(t, c, 2.0, 0.5, 1), 0.5, "tốc độ không đổi 100 Mbps → ≈100");

        // một đợt tăng vọt (lát nhanh) và một đợt khựng (lát chậm) bị cắt bỏ
        Build(x => (x >= 5.0 && x < 5.5) ? 1000.0 : (x >= 7.0 && x < 7.5) ? 0.0 : 100.0, 10.0, out t, out c);
        double trimmed = SpeedMath.TrimmedSliceMean(t, c, 2.0, 0.5, 1);
        Near(100.0, trimmed, 2.0, "bỏ lát nhanh/chậm nhất → vẫn ≈100");

        // trung bình thường (không cắt) bị lệch nhiều hơn, chứng minh cắt có tác dụng
        double plain = (c[c.Count - 1] - SpeedMath.BytesAt(t, c, 2.0)) * 8.0 / (t[t.Count - 1] - 2.0) / 1e6;
        Check(Math.Abs(plain - 100.0) > Math.Abs(trimmed - 100.0), "trung bình cắt gần 100 hơn trung bình thường");

        Build(x => 100.0, 3.0, out t, out c);
        Eq(-1.0, SpeedMath.TrimmedSliceMean(t, c, 2.0, 0.5, 1), "đo quá ngắn → -1 (dùng trung bình thường)");
        Eq(-1.0, SpeedMath.TrimmedSliceMean(new List<double>(), new List<long>(), 2.0, 0.5, 1), "không có mẫu → -1");

        Build(x => 50.0, 4.0, out t, out c);
        Near(0.0, SpeedMath.BytesAt(t, c, 0), 0.001, "BytesAt(0) = 0");
        Near((double)c[c.Count - 1], SpeedMath.BytesAt(t, c, 99), 0.001, "BytesAt quá cuối = tổng");
        Near(50.0 * 1e6 / 8 * 1.0, SpeedMath.BytesAt(t, c, 1.0), 1000.0, "BytesAt nội suy đúng (1s @50Mbps)");
    }

    // ---------------------------------------------------------------------
    static List<KeyValuePair<string, string>> N(params string[] names)
    {
        return names.Select(x => new KeyValuePair<string, string>("Tên máy", x)).ToList();
    }

    static string Brand(string name)
    {
        var g = VendorInference.Infer(null, N(name), null);
        return g == null ? null : g.Brand;
    }

    static void VendorTests()
    {
        Eq("Samsung", Brand("Galaxy-S23-Ultra"), "Galaxy → Samsung");
        Eq("Samsung", Brand("SM-G991B"), "SM-xxxx → Samsung");
        Eq("Apple", Brand("Minhs-iPhone"), "iPhone → Apple");
        Eq("Apple", Brand("MacBook-Air-cua-An"), "MacBook → Apple");
        Eq("Xiaomi", Brand("Redmi-Note-11"), "Redmi → Xiaomi");
        Eq("Xiaomi", Brand("POCO-X3-Pro"), "POCO → Xiaomi");
        Eq("OPPO", Brand("OPPO-Reno8"), "OPPO");
        Eq("OPPO", Brand("CPH2321"), "mã máy CPH → OPPO");
        Eq("realme", Brand("RMX3085"), "mã máy RMX → realme");
        Eq("vivo", Brand("vivo-Y20"), "vivo");
        Eq("ASUS", Brand("VivoBook-15"), "VivoBook là ASUS, không phải vivo");
        Eq("Google", Brand("Pixel-7"), "Pixel → Google");
        Eq("Microsoft Windows", Brand("DESKTOP-AB12CD3"), "DESKTOP-xxx → Windows");
        Eq("HP", Brand("HP1A2B3C"), "HPxxxxxx → máy in HP");
        Eq(null, Brand("my-laptop"), "tên chung chung → không đoán");
        Eq(null, Brand(""), "tên rỗng → không đoán");

        var android = VendorInference.Infer(null, N("android-1a2b3c4d5e6f7890"), null);
        Check(android != null && android.Brand == null && android.Os == "Android", "android-<hex> → chỉ đoán được HĐH Android");

        var iphone = VendorInference.Infer(null, N("iPhone"), null);
        Check(iphone != null && iphone.Os == "iOS", "iPhone → HĐH iOS");

        var banner = VendorInference.Infer(null, null,
            new[] { new KeyValuePair<string, string>("HTTP", "DNVRS-Webs") });
        Check(banner != null && banner.Brand == "Hikvision", "banner DNVRS-Webs → Hikvision");

        var upnp = VendorInference.Infer("Samsung Electronics Co., Ltd.", N("whatever"), null);
        Check(upnp != null && upnp.Brand != null && upnp.Brand.IndexOf("Samsung", StringComparison.OrdinalIgnoreCase) >= 0 && upnp.Source == "UPnP",
            "manufacturer UPnP được ưu tiên hơn tên máy");
    }

    // ---------------------------------------------------------------------
    static DeviceInfo Dev(string ip, string mac, string status)
    {
        return new DeviceInfo { IpAddress = ip, MacAddress = mac, Brand = "TestBrand", Status = status };
    }

    static void PatchV1Tests()
    {
        // BUG-12: một nguồn phiên bản duy nhất, các nhãn phải đồng bộ
        Eq("3.0.1", AppInfo.Version, "AppInfo.Version");
        Eq("3.0.1.0", AppInfo.AssemblyVersionString, "AssemblyVersionString khớp Version");
        Check(AppInfo.FullLabel == "v" + AppInfo.Version, "FullLabel khớp Version");
        Check(AppInfo.WindowTitle.Contains(AppInfo.ShortLabel), "Tiêu đề cửa sổ chứa nhãn phiên bản");

        // BUG-10: Clone phải độc lập với bản gốc (cache trả bản sao, không chia sẻ object)
        var g = new GeoIpResult { IpAddress = "8.8.8.8", Country = "US", Isp = "Google" };
        var c = g.Clone();
        c.CachedSource = "cache";
        c.Country = "XX";
        Check(!object.ReferenceEquals(g, c), "Clone là object mới");
        Eq("US", g.Country, "sửa bản sao không ảnh hưởng bản gốc");
        Eq("Google", c.Isp, "Clone giữ nguyên dữ liệu");
        Check(g.CachedSource != "cache", "CachedSource bản gốc không bị đổi");
    }

    static void BaselineTests()
    {
        var arp = new Dictionary<string, string> { { "192.168.1.1", "aa:bb:cc:00:11:22" } };
        Eq("gw:AA:BB:CC:00:11:22", DeviceBaseline.NetworkKey("192.168.1.1", arp, "192.168.1."), "NetworkKey ưu tiên MAC gateway");
        Eq("gwip:192.168.1.1", DeviceBaseline.NetworkKey("192.168.1.1", new Dictionary<string, string>(), "x"), "NetworkKey rơi về IP gateway");
        Eq("net:10.0.0.0/22", DeviceBaseline.NetworkKey(null, null, " 10.0.0.0/22 "), "NetworkKey rơi về dải quét");

        var all = new List<BaselineEntry>();
        var gwDev = Dev("192.168.1.1", "AA:BB:CC:00:11:22", "Online");
        var pc = Dev("192.168.1.20", "00:11:22:33:44:55", "Online");
        DeviceBaseline.Approve(all, "NET", new[] { gwDev, pc }, "192.168.1.1");
        Eq(2, all.Count, "Approve thêm 2 thiết bị");
        Check(all.First(e => e.Ip == "192.168.1.1").IsGateway, "gateway được đánh dấu");
        DeviceBaseline.Approve(all, "NET", new[] { pc }, "192.168.1.1");
        Eq(2, all.Count, "Approve lại cùng thiết bị không nhân đôi");
        Eq(0, DeviceBaseline.ForNetwork(all, "OTHER").Count, "mạng khác không lẫn");

        var baseline = DeviceBaseline.ForNetwork(all, "NET");

        Eq(0, DeviceBaseline.Evaluate(baseline, new[] { gwDev, pc }, "192.168.1.1").Count, "không có gì mới → không cảnh báo");

        var pcNewIp = Dev("192.168.1.99", "00:11:22:33:44:55", "Online");
        Eq(0, DeviceBaseline.Evaluate(baseline, new[] { gwDev, pcNewIp }, "192.168.1.1").Count, "thiết bị đã duyệt đổi IP (DHCP) không bị coi là lạ");

        var stranger = Dev("192.168.1.50", "DC:A6:32:11:22:33", "Online");
        var f1 = DeviceBaseline.Evaluate(baseline, new[] { gwDev, stranger }, "192.168.1.1");
        Check(f1.Count == 1 && f1[0].Kind == RogueKind.UnknownDevice && f1[0].Severity == "WARNING", "MAC thật chưa duyệt → WARNING");

        var phone = Dev("192.168.1.51", "02:AA:BB:CC:DD:EE", "Online");
        var f2 = DeviceBaseline.Evaluate(baseline, new[] { phone }, "192.168.1.1");
        Check(f2.Count == 1 && f2[0].Kind == RogueKind.UnknownRandomMac && f2[0].Severity == "INFO", "MAC ngẫu nhiên chưa duyệt → INFO");

        var fakeGw = Dev("192.168.1.1", "DC:A6:32:99:99:99", "Online");
        var f3 = DeviceBaseline.Evaluate(baseline, new[] { fakeGw }, "192.168.1.1");
        Check(f3.Count == 1 && f3[0].Kind == RogueKind.GatewayChanged && f3[0].Severity == "CRITICAL", "gateway đổi MAC → CRITICAL");

        var offline = Dev("192.168.1.60", "DC:A6:32:44:44:44", "Offline (ARP)");
        Eq(0, DeviceBaseline.Evaluate(baseline, new[] { offline }, "192.168.1.1").Count, "thiết bị offline không bị cảnh báo");

        Eq(0, DeviceBaseline.Evaluate(new List<BaselineEntry>(), new[] { stranger }, "192.168.1.1").Count, "chưa có baseline → không cảnh báo");

        Eq(2, DeviceBaseline.Clear(all, "NET"), "Clear xoá đúng số mục");
        Eq(0, all.Count, "Clear xong rỗng");
    }
}
#endif
