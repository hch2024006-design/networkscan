// WifiProPanel - Do song WiFi chuyen nghiep dang UserControl (C# 5, .NET Framework 4.5+)
// Cach nhung: tab.Controls.Add(new WifiPro.WifiProPanel { Dock = DockStyle.Fill });
// Dung Native WiFi API (wlanapi.dll) de lay RSSI dBm that, kenh, bang tan, chuan, bao mat.
// Khong can thu vien ben ngoai: chi dung System.*, bien dich thanh 1 file exe duy nhat.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Net.NetworkInformation;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

using HachihiNetworkScanner.UI;

namespace WifiPro
{
    // =====================================================================
    //  NATIVE WLAN API
    // =====================================================================
    static class Native
    {
        [DllImport("wlanapi.dll")]
        public static extern int WlanOpenHandle(uint clientVersion, IntPtr reserved, out uint negotiated, out IntPtr handle);
        [DllImport("wlanapi.dll")]
        public static extern int WlanCloseHandle(IntPtr handle, IntPtr reserved);
        [DllImport("wlanapi.dll")]
        public static extern int WlanEnumInterfaces(IntPtr handle, IntPtr reserved, out IntPtr list);
        [DllImport("wlanapi.dll")]
        public static extern int WlanScan(IntPtr handle, ref Guid iface, IntPtr ssid, IntPtr ie, IntPtr reserved);
        [DllImport("wlanapi.dll")]
        public static extern int WlanGetNetworkBssList(IntPtr handle, ref Guid iface, IntPtr ssid, int bssType,
            [MarshalAs(UnmanagedType.Bool)] bool securityEnabled, IntPtr reserved, out IntPtr list);
        [DllImport("wlanapi.dll")]
        public static extern int WlanQueryInterface(IntPtr handle, ref Guid iface, int opCode, IntPtr reserved,
            out int size, out IntPtr data, IntPtr opType);
        [DllImport("wlanapi.dll")]
        public static extern void WlanFreeMemory(IntPtr p);

        [DllImport("wlanapi.dll")]
        public static extern int WlanGetProfileList(IntPtr handle, ref Guid iface, IntPtr reserved, out IntPtr list);
        [DllImport("wlanapi.dll")]
        public static extern int WlanGetProfile(IntPtr handle, ref Guid iface, [MarshalAs(UnmanagedType.LPWStr)] string profileName,
            IntPtr reserved, out IntPtr xml, ref uint flags, out uint access);

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate void WlanNotificationCallback(IntPtr data, IntPtr context);
        [DllImport("wlanapi.dll")]
        public static extern int WlanRegisterNotification(IntPtr handle, uint source, bool ignoreDuplicate,
            WlanNotificationCallback callback, IntPtr context, IntPtr reserved, out uint prevSource);
        [DllImport("kernel32.dll")]
        public static extern bool Beep(uint freq, uint duration);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct DOT11_SSID
    {
        public uint uSSIDLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] ucSSID;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct WLAN_RATE_SET
    {
        public uint uRateSetLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 126)]
        public ushort[] usRateSet;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct WLAN_BSS_ENTRY
    {
        public DOT11_SSID dot11Ssid;
        public uint uPhyId;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)]
        public byte[] dot11Bssid;
        public int dot11BssType;
        public int dot11BssPhyType;
        public int lRssi;
        public uint uLinkQuality;
        [MarshalAs(UnmanagedType.U1)]
        public bool bInRegDomain;
        public ushort usBeaconPeriod;
        public ulong ullTimestamp;
        public ulong ullHostTimestamp;
        public ushort usCapabilityInformation;
        public uint ulChCenterFrequency; // kHz
        public WLAN_RATE_SET wlanRateSet;
        public uint ulIeOffset;
        public uint ulIeSize;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WLAN_INTERFACE_INFO
    {
        public Guid InterfaceGuid;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string strInterfaceDescription;
        public int isState;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct WLAN_ASSOCIATION_ATTRIBUTES
    {
        public DOT11_SSID dot11Ssid;
        public int dot11BssType;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)]
        public byte[] dot11Bssid;
        public int dot11PhyType;
        public uint uDot11PhyIndex;
        public uint wlanSignalQuality;
        public uint ulRxRate; // Kbps
        public uint ulTxRate; // Kbps
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WLAN_CONNECTION_ATTRIBUTES
    {
        public int isState;
        public int wlanConnectionMode;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string strProfileName;
        public WLAN_ASSOCIATION_ATTRIBUTES wlanAssociationAttributes;
    }

    // =====================================================================
    //  MODEL
    // =====================================================================
    class WifiAp
    {
        public string Ssid, Bssid, Phy, Security, Band;
        public int Rssi, Quality, FreqMHz, Channel;
        public bool Connected;
        public string Vendor;          // hang san xuat theo OUI cua BSSID (dien luc hien thi)
        public bool VendorMix;         // cung SSID nhung co AP khac hang -> can luu y (AP la / evil twin)
    }

    // Profile WiFi da luu trong may (dung cho tab "WiFi da luu")
    class SavedProfile
    {
        public string Name = "", Ssid = "", Auth = "", Encryption = "", Connection = "", Scope = "";
        public string Password;          // null = khong doc duoc / khong co mat khau
        public bool Hidden, IsOpen, IsEnterprise, KeyDenied;
    }

    class ConnInfo
    {
        public string Ssid, Bssid, Profile;
        public int Quality;
        public double RxMbps, TxMbps;
    }

    class WlanIface
    {
        public Guid Id;
        public string Name;
        public override string ToString() { return Name; }
    }

    class ScanResult
    {
        public List<WifiAp> Aps;
        public ConnInfo Conn;
    }

    static class Util
    {
        public static int ChannelOf(int mhz)
        {
            if (mhz == 2484) return 14;
            if (mhz >= 2400 && mhz < 2500) return (mhz - 2407) / 5;
            if (mhz >= 5925) return (mhz - 5950) / 5;
            if (mhz >= 4900) return (mhz - 5000) / 5;
            return 0;
        }

        public static string BandOf(int mhz)
        {
            if (mhz < 3000) return "2.4";
            if (mhz < 5925) return "5";
            return "6";
        }

        public static string PhyName(int t)
        {
            switch (t)
            {
                case 1: return "FHSS";
                case 2: return "802.11 DSSS";
                case 3: return "IR";
                case 4: return "802.11a";
                case 5: return "802.11b";
                case 6: return "802.11g";
                case 7: return "802.11n (Wi-Fi 4)";
                case 8: return "802.11ac (Wi-Fi 5)";
                case 9: return "802.11ad";
                case 10: return "802.11ax (Wi-Fi 6)";
                case 11: return "802.11be (Wi-Fi 7)";
                default: return "?";
            }
        }

        public static string Rating(int rssi)
        {
            if (rssi >= -50) return "Xuất sắc";
            if (rssi >= -60) return "Tốt";
            if (rssi >= -70) return "Khá";
            if (rssi >= -80) return "Yếu";
            return "Rất yếu";
        }

        public static Color RssiColor(int rssi)
        {
            if (rssi >= -60) return Color.FromArgb(52, 211, 153);
            if (rssi >= -70) return Color.FromArgb(250, 204, 21);
            if (rssi >= -80) return Color.FromArgb(251, 146, 60);
            return Color.FromArgb(248, 113, 113);
        }

        public static string Csv(string s)
        {
            if (s == null) return "";
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        static readonly double[] HeatStops = new double[] { -95, -85, -75, -65, -55, -45 };
        static readonly Color[] HeatCols = new Color[] {
            Color.FromArgb(170, 0, 0), Color.FromArgb(235, 50, 0), Color.FromArgb(255, 150, 0),
            Color.FromArgb(255, 225, 0), Color.FromArgb(140, 215, 0), Color.FromArgb(0, 190, 70) };

        // dBm -> mau heatmap (do dam = yeu, xanh la = manh)
        public static Color HeatColor(double v)
        {
            if (v <= HeatStops[0]) return HeatCols[0];
            for (int i = 1; i < HeatStops.Length; i++)
            {
                if (v <= HeatStops[i])
                {
                    double t = (v - HeatStops[i - 1]) / (HeatStops[i] - HeatStops[i - 1]);
                    Color a = HeatCols[i - 1], b = HeatCols[i];
                    return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
                }
            }
            return HeatCols[HeatCols.Length - 1];
        }

        public static string Mac(byte[] b)
        {
            return BitConverter.ToString(b).Replace('-', ':');
        }

        public const string VendorUnknown = "Không rõ";
        const string VendorVirtual = "MAC ảo/riêng";
        static readonly Dictionary<string, string> vendorCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // Hang san xuat cua AP theo OUI (bang IEEE nhung san + oui.csv). Co cache vi bang quet WiFi lam moi lien tuc.
        // BSSID cua SSID phu (multi-SSID) thuong bat bit "locally administered" (0x02) tren byte dau cua MAC goc,
        // nen neu tra khong ra thi thu lai voi bit nay da tat.
        public static string ApVendor(string bssid)
        {
            if (string.IsNullOrEmpty(bssid)) return VendorUnknown;
            string cached;
            lock (vendorCache) { if (vendorCache.TryGetValue(bssid, out cached)) return cached; }

            string v = HachihiNetworkScanner.Core.DeviceClassifier.GetBrand(bssid);
            bool unknown = string.IsNullOrEmpty(v) || v == VendorUnknown;
            if (unknown && bssid.Length >= 2)
            {
                try
                {
                    int first = Convert.ToInt32(bssid.Substring(0, 2), 16);
                    if ((first & 0x02) != 0)
                    {
                        string baseMac = (first & ~0x02).ToString("X2") + bssid.Substring(2);
                        v = HachihiNetworkScanner.Core.DeviceClassifier.GetBrand(baseMac);
                        unknown = string.IsNullOrEmpty(v) || v == VendorUnknown;
                        if (unknown) v = VendorVirtual;
                    }
                }
                catch { }
            }
            if (string.IsNullOrEmpty(v)) v = VendorUnknown;
            lock (vendorCache) { vendorCache[bssid] = v; }
            return v;
        }

        public static bool IsKnownVendor(string v)
        {
            return !string.IsNullOrEmpty(v) && v != VendorUnknown && v != VendorVirtual;
        }

        public static string SsidOf(DOT11_SSID s)
        {
            int len = (int)Math.Min(s.uSSIDLength, 32u);
            return len == 0 ? "" : Encoding.UTF8.GetString(s.ucSSID, 0, len);
        }

        // Doc IE de nhan dien WPA / WPA2 / WPA3 / Enterprise / OWE
        public static string ParseSecurity(byte[] ie, bool privacy)
        {
            bool wpa = false, rsn = false, sae = false, psk = false, eap = false, owe = false;
            int i = 0;
            while (i + 2 <= ie.Length)
            {
                int id = ie[i], len = ie[i + 1];
                int o = i + 2;
                if (o + len > ie.Length) break;

                if (id == 48 && len >= 8)
                {
                    rsn = true;
                    int p = o + 2 + 4; // version + group cipher
                    int end = o + len;
                    if (p + 2 <= end)
                    {
                        int pc = ie[p] | (ie[p + 1] << 8);
                        p += 2 + pc * 4;
                        if (p + 2 <= end)
                        {
                            int ac = ie[p] | (ie[p + 1] << 8);
                            p += 2;
                            for (int k = 0; k < ac && p + 4 <= end; k++, p += 4)
                            {
                                if (ie[p] == 0x00 && ie[p + 1] == 0x0F && ie[p + 2] == 0xAC)
                                {
                                    int t = ie[p + 3];
                                    if (t == 8 || t == 9) sae = true;
                                    else if (t == 2 || t == 4 || t == 6) psk = true;
                                    else if (t == 1 || t == 3 || t == 5) eap = true;
                                    else if (t == 18) owe = true;
                                }
                            }
                        }
                    }
                }
                else if (id == 221 && len >= 4 && ie[o] == 0x00 && ie[o + 1] == 0x50 && ie[o + 2] == 0xF2 && ie[o + 3] == 1)
                {
                    wpa = true;
                }
                i += 2 + len;
            }

            if (owe) return "OWE (Enhanced Open)";
            if (sae) return psk ? "WPA2/WPA3" : "WPA3";
            if (rsn) return eap ? "WPA2-Enterprise" : "WPA2";
            if (wpa) return "WPA";
            if (privacy) return "WEP";
            return "Mở (không bảo mật)";
        }
    }

    // =====================================================================
    //  WLAN CLIENT
    // =====================================================================
    class WlanClient : IDisposable
    {
        IntPtr handle = IntPtr.Zero;

        public WlanClient()
        {
            uint ver;
            int r = Native.WlanOpenHandle(2, IntPtr.Zero, out ver, out handle);
            if (r != 0)
                throw new Exception("Không mở được WLAN API (mã " + r + "). Hãy kiểm tra dịch vụ WLAN AutoConfig.");
        }

        // ---- su kien tu Windows (ket noi / ngat / cam rut card) ----
        Native.WlanNotificationCallback notifyCb;
        public event Action<uint> AcmEvent;

        // BUG-06: tín hiệu "quét xong" từ Windows (ACM 7 = scan_complete, 8 = scan_fail) thay cho Sleep cố định.
        // ManualResetEventSlim không giữ handle hệ điều hành nếu không dùng WaitHandle nên không cần Dispose.
        readonly System.Threading.ManualResetEventSlim scanDone = new System.Threading.ManualResetEventSlim(false);

        public void EnableEvents()
        {
            if (notifyCb != null || handle == IntPtr.Zero) return;
            try
            {
                notifyCb = OnNotify; // giu tham chieu de GC khong thu hoi delegate
                uint prev;
                Native.WlanRegisterNotification(handle, 0x8 /* ACM */, true, notifyCb, IntPtr.Zero, IntPtr.Zero, out prev);
            }
            catch { notifyCb = null; }
        }

        void OnNotify(IntPtr data, IntPtr ctx)
        {
            try
            {
                if (data == IntPtr.Zero) return;
                uint src = (uint)Marshal.ReadInt32(data, 0);
                uint code = (uint)Marshal.ReadInt32(data, 4);
                if (src != 8) return;
                if (code == 7 || code == 8) scanDone.Set();
                var h = AcmEvent;
                if (h != null) h(code);
            }
            catch { }
        }

        // ---- danh sach profile WiFi da luu (+ mat khau neu Windows cho phep) ----
        public List<SavedProfile> GetSavedProfiles(WlanIface ifc)
        {
            var res = new List<SavedProfile>();
            Guid g = ifc.Id;
            IntPtr list;
            int r = Native.WlanGetProfileList(handle, ref g, IntPtr.Zero, out list);
            if (r != 0) throw new Exception("WlanGetProfileList lỗi " + r);
            var items = new List<KeyValuePair<string, uint>>();
            try
            {
                int n = Marshal.ReadInt32(list, 0);
                for (int i = 0; i < n; i++)
                {
                    IntPtr e = new IntPtr(list.ToInt64() + 8 + (long)i * 516); // WLAN_PROFILE_INFO = 256 WCHAR + DWORD
                    items.Add(new KeyValuePair<string, uint>(Marshal.PtrToStringUni(e), (uint)Marshal.ReadInt32(e, 512)));
                }
            }
            finally { Native.WlanFreeMemory(list); }

            foreach (var it in items)
            {
                uint flags = 4; // WLAN_PROFILE_GET_PLAINTEXT_KEY
                uint access;
                IntPtr x;
                bool denied = false;
                int rr = Native.WlanGetProfile(handle, ref g, it.Key, IntPtr.Zero, out x, ref flags, out access);
                if (rr != 0)
                {
                    denied = rr == 5; // ERROR_ACCESS_DENIED: thieu quyen doc mat khau
                    flags = 0;
                    rr = Native.WlanGetProfile(handle, ref g, it.Key, IntPtr.Zero, out x, ref flags, out access);
                }
                if (rr != 0) continue;
                string xml;
                try { xml = Marshal.PtrToStringUni(x); }
                finally { Native.WlanFreeMemory(x); }
                var sp = ParseProfile(xml, it.Key);
                if (sp == null) continue;
                sp.KeyDenied = denied && sp.Password == null && !sp.IsOpen && !sp.IsEnterprise;
                sp.Scope = (it.Value & 1) != 0 ? "Chính sách nhóm" : ((it.Value & 2) != 0 ? "Chỉ tài khoản này" : "Mọi người dùng");
                res.Add(sp);
            }
            return res;
        }

        static string XText(System.Xml.XmlNode root, params string[] path)
        {
            System.Xml.XmlNode cur = root;
            foreach (string name in path)
            {
                System.Xml.XmlNode next = null;
                if (cur != null)
                    foreach (System.Xml.XmlNode c in cur.ChildNodes)
                        if (c.LocalName == name) { next = c; break; }
                cur = next;
                if (cur == null) return null;
            }
            return cur.InnerText;
        }

        static SavedProfile ParseProfile(string xml, string name)
        {
            try
            {
                var doc = new System.Xml.XmlDocument();
                doc.LoadXml(xml);
                System.Xml.XmlNode root = doc.DocumentElement;
                var sp = new SavedProfile { Name = name };
                sp.Ssid = XText(root, "SSIDConfig", "SSID", "name") ?? name;
                sp.Hidden = string.Equals(XText(root, "SSIDConfig", "nonBroadcast"), "true", StringComparison.OrdinalIgnoreCase);
                string cm = XText(root, "connectionMode");
                sp.Connection = string.Equals(cm, "auto", StringComparison.OrdinalIgnoreCase) ? "Tự động" : "Thủ công";

                string auth = XText(root, "MSM", "security", "authEncryption", "authentication") ?? "";
                string enc = XText(root, "MSM", "security", "authEncryption", "encryption") ?? "";
                bool oneX = string.Equals(XText(root, "MSM", "security", "authEncryption", "useOneX"), "true", StringComparison.OrdinalIgnoreCase);
                switch (auth.ToLowerInvariant())
                {
                    case "open": sp.Auth = "Mở"; break;
                    case "shared": sp.Auth = "Shared (WEP)"; break;
                    case "wpapsk": sp.Auth = "WPA-Personal"; break;
                    case "wpa2psk": sp.Auth = "WPA2-Personal"; break;
                    case "wpa3sae": sp.Auth = "WPA3-Personal"; break;
                    case "wpa": sp.Auth = "WPA-Enterprise"; break;
                    case "wpa2": sp.Auth = "WPA2-Enterprise"; break;
                    case "wpa3": sp.Auth = "WPA3-Enterprise"; break;
                    case "owe": sp.Auth = "Enhanced Open (OWE)"; break;
                    default: sp.Auth = auth; break;
                }
                switch (enc.ToLowerInvariant())
                {
                    case "aes": sp.Encryption = "AES (CCMP)"; break;
                    case "tkip": sp.Encryption = "TKIP"; break;
                    case "wep": sp.Encryption = "WEP"; break;
                    case "none": sp.Encryption = "Không"; break;
                    default: sp.Encryption = enc; break;
                }
                sp.IsEnterprise = oneX || sp.Auth.EndsWith("Enterprise");
                sp.IsOpen = auth.Equals("open", StringComparison.OrdinalIgnoreCase) && enc.Equals("none", StringComparison.OrdinalIgnoreCase);

                string prot = XText(root, "MSM", "security", "sharedKey", "protected");
                string mat = XText(root, "MSM", "security", "sharedKey", "keyMaterial");
                if (!string.IsNullOrEmpty(mat) && string.Equals(prot, "false", StringComparison.OrdinalIgnoreCase))
                    sp.Password = mat;
                return sp;
            }
            catch { return null; }
        }

        public List<WlanIface> GetInterfaces()
        {
            var list = new List<WlanIface>();
            IntPtr p;
            int r = Native.WlanEnumInterfaces(handle, IntPtr.Zero, out p);
            if (r != 0) throw new Exception("WlanEnumInterfaces lỗi " + r);
            try
            {
                int n = Marshal.ReadInt32(p, 0);
                int size = Marshal.SizeOf(typeof(WLAN_INTERFACE_INFO));
                for (int i = 0; i < n; i++)
                {
                    IntPtr e = new IntPtr(p.ToInt64() + 8 + (long)i * size);
                    var info = (WLAN_INTERFACE_INFO)Marshal.PtrToStructure(e, typeof(WLAN_INTERFACE_INFO));
                    list.Add(new WlanIface { Id = info.InterfaceGuid, Name = info.strInterfaceDescription });
                }
            }
            finally { Native.WlanFreeMemory(p); }
            return list;
        }

        public void Scan(Guid iface)
        {
            Native.WlanScan(handle, ref iface, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        }

        /// <summary>
        /// Yêu cầu quét và chờ Windows báo hoàn tất (hoặc hết timeoutMs). Trả về true nếu nhận được thông báo.
        /// Nếu chưa bật EnableEvents() thì chờ hết timeout, tương đương hành vi cũ (Sleep).
        /// </summary>
        public bool ScanAndWait(Guid iface, int timeoutMs)
        {
            scanDone.Reset();
            Scan(iface);
            return scanDone.Wait(timeoutMs);
        }

        public List<WifiAp> GetBssList(Guid iface)
        {
            var result = new List<WifiAp>();
            IntPtr p;
            int r = Native.WlanGetNetworkBssList(handle, ref iface, IntPtr.Zero, 3, false, IntPtr.Zero, out p);
            if (r != 0) throw new Exception("WlanGetNetworkBssList lỗi " + r);
            try
            {
                int n = Marshal.ReadInt32(p, 4);
                int size = Marshal.SizeOf(typeof(WLAN_BSS_ENTRY));
                for (int i = 0; i < n; i++)
                {
                    IntPtr e = new IntPtr(p.ToInt64() + 8 + (long)i * size);
                    var b = (WLAN_BSS_ENTRY)Marshal.PtrToStructure(e, typeof(WLAN_BSS_ENTRY));

                    byte[] ie = new byte[0];
                    if (b.ulIeSize > 0 && b.ulIeSize < 8192)
                    {
                        ie = new byte[b.ulIeSize];
                        Marshal.Copy(new IntPtr(e.ToInt64() + b.ulIeOffset), ie, 0, (int)b.ulIeSize);
                    }

                    var ap = new WifiAp();
                    ap.Ssid = Util.SsidOf(b.dot11Ssid);
                    if (ap.Ssid.Length == 0) ap.Ssid = "(ẩn)";
                    ap.Bssid = Util.Mac(b.dot11Bssid);
                    ap.Rssi = b.lRssi;
                    ap.Quality = (int)b.uLinkQuality;
                    ap.FreqMHz = (int)(b.ulChCenterFrequency / 1000);
                    ap.Channel = Util.ChannelOf(ap.FreqMHz);
                    ap.Band = Util.BandOf(ap.FreqMHz);
                    ap.Phy = Util.PhyName(b.dot11BssPhyType);
                    ap.Security = Util.ParseSecurity(ie, (b.usCapabilityInformation & 0x10) != 0);
                    result.Add(ap);
                }
            }
            finally { Native.WlanFreeMemory(p); }
            return result;
        }

        public ConnInfo GetConnection(Guid iface)
        {
            IntPtr p;
            int size;
            int r = Native.WlanQueryInterface(handle, ref iface, 7, IntPtr.Zero, out size, out p, IntPtr.Zero);
            if (r != 0) return null;
            try
            {
                var c = (WLAN_CONNECTION_ATTRIBUTES)Marshal.PtrToStructure(p, typeof(WLAN_CONNECTION_ATTRIBUTES));
                if (c.isState != 1) return null;
                var a = c.wlanAssociationAttributes;
                return new ConnInfo
                {
                    Ssid = Util.SsidOf(a.dot11Ssid),
                    Bssid = Util.Mac(a.dot11Bssid),
                    Profile = c.strProfileName,
                    Quality = (int)a.wlanSignalQuality,
                    RxMbps = a.ulRxRate / 1000.0,
                    TxMbps = a.ulTxRate / 1000.0
                };
            }
            finally { Native.WlanFreeMemory(p); }
        }

        public void Dispose()
        {
            if (handle != IntPtr.Zero)
            {
                if (notifyCb != null)
                {
                    try { uint prev; Native.WlanRegisterNotification(handle, 0, true, null, IntPtr.Zero, IntPtr.Zero, out prev); } catch { }
                    notifyCb = null;
                }
                Native.WlanCloseHandle(handle, IntPtr.Zero);
                handle = IntPtr.Zero;
            }
        }
    }

    // =====================================================================
    //  CUSTOM CONTROLS
    // =====================================================================
    // Bang mau toi dong bo voi Hachihi Network Scanner (slate / sky)
    static class Theme
    {
        public static readonly Color Bg = HachihiNetworkScanner.UI.AppTheme.Bg;
        public static readonly Color Panel = HachihiNetworkScanner.UI.AppTheme.Panel;
        public static readonly Color Border = HachihiNetworkScanner.UI.AppTheme.Border;
        public static readonly Color Text = HachihiNetworkScanner.UI.AppTheme.Text;
        public static readonly Color Muted = HachihiNetworkScanner.UI.AppTheme.Muted;
        public static readonly Color Accent = HachihiNetworkScanner.UI.AppTheme.Accent;
        public static readonly Color Blue = HachihiNetworkScanner.UI.AppTheme.Blue;
        public static readonly Brush MutedBrush = new SolidBrush(Muted);
    }

    class DarkColorTable : ProfessionalColorTable
    {
        public override Color ToolStripGradientBegin { get { return Theme.Panel; } }
        public override Color ToolStripGradientMiddle { get { return Theme.Panel; } }
        public override Color ToolStripGradientEnd { get { return Theme.Panel; } }
        public override Color ToolStripBorder { get { return Theme.Border; } }
        public override Color ToolStripDropDownBackground { get { return Theme.Panel; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Panel; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Panel; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Panel; } }
        public override Color MenuBorder { get { return Theme.Border; } }
        public override Color MenuItemBorder { get { return Theme.Accent; } }
        public override Color MenuItemSelected { get { return Theme.Border; } }
        public override Color MenuItemSelectedGradientBegin { get { return Theme.Border; } }
        public override Color MenuItemSelectedGradientEnd { get { return Theme.Border; } }
        public override Color OverflowButtonGradientBegin { get { return Theme.Panel; } }
        public override Color OverflowButtonGradientMiddle { get { return Theme.Panel; } }
        public override Color OverflowButtonGradientEnd { get { return Theme.Panel; } }
        public override Color SeparatorDark { get { return Theme.Border; } }
        public override Color SeparatorLight { get { return Theme.Border; } }
        public override Color StatusStripGradientBegin { get { return Theme.Panel; } }
        public override Color StatusStripGradientEnd { get { return Theme.Panel; } }
        public override Color GripDark { get { return Theme.Border; } }
        public override Color GripLight { get { return Theme.Border; } }
    }

    // Thanh cong cu toi: nut co vien ro rang, nut dang bat to mau xanh
    class BoldToolRenderer : ToolStripProfessionalRenderer
    {
        public BoldToolRenderer() : base(new DarkColorTable()) { }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (var br = new SolidBrush(Theme.Panel))
                e.Graphics.FillRectangle(br, e.AffectedBounds);
        }

        protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
        {
            var b = e.Item as ToolStripButton;
            bool on = b != null && b.Checked;
            Rectangle r = new Rectangle(0, 1, e.Item.Width - 1, e.Item.Height - 3);
            Color bg = on ? Theme.Blue
                          : (e.Item.Pressed ? Color.FromArgb(71, 85, 105)
                          : (e.Item.Selected ? Theme.Border : Color.FromArgb(38, 52, 74)));
            using (var br = new SolidBrush(bg)) e.Graphics.FillRectangle(br, r);
            using (var pen = new Pen(on ? Theme.Accent : Color.FromArgb(71, 85, 105)))
                e.Graphics.DrawRectangle(pen, r);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            var b = e.Item as ToolStripButton;
            e.TextColor = (b != null && b.Checked) ? Color.White : Theme.Text;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Theme.Text;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using (var pen = new Pen(Theme.Border))
            {
                if (e.Vertical)
                {
                    int x = e.Item.Width / 2;
                    e.Graphics.DrawLine(pen, x, 4, x, e.Item.Height - 4);
                }
                else
                {
                    int y = e.Item.Height / 2;
                    e.Graphics.DrawLine(pen, 4, y, e.Item.Width - 4, y);
                }
            }
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (var pen = new Pen(Theme.Border))
            {
                int y = (e.ToolStrip is StatusStrip) ? 0 : e.ToolStrip.Height - 1;
                e.Graphics.DrawLine(pen, 0, y, e.ToolStrip.Width, y);
            }
        }
    }

    class BufferedListView : ListView
    {
        public BufferedListView() { DoubleBuffered = true; }
    }

    // Thanh do tin hieu dang gradient + kim chi
    class SignalBar : Control
    {
        int val = -100;
        public int Value { get { return val; } set { val = value; Invalidate(); } }

        public SignalBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 42;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            var bar = new Rectangle(10, 6, Width - 22, 18);
            if (bar.Width < 20) return;

            using (var br = new LinearGradientBrush(bar, Color.Red, Color.LimeGreen, 0f))
            {
                var cb = new ColorBlend();
                cb.Colors = new Color[] { Color.Red, Color.OrangeRed, Color.Gold, Color.YellowGreen, Color.LimeGreen };
                cb.Positions = new float[] { 0f, 0.25f, 0.5f, 0.75f, 1f };
                br.InterpolationColors = cb;
                g.FillRectangle(br, bar);
            }
            using (var bp = new Pen(Color.FromArgb(71, 85, 105))) g.DrawRectangle(bp, bar);

            for (int d = -100; d <= -30; d += 10)
            {
                float x = bar.Left + (d + 100) * bar.Width / 70f;
                g.DrawLine(Pens.Gray, x, bar.Bottom, x, bar.Bottom + 3);
                string s = d.ToString();
                SizeF sz = g.MeasureStringT(s, Font);
                g.DrawStringT(s, Font, Theme.MutedBrush, x - sz.Width / 2, bar.Bottom + 3);
            }

            int v = Math.Max(-100, Math.Min(-30, val));
            float mx = bar.Left + (v + 100) * bar.Width / 70f;
            using (var p = new Pen(Color.White, 3f))
                g.DrawLine(p, mx, bar.Top - 2, mx, bar.Bottom + 1);
            g.FillPolygon(Brushes.White, new PointF[] {
                new PointF(mx - 5, bar.Top - 5), new PointF(mx + 5, bar.Top - 5), new PointF(mx, bar.Top + 2) });
        }
    }

    // Bieu do tin hieu theo thoi gian
    class SignalChart : Control
    {
        public List<int> Data = new List<int>();
        public string Title = "";
        public int IntervalSec = 2;
        const int Window = 150;

        public SignalChart()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
        }

        float YOf(float dbm, Rectangle r)
        {
            return r.Bottom - (dbm + 100f) / 80f * r.Height;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            var plot = new Rectangle(46, 26, Width - 62, Height - 54);
            if (plot.Width < 60 || plot.Height < 40) return;

            // vung mau
            FillZone(g, plot, -20, -60, Color.FromArgb(28, 0, 200, 0));
            FillZone(g, plot, -60, -75, Color.FromArgb(28, 230, 200, 0));
            FillZone(g, plot, -75, -100, Color.FromArgb(32, 220, 0, 0));

            using (var grid = new Pen(Theme.Border))
            using (var txt = new SolidBrush(Theme.Muted))
            {
                for (int d = -100; d <= -20; d += 10)
                {
                    float y = YOf(d, plot);
                    g.DrawLine(grid, plot.Left, y, plot.Right, y);
                    g.DrawStringT(d.ToString(), Font, txt, 6, y - 7);
                }
                g.DrawStringT("dBm", Font, txt, 6, 6);
                g.DrawStringT(Title, new Font(Font, FontStyle.Bold), Brushes.White, plot.Left, 6);

                float dx = plot.Width / (float)(Window - 1);
                for (int k = 0; k * 30 < Window; k++)
                {
                    float x = plot.Right - k * 30 * dx;
                    g.DrawLine(grid, x, plot.Top, x, plot.Bottom);
                    int secs = k * 30 * IntervalSec;
                    string lb = k == 0 ? "bây giờ" : (secs >= 60 ? (secs / 60) + " phút" : secs + " giây");
                    SizeF sz = g.MeasureStringT(lb, Font);
                    g.DrawStringT(lb, Font, txt, x - sz.Width / 2, plot.Bottom + 4);
                }
            }

            int start = Math.Max(0, Data.Count - Window);
            int n = Data.Count - start;
            if (n < 1)
            {
                g.DrawStringT("Chưa có dữ liệu - hãy chọn một mạng trong danh sách", Font, Theme.MutedBrush, plot.Left + 10, plot.Top + 10);
                return;
            }

            float step = plot.Width / (float)(Window - 1);
            var pts = new PointF[n];
            double sum = 0;
            int mn = 0, mx = -200;
            for (int i = 0; i < n; i++)
            {
                int v = Data[start + i];
                sum += v;
                if (v > mx) mx = v;
                if (i == 0 || v < mn) mn = v;
                float x = plot.Right - (n - 1 - i) * step;
                float y = YOf(Math.Max(-100, Math.Min(-20, v)), plot);
                pts[i] = new PointF(x, y);
            }
            int avg = (int)Math.Round(sum / n);

            if (n >= 2)
            {
                var poly = new List<PointF>(pts);
                poly.Add(new PointF(pts[n - 1].X, plot.Bottom));
                poly.Add(new PointF(pts[0].X, plot.Bottom));
                using (var fb = new SolidBrush(Color.FromArgb(50, 0, 170, 255)))
                    g.FillPolygon(fb, poly.ToArray());
                using (var pen = new Pen(Color.DeepSkyBlue, 2f))
                    g.DrawLines(pen, pts);
            }

            using (var dash = new Pen(Color.Orange, 1f))
            {
                dash.DashStyle = DashStyle.Dash;
                float ya = YOf(avg, plot);
                g.DrawLine(dash, plot.Left, ya, plot.Right, ya);
                g.DrawStringT("TB " + avg, Font, Brushes.Orange, plot.Right - 56, ya - 16);
            }

            PointF last = pts[n - 1];
            g.FillEllipse(Brushes.White, last.X - 4, last.Y - 4, 8, 8);
            string cur = Data[Data.Count - 1] + " dBm";
            SizeF cs = g.MeasureStringT(cur, Font);
            g.DrawStringT(cur, new Font(Font, FontStyle.Bold), Brushes.White,
                Math.Min(last.X - cs.Width / 2, plot.Right - cs.Width), Math.Max(plot.Top, last.Y - 22));
        }

        void FillZone(Graphics g, Rectangle plot, int hi, int lo, Color c)
        {
            float y1 = YOf(hi, plot), y2 = YOf(lo, plot);
            using (var b = new SolidBrush(c))
                g.FillRectangle(b, plot.Left, y1, plot.Width, y2 - y1);
        }
    }

    // Bieu do kenh (2.4 / 5 / 6 GHz) - moi AP la 1 hinh chuong theo tan so
    class ChannelChart : Control
    {
        public List<WifiAp> Aps = new List<WifiAp>();
        public string Selected;
        readonly string bandName;
        readonly int minMhz, maxMhz, baseMhz, firstCh, lastCh, chStep;
        readonly float halfW;

        static readonly Color[] Palette = new Color[] {
            Color.DeepSkyBlue, Color.Orange, Color.LimeGreen, Color.Violet, Color.Gold,
            Color.Tomato, Color.Turquoise, Color.HotPink, Color.YellowGreen, Color.MediumPurple };

        public ChannelChart(string bandName, int minMhz, int maxMhz, int baseMhz, int firstCh, int lastCh, int chStep, float halfW)
        {
            this.bandName = bandName; this.minMhz = minMhz; this.maxMhz = maxMhz; this.baseMhz = baseMhz;
            this.firstCh = firstCh; this.lastCh = lastCh; this.chStep = chStep; this.halfW = halfW;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
        }

        float XOf(float mhz, Rectangle r) { return r.Left + (mhz - minMhz) * r.Width / (float)(maxMhz - minMhz); }
        float YOf(float dbm, Rectangle r) { return r.Bottom - (dbm + 100f) / 80f * r.Height; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            var plot = new Rectangle(46, 26, Width - 62, Height - 54);
            if (plot.Width < 60 || plot.Height < 40) return;

            using (var grid = new Pen(Theme.Border))
            using (var txt = new SolidBrush(Theme.Muted))
            {
                for (int d = -100; d <= -20; d += 10)
                {
                    float y = YOf(d, plot);
                    g.DrawLine(grid, plot.Left, y, plot.Right, y);
                    g.DrawStringT(d.ToString(), Font, txt, 6, y - 7);
                }

                float pxPerCh = chStep * 5f * plot.Width / (maxMhz - minMhz);
                int every = Math.Max(1, (int)Math.Ceiling(26f / pxPerCh));
                int idx = 0;
                for (int ch = firstCh; ch <= lastCh; ch += chStep, idx++)
                {
                    float x = XOf(baseMhz + 5 * ch, plot);
                    if (x < plot.Left || x > plot.Right) continue;
                    g.DrawLine(grid, x, plot.Top, x, plot.Bottom);
                    if (idx % every == 0)
                    {
                        string s = ch.ToString();
                        SizeF sz = g.MeasureStringT(s, Font);
                        g.DrawStringT(s, Font, txt, x - sz.Width / 2, plot.Bottom + 4);
                    }
                }
                g.DrawStringT("Băng tần " + bandName + " GHz  -  " + Aps.Count + " mạng   (số dưới trục = kênh)",
                    new Font(Font, FontStyle.Bold), Brushes.White, plot.Left, 6);
            }

            var sorted = Aps.OrderBy(a => a.Rssi).ToList();
            foreach (var ap in sorted)
            {
                if (ap.FreqMHz < minMhz - 30 || ap.FreqMHz > maxMhz + 30) continue;
                Color c = Palette[(ap.Ssid.GetHashCode() & 0x7FFFFFFF) % Palette.Length];
                float cx = XOf(ap.FreqMHz, plot);
                float hw = halfW * plot.Width / (maxMhz - minMhz);
                float top = YOf(Math.Max(-100, Math.Min(-20, ap.Rssi)), plot);
                float bottom = plot.Bottom;

                const int N = 25;
                var pts = new PointF[N];
                for (int i = 0; i < N; i++)
                {
                    double t = -1.0 + 2.0 * i / (N - 1);
                    float x = cx + (float)t * hw;
                    float y = bottom - (bottom - top) * (float)Math.Cos(t * Math.PI / 2.0);
                    pts[i] = new PointF(x, y);
                }

                bool sel = ap.Bssid == Selected;
                using (var fb = new SolidBrush(Color.FromArgb(sel ? 90 : 45, c)))
                    g.FillPolygon(fb, pts);
                using (var pen = new Pen(sel ? Color.White : c, sel ? 3f : 1.5f))
                    g.DrawPolygon(pen, pts);

                string label = ap.Ssid;
                SizeF ls = g.MeasureStringT(label, Font);
                using (var lb = new SolidBrush(c))
                    g.DrawStringT(label, Font, lb, cx - ls.Width / 2, top - 15);
            }
        }
    }

    // =====================================================================
    //  SURVEY (HEATMAP) - do song theo vi tri tren so do mat bang
    // =====================================================================
    class SurveyPoint
    {
        public float X, Y;            // toa do chuan hoa 0..1 tren so do
        public DateTime Time;
        public Dictionary<string, int> Rssi = new Dictionary<string, int>(); // "SSID [5G]" -> dBm
    }

    class PendingMeas
    {
        public float X, Y;
        public int Remaining, Total;
        public Dictionary<string, List<int>> Acc = new Dictionary<string, List<int>>();
    }

    class SurveyMap : Control
    {
        public List<SurveyPoint> Points = new List<SurveyPoint>();
        public Image Background;
        public string Key;
        public bool ShowHeat = true, ShowLabels = true;
        public bool Pending;
        public float PendX, PendY;
        public string PendText = "";
        public string CoverageText = "";
        public event Action<float, float> AddRequested;
        public event Action<int> DeleteRequested;

        Bitmap heat;
        bool dirty = true;
        Rectangle lastRect;

        public SurveyMap()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            Cursor = Cursors.Cross;
        }

        public void MarkDirty() { dirty = true; Invalidate(); }

        public Rectangle MapRect()
        {
            int pad = 10;
            var area = new Rectangle(pad, pad, Width - 2 * pad, Height - 2 * pad);
            if (area.Width < 20 || area.Height < 20) return area;
            double ar = Background != null ? (double)Background.Width / Background.Height : 4.0 / 3.0;
            int w = area.Width, h = (int)(w / ar);
            if (h > area.Height) { h = area.Height; w = (int)(h * ar); }
            return new Rectangle(area.Left + (area.Width - w) / 2, area.Top + (area.Height - h) / 2, w, h);
        }

        public void EnsureHeat()
        {
            Rectangle r = MapRect();
            if (r.Width < 20 || r.Height < 20) return;
            if (dirty || r != lastRect)
            {
                lastRect = r;
                BuildHeat(r);
                dirty = false;
            }
        }

        // Noi suy IDW: gia tri tai moi o = trung binh co trong so (gan hon -> trong so lon hon)
        void BuildHeat(Rectangle r)
        {
            CoverageText = "";
            if (heat != null) { heat.Dispose(); heat = null; }
            if (Key == null) return;
            var pts = Points.Where(p => p.Rssi.ContainsKey(Key)).ToList();
            if (pts.Count == 0) return;

            int gw = 90;
            int gh = Math.Max(10, (int)(gw * (double)r.Height / r.Width));
            heat = new Bitmap(gw, gh, PixelFormat.Format32bppArgb);
            double reach = 0.30 * Math.Sqrt((double)r.Width * r.Width + (double)r.Height * r.Height);
            int cov = 0, good = 0, bad = 0;

            for (int j = 0; j < gh; j++)
            {
                for (int i = 0; i < gw; i++)
                {
                    double x = (i + 0.5) / gw, y = (j + 0.5) / gh;
                    double num = 0, den = 0, dmin = double.MaxValue;
                    foreach (var p in pts)
                    {
                        double dx = (x - p.X) * r.Width, dy = (y - p.Y) * r.Height;
                        double d = Math.Sqrt(dx * dx + dy * dy);
                        if (d < dmin) dmin = d;
                        double w = 1.0 / (d * d + 25.0);
                        num += w * p.Rssi[Key];
                        den += w;
                    }
                    double val = num / den;
                    double fade = 1.0 - Math.Max(0.0, dmin - reach * 0.5) / (reach * 0.5);
                    if (fade <= 0) continue;
                    heat.SetPixel(i, j, Color.FromArgb((int)(150 * Math.Min(1.0, fade)), Util.HeatColor(val)));
                    cov++;
                    if (val >= -67) good++;
                    else if (val < -80) bad++;
                }
            }
            if (cov > 0)
                CoverageText = string.Format("Vùng đã đo: tốt (≥ -67 dBm) {0:0}%  |  trung bình {1:0}%  |  yếu (< -80 dBm) {2:0}%",
                    100.0 * good / cov, 100.0 * (cov - good - bad) / cov, 100.0 * bad / cov);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Rectangle r = MapRect();
            if (!r.Contains(e.Location)) return;
            if (e.Button == MouseButtons.Left)
            {
                if (AddRequested != null)
                    AddRequested((e.X - r.Left) / (float)r.Width, (e.Y - r.Top) / (float)r.Height);
            }
            else if (e.Button == MouseButtons.Right)
            {
                int best = -1;
                double bd = 18;
                for (int i = 0; i < Points.Count; i++)
                {
                    double dx = r.Left + Points[i].X * r.Width - e.X, dy = r.Top + Points[i].Y * r.Height - e.Y;
                    double d = Math.Sqrt(dx * dx + dy * dy);
                    if (d < bd) { bd = d; best = i; }
                }
                if (best >= 0 && DeleteRequested != null) DeleteRequested(best);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            Rectangle r = MapRect();
            if (r.Width < 40 || r.Height < 40) return;
            EnsureHeat();

            if (Background != null)
            {
                g.DrawImage(Background, r);
            }
            else
            {
                using (var b = new SolidBrush(Theme.Panel)) g.FillRectangle(b, r);
                using (var gp = new Pen(Theme.Border))
                {
                    for (int k = 1; k < 10; k++)
                    {
                        g.DrawLine(gp, r.Left + k * r.Width / 10, r.Top, r.Left + k * r.Width / 10, r.Bottom);
                        g.DrawLine(gp, r.Left, r.Top + k * r.Height / 10, r.Right, r.Top + k * r.Height / 10);
                    }
                }
                g.DrawStringT("Chưa có sơ đồ - bấm \"Mở sơ đồ...\" để nạp ảnh mặt bằng, hoặc cứ đo trên lưới trống này",
                    Font, Theme.MutedBrush, r.Left + 8, r.Top + 6);
            }
            using (var rp = new Pen(Color.FromArgb(71, 85, 105))) g.DrawRectangle(rp, r);

            if (ShowHeat && heat != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                using (var ia = new ImageAttributes())
                {
                    ia.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(heat, r, 0, 0, heat.Width, heat.Height, GraphicsUnit.Pixel, ia);
                }
            }

            using (var bold = new Font(Font, FontStyle.Bold))
            {
                for (int i = 0; i < Points.Count; i++)
                {
                    SurveyPoint p = Points[i];
                    float px = r.Left + p.X * r.Width, py = r.Top + p.Y * r.Height;
                    int v;
                    bool has = Key != null && p.Rssi.TryGetValue(Key, out v);
                    v = has ? p.Rssi[Key] : 0;
                    Color c = has ? Util.HeatColor(v) : Color.Gray;
                    using (var fb = new SolidBrush(c)) g.FillEllipse(fb, px - 8, py - 8, 16, 16);
                    using (var pen = new Pen(Color.White, 2f)) g.DrawEllipse(pen, px - 8, py - 8, 16, 16);
                    if (ShowLabels)
                    {
                        string t = (i + 1) + ": " + (has ? v.ToString() : "-");
                        g.DrawStringT(t, bold, Brushes.Black, px + 11, py - 6);
                        g.DrawStringT(t, bold, Brushes.White, px + 10, py - 7);
                    }
                }

                if (Pending)
                {
                    float px = r.Left + PendX * r.Width, py = r.Top + PendY * r.Height;
                    using (var pen = new Pen(Color.White, 2f))
                    {
                        pen.DashStyle = DashStyle.Dash;
                        g.DrawEllipse(pen, px - 15, py - 15, 30, 30);
                    }
                    g.DrawStringT("Đang đo " + PendText, bold, Brushes.Black, px + 19, py - 5);
                    g.DrawStringT("Đang đo " + PendText, bold, Brushes.Yellow, px + 18, py - 6);
                }

                // chu giai mau
                if (r.Width > 260 && r.Height > 100)
                {
                    int lx = r.Left + 14, ly = r.Bottom - 26, lw = 180;
                    using (var bg = new SolidBrush(Color.FromArgb(170, 0, 0, 0)))
                        g.FillRectangle(bg, lx - 6, ly - 6, lw + 12, 34);
                    for (int i = 0; i < lw; i++)
                    {
                        using (var pen = new Pen(Util.HeatColor(-90 + 50.0 * i / lw)))
                            g.DrawLine(pen, lx + i, ly, lx + i, ly + 8);
                    }
                    g.DrawStringT("-90", Font, Brushes.White, lx - 6, ly + 8);
                    g.DrawStringT("-65", Font, Brushes.White, lx + lw * 25 / 50 - 8, ly + 8);
                    g.DrawStringT("-40 dBm", Font, Brushes.White, lx + lw - 30, ly + 8);
                }
            }
        }
    }

    // =====================================================================
    //  MAIN FORM
    // =====================================================================
    [DesignerCategory("Code")]
    public class WifiProPanel : UserControl
    {
        WlanClient client;
        List<WlanIface> ifaces = new List<WlanIface>();
        List<WifiAp> aps = new List<WifiAp>();
        ConnInfo conn;
        Dictionary<string, List<int>> history = new Dictionary<string, List<int>>();
        string selBssid;
        bool paused, scanning, beeping, updating;
        int sortCol = 3;
        bool sortAsc = false;
        string logPath;
        // --- theo doi doi mang / mat ket noi ---
        bool haveLastConn;          // da co lan do dau tien chua
        string lastConnSsid, lastConnBssid;   // ket noi o lan do truoc (null = khong ket noi)
        int errCount;               // so lan quet loi lien tiep
        bool refreshPending;        // yeu cau lam moi khi dang quet do
        Timer netDebounce;          // gom nhieu su kien mang thanh 1 lan lam moi
        NetworkAddressChangedEventHandler addrHandler;
        NetworkAvailabilityChangedEventHandler availHandler;

        ToolStrip tool;
        // --- nhat ky ket noi / goi y kenh / canh bao yeu ---
        ListView lvEvents, lvAdvice;
        Label lblAdvice;
        ToolStripComboBox cbWeak;
        int weakCount;
        bool weakAlerted;
        static readonly int[] WeakLevels = new int[] { 0, -65, -70, -75, -80 };

        ToolStripButton btnRefresh, btnPause, btnBeep, btnLog, btnExport, btnClear;
        ToolStripComboBox cbIface, cbInterval;
        ToolStripTextBox txtFilter;
        StatusStrip status;
        ToolStripStatusLabel lblStatus;
        Panel info;
        Label lblBig, lblStats, lblConn;
        SignalBar sigBar;
        SplitContainer split;
        BufferedListView lv;
        TabControl tabs;
        SignalChart chart;
        ChannelChart ch24, ch5, ch6;
        Timer timer;
        SurveyMap map;
        TabPage surveyTab;
        ToolStripComboBox cbNet, cbSamples;
        ToolStripButton btnHeat, btnLabels;
        Label lblSurvey;
        string imgPath;
        bool updatingNet, updatingIface;
        PendingMeas pending;
        Font lvFont, lvBold;

        static readonly int[] IntervalMs = new int[] { 1000, 2000, 3000, 5000 };

        public WifiProPanel()
        {
            Font = new Font("Segoe UI", 9f);
            Size = new Size(1000, 700);
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;

            // ---- list ----
            lvFont = new Font("Segoe UI", 9.5f);
            lvBold = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            lv = new BufferedListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true,
                MultiSelect = false, GridLines = false, HideSelection = false,
                OwnerDraw = true, BorderStyle = BorderStyle.None,
                BackColor = Theme.Bg, ForeColor = Theme.Text, Font = lvFont
            };
            lv.DrawColumnHeader += OnDrawHeader;
            lv.DrawItem += (s, e) => { };
            lv.DrawSubItem += OnDrawSubItem;
            string[] heads = { "SSID", "BSSID (MAC)", "Hãng", "Tín hiệu (dBm)", "Chất lượng", "Kênh", "Tần số (MHz)", "Băng (GHz)", "Chuẩn", "Bảo mật" };
            int[] widths = { 190, 130, 130, 100, 80, 55, 90, 80, 130, 140 };
            for (int i = 0; i < heads.Length; i++) lv.Columns.Add(heads[i], widths[i]);
            lv.SelectedIndexChanged += OnListSelect;
            lv.ColumnClick += (s, e) =>
            {
                if (e.Column == sortCol) sortAsc = !sortAsc;
                else { sortCol = e.Column; sortAsc = (e.Column != 3 && e.Column != 4); }
                FillList();
            };

            // ---- tabs ----
            chart = new SignalChart { Dock = DockStyle.Fill };
            ch24 = new ChannelChart("2.4", 2397, 2487, 2407, 1, 13, 1, 11f) { Dock = DockStyle.Fill };
            ch5 = new ChannelChart("5", 5160, 5840, 5000, 36, 165, 4, 10f) { Dock = DockStyle.Fill };
            ch6 = new ChannelChart("6", 5940, 7130, 5950, 1, 233, 4, 10f) { Dock = DockStyle.Fill };
            tabs = new TabControl
            {
                Dock = DockStyle.Fill,
                DrawMode = TabDrawMode.OwnerDrawFixed,
                ItemSize = new Size(60, 36),
                Padding = new Point(20, 6),
                Font = new Font("Segoe UI", 10f, FontStyle.Bold)
            };
            tabs.DrawItem += (s, e) =>
            {
                Rectangle r = tabs.GetTabRect(e.Index);
                bool sel = e.Index == tabs.SelectedIndex;
                Color bg = sel ? Theme.Blue : Theme.Panel;
                Color fg = sel ? Color.White : Theme.Muted;
                using (var b = new SolidBrush(bg)) e.Graphics.FillRectangle(b, r);
                using (var pen = new Pen(Theme.Border))
                    e.Graphics.DrawRectangle(pen, r.X, r.Y, r.Width - 1, r.Height - 1);
                if (sel)
                    using (var ob = new SolidBrush(Theme.Accent))
                        e.Graphics.FillRectangle(ob, r.X, r.Bottom - 4, r.Width, 4);
                I18n.DrawText(e.Graphics, tabs.TabPages[e.Index].Text, tabs.Font, r, fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            };
            AddTab("Biểu đồ tín hiệu", chart);
            AddTab("Kênh 2.4 GHz", ch24);
            AddTab("Kênh 5 GHz", ch5);
            AddTab("Kênh 6 GHz", ch6);
            AddTab("Nhật ký kết nối", BuildEventsTab());
            AddTab("Gợi ý kênh", BuildAdviceTab());
            surveyTab = AddTab("Khảo sát vị trí (Heatmap)", BuildSurveyTab());
            tabs.SelectedIndexChanged += (s, e) =>
            {
                // tab khao sat: an danh sach de ban do rong toi da
                split.Panel1Collapsed = (tabs.SelectedTab == surveyTab);
                if (split.Panel1Collapsed) UpdateSurveyStats();
            };

            split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, BackColor = Theme.Border, SplitterWidth = 5 };
            split.Panel1.BackColor = Theme.Bg;
            split.Panel2.BackColor = Theme.Bg;
            split.Panel1.Controls.Add(lv);
            split.Panel2.Controls.Add(tabs);

            // ---- info panel ----
            lblBig = new Label
            {
                Dock = DockStyle.Top, Height = 34, Font = new Font("Segoe UI", 15f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft, Text = "Đang chờ dữ liệu..."
            };
            sigBar = new SignalBar { Dock = DockStyle.Top };
            lblStats = new Label { Dock = DockStyle.Top, Height = 20, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.FromArgb(203, 213, 225) };
            lblConn = new Label
            {
                Dock = DockStyle.Top, Height = 20, TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Theme.Accent
            };
            info = new Panel { Dock = DockStyle.Top, Height = 34 + 42 + 20 + 20 + 8, Padding = new Padding(8, 4, 8, 4), BackColor = Theme.Panel };
            info.Controls.Add(lblConn);
            info.Controls.Add(lblStats);
            info.Controls.Add(sigBar);
            info.Controls.Add(lblBig);

            // ---- status ----
            status = new StatusStrip { SizingGrip = false };
            lblStatus = new ToolStripStatusLabel("Sẵn sàng");
            status.Items.Add(lblStatus);
            status.Renderer = new BoldToolRenderer();
            status.BackColor = Theme.Panel;
            lblStatus.ForeColor = Theme.Muted;

            // ---- toolbar ----
            tool = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden };
            cbIface = new ToolStripComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
            cbIface.SelectedIndexChanged += (s, e) => { if (!updatingIface) { ResetData(); haveLastConn = false; } };
            cbInterval = new ToolStripComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 70 };
            cbInterval.Items.AddRange(new object[] { "1 giây", "2 giây", "3 giây", "5 giây" });
            cbInterval.SelectedIndex = 1;
            cbInterval.SelectedIndexChanged += (s, e) =>
            {
                timer.Interval = IntervalMs[cbInterval.SelectedIndex];
                chart.IntervalSec = IntervalMs[cbInterval.SelectedIndex] / 1000;
            };
            btnRefresh = new ToolStripButton("⟳ Làm mới");
            btnRefresh.ToolTipText = "Dò lại card WiFi, xóa dữ liệu cũ và quét lại ngay (dùng khi đổi mạng WiFi)";
            btnRefresh.Click += (s, e) => DoRefresh(false);
            btnPause = new ToolStripButton("Tạm dừng") { CheckOnClick = true };
            btnPause.CheckedChanged += (s, e) =>
            {
                paused = btnPause.Checked;
                btnPause.Text = paused ? "Tiếp tục" : "Tạm dừng";
            };
            btnBeep = new ToolStripButton("Âm báo (dò sóng)") { CheckOnClick = true };
            btnLog = new ToolStripButton("Ghi log CSV") { CheckOnClick = true };
            btnLog.CheckedChanged += OnLogToggle;
            btnExport = new ToolStripButton("Xuất CSV");
            btnExport.Click += OnExport;
            btnClear = new ToolStripButton("Xóa lịch sử");
            btnClear.Click += (s, e) => { history.Clear(); RefreshAll(); };
            txtFilter = new ToolStripTextBox { Width = 120 };
            txtFilter.TextChanged += (s, e) => FillList();

            tool.Items.Add(new ToolStripLabel("Card WiFi:"));
            tool.Items.Add(cbIface);
            tool.Items.Add(btnRefresh);
            tool.Items.Add(new ToolStripLabel("Chu kỳ:"));
            tool.Items.Add(cbInterval);
            tool.Items.Add(new ToolStripSeparator());
            tool.Items.Add(btnPause);
            tool.Items.Add(btnBeep);
            tool.Items.Add(btnLog);
            tool.Items.Add(btnExport);
            tool.Items.Add(btnClear);
            tool.Items.Add(new ToolStripSeparator());
            cbWeak = new ToolStripComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 100 };
            cbWeak.Items.AddRange(new object[] { "Tắt", "< -65 dBm", "< -70 dBm", "< -75 dBm", "< -80 dBm" });
            int wi = HachihiNetworkScanner.UI.AppSettings.GetInt("wifi.weak", 3);
            cbWeak.SelectedIndex = wi >= 0 && wi < WeakLevels.Length ? wi : 3;
            cbWeak.SelectedIndexChanged += (s, e) =>
            {
                HachihiNetworkScanner.UI.AppSettings.SetInt("wifi.weak", cbWeak.SelectedIndex);
                weakCount = 0; weakAlerted = false;
            };
            tool.Items.Add(new ToolStripLabel("Cảnh báo yếu:"));
            tool.Items.Add(cbWeak);
            tool.Items.Add(new ToolStripSeparator());
            tool.Items.Add(new ToolStripLabel("Lọc:"));
            tool.Items.Add(txtFilter);

            StyleBar(tool);
            // thu tu add: control add sau se dock truoc
            Controls.Add(split);
            Controls.Add(status);
            Controls.Add(info);
            Controls.Add(tool);

            timer = new Timer { Interval = 2000 };
            timer.Tick += (s, e) => ScanOnce(false);

            // Tu dong lam moi khi Windows bao doi mang / mat mang / cam rut card WiFi
            netDebounce = new Timer { Interval = 1500 };
            netDebounce.Tick += (s, e) => { netDebounce.Stop(); DoRefresh(true); };
            addrHandler = (s, e) => OnNetworkEvent();
            availHandler = (s, e) => OnNetworkEvent();
            NetworkChange.NetworkAddressChanged += addrHandler;
            NetworkChange.NetworkAvailabilityChanged += availHandler;

            Load += OnFormLoad; // khoi tao lazy: chi mo WLAN khi tab duoc hien lan dau
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (timer != null) timer.Stop();
                if (netDebounce != null) netDebounce.Stop();
                if (addrHandler != null) NetworkChange.NetworkAddressChanged -= addrHandler;
                if (availHandler != null) NetworkChange.NetworkAvailabilityChanged -= availHandler;
                if (client != null) { client.Dispose(); client = null; }
            }
            base.Dispose(disposing);
        }

        static void StyleBar(ToolStrip ts)
        {
            ts.Renderer = new BoldToolRenderer();
            ts.Font = new Font("Segoe UI", 9.5f);
            ts.Padding = new Padding(6, 4, 6, 4);
            ts.BackColor = Theme.Panel;
            foreach (ToolStripItem it in ts.Items)
            {
                if (it is ToolStripButton)
                {
                    it.Padding = new Padding(8, 4, 8, 4);
                    it.Margin = new Padding(2, 1, 2, 2);
                    it.ForeColor = Theme.Text;
                }
                else if (it is ToolStripLabel)
                {
                    it.ForeColor = Theme.Muted;
                }
                else if (it is ToolStripComboBox)
                {
                    var cb = (ToolStripComboBox)it;
                    cb.BackColor = Theme.Bg;
                    cb.ForeColor = Theme.Text;
                    cb.FlatStyle = FlatStyle.Flat;
                }
                else if (it is ToolStripTextBox)
                {
                    var tb = (ToolStripTextBox)it;
                    tb.BackColor = Theme.Bg;
                    tb.ForeColor = Theme.Text;
                    tb.BorderStyle = BorderStyle.FixedSingle;
                }
            }
        }

        TabPage AddTab(string title, Control c)
        {
            var tp = new TabPage(title);
            tp.UseVisualStyleBackColor = false;
            tp.BackColor = Theme.Bg;
            tp.Controls.Add(c);
            tabs.TabPages.Add(tp);
            return tp;
        }

        // ---------- KHAO SAT VI TRI (HEATMAP) ----------
        static string NetKey(WifiAp a) { return a.Ssid + " [" + a.Band + "G]"; }

        static Dictionary<string, int> Snapshot(List<WifiAp> list)
        {
            var d = new Dictionary<string, int>();
            foreach (var a in list)
            {
                string k = NetKey(a);
                int v;
                if (!d.TryGetValue(k, out v) || a.Rssi > v) d[k] = a.Rssi; // nhieu AP cung SSID: lay AP manh nhat
            }
            return d;
        }

        Control BuildSurveyTab()
        {
            map = new SurveyMap { Dock = DockStyle.Fill };
            map.AddRequested += OnMapAdd;
            map.DeleteRequested += OnMapDelete;

            lblSurvey = new Label
            {
                Dock = DockStyle.Bottom, Height = 40, TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 8, 0), BackColor = Theme.Panel, ForeColor = Theme.Text,
                Text = "Cách dùng: nạp ảnh sơ đồ (hoặc dùng lưới trống) → đứng đúng vị trí thật → bấm CHUỘT TRÁI lên sơ đồ để đo. Bấm CHUỘT PHẢI vào một điểm để xóa."
            };

            var bar = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden };
            var bOpen = new ToolStripButton("Mở sơ đồ...");
            bOpen.Click += OnOpenPlan;
            var bNoPlan = new ToolStripButton("Bỏ sơ đồ");
            bNoPlan.Click += (s, e) =>
            {
                if (map.Background != null) { map.Background.Dispose(); map.Background = null; }
                imgPath = null;
                map.MarkDirty();
            };
            cbNet = new ToolStripComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 230 };
            cbNet.SelectedIndexChanged += (s, e) =>
            {
                if (updatingNet) return;
                map.Key = cbNet.SelectedItem as string;
                map.MarkDirty();
                UpdateSurveyStats();
            };
            cbSamples = new ToolStripComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 95 };
            cbSamples.Items.AddRange(new object[] { "1 lần quét", "3 lần quét", "5 lần quét" });
            cbSamples.SelectedIndex = 1;
            btnHeat = new ToolStripButton("Heatmap") { CheckOnClick = true, Checked = true };
            btnHeat.CheckedChanged += (s, e) => { map.ShowHeat = btnHeat.Checked; map.Invalidate(); };
            btnLabels = new ToolStripButton("Nhãn dBm") { CheckOnClick = true, Checked = true };
            btnLabels.CheckedChanged += (s, e) => { map.ShowLabels = btnLabels.Checked; map.Invalidate(); };
            var bUndo = new ToolStripButton("Xóa điểm cuối");
            bUndo.Click += (s, e) =>
            {
                if (map.Points.Count > 0) OnMapDelete(map.Points.Count - 1);
            };
            var bClear = new ToolStripButton("Xóa hết");
            bClear.Click += (s, e) =>
            {
                if (map.Points.Count == 0) return;
                if (I18n.Box("Xóa toàn bộ điểm đo?", "WifiPro", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                map.Points.Clear();
                pending = null; map.Pending = false;
                RefreshNetCombo(); map.MarkDirty(); UpdateSurveyStats();
            };
            var bSave = new ToolStripButton("Lưu khảo sát");
            bSave.Click += OnSaveSurvey;
            var bLoad = new ToolStripButton("Mở khảo sát");
            bLoad.Click += OnLoadSurvey;
            var bPng = new ToolStripButton("Xuất ảnh PNG");
            bPng.Click += OnExportMapPng;

            bar.Items.AddRange(new ToolStripItem[] {
                bOpen, bNoPlan, new ToolStripSeparator(),
                new ToolStripLabel("Xem mạng:"), cbNet,
                new ToolStripLabel("Đo:"), cbSamples, new ToolStripSeparator(),
                btnHeat, btnLabels, new ToolStripSeparator(),
                bUndo, bClear, new ToolStripSeparator(),
                bSave, bLoad, bPng });

            StyleBar(bar);
            var panel = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
            panel.Controls.Add(map);
            panel.Controls.Add(lblSurvey);
            panel.Controls.Add(bar);
            return panel;
        }

        void OnMapAdd(float nx, float ny)
        {
            if (client == null || cbIface.SelectedIndex < 0)
            {
                I18n.Box("Chưa có card WiFi để đo.", "WifiPro");
                return;
            }
            if (paused)
            {
                I18n.Box("Đang tạm dừng quét. Bấm \"Tiếp tục\" rồi đo lại.", "WifiPro");
                return;
            }
            if (pending != null)
            {
                lblSurvey.Text = "Đang đo điểm trước - hãy đứng yên đến khi xong.";
                return;
            }
            int n = cbSamples.SelectedIndex == 0 ? 1 : (cbSamples.SelectedIndex == 1 ? 3 : 5);
            pending = new PendingMeas { X = nx, Y = ny, Remaining = n, Total = n };
            map.Pending = true; map.PendX = nx; map.PendY = ny; map.PendText = "0/" + n;
            map.Invalidate();
            lblSurvey.Text = "Đang đo (0/" + n + ") - hãy đứng yên tại vị trí này...";
        }

        // goi sau moi lan quet xong
        void FeedPending()
        {
            if (pending == null) return;
            foreach (var kv in Snapshot(aps))
            {
                List<int> l;
                if (!pending.Acc.TryGetValue(kv.Key, out l)) { l = new List<int>(); pending.Acc[kv.Key] = l; }
                l.Add(kv.Value);
            }
            pending.Remaining--;
            int done = pending.Total - pending.Remaining;
            map.PendText = done + "/" + pending.Total;

            if (pending.Remaining > 0)
            {
                lblSurvey.Text = "Đang đo (" + done + "/" + pending.Total + ") - hãy đứng yên...";
                map.Invalidate();
                return;
            }

            var sp = new SurveyPoint { X = pending.X, Y = pending.Y, Time = DateTime.Now };
            foreach (var kv in pending.Acc) sp.Rssi[kv.Key] = (int)Math.Round(kv.Value.Average());
            map.Points.Add(sp);
            pending = null;
            map.Pending = false;
            RefreshNetCombo();
            map.MarkDirty();
            UpdateSurveyStats();
            Task.Run(() => { try { Native.Beep(1200, 150); } catch { } });
        }

        void OnMapDelete(int idx)
        {
            if (idx < 0 || idx >= map.Points.Count) return;
            map.Points.RemoveAt(idx);
            RefreshNetCombo();
            map.MarkDirty();
            UpdateSurveyStats();
        }

        void RefreshNetCombo()
        {
            var counts = new Dictionary<string, int>();
            foreach (var p in map.Points)
                foreach (var k in p.Rssi.Keys)
                {
                    int c;
                    counts.TryGetValue(k, out c);
                    counts[k] = c + 1;
                }

            string keep = cbNet.SelectedItem as string;
            updatingNet = true;
            cbNet.Items.Clear();
            foreach (var kv in counts.OrderByDescending(x => x.Value).ThenBy(x => x.Key)) cbNet.Items.Add(kv.Key);
            if (cbNet.Items.Count > 0)
            {
                int idx = keep != null ? cbNet.Items.IndexOf(keep) : -1;
                if (idx < 0)
                {
                    var ca = aps.FirstOrDefault(a => a.Connected);
                    idx = ca != null ? cbNet.Items.IndexOf(NetKey(ca)) : -1;
                    if (idx < 0) idx = 0;
                }
                cbNet.SelectedIndex = idx;
            }
            updatingNet = false;
            map.Key = cbNet.SelectedItem as string;
        }

        void UpdateSurveyStats()
        {
            map.EnsureHeat();
            string key = map.Key;
            if (key == null || map.Points.Count == 0)
            {
                lblSurvey.Text = "Chưa có điểm đo nào. Đứng tại vị trí thật rồi bấm lên sơ đồ.";
                return;
            }
            int n = 0, best = -1, worst = -1, bv = -200, wv = 0;
            double sum = 0;
            for (int i = 0; i < map.Points.Count; i++)
            {
                int v;
                if (!map.Points[i].Rssi.TryGetValue(key, out v)) continue;
                n++; sum += v;
                if (v > bv) { bv = v; best = i; }
                if (worst < 0 || v < wv) { wv = v; worst = i; }
            }
            if (n == 0) { lblSurvey.Text = "Mạng này chưa có dữ liệu ở điểm đo nào."; return; }
            lblSurvey.Text = string.Format("{0} điểm đo  |  TB {1:0} dBm  |  Mạnh nhất: điểm {2} ({3} dBm)  |  Yếu nhất: điểm {4} ({5} dBm){6}",
                n, sum / n, best + 1, bv, worst + 1, wv,
                map.CoverageText.Length > 0 ? "\n" + map.CoverageText : "");
        }

        void OnOpenPlan(object sender, EventArgs e)
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Filter = "Ảnh sơ đồ|*.png;*.jpg;*.jpeg;*.bmp;*.gif";
                if (dlg.ShowDialog(this) == DialogResult.OK) LoadPlan(dlg.FileName);
            }
        }

        void LoadPlan(string path)
        {
            try
            {
                using (var tmp = Image.FromFile(path))
                {
                    double sc = Math.Min(1.0, 2000.0 / Math.Max(tmp.Width, tmp.Height));
                    var bmp = new Bitmap(tmp, Math.Max(1, (int)(tmp.Width * sc)), Math.Max(1, (int)(tmp.Height * sc)));
                    if (map.Background != null) map.Background.Dispose();
                    map.Background = bmp;
                }
                imgPath = path;
                map.MarkDirty();
                UpdateSurveyStats();
            }
            catch (Exception ex)
            {
                I18n.Box("Không mở được ảnh: " + ex.Message, "WifiPro");
            }
        }

        void OnSaveSurvey(object sender, EventArgs e)
        {
            if (map.Points.Count == 0) { I18n.Box("Chưa có điểm đo để lưu."); return; }
            using (var dlg = new SaveFileDialog())
            {
                dlg.Filter = "Khảo sát WifiPro (*.wsurvey)|*.wsurvey";
                dlg.FileName = "KhaoSat_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".wsurvey";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                var sb = new StringBuilder();
                sb.AppendLine("WIFIPRO-SURVEY,1");
                sb.AppendLine("IMG," + Uri.EscapeDataString(imgPath ?? ""));
                foreach (var p in map.Points)
                {
                    var parts = new List<string>();
                    foreach (var kv in p.Rssi) parts.Add(Uri.EscapeDataString(kv.Key) + "=" + kv.Value);
                    sb.AppendLine("P," + p.X.ToString("R", CultureInfo.InvariantCulture) + "," +
                        p.Y.ToString("R", CultureInfo.InvariantCulture) + "," +
                        p.Time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "," +
                        string.Join("|", parts.ToArray()));
                }
                try { File.WriteAllText(dlg.FileName, I18n.TranslateDoc(sb.ToString()), new UTF8Encoding(true)); }
                catch (Exception ex) { I18n.Box(ex.Message); }
            }
        }

        void OnLoadSurvey(object sender, EventArgs e)
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Filter = "Khảo sát WifiPro (*.wsurvey)|*.wsurvey";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var pts = new List<SurveyPoint>();
                    string img = null;
                    foreach (string line in File.ReadAllLines(dlg.FileName, Encoding.UTF8))
                    {
                        if (line.StartsWith("IMG,")) img = Uri.UnescapeDataString(line.Substring(4));
                        else if (line.StartsWith("P,"))
                        {
                            string[] f = line.Split(new char[] { ',' }, 5);
                            if (f.Length < 5) continue;
                            var sp = new SurveyPoint();
                            sp.X = float.Parse(f[1], CultureInfo.InvariantCulture);
                            sp.Y = float.Parse(f[2], CultureInfo.InvariantCulture);
                            DateTime t;
                            if (DateTime.TryParse(f[3], CultureInfo.InvariantCulture, DateTimeStyles.None, out t)) sp.Time = t;
                            foreach (string kv in f[4].Split('|'))
                            {
                                int eq = kv.LastIndexOf('=');
                                if (eq <= 0) continue;
                                sp.Rssi[Uri.UnescapeDataString(kv.Substring(0, eq))] =
                                    int.Parse(kv.Substring(eq + 1), CultureInfo.InvariantCulture);
                            }
                            pts.Add(sp);
                        }
                    }
                    map.Points = pts;
                    pending = null; map.Pending = false;
                    if (!string.IsNullOrEmpty(img))
                    {
                        if (File.Exists(img)) LoadPlan(img);
                        else I18n.Box("Không thấy ảnh sơ đồ cũ:\n" + img + "\nHãy bấm \"Mở sơ đồ...\" để chọn lại.", "WifiPro");
                    }
                    RefreshNetCombo();
                    map.MarkDirty();
                    UpdateSurveyStats();
                }
                catch (Exception ex)
                {
                    I18n.Box("File khảo sát không hợp lệ: " + ex.Message, "WifiPro");
                }
            }
        }

        void OnExportMapPng(object sender, EventArgs e)
        {
            if (map.Points.Count == 0) { I18n.Box("Chưa có điểm đo để xuất."); return; }
            using (var dlg = new SaveFileDialog())
            {
                dlg.Filter = "PNG (*.png)|*.png";
                dlg.FileName = "Heatmap_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".png";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    using (var bmp = new Bitmap(map.Width, map.Height))
                    {
                        map.DrawToBitmap(bmp, new Rectangle(0, 0, map.Width, map.Height));
                        bmp.Save(dlg.FileName, ImageFormat.Png);
                    }
                }
                catch (Exception ex) { I18n.Box(ex.Message); }
            }
        }

        void OnFormLoad(object sender, EventArgs e)
        {
            try { split.SplitterDistance = Math.Max(120, split.Height * 38 / 100); } catch { }
            try
            {
                client = new WlanClient();
                client.AcmEvent += OnAcmEvent;
                client.EnableEvents();
                ifaces = client.GetInterfaces();
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Lỗi: " + ex.Message;
                I18n.Box(ex.Message, "WifiPro", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (ifaces.Count == 0)
            {
                lblStatus.Text = "Không tìm thấy card WiFi trên máy này.";
                lblBig.Text = "Không có card WiFi";
                return;
            }
            foreach (var i in ifaces) cbIface.Items.Add(i);
            cbIface.SelectedIndex = 0; // se goi ResetData
            timer.Start();
            ScanOnce(true);
        }

        void ResetData()
        {
            history.Clear();
            aps.Clear();
            conn = null;
            selBssid = null;
            lv.Items.Clear();
        }

        // su kien tu he dieu hanh (co the den tu thread khac) -> gom lai roi lam moi
        void OnNetworkEvent()
        {
            try
            {
                if (IsDisposed || !IsHandleCreated) return;
                BeginInvoke((Action)(() =>
                {
                    if (IsDisposed || netDebounce == null) return;
                    netDebounce.Stop();
                    netDebounce.Start(); // reset bo dem 1.5s
                }));
            }
            catch { }
        }

        // Lam moi: mo lai WLAN API, dò lai danh sach card, xoa du lieu cu, quet ngay.
        // auto = true khi do he thong tu kich hoat (khong hien hop thoai loi).
        void DoRefresh(bool auto)
        {
            if (IsDisposed) return;
            if (scanning) { refreshPending = true; return; } // doi quet xong roi lam moi
            refreshPending = false;

            Guid? keep = null;
            if (cbIface.SelectedItem is WlanIface) keep = ((WlanIface)cbIface.SelectedItem).Id;

            try
            {
                if (client != null) { client.Dispose(); client = null; }
                client = new WlanClient();
                client.AcmEvent += OnAcmEvent;
                client.EnableEvents();
                ifaces = client.GetInterfaces();
            }
            catch (Exception ex)
            {
                client = null;
                lblStatus.Text = "Lỗi làm mới: " + ex.Message;
                if (!auto) I18n.Box(ex.Message, "WifiPro", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            updatingIface = true; // chan ResetData lap khi do lai combo
            try
            {
                cbIface.Items.Clear();
                foreach (var i in ifaces) cbIface.Items.Add(i);
                int idx = 0;
                if (keep.HasValue)
                    for (int i = 0; i < ifaces.Count; i++)
                        if (ifaces[i].Id == keep.Value) { idx = i; break; }
                if (ifaces.Count > 0) cbIface.SelectedIndex = idx;
            }
            finally { updatingIface = false; }

            ResetData();
            haveLastConn = false;
            errCount = 0;

            if (ifaces.Count == 0)
            {
                lblBig.Text = "Không có card WiFi";
                lblBig.ForeColor = Color.FromArgb(239, 68, 68);
                lblConn.ForeColor = Color.FromArgb(239, 68, 68);
                lblConn.Text = "Đã ngưng kết nối: không tìm thấy card WiFi (đã tắt/rút card?). Bấm \"Làm mới\" sau khi bật lại.";
                lblStats.Text = "";
                chart.Data = new List<int>();
                chart.Invalidate();
                RefreshAll();
                lblStatus.Text = "Không tìm thấy card WiFi trên máy này.";
                return;
            }

            lblStatus.Text = auto ? "Phát hiện thay đổi mạng - đang đo lại..." : "Đang làm mới...";
            if (!timer.Enabled) timer.Start();
            ScanOnce(true);
        }

        async void ScanOnce(bool force)
        {
            if (scanning || client == null || cbIface.SelectedIndex < 0) return;
            if (paused && !force) return;
            scanning = true;
            try
            {
                Guid g = ((WlanIface)cbIface.SelectedItem).Id;
                var c = client;
                ScanResult res = await Task.Run(() =>
                {
                    var r = new ScanResult();
                    if (force)
                    {
                        // BUG-06: cho thong bao scan_complete tu Windows (toi da 3s) thay vi Sleep co dinh 1.5s
                        c.ScanAndWait(g, 3000); // quet that truoc de khong lay danh sach cache cua mang cu
                    }
                    r.Aps = c.GetBssList(g);
                    r.Conn = c.GetConnection(g);
                    c.Scan(g); // yeu cau quet moi cho lan sau
                    return r;
                });
                if (IsDisposed) return;
                errCount = 0;
                Apply(res);
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Lỗi quét: " + ex.Message;
                errCount++;
                if (errCount >= 3) refreshPending = true; // handle WLAN co the hong (sleep/resume, doi card) -> mo lai
            }
            finally
            {
                scanning = false;
                if (refreshPending && !IsDisposed)
                {
                    refreshPending = false;
                    DoRefresh(true);
                }
            }
        }

        void Apply(ScanResult res)
        {
            aps = res.Aps;
            conn = res.Conn;
            DetectConnChange();
            foreach (var a in aps)
            {
                a.Connected = conn != null && string.Equals(a.Bssid, conn.Bssid, StringComparison.OrdinalIgnoreCase);
                List<int> h;
                if (!history.TryGetValue(a.Bssid, out h))
                {
                    h = new List<int>();
                    history[a.Bssid] = h;
                }
                h.Add(a.Rssi);
                if (h.Count > 1800) h.RemoveRange(0, h.Count - 1800);
            }

            WriteLog();
            RefreshAll();
            FeedPending();
            PublishContext();
            CheckWeakSignal();
            UpdateAdvice();

            if (btnBeep.Checked)
            {
                var sel = aps.FirstOrDefault(a => a.Bssid == selBssid);
                if (sel != null) DoBeep(sel.Rssi);
            }
        }

        // So sanh ket noi hien tai voi lan truoc: doi mang / roaming / mat ket noi
        // ================= SU KIEN / NHAT KY / GOI Y KENH / CANH BAO =================
        void OnAcmEvent(uint code)
        {
            // 10 = ket noi xong, 21 = ngat ket noi, 13/14 = cam/rut card WiFi
            if (code == 10 || code == 21 || code == 13 || code == 14)
            {
                if (code == 13 || code == 14)
                {
                    string msg = code == 13 ? "Card WiFi được bật / cắm vào" : "Card WiFi bị tắt / rút ra";
                    try { if (IsHandleCreated && !IsDisposed) BeginInvoke((Action)(() => LogEvent("Card WiFi", msg, 0))); } catch { }
                }
                OnNetworkEvent(); // gom lai roi lam moi sau ~1.5s
            }
        }

        void LogEvent(string kind, string detail, int rssi)
        {
            if (lvEvents == null) return;
            var it = new ListViewItem(DateTime.Now.ToString("dd/MM HH:mm:ss"));
            it.SubItems.Add(kind);
            it.SubItems.Add(detail);
            it.SubItems.Add(rssi < 0 ? rssi + " dBm" : "");
            lvEvents.Items.Insert(0, it);
            while (lvEvents.Items.Count > 500) lvEvents.Items.RemoveAt(lvEvents.Items.Count - 1);
            HachihiNetworkScanner.UI.WifiContext.AddEvent(kind, detail, rssi);
        }

        static ListView MakeDarkList(string[] cols, int[] widths)
        {
            var l = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false,
                HideSelection = false, OwnerDraw = true, BorderStyle = BorderStyle.None,
                BackColor = Theme.Bg, ForeColor = Theme.Text, Font = new Font("Segoe UI", 9.5f)
            };
            for (int i = 0; i < cols.Length; i++) l.Columns.Add(cols[i], widths[i]);
            l.DrawColumnHeader += (s, e) =>
            {
                using (var b = new SolidBrush(Theme.Panel)) e.Graphics.FillRectangle(b, e.Bounds);
                using (var p = new Pen(Theme.Border)) e.Graphics.DrawRectangle(p, e.Bounds.X, e.Bounds.Y, e.Bounds.Width - 1, e.Bounds.Height - 1);
                I18n.DrawText(e.Graphics, e.Header.Text, l.Font, e.Bounds, Theme.Muted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            };
            l.DrawItem += (s, e) => { e.DrawDefault = true; };
            l.DrawSubItem += (s, e) => { e.DrawDefault = true; };
            return l;
        }

        Control BuildEventsTab()
        {
            lvEvents = MakeDarkList(new[] { "Thời gian", "Sự kiện", "Chi tiết", "Tín hiệu" }, new[] { 120, 150, 560, 90 });
            return lvEvents;
        }

        Control BuildAdviceTab()
        {
            lvAdvice = MakeDarkList(new[] { "Băng tần", "Gợi ý", "Chi tiết" }, new[] { 110, 190, 640 });
            lblAdvice = new Label
            {
                Dock = DockStyle.Top, Height = 54, Padding = new Padding(10, 6, 10, 0), ForeColor = Theme.Accent,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold), Text = "Đang chờ dữ liệu quét WiFi..."
            };
            var p = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
            p.Controls.Add(lvAdvice);
            p.Controls.Add(lblAdvice);
            return p;
        }

        void UpdateAdvice()
        {
            if (lvAdvice == null) return;
            var adv = HachihiNetworkScanner.UI.ChannelAdvisor.Analyze(aps);
            lblAdvice.Text = adv.Summary.Length > 0 ? adv.Summary : "Chưa có dữ liệu mạng xung quanh để gợi ý kênh.";
            lvAdvice.BeginUpdate();
            lvAdvice.Items.Clear();
            if (adv.Rec24 != 0)
            {
                var it = new ListViewItem("2.4 GHz"); it.SubItems.Add("★ Nên dùng kênh " + adv.Rec24); it.SubItems.Add(adv.Detail24);
                lvAdvice.Items.Add(it);
            }
            if (adv.Rec5 != 0)
            {
                var it = new ListViewItem("5 GHz"); it.SubItems.Add("★ Nên dùng kênh " + adv.Rec5); it.SubItems.Add(adv.Detail5);
                lvAdvice.Items.Add(it);
            }
            if (adv.Current.Length > 0)
            {
                var it = new ListViewItem("Mạng của bạn"); it.SubItems.Add("Kênh hiện tại"); it.SubItems.Add(adv.Current);
                lvAdvice.Items.Add(it);
            }
            lvAdvice.EndUpdate();
            HachihiNetworkScanner.UI.WifiContext.ChannelAdvice = adv.Summary;
        }

        // day trang thai chi tiet cho thanh trang thai / Speed Test / bao cao
        void PublishContext()
        {
            var me = aps.FirstOrDefault(a => a.Connected);
            var list = new List<HachihiNetworkScanner.UI.WifiApInfo>();
            foreach (var a in aps)
                list.Add(new HachihiNetworkScanner.UI.WifiApInfo
                {
                    Ssid = a.Ssid, Bssid = a.Bssid, Band = a.Band, Phy = a.Phy, Security = a.Security,
                    Rssi = a.Rssi, Channel = a.Channel, Quality = a.Quality, Connected = a.Connected
                });
            HachihiNetworkScanner.UI.WifiContext.UpdateDetail(conn != null, conn != null ? conn.Ssid : "", conn != null ? conn.Bssid : "",
                me != null ? me.Rssi : (conn != null ? conn.Quality / 2 - 100 : 0), conn != null ? conn.Quality : 0,
                me != null ? me.Channel : 0, me != null ? me.Band : "", list);
        }

        // tin hieu yeu lien tuc 3 lan quet -> canh bao
        void CheckWeakSignal()
        {
            int level = WeakLevels[Math.Max(0, Math.Min(WeakLevels.Length - 1, cbWeak.SelectedIndex))];
            var me = aps.FirstOrDefault(a => a.Connected);
            if (level == 0 || me == null) { weakCount = 0; weakAlerted = false; return; }
            if (me.Rssi < level) weakCount++;
            else if (me.Rssi >= level + 4)
            {
                if (weakAlerted) LogEvent("Tín hiệu phục hồi", me.Ssid + " đã trở lại mức tốt", me.Rssi);
                weakCount = 0; weakAlerted = false;
            }
            if (weakCount >= 3 && !weakAlerted)
            {
                weakAlerted = true;
                LogEvent("Tín hiệu yếu", me.Ssid + " thấp hơn ngưỡng " + level + " dBm", me.Rssi);
                HachihiNetworkScanner.UI.AlertService.Raise(HachihiNetworkScanner.UI.AlertLevel.Warning, "Tín hiệu WiFi yếu",
                    "\"" + me.Ssid + "\" chỉ còn " + me.Rssi + " dBm (ngưỡng " + level + "). Hãy lại gần router hoặc đổi vị trí.",
                    "wifi", "wifi.weak", 180);
            }
        }

        void DetectConnChange()
        {
            string ssid = conn != null ? conn.Ssid : null;
            string bssid = conn != null ? conn.Bssid : null;
            if (!haveLastConn)
            {
                haveLastConn = true;
                lastConnSsid = ssid; lastConnBssid = bssid;
                return;
            }
            bool ssidChanged = !string.Equals(ssid, lastConnSsid, StringComparison.Ordinal);
            bool bssidChanged = !string.Equals(bssid, lastConnBssid, StringComparison.OrdinalIgnoreCase);
            if (!ssidChanged && !bssidChanged) return;

            if (ssidChanged)
            {
                // sang mang WiFi khac (hoac mat/co lai ket noi): bo lich su & lua chon cu, do lai tu dau
                history.Clear();
                selBssid = null;
                chart.Data = new List<int>();
                weakCount = 0; weakAlerted = false;
                if (conn == null)
                {
                    lblStatus.Text = "Đã ngưng kết nối WiFi \"" + lastConnSsid + "\" - đang dò sóng các mạng xung quanh.";
                    LogEvent("Mất kết nối", "Đã ngắt khỏi \"" + lastConnSsid + "\"", 0);
                    HachihiNetworkScanner.UI.AlertService.Raise(HachihiNetworkScanner.UI.AlertLevel.Warning, "WiFi đã ngắt kết nối",
                        "Máy vừa mất kết nối mạng \"" + lastConnSsid + "\".", "wifi", "wifi.disc", 60);
                }
                else if (lastConnSsid == null)
                {
                    lblStatus.Text = "Đã kết nối WiFi \"" + ssid + "\" - đo lại từ đầu.";
                    LogEvent("Đã kết nối", "Mạng \"" + ssid + "\"  (" + bssid + ")", 0);
                }
                else
                {
                    lblStatus.Text = "Đã chuyển từ \"" + lastConnSsid + "\" sang \"" + ssid + "\" - đo lại từ đầu.";
                    LogEvent("Chuyển mạng", "\"" + lastConnSsid + "\"  →  \"" + ssid + "\"", 0);
                }
            }
            else if (conn != null)
            {
                // roaming cung SSID: ghi nhat ky, tu dong theo AP moi dang ket noi
                var np = aps.FirstOrDefault(a => string.Equals(a.Bssid, bssid, StringComparison.OrdinalIgnoreCase));
                LogEvent("Roaming", "\"" + ssid + "\": " + lastConnBssid + " → " + bssid
                    + (np != null ? "  (kênh " + np.Channel + ", " + np.Band + " GHz)" : ""), np != null ? np.Rssi : 0);
                if (selBssid != null && string.Equals(selBssid, lastConnBssid, StringComparison.OrdinalIgnoreCase))
                    selBssid = null;
            }
            lastConnSsid = ssid; lastConnBssid = bssid;
        }

        void RefreshAll()
        {
            UpdateInfo();
            FillList();

            ch24.Aps = aps.Where(a => a.Band == "2.4").ToList();
            ch5.Aps = aps.Where(a => a.Band == "5").ToList();
            ch6.Aps = aps.Where(a => a.Band == "6").ToList();
            ch24.Selected = ch5.Selected = ch6.Selected = selBssid;
            ch24.Invalidate(); ch5.Invalidate(); ch6.Invalidate();

            lblStatus.Text = string.Format("{0} mạng (2.4G: {1} | 5G: {2} | 6G: {3})  -  cập nhật {4:HH:mm:ss}{5}",
                aps.Count, ch24.Aps.Count, ch5.Aps.Count, ch6.Aps.Count, DateTime.Now,
                logPath != null ? "  -  đang ghi: " + logPath : "");
        }

        void UpdateInfo()
        {
            if (selBssid == null || !aps.Any(a => a.Bssid == selBssid))
            {
                var pick = aps.FirstOrDefault(a => a.Connected) ?? aps.OrderByDescending(a => a.Rssi).FirstOrDefault();
                selBssid = pick != null ? pick.Bssid : null;
            }

            lblConn.ForeColor = conn != null ? Theme.Accent : Color.FromArgb(239, 68, 68);
            if (conn != null)
                lblConn.Text = string.Format("Đang kết nối: {0}  ({1})   |   Chất lượng {2}%   |   Nhận {3:0.#} Mbps   |   Gửi {4:0.#} Mbps",
                    conn.Ssid, conn.Bssid, conn.Quality, conn.RxMbps, conn.TxMbps);
            else
                lblConn.Text = "ĐÃ NGƯNG KẾT NỐI: hiện không kết nối mạng WiFi nào (đang dò sóng các mạng xung quanh). Bấm \"Làm mới\" để đo lại.";

            var ap = aps.FirstOrDefault(a => a.Bssid == selBssid);
            if (ap == null)
            {
                lblBig.Text = "Không có mạng nào";
                lblBig.ForeColor = Theme.Text;
                lblStats.Text = "Kiểm tra: WiFi đã bật chưa? Windows 10/11 cần bật Cài đặt > Quyền riêng tư > Vị trí.";
                chart.Data = new List<int>();
                chart.Invalidate();
                return;
            }

            lblBig.Text = string.Format("{0}    {1} dBm    ({2})", ap.Ssid, ap.Rssi, Util.Rating(ap.Rssi));
            lblBig.ForeColor = Util.RssiColor(ap.Rssi);
            sigBar.Value = ap.Rssi;

            List<int> h;
            history.TryGetValue(ap.Bssid, out h);
            string st = "";
            if (h != null && h.Count > 0)
                st = string.Format("   |   Min {0} / TB {1:0} / Max {2} dBm ({3} mẫu)", h.Min(), h.Average(), h.Max(), h.Count);
            lblStats.Text = string.Format("{0}   |   Kênh {1} ({2} MHz, {3} GHz)   |   {4}   |   {5}   |   Chất lượng {6}%{7}",
                ap.Bssid, ap.Channel, ap.FreqMHz, ap.Band, ap.Phy, ap.Security, ap.Quality, st);

            chart.Data = h != null ? new List<int>(h) : new List<int>();
            chart.Title = ap.Ssid + "  [" + ap.Bssid + "]";
            chart.Invalidate();
        }

        // Gan hang cho tung AP va danh dau cac SSID co AP khac hang (mesh/repeater hop phap cung co the khac hang,
        // nen day chi la goi y de nguoi dung kiem tra, khong ket luan la AP gia mao).
        void AssignVendors()
        {
            foreach (var a in aps) a.Vendor = Util.ApVendor(a.Bssid);

            var vendorsBySsid = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            foreach (var a in aps)
            {
                if (string.IsNullOrEmpty(a.Ssid) || !Util.IsKnownVendor(a.Vendor)) continue;
                HashSet<string> set;
                if (!vendorsBySsid.TryGetValue(a.Ssid, out set))
                {
                    set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    vendorsBySsid[a.Ssid] = set;
                }
                set.Add(a.Vendor);
            }
            foreach (var a in aps)
            {
                HashSet<string> set;
                a.VendorMix = !string.IsNullOrEmpty(a.Ssid) && vendorsBySsid.TryGetValue(a.Ssid, out set) && set.Count > 1;
            }
        }

        void FillList()
        {
            string f = txtFilter.Text.Trim().ToLowerInvariant();
            AssignVendors();
            var view = aps.Where(a => f.Length == 0 ||
                a.Ssid.ToLowerInvariant().Contains(f) || a.Bssid.ToLowerInvariant().Contains(f) ||
                (a.Vendor ?? "").ToLowerInvariant().Contains(f)).ToList();
            view.Sort(CompareAp);

            updating = true;
            lv.BeginUpdate();
            int top = lv.TopItem != null ? lv.TopItem.Index : 0;
            lv.Items.Clear();
            foreach (var a in view)
            {
                var it = new ListViewItem((a.Connected ? "★ " : "") + a.Ssid);
                it.SubItems.Add(a.Bssid);
                it.SubItems.Add((a.VendorMix ? "⚠ " : "") + a.Vendor);
                it.SubItems.Add(a.Rssi.ToString());
                it.SubItems.Add(a.Quality + "%");
                it.SubItems.Add(a.Channel.ToString());
                it.SubItems.Add(a.FreqMHz.ToString());
                it.SubItems.Add(a.Band);
                it.SubItems.Add(a.Phy);
                it.SubItems.Add(a.Security);
                it.ForeColor = Util.RssiColor(a.Rssi);
                if (a.Connected) it.Font = new Font(lv.Font, FontStyle.Bold);
                it.Tag = a;
                lv.Items.Add(it);
                if (a.Bssid == selBssid) it.Selected = true;
            }
            if (lv.Items.Count > top && top > 0) lv.TopItem = lv.Items[top];
            lv.EndUpdate();
            updating = false;
        }

        const TextFormatFlags CellFlags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;

        void OnDrawHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            var g = e.Graphics;
            using (var br = new SolidBrush(Theme.Panel)) g.FillRectangle(br, e.Bounds);
            using (var pen = new Pen(Theme.Border))
            {
                g.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                g.DrawLine(pen, e.Bounds.Right - 1, e.Bounds.Top + 4, e.Bounds.Right - 1, e.Bounds.Bottom - 5);
            }
            string t = e.Header.Text;
            if (e.ColumnIndex == sortCol) t += sortAsc ? "  ▲" : "  ▼";
            var r = new Rectangle(e.Bounds.X + 6, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 8), e.Bounds.Height);
            I18n.DrawText(g, t, lvBold, r, e.ColumnIndex == sortCol ? Theme.Accent : Theme.Text, CellFlags);
        }

        void OnDrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            Rectangle b = e.Bounds;
            if (e.ColumnIndex == 0) b.Width = lv.Columns[0].Width;
            bool sel = e.Item.Selected;
            Color bg = sel ? Color.FromArgb(30, 64, 115)
                           : ((e.ItemIndex & 1) == 0 ? Theme.Bg : Color.FromArgb(19, 29, 50));
            using (var br = new SolidBrush(bg)) e.Graphics.FillRectangle(br, b);

            var ap = e.Item.Tag as WifiAp;
            Color fg = Theme.Text;
            Font f = lvFont;
            if (ap != null && (e.ColumnIndex == 3 || e.ColumnIndex == 4)) { fg = Util.RssiColor(ap.Rssi); f = lvBold; }
            else if (ap != null && e.ColumnIndex == 0 && ap.Connected) { fg = Theme.Accent; f = lvBold; }
            else if (e.ColumnIndex == 1) fg = Theme.Muted;
            else if (ap != null && e.ColumnIndex == 2)
            {
                if (ap.VendorMix) { fg = Color.FromArgb(251, 191, 36); f = lvBold; }
                else if (!Util.IsKnownVendor(ap.Vendor)) fg = Theme.Muted;
            }

            var tr = new Rectangle(b.X + 4, b.Y, Math.Max(0, b.Width - 6), b.Height);
            I18n.DrawText(e.Graphics, e.SubItem.Text, f, tr, fg, CellFlags);
        }

        int CompareAp(WifiAp a, WifiAp b)
        {
            int r;
            switch (sortCol)
            {
                case 0: r = string.Compare(a.Ssid, b.Ssid, StringComparison.CurrentCultureIgnoreCase); break;
                case 1: r = string.Compare(a.Bssid, b.Bssid, StringComparison.Ordinal); break;
                case 2: r = string.Compare(a.Vendor, b.Vendor, StringComparison.CurrentCultureIgnoreCase); break;
                case 3: r = a.Rssi.CompareTo(b.Rssi); break;
                case 4: r = a.Quality.CompareTo(b.Quality); break;
                case 5: r = a.Channel.CompareTo(b.Channel); break;
                case 6: r = a.FreqMHz.CompareTo(b.FreqMHz); break;
                case 7: r = a.FreqMHz.CompareTo(b.FreqMHz); break;
                case 8: r = string.Compare(a.Phy, b.Phy, StringComparison.Ordinal); break;
                default: r = string.Compare(a.Security, b.Security, StringComparison.Ordinal); break;
            }
            return sortAsc ? r : -r;
        }

        void OnListSelect(object sender, EventArgs e)
        {
            if (updating || lv.SelectedItems.Count == 0) return;
            selBssid = ((WifiAp)lv.SelectedItems[0].Tag).Bssid;
            UpdateInfo();
            ch24.Selected = ch5.Selected = ch6.Selected = selBssid;
            ch24.Invalidate(); ch5.Invalidate(); ch6.Invalidate();
        }

        void DoBeep(int rssi)
        {
            if (beeping) return;
            beeping = true;
            uint freq = (uint)(400 + Math.Max(0, Math.Min(80, rssi + 100)) * 25);
            Task.Run(() =>
            {
                try { Native.Beep(freq, 120); } catch { }
                finally { beeping = false; }
            });
        }

        // ---------- log / export ----------
        const string CsvHeader = "Time,SSID,BSSID,RSSI_dBm,Quality_pct,Channel,Freq_MHz,Band_GHz,PHY,Security,Vendor";

        static string CsvLine(string time, WifiAp a)
        {
            return string.Join(",", new string[] {
                time, Util.Csv(a.Ssid), a.Bssid, a.Rssi.ToString(), a.Quality.ToString(), a.Channel.ToString(),
                a.FreqMHz.ToString(), a.Band, Util.Csv(a.Phy), Util.Csv(a.Security), Util.Csv(a.Vendor ?? Util.ApVendor(a.Bssid)) });
        }

        void OnLogToggle(object sender, EventArgs e)
        {
            if (btnLog.Checked)
            {
                string dir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                logPath = Path.Combine(dir, "WifiPro_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv");
                try { File.WriteAllText(logPath, CsvHeader + Environment.NewLine, new UTF8Encoding(true)); }
                catch (Exception ex) { I18n.Box(ex.Message); logPath = null; btnLog.Checked = false; }
            }
            else logPath = null;
        }

        void WriteLog()
        {
            if (logPath == null) return;
            try
            {
                var sb = new StringBuilder();
                string t = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                foreach (var a in aps) sb.AppendLine(CsvLine(t, a));
                File.AppendAllText(logPath, sb.ToString(), new UTF8Encoding(true));
            }
            catch { }
        }

        void OnExport(object sender, EventArgs e)
        {
            if (aps.Count == 0) { I18n.Box("Chưa có dữ liệu để xuất."); return; }
            using (var dlg = new SaveFileDialog())
            {
                dlg.Filter = "CSV (*.csv)|*.csv";
                dlg.FileName = "WifiPro_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                var sb = new StringBuilder();
                sb.AppendLine(CsvHeader);
                string t = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                foreach (var a in aps.OrderByDescending(x => x.Rssi)) sb.AppendLine(CsvLine(t, a));
                try { File.WriteAllText(dlg.FileName, I18n.TranslateDoc(sb.ToString()), new UTF8Encoding(true)); }
                catch (Exception ex) { I18n.Box(ex.Message); }
            }
        }
    }
}
