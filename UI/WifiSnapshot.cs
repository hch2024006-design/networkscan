// WifiSnapshot - chup nhanh trang thai WiFi hien tai (SSID, RSSI, kenh...) cho Speed Test, thanh trang thai, bao cao.
// Dung lai WlanClient cua WifiPro (khong tao them thu vien). Goi duoc tu thread nen.

using System;
using System.Collections.Generic;
using System.Linq;
using WifiPro;

namespace HachihiNetworkScanner.UI
{
    class WifiSnapshot
    {
        public bool HasAdapter;
        public bool Connected;
        public string AdapterName = "";
        public string Ssid = "", Bssid = "", Phy = "", Security = "", Band = "";
        public int Rssi, Channel, FreqMHz, Quality;
        public double RxMbps, TxMbps;
        public DateTime Time = DateTime.Now;
        public List<WifiAp> Aps = new List<WifiAp>();   // cac mang xung quanh (de goi y kenh / bao cao)

        public string Display
        {
            get
            {
                if (!HasAdapter) return "Không có card WiFi";
                if (!Connected) return "WiFi: chưa kết nối";
                return Ssid + (Rssi != 0 ? "  " + Rssi + " dBm" : "");
            }
        }

        public static WifiSnapshot Capture()
        {
            var s = new WifiSnapshot();
            WlanClient c = null;
            try
            {
                c = new WlanClient();
                var ifs = c.GetInterfaces();
                if (ifs.Count == 0) return s;
                s.HasAdapter = true;
                s.AdapterName = ifs[0].Name;

                WlanIface use = ifs[0];
                ConnInfo conn = null;
                foreach (var i in ifs)
                {
                    var ci = c.GetConnection(i.Id);
                    if (ci != null) { use = i; conn = ci; break; }
                }
                s.AdapterName = use.Name;

                List<WifiAp> aps = null;
                try { aps = c.GetBssList(use.Id); } catch { }
                if (aps != null)
                {
                    s.Aps = aps;
                    if (conn != null)
                        foreach (var a in aps)
                            a.Connected = string.Equals(a.Bssid, conn.Bssid, StringComparison.OrdinalIgnoreCase);
                }

                if (conn != null)
                {
                    s.Connected = true;
                    s.Ssid = conn.Ssid; s.Bssid = conn.Bssid; s.Quality = conn.Quality;
                    s.RxMbps = conn.RxMbps; s.TxMbps = conn.TxMbps;
                    var me = aps != null ? aps.FirstOrDefault(a => a.Connected) : null;
                    if (me != null)
                    {
                        s.Rssi = me.Rssi; s.Channel = me.Channel; s.FreqMHz = me.FreqMHz;
                        s.Band = me.Band; s.Phy = me.Phy; s.Security = me.Security;
                    }
                    else s.Rssi = conn.Quality / 2 - 100; // xap xi theo chat luong (0-100% -> -100..-50 dBm)
                }
            }
            catch { }
            finally { if (c != null) { try { c.Dispose(); } catch { } } }
            return s;
        }
    }
}
