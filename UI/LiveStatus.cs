// LiveStatus - theo doi trang thai WiFi + Internet moi 5 giay, phat canh bao khi mat ket noi / tin hieu yeu.
// Chay nen (khong chan UI). C# 5, .NET 4.5+.

using System;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace HachihiNetworkScanner.UI
{
    class LiveStatus : IDisposable
    {
        public WifiSnapshot Wifi = new WifiSnapshot();
        public double InternetMs = -1;       // -1 = chua do / mat Internet
        public bool InternetUp = true;
        public bool Probed;
        public DateTime Updated;

        public event Action Changed;
        public event Action<string, string, int> Alert;   // tieu de, noi dung, muc (0 thong tin, 1 canh bao, 2 nghiem trong)

        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 5000 };
        bool busy, disposed;
        int netFails, weakCount;
        bool weakAlerted;
        bool prevConnected, prevHasAdapter;
        string prevSsid;
        bool havePrev;

        public LiveStatus()
        {
            timer.Tick += delegate { RefreshNow(); };
        }

        public void Start() { timer.Start(); RefreshNow(); }
        public void Stop() { timer.Stop(); }

        public void Dispose()
        {
            disposed = true;
            timer.Stop();
            timer.Dispose();
        }

        class Probe { public WifiSnapshot Wifi; public double Ms; }

        public async void RefreshNow()
        {
            if (busy || disposed) return;
            busy = true;
            try
            {
                Probe p = await Task.Run(() => new Probe { Wifi = WifiSnapshot.Capture(), Ms = PingInternet() });
                if (disposed) return;
                Apply(p);
            }
            catch { }
            finally { busy = false; }
        }

        static double PingInternet()
        {
            string[] hosts = { "1.1.1.1", "8.8.8.8" };
            foreach (string h in hosts)
            {
                try
                {
                    using (var ping = new Ping())
                    {
                        var r = ping.Send(h, 1200);
                        if (r != null && r.Status == IPStatus.Success) return Math.Max(1, r.RoundtripTime);
                    }
                }
                catch { }
            }
            return -1;
        }

        void Raise(string title, string text, int level)
        {
            var h = Alert;
            if (h != null) { try { h(title, text, level); } catch { } }
        }

        void Apply(Probe p)
        {
            var w = p.Wifi;

            // ---- Internet ----
            bool up = p.Ms >= 0;
            if (up) netFails = 0; else netFails++;
            bool wasUp = InternetUp;
            if (up) InternetUp = true;
            else if (netFails >= 2) InternetUp = false;   // 2 lan lien tiep moi tinh la mat (tranh bao nham)
            InternetMs = up ? p.Ms : -1;
            if (havePrev)
            {
                if (wasUp && !InternetUp) Raise("Mất kết nối Internet", "Không ping được 1.1.1.1 / 8.8.8.8. Kiểm tra router, modem hoặc đường truyền nhà mạng.", 2);
                else if (!wasUp && InternetUp) Raise("Internet đã hoạt động lại", "Kết nối đã được khôi phục.", 0);
            }

            // ---- WiFi ----
            if (havePrev)
            {
                if (prevConnected && !w.Connected && w.HasAdapter)
                    Raise("WiFi đã ngắt kết nối", "Máy vừa mất kết nối mạng \"" + prevSsid + "\".", 1);
                else if (w.Connected && prevConnected && prevSsid != w.Ssid)
                    Raise("Đã chuyển mạng WiFi", "Từ \"" + prevSsid + "\" sang \"" + w.Ssid + "\".", 0);
                else if (w.Connected && !prevConnected && prevHasAdapter)
                    Raise("Đã kết nối WiFi", "Đang dùng mạng \"" + w.Ssid + "\" (" + w.Rssi + " dBm).", 0);
            }

            if (w.Connected && w.Rssi != 0 && w.Rssi < -75) weakCount++; else if (!w.Connected || w.Rssi >= -70) { weakCount = 0; weakAlerted = false; }
            if (weakCount >= 3 && !weakAlerted)
            {
                weakAlerted = true;
                Raise("Tín hiệu WiFi yếu", "\"" + w.Ssid + "\" chỉ còn " + w.Rssi + " dBm. Hãy lại gần router hoặc đổi vị trí.", 1);
            }

            prevConnected = w.Connected; prevHasAdapter = w.HasAdapter; prevSsid = w.Ssid;
            havePrev = true;
            Wifi = w;
            Probed = true;
            Updated = DateTime.Now;
            var ch = Changed;
            if (ch != null) { try { ch(); } catch { } }
        }
    }
}
