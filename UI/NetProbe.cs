// NetProbe - Do nen: ping gateway + internet, trang thai WiFi dang ket noi. Cung cap WifiContext / SpeedStore dung chung.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace HachihiNetworkScanner.UI
{
    class WifiApInfo
    {
        public string Ssid, Bssid, Band, Phy, Security;
        public int Rssi, Channel, Quality;
        public bool Connected;
    }

    class WifiEvent
    {
        public DateTime Time;
        public string Kind, Detail;
        public int Rssi;   // 0 = khong co
    }

    // Trang thai WiFi hien tai, dung chung cho thanh trang thai / Speed Test / bao cao
    static class WifiContext
    {
        static readonly object Sync = new object();
        static readonly List<WifiEvent> events = new List<WifiEvent>();

        public static string Ssid = "", Bssid = "", Band = "";
        public static int Rssi, Quality, Channel;      // Rssi = 0: chua biet
        public static bool Connected;
        public static DateTime DetailStamp = DateTime.MinValue;   // lan cap nhat chi tiet gan nhat tu WiFi Meter
        public static List<WifiApInfo> Aps = new List<WifiApInfo>();
        public static string ChannelAdvice = "";
        public static event Action Changed;

        public static List<WifiEvent> Events { get { lock (Sync) return events.ToList(); } }

        public static void AddEvent(string kind, string detail, int rssi)
        {
            lock (Sync)
            {
                events.Add(new WifiEvent { Time = DateTime.Now, Kind = kind, Detail = detail, Rssi = rssi });
                if (events.Count > 500) events.RemoveAt(0);
            }
        }

        // tu NetProbe (khong co kenh / RSSI chinh xac)
        public static void UpdateBasic(bool connected, string ssid, string bssid, int quality)
        {
            lock (Sync)
            {
                bool sameAp = string.Equals(bssid, Bssid, StringComparison.OrdinalIgnoreCase);
                Connected = connected;
                Ssid = ssid ?? ""; Bssid = bssid ?? ""; Quality = quality;
                if (!connected) { Rssi = 0; Channel = 0; Band = ""; }
                else if ((DateTime.Now - DetailStamp).TotalSeconds > 8)
                {
                    Rssi = quality / 2 - 100;               // quy doi cua Windows: 0..100% -> -100..-50 dBm
                    if (!sameAp) { Channel = 0; Band = ""; }
                }
            }
            RaiseChanged();
        }

        // tu WiFi Meter (co day du kenh / RSSI that)
        public static void UpdateDetail(bool connected, string ssid, string bssid, int rssi, int quality, int channel, string band, List<WifiApInfo> aps)
        {
            lock (Sync)
            {
                Connected = connected;
                Ssid = ssid ?? ""; Bssid = bssid ?? ""; Rssi = connected ? rssi : 0; Quality = quality;
                Channel = connected ? channel : 0; Band = connected ? (band ?? "") : "";
                if (aps != null) Aps = aps;
                DetailStamp = DateTime.Now;
            }
            RaiseChanged();
        }

        static void RaiseChanged() { var h = Changed; if (h != null) h(); }
    }

    // Lich su cac lan do toc do (dung chung)
    static class SpeedStore
    {
        static readonly List<SpeedResult> items = new List<SpeedResult>();
        public static event Action Changed;

        public static List<SpeedResult> All() { lock (items) return items.ToList(); }
        public static SpeedResult Latest { get { lock (items) return items.Count > 0 ? items[items.Count - 1] : null; } }
        public static void Add(SpeedResult r) { lock (items) items.Add(r); Raise(); }
        public static void Replace(IEnumerable<SpeedResult> list) { lock (items) { items.Clear(); items.AddRange(list); } Raise(); }
        public static void Clear() { lock (items) items.Clear(); Raise(); }
        static void Raise() { var h = Changed; if (h != null) h(); }
    }

    static class NetProbe
    {
        class ProbeResult
        {
            public double Gateway = -1, Internet = -1;
            public string GatewayIp = "";
            public bool WifiOk;
            public string Ssid = "", Bssid = "";
            public int Quality;
        }

        const int Keep = 120;
        static readonly object Sync = new object();
        static readonly List<double> inetHist = new List<double>();
        static readonly List<double> gwHist = new List<double>();
        static System.Windows.Forms.Timer timer;
        static Control owner;
        static bool busy;
        static WifiPro.WlanClient wlan;
        static int inetFails, gwFails;
        static bool inetAlerted, gwAlerted;

        public static double GatewayMs = -1, InternetMs = -1;
        public static string GatewayIp = "";
        public static event Action Updated;

        public static List<double> InternetHistory { get { lock (Sync) return inetHist.ToList(); } }
        public static List<double> GatewayHistory { get { lock (Sync) return gwHist.ToList(); } }

        public static void Start(Control ui)
        {
            owner = ui;
            timer = new System.Windows.Forms.Timer { Interval = 3000 };
            timer.Tick += delegate { TickAsync(); };
            timer.Start();
            TickAsync();
        }

        public static void Stop()
        {
            if (timer != null) { timer.Stop(); timer.Dispose(); timer = null; }
            if (wlan != null) { try { wlan.Dispose(); } catch { } wlan = null; }
        }

        static async void TickAsync()
        {
            if (busy) return;
            busy = true;
            try
            {
                ProbeResult r = await Task.Run(() => Probe());
                if (owner == null || owner.IsDisposed) return;
                Apply(r);
            }
            catch { }
            finally { busy = false; }
        }

        static ProbeResult Probe()
        {
            var r = new ProbeResult();
            try
            {
                IPAddress gw = FindGateway();
                if (gw != null)
                {
                    r.GatewayIp = gw.ToString();
                    r.Gateway = PingOnce(gw, 900);
                }
                r.Internet = PingOnce(IPAddress.Parse("1.1.1.1"), 1200);
                if (r.Internet < 0) r.Internet = PingOnce(IPAddress.Parse("8.8.8.8"), 1200);
            }
            catch { }

            try
            {
                if (wlan == null) wlan = new WifiPro.WlanClient();
                foreach (var i in wlan.GetInterfaces())
                {
                    var c = wlan.GetConnection(i.Id);
                    if (c != null)
                    {
                        r.WifiOk = true; r.Ssid = c.Ssid; r.Bssid = c.Bssid; r.Quality = c.Quality;
                        break;
                    }
                }
            }
            catch
            {
                if (wlan != null) { try { wlan.Dispose(); } catch { } wlan = null; }
            }
            return r;
        }

        static double PingOnce(IPAddress ip, int timeout)
        {
            try
            {
                using (var p = new Ping())
                {
                    var rep = p.Send(ip, timeout);
                    if (rep != null && rep.Status == IPStatus.Success) return Math.Max(1, rep.RoundtripTime);
                }
            }
            catch { }
            return -1;
        }

        static IPAddress FindGateway()
        {
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var g in ni.GetIPProperties().GatewayAddresses)
                        if (g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any))
                            return g.Address;
                }
            }
            catch { }
            return null;
        }

        static void Apply(ProbeResult r)
        {
            GatewayMs = r.Gateway; InternetMs = r.Internet; GatewayIp = r.GatewayIp;
            lock (Sync)
            {
                inetHist.Add(r.Internet); if (inetHist.Count > Keep) inetHist.RemoveAt(0);
                gwHist.Add(r.Gateway); if (gwHist.Count > Keep) gwHist.RemoveAt(0);
            }
            WifiContext.UpdateBasic(r.WifiOk, r.Ssid, r.Bssid, r.Quality);

            // canh bao mat mang (>= 3 lan do lien tiep ~ 9 giay)
            inetFails = r.Internet < 0 ? inetFails + 1 : 0;
            gwFails = r.Gateway < 0 && r.GatewayIp.Length > 0 ? gwFails + 1 : 0;

            if (gwFails >= 3 && !gwAlerted)
            {
                gwAlerted = true;
                AlertService.Raise(AlertLevel.Critical, "Mất kết nối tới Router/Gateway",
                    "Không ping được " + r.GatewayIp + ". Kiểm tra WiFi/dây mạng hoặc router.", "net", "net.gw", 300);
            }
            else if (gwFails == 0 && gwAlerted)
            {
                gwAlerted = false;
                AlertService.Raise(AlertLevel.Success, "Đã kết nối lại Router", "Gateway " + r.GatewayIp + " phản hồi trở lại.", "net");
            }

            if (inetFails >= 3 && gwFails == 0 && !inetAlerted)
            {
                inetAlerted = true;
                AlertService.Raise(AlertLevel.Critical, "Mất kết nối Internet",
                    "Router vẫn phản hồi nhưng không ra được Internet (1.1.1.1 / 8.8.8.8). Kiểm tra modem / nhà mạng.", "net", "net.inet", 300);
            }
            else if (inetFails == 0 && inetAlerted)
            {
                inetAlerted = false;
                AlertService.Raise(AlertLevel.Success, "Internet đã phục hồi", "Kết nối ra Internet hoạt động trở lại.", "net");
            }

            var h = Updated; if (h != null) h();
        }
    }
}
