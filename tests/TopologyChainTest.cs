#if TOPO_TESTS
using System; using System.Collections.Generic; using System.Drawing; using System.Linq; using System.Windows.Forms;
using HachihiNetworkScanner.UI; using HachihiNetworkScanner.Models; using HachihiNetworkScanner.Core;

static class TopologyChainTest
{
    static int fails = 0;
    static void Ok(bool c, string n, string x = "") { Console.WriteLine((c ? "PASS " : "FAIL ") + n + (c ? "" : "  " + x)); if (!c) fails++; }
    static DeviceInfo D(string ip, string host, string brand, string type) { return new DeviceInfo { IpAddress = ip, Hostname = host, Brand = brand, DeviceType = type, MacAddress = "AA:BB:CC:00:00:" + (ip.GetHashCode() & 0xFF).ToString("X2") }; }
    static string Parent(TopologyPanel p, string id) { var e = p.Edges.FirstOrDefault(x => x.ToId == id); return e == null ? null : e.FromId; }

    static int Main()
    {
        // ResolveRouterChain
        Ok(TopologyPanel.ResolveRouterChain("192.168.50.1", new[] { "192.168.50.1", "192.168.1.1" }).SequenceEqual(new[] { "192.168.1.1", "192.168.50.1" }), "chain outermost first");
        Ok(TopologyPanel.ResolveRouterChain("192.168.50.1", new string[0]).SequenceEqual(new[] { "192.168.50.1" }), "no hops -> only gateway");
        Ok(TopologyPanel.ResolveRouterChain("192.168.50.1", new[] { "10.0.0.1" }).SequenceEqual(new[] { "192.168.50.1" }), "hop1 != gateway ignored (VPN)");
        Ok(TopologyPanel.ResolveRouterChain(null, new[] { "1.1.1.1" }).Count == 0, "no gateway");
        Ok(NetworkUtils.IsPrivateLan("192.168.1.1") && NetworkUtils.IsPrivateLan("172.20.0.1") && NetworkUtils.IsPrivateLan("10.1.2.3") && !NetworkUtils.IsPrivateLan("8.8.8.8") && !NetworkUtils.IsPrivateLan("100.64.0.1") && !NetworkUtils.IsPrivateLan("172.32.0.1"), "IsPrivateLan");

        // Kich ban cua nguoi dung: may cam vao ASUS 192.168.50.1; phia tren la MikroTik 192.168.1.1 -> Internet
        var devs = new List<DeviceInfo> {
            D("192.168.50.1","RT-AX88U","ASUS","Router"), D("192.168.1.1","MikroTik","MikroTik","Router"),
            D("192.168.50.185","HAIHOANG","Dell","Máy tính"), D("192.168.50.39","Hai-Hoang","Apple","Điện thoại"),
            D("192.168.1.43","Thiết bị mạng","","Điện thoại"), D("192.168.1.23","KHO41BT-WIN","Dell","Máy tính"), D("192.168.1.222","RT-AX53U","ASUS","Router") };
        var form = new Form { Width = 1500, Height = 900 }; var tp = new TopologyPanel { Dock = DockStyle.Fill }; form.Controls.Add(tp); form.Show();
        tp.BuildGraph(devs, "192.168.50.", "192.168.50.1", new[] { "192.168.50.1", "192.168.1.1" });
        var root = tp.Nodes.First(n => n.Title == "ROUTER CHÍNH");
        Ok(root.Id == "192.168.1.1", "main router = 192.168.1.1 (MikroTik)", root.Id);
        Ok(Parent(tp, "192.168.1.1") == "INTERNET_CLOUD", "Internet -> 192.168.1.1");
        Ok(Parent(tp, "192.168.50.1") == "192.168.1.1", "192.168.1.1 -> 192.168.50.1 (ASUS)", Parent(tp, "192.168.50.1"));
        Ok(tp.Nodes.First(n => n.Id == "192.168.50.1").Title.StartsWith("Router Phụ"), "ASUS is secondary router");
        Ok(Parent(tp, "192.168.50.185") == "192.168.50.1" && Parent(tp, "192.168.50.39") == "192.168.50.1", "50.x clients under ASUS");
        Ok(Parent(tp, "192.168.1.43") == "192.168.1.1" && Parent(tp, "192.168.1.23") == "192.168.1.1", "1.x clients under MikroTik");
        Ok(tp.Nodes.Count(n => n.Id == "192.168.50.1") == 1 && tp.Nodes.Count(n => n.Id == "192.168.1.1") == 1, "no duplicate router nodes");
        Ok(tp.Nodes.First(n => n.Id == "192.168.50.185").Layer == 3 && tp.Nodes.First(n => n.Id == "192.168.1.43").Layer == 2, "layers by depth");
        var bmp = new Bitmap(1500, 900); tp.DrawToBitmap(bmp, new Rectangle(0, 0, 1500, 900)); bmp.Save("/home/claude/bench/topo_after.png");

        // Khong do duoc chuoi (tuong lua chan TTL) -> hanh vi cu: gateway cua may la router chinh
        tp.BuildGraph(devs, "192.168.50.", "192.168.50.1", new string[0]);
        Ok(tp.Nodes.First(n => n.Title == "ROUTER CHÍNH").Id == "192.168.50.1", "fallback: gateway is main router when trace unavailable");
        Console.WriteLine(fails == 0 ? "ALL OK" : "FAILED " + fails); return fails;
    }
}
#endif
