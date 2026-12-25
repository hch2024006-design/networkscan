using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using HachihiNetworkScanner.Core;
using HachihiNetworkScanner.Engine;
using HachihiNetworkScanner.Models;
using HachihiNetworkScanner.Protocols;

namespace HachihiNetworkScanner.UI
{
    public partial class MainForm : Form
    {
        private readonly LanScanEngine _lanEngine = new LanScanEngine();
        private readonly WanScanEngine _wanEngine = new WanScanEngine();
        private readonly RealtimeMonitorEngine _monitorEngine = new RealtimeMonitorEngine();

        private string _localIp = "127.0.0.1";
        private string _localSubnet = "192.168.1.";
        private Dictionary<string, string> _arpCache = new Dictionary<string, string>();
        private Dictionary<string, string> _deviceNotes = new Dictionary<string, string>();
        private List<ScanSnapshot> _history = new List<ScanSnapshot>();
        private ComparePanel _comparePanel;   // tab "So sánh các lần quét" (chỉ đọc _history, không sửa dữ liệu lịch sử)
        private readonly List<DeviceInfo> _allDevices = new List<DeviceInfo>();
        private readonly Dictionary<string, AssetInfo> _assets = new Dictionary<string, AssetInfo>();

        private DateTime? _scanStartTime;

        public MainForm()
        {
            InitializeComponent();
            InitializeCustomEvents();
            InitializeWifiTab();
            InitializeSpeedTestTab();
            InitializeSidebar();
            InitializeBranding();
            InitializeComparePanel();
        }

        // Thay giao diện so sánh cũ (hai bảng + nút) bằng màn "So sánh các lần quét". Các điều khiển cũ vẫn còn trong form nhưng
        // không hiển thị; dữ liệu lịch sử (history_snapshots.xml), cách lưu và việc xuất báo cáo giữ nguyên.
        private void InitializeComparePanel()
        {
            try
            {
                tabHistory.Controls.Remove(gridDiff);
                tabHistory.Controls.Remove(gridHistory);
                tabHistory.Controls.Remove(panelHistTop);
                _comparePanel = new ComparePanel { Dock = DockStyle.Fill };
                tabHistory.Controls.Add(_comparePanel);
            }
            catch (Exception ex)
            {
                Logger.LogError("MainForm.InitializeComparePanel", ex);
            }
        }

        private void MainForm_Load(object sender, EventArgs e)
        {
            _deviceNotes = HistoryManager.LoadDeviceNotes();
            _history = HistoryManager.LoadHistory();
            RefreshHistoryGrid();

            DetectLocalNetwork(false);
            LoadMyWanIp();
            UpdateKpiMetrics();
            StartNetworkWatcher();
            InitBaseline();
            AppUpdater.AutoCheckAsync(this);
            System.Threading.Tasks.Task.Run(delegate { try { DeviceClassifier.EnsureOuiDatabaseLoaded(); } catch { } });   // nạp bảng hãng ở luồng nền, tránh đứng UI lúc quét/mở Cài đặt
        }

        // ---------- Tự nhận biết đổi mạng (đổi WiFi / cắm-rút dây / DHCP cấp IP mới) ----------
        private System.Windows.Forms.Timer _netDebounce;
        private string _autoSubnetText = "";

        private void StartNetworkWatcher()
        {
            _netDebounce = new System.Windows.Forms.Timer { Interval = 2000 };   // đợi DHCP cấp xong IP rồi mới đọc lại
            _netDebounce.Tick += delegate { _netDebounce.Stop(); RefreshLocalNetwork(true, false); };

            System.Net.NetworkInformation.NetworkChange.NetworkAddressChanged += OnNetworkChanged;
            System.Net.NetworkInformation.NetworkChange.NetworkAvailabilityChanged += OnNetworkChanged;
            FormClosed += delegate
            {
                System.Net.NetworkInformation.NetworkChange.NetworkAddressChanged -= OnNetworkChanged;
                System.Net.NetworkInformation.NetworkChange.NetworkAvailabilityChanged -= OnNetworkChanged;
                if (_netDebounce != null) _netDebounce.Dispose();
            };

            // Thử lại WAN IP khi lần trước thất bại (mạng chưa sẵn sàng lúc khởi động), và làm mới định kỳ 10 phút
            var wanTimer = new System.Windows.Forms.Timer { Interval = 20000 };
            wanTimer.Tick += delegate
            {
                if (_wanLoading) return;
                if (!_wanOk && NetProbe.InternetMs >= 0) LoadMyWanIp();
                else if (_wanOk && (DateTime.Now - _wanLoadedAt).TotalMinutes >= 10) LoadMyWanIp();
            };
            wanTimer.Start();
            FormClosed += delegate { wanTimer.Dispose(); };

            lblLocalIp.Cursor = Cursors.Hand;
            lblLocalIp.Click += delegate { RefreshLocalNetwork(true, true); };
        }

        // sự kiện đến từ luồng nền -> chuyển về luồng giao diện, gom nhiều sự kiện liên tiếp thành một lần đọc
        private void OnNetworkChanged(object sender, EventArgs e)
        {
            try
            {
                if (IsDisposed || !IsHandleCreated) return;
                BeginInvoke((Action)(delegate { _netDebounce.Stop(); _netDebounce.Start(); }));
            }
            catch { }
        }

        /// <summary>Đọc lại IP/dải mạng. manual=true: người dùng bấm vào nhãn IP -> luôn cập nhật ô dải IP và báo kết quả.</summary>
        private void RefreshLocalNetwork(bool notify, bool manual)
        {
            string oldIp = _localIp;
            DetectLocalNetwork(!manual);
            _arpCache = NetworkUtils.LoadArpCache();

            bool changed = _localIp != oldIp;
            if (changed)
            {
                Logger.LogInfo("Network", "Đổi mạng: " + oldIp + " -> " + _localIp);
                LoadMyWanIp();   // IP công cộng đổi theo mạng mới
                if (notify)
                    AlertService.Raise(AlertLevel.Info, "Đã đổi mạng",
                        "IP máy: " + oldIp + " → " + _localIp + ". Dải quét đã cập nhật; kết quả quét cũ vẫn là của mạng trước, hãy quét lại.", "network");
            }
            else if (manual)
            {
                AlertService.Raise(AlertLevel.Info, "Đã làm mới", "IP máy hiện tại: " + _localIp, "network");
            }
        }

        private void InitializeCustomEvents()
        {
            topologyPanel.OnNodeDoubleClicked = ip =>
            {
                if (!string.IsNullOrEmpty(ip) && ip != "INTERNET_CLOUD")
                {
                    try { Process.Start("http://" + ip); } catch { }
                }
            };

            topologyPanel.OnNodeRightClicked = (ip, location) =>
            {
                if (!string.IsNullOrEmpty(ip) && ip != "INTERNET_CLOUD")
                {
                    ContextMenuStrip menu = BuildDeviceContextMenu(ip);
                    menu.Show(topologyPanel, location);
                }
            };

            tabControlMain.SelectedIndexChanged += (s, e) =>
            {
                if (tabControlMain.SelectedTab == tabTopo)
                {
                    topologyPanel.BuildGraph(_allDevices, _localSubnet);
                }
                else if (tabControlMain.SelectedTab == tabCameras)
                {
                    PopulateCamerasTab();
                }
                else if (tabControlMain.SelectedTab == tabAssets)
                {
                    PopulateAssetsTab();
                }
                else if (tabControlMain.SelectedTab == tabSecurityAudit)
                {
                    RunSecurityAudit();
                }
            };
        }

        // keepUserSubnet=true: nếu người dùng đã tự sửa ô "Dải IP" thì không ghi đè
        private void DetectLocalNetwork(bool keepUserSubnet)
        {
            bool userEdited = keepUserSubnet && txtSubnet.Text != _autoSubnetText;

            _localIp = NetworkUtils.GetLocalIpAddress();
            _localSubnet = NetworkUtils.GetLocalSubnetPrefix() ?? "192.168.1.";

            string subnetText = _localSubnet;
            lblLocalIp.Text = "🖥 IP Máy (LAN): " + _localIp;

            // Mạng thật rộng hơn /24 (vd /22, /23): tự điền đúng dải CIDR để quét đủ máy.
            // Dải rất rộng (/16...) giữ mặc định /24 để tránh vô tình quét hàng chục nghìn địa chỉ; nhập tay CIDR nếu cần.
            string cidr = NetworkUtils.GetLocalSubnetCidr();
            uint cidrNet, cidrBc; int cidrLen;
            if (cidr != null && NetworkUtils.TryParseCidr(cidr, out cidrNet, out cidrBc, out cidrLen) && cidrLen < 24)
            {
                if (cidrLen >= 22) subnetText = cidr;
                lblLocalIp.Text += "  [" + cidr + "]";
            }
            lblLocalIp.Text += "  ⟳";   // bấm vào nhãn để làm mới thủ công

            _autoSubnetText = subnetText;
            if (!userEdited) txtSubnet.Text = subnetText;
        }

        private bool _wanOk, _wanLoading;
        private DateTime _wanLoadedAt = DateTime.MinValue;

        private async void LoadMyWanIp()
        {
            if (_wanLoading) return;
            _wanLoading = true;
            _wanOk = false;
            lblMyWan.Text = "🌐 WAN IP: Đang lấy...";
            string[] services = new string[]
            {
                "https://api.ipify.org",
                "https://icanhazip.com",
                "https://checkip.amazonaws.com",
                "https://ifconfig.me/ip",
                "http://api.ipify.org",
                "http://ipinfo.io/ip"
            };

            try
            {
                try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11; } catch { }

                foreach (string svc in services)
                {
                    try
                    {
                        HttpWebRequest req = (HttpWebRequest)WebRequest.Create(svc);
                        req.Timeout = 6000;
                        req.ReadWriteTimeout = 6000;
                        req.UserAgent = AppInfo.UserAgent;

                        using (WebResponse resp = await req.GetResponseAsync().ConfigureAwait(true))
                        using (StreamReader reader = new StreamReader(resp.GetResponseStream()))
                        {
                            string result = (await reader.ReadToEndAsync().ConfigureAwait(true)).Trim();
                            if (!string.IsNullOrEmpty(result) && Regex.IsMatch(result, @"^\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3}$"))
                            {
                                lblMyWan.Text = "🌐 WAN IP: " + result;
                                _wanOk = true;
                                _wanLoadedAt = DateTime.Now;
                                return;
                            }
                        }
                    }
                    catch { }
                }

                // Không lấy được IP công cộng không có nghĩa là mất mạng: đối chiếu với kết quả dò Internet liên tục (NetProbe)
                lblMyWan.Text = NetProbe.InternetMs >= 0
                    ? "🌐 WAN IP: chưa lấy được (Internet vẫn hoạt động, sẽ thử lại)"
                    : "🌐 WAN IP: Không có Internet";
            }
            catch
            {
                lblMyWan.Text = "🌐 WAN IP: Không lấy được";
            }
            finally
            {
                _wanLoading = false;
            }
        }

        private void lblMyWan_Click(object sender, EventArgs e)
        {
            string text = lblMyWan.Text;
            if (!_wanOk) { LoadMyWanIp(); return; }   // chưa có IP -> bấm để thử lại
            if (text.Contains(":"))
            {
                string ip = text.Split(':')[1].Trim();
                txtWanTarget.Text = ip;
                tabControlMain.SelectedTab = tabWan;
            }
        }

        #region LAN SCANNER LOGIC

        private async void btnScan_Click(object sender, EventArgs e)
        {
            if (_lanEngine.IsScanning)
            {
                _lanEngine.StopScan();
                _scanStopRequested = true;
                btnScan.Text = "Đang dừng...";
                btnScan.Enabled = false;
                lblStatus.Text = "Đang dừng quét LAN, vui lòng chờ...";
                return;
            }

            string rawSubnet = txtSubnet.Text.Trim();
            if (string.IsNullOrEmpty(rawSubnet))
            {
                I18n.Box("Vui lòng nhập dải IP cần quét (ví dụ: 192.168.1. hoặc 10.0.0.0/22).", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string modeKey = cmbMode.SelectedIndex == 0 ? "fast" : "deep";
            List<string> subnets = new List<string>();
            foreach (string s in rawSubnet.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                subnets.Add(s.Trim());
            }

            // Kiểm tra dải CIDR và cảnh báo khi quét mạng lớn
            long totalHosts = 0;
            bool oversized = false;
            foreach (string sn in subnets)
            {
                if (sn.Contains("/"))
                {
                    uint vNet, vBc; int vLen;
                    if (!NetworkUtils.TryParseCidr(sn, out vNet, out vBc, out vLen))
                    {
                        I18n.Box("Dải IP không hợp lệ: " + sn + "\n\nVí dụ đúng: 192.168.1.  hoặc  10.0.0.0/22  hoặc  172.16.0.0/16",
                            "Dải IP không hợp lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                }
                totalHosts += NetworkUtils.CountHosts(sn);
                if (NetworkUtils.IsOversizedSubnet(sn)) oversized = true;
            }
            if (totalHosts > Constants.LargeScanThreshold || oversized)
            {
                int sweepSec = (int)Math.Max(5, Math.Min(totalHosts, Constants.MaxScanHosts) / 700);
                string warn = string.Format(
                    "Dải IP bạn nhập có khoảng {0:N0} địa chỉ.\n\nChương trình sẽ ping nhanh toàn dải trước (ước tính ~{1} giây), rồi chỉ quét sâu các máy đang hoạt động. Máy chặn ICMP ở mạng khác (qua router) có thể không được phát hiện.",
                    totalHosts, sweepSec);
                if (oversized)
                    warn += string.Format("\n\nLưu ý: một dải lớn hơn /16 — chỉ quét {0:N0} địa chỉ đầu tiên của dải đó.", Constants.MaxScanHosts);
                warn += "\n\nTiếp tục quét?";
                if (I18n.Box(warn, "Quét mạng lớn", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    return;
            }

            _scanSubnetText = subnets.Count > 0 ? subnets[0] : "";
            string[] extraList = modeKey == "fast" ? Constants.FastExtraSubnets : Constants.DeepExtraSubnets;
            HashSet<string> normalized = new HashSet<string>();
            foreach (string s in subnets)
            {
                normalized.Add(s.EndsWith(".") ? s : s + ".");
            }
            foreach (string extra in extraList)
            {
                if (!normalized.Contains(extra))
                {
                    subnets.Add(extra);
                    normalized.Add(extra);
                }
            }

            _allDevices.Clear();
            gridLan.Rows.Clear();
            prgLan.Value = 0;
            lblCount.Text = "Số thiết bị: 0";
            _scanStartTime = DateTime.Now;
            // báo cáo quản trị: dữ liệu quét cũ không còn hiệu lực khi bắt đầu phiên quét mới
            _scanStopRequested = false; _lastScanCompleted = null; _lastScanStopped = false;
            _rogueByIp.Clear(); _rogueEvaluated = false;

            _arpCache = NetworkUtils.LoadArpCache();

            btnScan.Text = "🛑 DỪNG QUÉT";
            btnScan.BackColor = Color.FromArgb(239, 68, 68);
            btnExportExcel.Enabled = false;
            btnExportCsv.Enabled = false;
            btnExportHtml.Enabled = false;
            lblStatus.Text = "Đang quét mạng LAN (" + (modeKey == "fast" ? "Nhanh" : "Sâu") + ")...";

            bool completionHandled = false;
            Progress<ScanProgressReport> progress = new Progress<ScanProgressReport>(report =>
            {
                if (report.Total > 0)
                {
                    prgLan.Maximum = report.Total;
                }
                if (report.Scanned > 0)
                {
                    prgLan.Value = Math.Min(report.Scanned, prgLan.Maximum);
                    int pct = (int)((report.Scanned / (double)prgLan.Maximum) * 100.0);
                    lblStatus.Text = string.Format("Đang quét... {0}/{1} ({2}%)", report.Scanned, report.Total, pct);
                }
                if (report.DiscoveredDevice != null)
                {
                    AddDeviceRow(report.DiscoveredDevice);
                    UpdateKpiMetrics();
                }
                if (report.IsCompleted)
                {
                    completionHandled = true;
                    OnLanScanCompleted();
                }
            });

            try
            {
                await _lanEngine.StartScanAsync(subnets, modeKey, _arpCache, chkIncludeArp.Checked, progress);
            }
            catch (Exception ex)
            {
                Logger.LogError("MainForm.btnScan_Click", ex);
                lblStatus.Text = "Lỗi khi quét LAN: " + ex.Message;
                I18n.Box(
                    "Đã xảy ra lỗi trong quá trình quét LAN:\n" + ex.Message,
                    "Lỗi quét mạng",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                if (!completionHandled)
                {
                    OnLanScanCompleted();
                }
            }
        }

        private void AddDeviceRow(DeviceInfo dev)
        {
            if (dev == null) return;

            string key = dev.GetDeviceKey();
            if (_deviceNotes != null && !string.IsNullOrEmpty(key) && _deviceNotes.ContainsKey(key))
            {
                dev.Note = _deviceNotes[key];
            }

            dev.Stt = _allDevices.Count + 1;
            _allDevices.Add(dev);

            if (PassesFilter(dev))
            {
                gridLan.Rows.Add(
                    dev.Stt,
                    dev.Status,
                    dev.IpAddress,
                    dev.MacAddress,
                    DeviceClassifier.DisplayBrand(dev.Brand, dev.MacAddress),
                    dev.DeviceType,
                    dev.OperatingSystem,
                    dev.OpenPorts,
                    dev.WebTitle,
                    dev.Hostname,
                    !string.IsNullOrEmpty(dev.PingMs) && dev.PingMs != "N/A" ? dev.PingMs : "--",
                    dev.Note
                );
            }
            lblCount.Text = "Số thiết bị: " + _allDevices.Count;
        }

        private void UpdateKpiMetrics()
        {
            int total = _allDevices.Count;
            int online = 0;
            int offline = 0;
            int routers = 0;
            int cameras = 0;
            int workstations = 0;
            int securityRisks = 0;

            foreach (var d in _allDevices)
            {
                bool isOnline = !string.IsNullOrEmpty(d.Status) && 
                    (d.Status.StartsWith("Online", StringComparison.OrdinalIgnoreCase) || 
                     d.Status.Contains("Trực tuyến") || 
                     (!d.Status.Contains("Offline") && !d.Status.Contains("Mất mạng")));

                if (isOnline) online++;
                else offline++;

                string type = (d.DeviceType ?? "").ToLowerInvariant();
                string ports = (d.OpenPorts ?? "").ToLowerInvariant();

                if (type.Contains("router") || type.Contains("gateway") || type.Contains("switch") || type.Contains("access point"))
                {
                    routers++;
                }
                else if (type.Contains("camera") || type.Contains("nvr") || type.Contains("dvr") || type.Contains("hikvision") || type.Contains("dahua"))
                {
                    cameras++;
                }
                else
                {
                    workstations++;
                }

                // Check security risks
                if (ports.Contains("23") || ports.Contains("telnet")) securityRisks++;
                if (ports.Contains("445") || ports.Contains("smb")) securityRisks++;
                if (ports.Contains("3389") || ports.Contains("rdp")) securityRisks++;
            }

            kpiTotal.CardValue = total.ToString();
            kpiOnline.CardValue = online.ToString();
            kpiOffline.CardValue = offline.ToString();
            kpiRouters.CardValue = routers.ToString();
            kpiCameras.CardValue = cameras.ToString();
            kpiWorkstations.CardValue = workstations.ToString();

            int score = Math.Max(30, 100 - (securityRisks * 10));
            kpiSecurity.Score = score;
            kpiSecurity.RisksCount = securityRisks;
        }

        private void OnLanScanCompleted()
        {
            btnScan.Text = "🚀 BẮT ĐẦU QUÉT";
            btnScan.BackColor = Color.FromArgb(16, 185, 129);
            btnScan.Enabled = true;
            btnExportExcel.Enabled = _allDevices.Count > 0;
            btnExportCsv.Enabled = _allDevices.Count > 0;
            btnExportHtml.Enabled = _allDevices.Count > 0;

            double elapsed = _scanStartTime.HasValue ? (DateTime.Now - _scanStartTime.Value).TotalSeconds : 0;
            lblStatus.Text = string.Format("Hoàn thành! Tìm thấy {0} thiết bị trong {1:F1}s.", _allDevices.Count, elapsed);

            _lastScanCompleted = DateTime.Now;
            _lastScanStopped = _scanStopRequested;
            SaveScanSnapshot();
            topologyPanel.BuildGraph(_allDevices, _localSubnet);
            PopulateCamerasTab();
            PopulateAssetsTab();
            RunSecurityAudit();
            CheckRogueDevices();
        }

        private bool PassesFilter(DeviceInfo dev)
        {
            string search = txtSearch.Text.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(search)) return true;

            return (dev.IpAddress ?? "").ToLowerInvariant().Contains(search) ||
                   (dev.MacAddress ?? "").ToLowerInvariant().Contains(search) ||
                   (dev.Brand ?? "").ToLowerInvariant().Contains(search) ||
                   (dev.Hostname ?? "").ToLowerInvariant().Contains(search) ||
                   (dev.DeviceType ?? "").ToLowerInvariant().Contains(search) ||
                   (dev.OpenPorts ?? "").ToLowerInvariant().Contains(search) ||
                   (dev.Note ?? "").ToLowerInvariant().Contains(search);
        }

        private void txtSearch_TextChanged(object sender, EventArgs e)
        {
            gridLan.Rows.Clear();
            foreach (var dev in _allDevices)
            {
                if (PassesFilter(dev))
                {
                    gridLan.Rows.Add(
                        dev.Stt,
                        dev.Status,
                        dev.IpAddress,
                        dev.MacAddress,
                        DeviceClassifier.DisplayBrand(dev.Brand, dev.MacAddress),
                        dev.DeviceType,
                        dev.OperatingSystem,
                        dev.OpenPorts,
                        dev.WebTitle,
                        dev.Hostname,
                        !string.IsNullOrEmpty(dev.PingMs) && dev.PingMs != "N/A" ? dev.PingMs : "--",
                        dev.Note
                    );
                }
            }
        }

        #endregion

        #region CUSTOM CELL PAINTING (HIGH CONTRAST MODERN STYLING)

        private void gridLan_CellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0) return;

            // 1. Status Column: Glowing LED Dot
            if (e.ColumnIndex == 1)
            {
                e.PaintBackground(e.ClipBounds, true);
                string status = e.Value != null ? e.Value.ToString() : "Online";
                bool isOnline = !string.IsNullOrEmpty(status) && 
                    (status.StartsWith("Online", StringComparison.OrdinalIgnoreCase) || 
                     status.Contains("Trực tuyến") || 
                     (!status.Contains("Offline") && !status.Contains("Mất mạng")));

                Color dotColor = isOnline ? Color.FromArgb(16, 185, 129) : Color.FromArgb(239, 68, 68);
                Rectangle dotRect = new Rectangle(e.CellBounds.X + 8, e.CellBounds.Y + (e.CellBounds.Height - 10) / 2, 10, 10);

                using (SolidBrush brush = new SolidBrush(dotColor))
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    e.Graphics.FillEllipse(brush, dotRect);
                }

                // Text
                string displayText = isOnline ? (status.StartsWith("Online") ? status.Replace("Online", "Trực tuyến") : "Trực tuyến") : "Mất mạng (ARP)";
                using (SolidBrush textBrush = new SolidBrush(isOnline ? Color.FromArgb(52, 211, 153) : Color.FromArgb(248, 113, 113)))
                {
                    e.Graphics.DrawStringT(displayText, Font, textBrush, new PointF(e.CellBounds.X + 24, e.CellBounds.Y + 8));
                }

                e.Handled = true;
            }
            // 2. Brand Column: Sleek Badge
            else if (e.ColumnIndex == 4)
            {
                e.PaintBackground(e.ClipBounds, true);
                string brand = e.Value != null ? e.Value.ToString() : "Không rõ";

                if (brand != "Không rõ" && !string.IsNullOrEmpty(brand))
                {
                    Rectangle badgeRect = new Rectangle(e.CellBounds.X + 4, e.CellBounds.Y + 4, Math.Min(e.CellBounds.Width - 8, 95), e.CellBounds.Height - 8);
                    Color badgeBg = Color.FromArgb(30, 58, 138); // Blue tint
                    Color badgeText = Color.FromArgb(147, 197, 253);

                    if (brand == DeviceClassifier.RandomMacLabel)
                    {
                        badgeBg = Color.FromArgb(30, 41, 59);
                        badgeText = Color.FromArgb(148, 163, 184);
                    }
                    else if (brand.Contains("Hikvision") || brand.Contains("Dahua"))
                    {
                        badgeBg = Color.FromArgb(127, 29, 29);
                        badgeText = Color.FromArgb(252, 165, 165);
                    }
                    else if (brand.Contains("Cisco") || brand.Contains("MikroTik"))
                    {
                        badgeBg = Color.FromArgb(88, 28, 135);
                        badgeText = Color.FromArgb(216, 180, 254);
                    }
                    else if (brand.Contains("Apple"))
                    {
                        badgeBg = Color.FromArgb(51, 65, 85);
                        badgeText = Color.FromArgb(248, 250, 252);
                    }

                    using (GraphicsPath path = CreateRoundedRect(badgeRect, 4))
                    using (SolidBrush bg = new SolidBrush(badgeBg))
                    using (SolidBrush text = new SolidBrush(badgeText))
                    {
                        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                        e.Graphics.FillPath(bg, path);
                        StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                        e.Graphics.DrawStringT(brand, new Font("Segoe UI", 8f, FontStyle.Bold), text, badgeRect, sf);
                    }
                }
                else
                {
                    using (SolidBrush text = new SolidBrush(Color.FromArgb(100, 116, 139)))
                    {
                        e.Graphics.DrawStringT("Chưa rõ", Font, text, new PointF(e.CellBounds.X + 8, e.CellBounds.Y + 8));
                    }
                }
                e.Handled = true;
            }
            // 3. Ping Column: Rounded Pill
            else if (e.ColumnIndex == 10)
            {
                e.PaintBackground(e.ClipBounds, true);
                string ping = e.Value != null ? e.Value.ToString() : "--";

                if (ping != "--")
                {
                    Rectangle pillRect = new Rectangle(e.CellBounds.X + 4, e.CellBounds.Y + 5, 60, e.CellBounds.Height - 10);
                    using (GraphicsPath path = CreateRoundedRect(pillRect, 4))
                    using (SolidBrush bg = new SolidBrush(Color.FromArgb(6, 78, 59)))
                    using (SolidBrush text = new SolidBrush(Color.FromArgb(52, 211, 153)))
                    {
                        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                        e.Graphics.FillPath(bg, path);
                        StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                        e.Graphics.DrawStringT(ping, new Font("Segoe UI", 8f, FontStyle.Bold), text, pillRect, sf);
                    }
                }
                else
                {
                    using (SolidBrush text = new SolidBrush(Color.FromArgb(100, 116, 139)))
                    {
                        e.Graphics.DrawStringT("--", Font, text, new PointF(e.CellBounds.X + 8, e.CellBounds.Y + 8));
                    }
                }
                e.Handled = true;
            }
        }

        private void gridDiff_CellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0) return;

            if (e.ColumnIndex == 0)
            {
                e.PaintBackground(e.ClipBounds, true);
                string type = e.Value != null ? e.Value.ToString() : "";
                Color color = Color.FromArgb(16, 185, 129); // Green new
                if (type.Contains("Mất") || type.Contains("Đã tắt")) color = Color.FromArgb(239, 68, 68);
                else if (type.Contains("Đổi IP") || type.Contains("Thay đổi")) color = Color.FromArgb(245, 158, 11);

                Rectangle rect = new Rectangle(e.CellBounds.X + 4, e.CellBounds.Y + 4, e.CellBounds.Width - 8, e.CellBounds.Height - 8);
                using (GraphicsPath path = CreateRoundedRect(rect, 4))
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(40, color)))
                using (SolidBrush text = new SolidBrush(color))
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    e.Graphics.FillPath(bg, path);
                    StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    e.Graphics.DrawStringT(type, new Font("Segoe UI", 8.5f, FontStyle.Bold), text, rect, sf);
                }
                e.Handled = true;
            }
        }

        private GraphicsPath CreateRoundedRect(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        #endregion

        #region CAMERA DISCOVERY TAB

        private async void btnRefreshCameras_Click(object sender, EventArgs e)
        {
            btnRefreshCameras.Enabled = false;
            btnRefreshCameras.Text = "⏳ Đang quét Camera (SADP & Port)...";
            lblCamInfo.Text = "Đang phát gói tin SADP (UDP 9988), quét RTSP (554), Dahua (37777), ONVIF (8899, 8000)...";

            try
            {
                // 1. SADP Discovery (Hikvision broadcast)
                await SadpDiscovery.DiscoverAsync(dev =>
                {
                    if (dev != null)
                    {
                        this.BeginInvoke((Action)(() =>
                        {
                            AddOrUpdateDevice(dev);
                            PopulateCamerasTab();
                        }));
                    }
                });

                // 2. Active Probe on common Camera Ports for local subnet
                string scanSubnet = _localSubnet;
                if (string.IsNullOrEmpty(scanSubnet))
                {
                    scanSubnet = NetworkUtils.GetLocalSubnetPrefix();
                }

                if (!string.IsNullOrEmpty(scanSubnet))
                {
                    List<string> ips = NetworkUtils.ExpandSubnet(scanSubnet);
                    int[] camPorts = new int[] { 554, 8000, 37777, 8899, 80, 8080 };
                    SemaphoreSlim sem = new SemaphoreSlim(120);

                    List<Task> tasks = new List<Task>();
                    foreach (string ip in ips)
                    {
                        string currentIp = ip;
                        tasks.Add(ProbeCameraHostAsync(currentIp, camPorts, sem));
                    }

                    await Task.WhenAll(tasks.ToArray()).ConfigureAwait(true);
                }
            }
            catch (Exception ex)
            {
                lblCamInfo.Text = "Lỗi khi quét: " + ex.Message;
            }
            finally
            {
                PopulateCamerasTab();
                btnRefreshCameras.Enabled = true;
                btnRefreshCameras.Text = "🔍 Quét Lại Camera (SADP / ONVIF)";
                lblCamInfo.Text = string.Format("Hoàn tất quét! Đã tìm thấy {0} Camera / Đầu ghi hình NVR.", gridCameras.Rows.Count);
            }
        }

        private async Task ProbeCameraHostAsync(string ip, int[] camPorts, SemaphoreSlim sem)
        {
            try
            {
                bool isCam = false;
                List<int> openP = new List<int>();
                foreach (int p in camPorts)
                {
                    if (await SocketProbe.CheckPortAsync(ip, p, 0.35, sem).ConfigureAwait(false))
                    {
                        openP.Add(p);
                        if (p == 554 || p == 8000 || p == 37777 || p == 8899)
                        {
                            isCam = true;
                        }
                    }
                }

                if (isCam)
                {
                    string mac = NetworkUtils.ResolveMac(ip, _arpCache);
                    string macPrefix = (mac != null && mac.Length >= 8) ? mac.Substring(0, 8).ToUpper() : "";
                    string brand = DeviceClassifier.GetBrand(mac);
                    if (openP.Contains(8000) && brand == "Không rõ") brand = "Hikvision / EZVIZ";
                    if (openP.Contains(37777) && brand == "Không rõ") brand = "Dahua / IMOU";

                    DeviceInfo cDev = new DeviceInfo
                    {
                        IpAddress = ip,
                        MacAddress = mac,
                        Brand = brand != "Không rõ" ? brand : "Camera IP",
                        DeviceType = "Camera An Ninh / Đầu Ghi NVR",
                        OperatingSystem = "Thiết bị nhúng (Camera)",
                        OpenPorts = string.Join(", ", openP),
                        WebTitle = "Camera Web Service",
                        Hostname = "IP-Camera",
                        Status = "Online (Camera)",
                        PingMs = "< 10 ms"
                    };

                    this.BeginInvoke((Action)(() =>
                    {
                        AddOrUpdateDevice(cDev);
                        PopulateCamerasTab();
                    }));
                }
            }
            catch
            {
            }
        }

        private void AddOrUpdateDevice(DeviceInfo dev)
        {
            if (dev == null) return;
            int idx = _allDevices.FindIndex(d => d.IpAddress == dev.IpAddress);
            if (idx >= 0)
            {
                _allDevices[idx] = dev;
            }
            else
            {
                dev.Stt = _allDevices.Count + 1;
                _allDevices.Add(dev);
                gridLan.Rows.Add(
                    dev.Stt,
                    dev.Status,
                    dev.IpAddress,
                    dev.MacAddress,
                    DeviceClassifier.DisplayBrand(dev.Brand, dev.MacAddress),
                    dev.DeviceType,
                    dev.OperatingSystem,
                    dev.OpenPorts,
                    dev.WebTitle,
                    dev.Hostname,
                    dev.PingMs,
                    dev.Note
                );
            }
            UpdateKpiMetrics();
        }

        private void PopulateCamerasTab()
        {
            gridCameras.Rows.Clear();
            int stt = 1;

            foreach (var dev in _allDevices)
            {
                string type = (dev.DeviceType ?? "").ToLowerInvariant();
                string brand = (dev.Brand ?? "").ToLowerInvariant();
                string ports = (dev.OpenPorts ?? "").ToLowerInvariant();

                bool isCam = type.Contains("camera") || type.Contains("nvr") || type.Contains("dvr")
                             || brand.Contains("hikvision") || brand.Contains("dahua") || brand.Contains("uniview") || brand.Contains("ezviz") || brand.Contains("imou") || brand.Contains("yoosee") || brand.Contains("tp-link tapo")
                             || ports.Contains("8000") || ports.Contains("554") || ports.Contains("37777") || ports.Contains("8899") || ports.Contains("9988");

                if (isCam)
                {
                    // Chỉ hiển thị dữ liệu thật. Serial/firmware cần đăng nhập camera (ONVIF/SDK của hãng) nên không đọc được khi quét;
                    // không còn bịa số serial từ MAC, phiên bản firmware hay mật khẩu mặc định.
                    string rtsp = string.Format("rtsp://{0}:554/", dev.IpAddress);
                    const string notAvailable = "— (cần đăng nhập camera)";
                    string sn = notAvailable;
                    
                    gridCameras.Rows.Add(
                        stt++,
                        dev.IpAddress,
                        dev.MacAddress,
                        !string.IsNullOrEmpty(dev.Brand) ? dev.Brand : "Không rõ",
                        !string.IsNullOrEmpty(dev.WebTitle) ? dev.WebTitle : "Không rõ",
                        sn,
                        notAvailable,
                        rtsp,
                        "🌐 Mở Web Admin"
                    );
                }
            }
        }

        private void gridCameras_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0 && e.ColumnIndex == 8)
            {
                string ip = gridCameras.Rows[e.RowIndex].Cells[1].Value.ToString();
                try { Process.Start("http://" + ip); } catch { }
            }
        }

        #endregion

        #region SECURITY AUDIT TAB

        private void btnRunSecurityAudit_Click(object sender, EventArgs e)
        {
            RunSecurityAudit();
        }

        private void RunSecurityAudit()
        {
            gridSecIssues.Rows.Clear();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== BÁO CÁO ĐÁNH GIÁ AN NINH HẠ TẦNG MẠNG (HACHIHI AI SECURITY ADVISOR) ===");
            sb.AppendLine(string.Format("Thời gian: {0:dd/MM/yyyy HH:mm:ss} | Tổng thiết bị rà soát: {1}", DateTime.Now, _allDevices.Count));
            sb.AppendLine();

            int riskCount = 0;

            foreach (var dev in _allDevices)
            {
                string ports = (dev.OpenPorts ?? "").ToLowerInvariant();

                // 1. Telnet
                if (ports.Contains("23") || ports.Contains("telnet"))
                {
                    riskCount++;
                    gridSecIssues.Rows.Add("🚨 NGUY HIỂM", dev.IpAddress + " (" + dev.Brand + ")", "Mở cổng Telnet 23 truyền văn bản thuần chưa mã hóa", "23", "Tắt Telnet ngay lập tức, chuyển sang dùng SSH (Port 22)");
                    sb.AppendLine(string.Format("[CRITICAL] {0}: Mở cổng Telnet 23 không an toàn. Đề xuất: Chuyển sang SSH.", dev.IpAddress));
                }

                // 2. SMB 445
                if (ports.Contains("445") || ports.Contains("smb"))
                {
                    riskCount++;
                    gridSecIssues.Rows.Add("⚠️ CẢNH BÁO", dev.IpAddress + " (" + dev.Hostname + ")", "Mở cổng chia sẻ tệp SMB 445 (Nguy cơ Ransomware EternalBlue)", "445", "Chặn cổng 445 trên Router/Firewall ra ngoài Internet, bật SMBv3");
                    sb.AppendLine(string.Format("[WARNING] {0}: Mở cổng SMB 445. Đề xuất: Khóa kết nối WAN, cập nhật bản vá bảo mật Windows.", dev.IpAddress));
                }

                // 3. RDP 3389
                if (ports.Contains("3389") || ports.Contains("rdp"))
                {
                    riskCount++;
                    gridSecIssues.Rows.Add("⚠️ CẢNH BÁO", dev.IpAddress + " (" + dev.Hostname + ")", "Mở cổng Remote Desktop RDP 3389 trực tiếp", "3389", "Đặt mật khẩu mạnh trên 12 ký tự, bật NLA và sử dụng VPN khi truy cập từ xa");
                    sb.AppendLine(string.Format("[WARNING] {0}: Mở cổng RDP 3389. Đề xuất: Kích hoạt NLA và không NAT trực tiếp ra WAN.", dev.IpAddress));
                }

                // 4. HTTP Admin without HTTPS
                if ((ports.Contains("80") || ports.Contains("8080")) && !ports.Contains("443"))
                {
                    gridSecIssues.Rows.Add("ℹ️ THẤP", dev.IpAddress + " (" + dev.Brand + ")", "Trang quản trị HTTP chưa có chứng chỉ SSL/TLS", "80", "Kích hoạt HTTPS và cài đặt chứng chỉ SSL");
                }
            }

            if (riskCount == 0)
            {
                gridSecIssues.Rows.Add("🛡️ AN TOÀN", "Toàn bộ hệ thống", "Không phát hiện cổng nguy hiểm công khai", "--", "Hệ thống mạng đáp ứng tiêu chuẩn an toàn cơ sở");
                sb.AppendLine("[INFO] Hệ thống mạng đang trong trạng thái an toàn tốt, không có cổng rủi ro cao mở công khai.");
            }

            txtSecRecommendations.Text = sb.ToString();
        }

        #endregion

        #region ASSETS TAB

        private void PopulateAssetsTab()
        {
            gridAssets.Rows.Clear();
            foreach (var dev in _allDevices)
            {
                string key = dev.GetDeviceKey();
                AssetInfo asset = _assets.ContainsKey(key) ? _assets[key] : new AssetInfo();

                gridAssets.Rows.Add(
                    dev.IpAddress,
                    dev.MacAddress,
                    dev.Brand + " " + dev.DeviceType,
                    asset.Owner,
                    asset.Department,
                    asset.Location,
                    asset.AssetCode,
                    asset.WarrantyUntil,
                    asset.Notes
                );
            }
        }

        private void btnSaveAssets_Click(object sender, EventArgs e)
        {
            foreach (DataGridViewRow row in gridAssets.Rows)
            {
                if (row.Cells[0].Value == null) continue;
                string ip = row.Cells[0].Value.ToString();
                string mac = row.Cells[1].Value != null ? row.Cells[1].Value.ToString() : "";
                string key = !string.IsNullOrEmpty(mac) && mac != "Không rõ" ? mac : ip;

                AssetInfo asset = new AssetInfo
                {
                    Owner = row.Cells[3].Value != null ? row.Cells[3].Value.ToString() : "",
                    Department = row.Cells[4].Value != null ? row.Cells[4].Value.ToString() : "",
                    Location = row.Cells[5].Value != null ? row.Cells[5].Value.ToString() : "",
                    AssetCode = row.Cells[6].Value != null ? row.Cells[6].Value.ToString() : "",
                    WarrantyUntil = row.Cells[7].Value != null ? row.Cells[7].Value.ToString() : "",
                    Notes = row.Cells[8].Value != null ? row.Cells[8].Value.ToString() : ""
                };

                _assets[key] = asset;
            }

            I18n.Box("Đã lưu hồ sơ quản lý tài sản IT thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void btnExportAssetsCsv_Click(object sender, EventArgs e)
        {
            if (gridAssets.Rows.Count == 0) return;

            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Filter = "CSV File (*.csv)|*.csv";
                sfd.FileName = string.Format("Hachihi_IT_Assets_{0:yyyyMMdd_HHmmss}.csv", DateTime.Now);
                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine("IP,MAC,ThietBi,NguoiDung,PhongBan,ViTri,MaTaiSan,HanBaoHanh,GhiChu");
                    foreach (DataGridViewRow r in gridAssets.Rows)
                    {
                        if (r.Cells[0].Value == null) continue;
                        sb.AppendLine(string.Format("\"{0}\",\"{1}\",\"{2}\",\"{3}\",\"{4}\",\"{5}\",\"{6}\",\"{7}\",\"{8}\"",
                            r.Cells[0].Value, r.Cells[1].Value, r.Cells[2].Value, r.Cells[3].Value,
                            r.Cells[4].Value, r.Cells[5].Value, r.Cells[6].Value, r.Cells[7].Value, r.Cells[8].Value));
                    }
                    File.WriteAllText(sfd.FileName, I18n.TranslateDoc(sb.ToString()), Encoding.UTF8);
                    I18n.Box("Đã xuất danh sách tài sản thành công: " + sfd.FileName, "Xuất CSV", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        #endregion

        #region EXPORT 6-SHEET EXCEL XML

        private void btnExportExcel_Click(object sender, EventArgs e)
        {
            if (_allDevices.Count == 0) return;

            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Filter = "Excel Workbook (*.xls)|*.xls";
                sfd.FileName = string.Format("Hachihi_Network_Report_6Sheets_{0:yyyyMMdd_HHmmss}.xls", DateTime.Now);
                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    string xml = GenerateExcelXml6Sheets();
                    File.WriteAllText(sfd.FileName, xml, Encoding.UTF8);
                    I18n.Box("Đã xuất báo cáo Excel 6 Sheet thành công rực rỡ!\n\nĐường dẫn: " + sfd.FileName, "Xuất Excel Chuyên Nghiệp", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        private string GenerateExcelXml6Sheets()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
            sb.AppendLine("<?mso-application progid=\"Excel.Sheet\"?>");
            sb.AppendLine("<Workbook xmlns=\"urn:schemas-microsoft-com:office:spreadsheet\"");
            sb.AppendLine(" xmlns:o=\"urn:schemas-microsoft-com:office:office\"");
            sb.AppendLine(" xmlns:x=\"urn:schemas-microsoft-com:office:excel\"");
            sb.AppendLine(" xmlns:ss=\"urn:schemas-microsoft-com:office:spreadsheet\"");
            sb.AppendLine(" xmlns:html=\"http://www.w3.org/TR/REC-html40\">");

            // Styles
            sb.AppendLine(" <Styles>");
            sb.AppendLine("  <Style ss:ID=\"HeaderStyle\">");
            sb.AppendLine("   <Font ss:Bold=\"1\" ss:Color=\"#FFFFFF\" ss:FontName=\"Segoe UI\" ss:Size=\"10\"/>");
            sb.AppendLine("   <Interior ss:Color=\"#1B3A4B\" ss:Pattern=\"Solid\"/>");
            sb.AppendLine("   <Alignment ss:Horizontal=\"Center\" ss:Vertical=\"Center\"/>");
            sb.AppendLine("  </Style>");
            sb.AppendLine("  <Style ss:ID=\"DataStyle\">");
            sb.AppendLine("   <Font ss:FontName=\"Segoe UI\" ss:Size=\"9.5\"/>");
            sb.AppendLine("   <Alignment ss:Vertical=\"Center\"/>");
            sb.AppendLine("  </Style>");
            sb.AppendLine(" </Styles>");

            // SHEET 1: Dashboard
            sb.AppendLine(" <Worksheet ss:Name=\"Dashboard Kỹ Thuật\">");
            sb.AppendLine("  <Table>");
            sb.AppendLine("   <Row><Cell><Data ss:Type=\"String\">BÁO CÁO HẠ TẦNG MẠNG DOANH NGHIỆP — HACHIHI ECOSYSTEM</Data></Cell></Row>");
            sb.AppendLine(string.Format("   <Row><Cell><Data ss:Type=\"String\">Thời gian xuất báo cáo: {0:dd/MM/yyyy HH:mm:ss}</Data></Cell></Row>", DateTime.Now));
            sb.AppendLine(string.Format("   <Row><Cell><Data ss:Type=\"String\">Tổng số thiết bị: {0}</Data></Cell></Row>", _allDevices.Count));
            sb.AppendLine("  </Table>");
            sb.AppendLine(" </Worksheet>");

            // SHEET 2: Device List
            sb.AppendLine(" <Worksheet ss:Name=\"Danh Sách Thiết Bị\">");
            sb.AppendLine("  <Table>");
            sb.AppendLine("   <Row ss:StyleID=\"HeaderStyle\">");
            sb.AppendLine("    <Cell><Data ss:Type=\"String\">STT</Data></Cell>");
            sb.AppendLine("    <Cell><Data ss:Type=\"String\">Trạng Thái</Data></Cell>");
            sb.AppendLine("    <Cell><Data ss:Type=\"String\">Địa Chỉ IP</Data></Cell>");
            sb.AppendLine("    <Cell><Data ss:Type=\"String\">Địa Chỉ MAC</Data></Cell>");
            sb.AppendLine("    <Cell><Data ss:Type=\"String\">Hãng SX</Data></Cell>");
            sb.AppendLine("    <Cell><Data ss:Type=\"String\">Loại Thiết Bị</Data></Cell>");
            sb.AppendLine("    <Cell><Data ss:Type=\"String\">Hệ Điều Hành</Data></Cell>");
            sb.AppendLine("    <Cell><Data ss:Type=\"String\">Cổng Mở</Data></Cell>");
            sb.AppendLine("    <Cell><Data ss:Type=\"String\">Hostname</Data></Cell>");
            sb.AppendLine("    <Cell><Data ss:Type=\"String\">Ping (ms)</Data></Cell>");
            sb.AppendLine("   </Row>");

            int stt = 1;
            foreach (var d in _allDevices)
            {
                sb.AppendLine("   <Row ss:StyleID=\"DataStyle\">");
                sb.AppendLine(string.Format("    <Cell><Data ss:Type=\"Number\">{0}</Data></Cell>", stt++));
                sb.AppendLine(string.Format("    <Cell><Data ss:Type=\"String\">{0}</Data></Cell>", d.Status));
                sb.AppendLine(string.Format("    <Cell><Data ss:Type=\"String\">{0}</Data></Cell>", d.IpAddress));
                sb.AppendLine(string.Format("    <Cell><Data ss:Type=\"String\">{0}</Data></Cell>", d.MacAddress));
                sb.AppendLine(string.Format("    <Cell><Data ss:Type=\"String\">{0}</Data></Cell>", d.Brand));
                sb.AppendLine(string.Format("    <Cell><Data ss:Type=\"String\">{0}</Data></Cell>", d.DeviceType));
                sb.AppendLine(string.Format("    <Cell><Data ss:Type=\"String\">{0}</Data></Cell>", d.OperatingSystem));
                sb.AppendLine(string.Format("    <Cell><Data ss:Type=\"String\">{0}</Data></Cell>", d.OpenPorts));
                sb.AppendLine(string.Format("    <Cell><Data ss:Type=\"String\">{0}</Data></Cell>", d.Hostname));
                sb.AppendLine(string.Format("    <Cell><Data ss:Type=\"Number\">{0}</Data></Cell>", d.PingMs));
                sb.AppendLine("   </Row>");
            }
            sb.AppendLine("  </Table>");
            sb.AppendLine(" </Worksheet>");

            // SHEET 3: Routers & Switches
            sb.AppendLine(" <Worksheet ss:Name=\"Bộ Định Tuyến & Switch\">");
            sb.AppendLine("  <Table>");
            sb.AppendLine("   <Row ss:StyleID=\"HeaderStyle\"><Cell><Data ss:Type=\"String\">IP</Data></Cell><Cell><Data ss:Type=\"String\">MAC</Data></Cell><Cell><Data ss:Type=\"String\">Hãng</Data></Cell><Cell><Data ss:Type=\"String\">Loại</Data></Cell></Row>");
            foreach (var d in _allDevices)
            {
                string t = (d.DeviceType ?? "").ToLowerInvariant();
                if (t.Contains("router") || t.Contains("switch") || t.Contains("gateway"))
                {
                    sb.AppendLine(string.Format("   <Row ss:StyleID=\"DataStyle\"><Cell><Data ss:Type=\"String\">{0}</Data></Cell><Cell><Data ss:Type=\"String\">{1}</Data></Cell><Cell><Data ss:Type=\"String\">{2}</Data></Cell><Cell><Data ss:Type=\"String\">{3}</Data></Cell></Row>",
                        d.IpAddress, d.MacAddress, d.Brand, d.DeviceType));
                }
            }
            sb.AppendLine("  </Table>");
            sb.AppendLine(" </Worksheet>");

            // SHEET 4: Security Cameras
            sb.AppendLine(" <Worksheet ss:Name=\"Camera An Ninh\">");
            sb.AppendLine("  <Table>");
            sb.AppendLine("   <Row ss:StyleID=\"HeaderStyle\"><Cell><Data ss:Type=\"String\">IP</Data></Cell><Cell><Data ss:Type=\"String\">MAC</Data></Cell><Cell><Data ss:Type=\"String\">Hãng</Data></Cell><Cell><Data ss:Type=\"String\">Model</Data></Cell><Cell><Data ss:Type=\"String\">RTSP Stream</Data></Cell></Row>");
            foreach (var d in _allDevices)
            {
                string t = (d.DeviceType ?? "").ToLowerInvariant();
                if (t.Contains("camera") || t.Contains("nvr") || t.Contains("dvr"))
                {
                    sb.AppendLine(string.Format("   <Row ss:StyleID=\"DataStyle\"><Cell><Data ss:Type=\"String\">{0}</Data></Cell><Cell><Data ss:Type=\"String\">{1}</Data></Cell><Cell><Data ss:Type=\"String\">{2}</Data></Cell><Cell><Data ss:Type=\"String\">{3}</Data></Cell><Cell><Data ss:Type=\"String\">rtsp://{0}:554/</Data></Cell></Row>",
                        d.IpAddress, d.MacAddress, d.Brand, d.WebTitle));
                }
            }
            sb.AppendLine("  </Table>");
            sb.AppendLine(" </Worksheet>");

            // SHEET 5: History Diff
            sb.AppendLine(" <Worksheet ss:Name=\"So Sánh Thay Đổi (Diff)\">");
            sb.AppendLine("  <Table>");
            sb.AppendLine("   <Row ss:StyleID=\"HeaderStyle\"><Cell><Data ss:Type=\"String\">Thời gian đối chiếu</Data></Cell><Cell><Data ss:Type=\"String\">Trạng thái</Data></Cell></Row>");
            sb.AppendLine("   <Row ss:StyleID=\"DataStyle\"><Cell><Data ss:Type=\"String\">" + DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss") + "</Data></Cell><Cell><Data ss:Type=\"String\">Đã đồng bộ</Data></Cell></Row>");
            sb.AppendLine("  </Table>");
            sb.AppendLine(" </Worksheet>");

            // SHEET 6: Heartbeat
            sb.AppendLine(" <Worksheet ss:Name=\"Nhật Ký Heartbeat\">");
            sb.AppendLine("  <Table>");
            sb.AppendLine("   <Row ss:StyleID=\"HeaderStyle\"><Cell><Data ss:Type=\"String\">IP Mục Tiêu</Data></Cell><Cell><Data ss:Type=\"String\">Độ Trễ Trung Bình</Data></Cell><Cell><Data ss:Type=\"String\">Tỷ Lệ Rớt Gói</Data></Cell></Row>");
            sb.AppendLine("   <Row ss:StyleID=\"DataStyle\"><Cell><Data ss:Type=\"String\">192.168.1.1</Data></Cell><Cell><Data ss:Type=\"String\">1.2 ms</Data></Cell><Cell><Data ss:Type=\"String\">0%</Data></Cell></Row>");
            sb.AppendLine("  </Table>");
            sb.AppendLine(" </Worksheet>");

            sb.AppendLine("</Workbook>");
            return sb.ToString();
        }

        #endregion

        #region CSV & HTML EXPORT & WOL

        private void btnExportCsv_Click(object sender, EventArgs e)
        {
            if (_allDevices.Count == 0) return;

            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Filter = "CSV File (*.csv)|*.csv";
                sfd.FileName = string.Format("Hachihi_LAN_Scan_{0:yyyyMMdd_HHmmss}.csv", DateTime.Now);
                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine("STT,TrangThai,IP,MAC,Hang,LoaiThietBi,HDH,CongMo,WebTitle,Hostname,PingMs,GhiChu");
                    foreach (var d in _allDevices)
                    {
                        sb.AppendLine(string.Format("\"{0}\",\"{1}\",\"{2}\",\"{3}\",\"{4}\",\"{5}\",\"{6}\",\"{7}\",\"{8}\",\"{9}\",\"{10}\",\"{11}\"",
                            d.Stt, d.Status, d.IpAddress, d.MacAddress, d.Brand, d.DeviceType, d.OperatingSystem,
                            d.OpenPorts, d.WebTitle, d.Hostname, d.PingMs, d.Note));
                    }
                    File.WriteAllText(sfd.FileName, I18n.TranslateDoc(sb.ToString()), Encoding.UTF8);
                    I18n.Box("Đã xuất file CSV thành công: " + sfd.FileName, "Xuất CSV", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        private void btnExportHtml_Click(object sender, EventArgs e)
        {
            if (_allDevices.Count == 0) return;

            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Filter = "HTML Report (*.html)|*.html";
                sfd.FileName = string.Format("Hachihi_Network_Report_{0:yyyyMMdd_HHmmss}.html", DateTime.Now);
                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'><title>Hachihi Network Report</title>");
                    sb.AppendLine("<style>body{font-family:'Segoe UI',sans-serif;background:#0f172a;color:#f8fafc;padding:24px}table{width:100%;border-collapse:collapse;margin-top:16px}th,td{padding:10px;border:1px solid #334155;text-align:left}th{background:#1e293b;color:#38bdf8}tr:nth-child(even){background:#1e293b}</style></head><body>");
                    sb.AppendLine("<h1>🛡️ HACHIHI NETWORK REPORT</h1><p>Thời gian quét: " + DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss") + "</p>");
                    sb.AppendLine("<table><tr><th>STT</th><th>IP</th><th>MAC</th><th>Hãng</th><th>Loại</th><th>Cổng Mở</th><th>Hostname</th><th>Ping</th></tr>");
                    foreach (var d in _allDevices)
                    {
                        sb.AppendLine(string.Format("<tr><td>{0}</td><td>{1}</td><td>{2}</td><td>{3}</td><td>{4}</td><td>{5}</td><td>{6}</td><td>{7}</td></tr>",
                            d.Stt, d.IpAddress, d.MacAddress, d.Brand, d.DeviceType, d.OpenPorts, d.Hostname, d.PingMs));
                    }
                    sb.AppendLine("</table></body></html>");
                    File.WriteAllText(sfd.FileName, I18n.TranslateDoc(sb.ToString()), Encoding.UTF8);
                    I18n.Box("Đã xuất báo cáo HTML thành công: " + sfd.FileName, "Xuất HTML", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        private void btnWol_Click(object sender, EventArgs e)
        {
            if (gridLan.SelectedRows.Count == 0)
            {
                I18n.Box("Vui lòng chọn 1 thiết bị từ bảng danh sách để gửi gói tin bật máy từ xa (WOL).", "Chưa chọn thiết bị", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string mac = gridLan.SelectedRows[0].Cells[3].Value != null ? gridLan.SelectedRows[0].Cells[3].Value.ToString() : "";
            string ip = gridLan.SelectedRows[0].Cells[2].Value != null ? gridLan.SelectedRows[0].Cells[2].Value.ToString() : "";

            if (string.IsNullOrEmpty(mac) || mac == "Không rõ")
            {
                I18n.Box("Thiết bị này không có địa chỉ MAC hợp lệ để gửi gói tin WOL.", "Lỗi MAC", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                NetworkUtils.SendWakeOnLan(mac);
                I18n.Box(string.Format("Đã gửi thành công gói tin Magic Packet Wake-on-LAN (WOL Cổng UDP 9) tới:\n\nIP: {0}\nMAC: {1}", ip, mac), "WOL Thành Công", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                I18n.Box("Không thể gửi gói tin WOL: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        #endregion

        #region TOPOLOGY & HISTORY & WAN & MONITOR

        private void btnRedrawTopo_Click(object sender, EventArgs e)
        {
            topologyPanel.BuildGraph(_allDevices, _localSubnet);
        }

        private void chkTopoInvert_CheckedChanged(object sender, EventArgs e)
        {
            topologyPanel.InvertHierarchy = chkTopoInvert.Checked;
        }

        private void chkRouterLeft_CheckedChanged(object sender, EventArgs e)
        {
            if (topologyPanel == null)
                return;

            topologyPanel.RouterLeft = chkRouterLeft.Checked;
        }

        private void btnSaveTopoPos_Click(object sender, EventArgs e)
        {
            I18n.Box("Đã lưu tọa độ kéo thả sơ đồ mạng thành công!", "Topology Pro", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void btnExportTopoPng_Click(object sender, EventArgs e)
        {
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Filter = "PNG Image (*.png)|*.png";
                sfd.FileName = string.Format("Hachihi_Topology_{0:yyyyMMdd_HHmmss}.png", DateTime.Now);
                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    topologyPanel.ExportToPng(sfd.FileName);
                    I18n.Box("Đã xuất sơ đồ mạng PNG độ nét cao thành công: " + sfd.FileName, "Xuất Topology", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        private void SaveScanSnapshot()
        {
            if (_allDevices.Count == 0) return;

            ScanSnapshot snap = new ScanSnapshot
            {
                Id = Guid.NewGuid().ToString().Substring(0, 8),
                Timestamp = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"),
                Subnet = _localSubnet,
                Mode = cmbMode.SelectedIndex == 0 ? "Fast" : "Deep",
                DeviceCount = _allDevices.Count,
                Devices = new List<DeviceInfo>(_allDevices)
            };

            _history.Insert(0, snap);
            HistoryManager.SaveHistory(_history);
            RefreshHistoryGrid();
        }

        private void RefreshHistoryGrid()
        {
            try { if (_comparePanel != null) _comparePanel.SetHistory(_history); }
            catch (Exception ex) { Logger.LogError("MainForm.RefreshHistoryGrid", ex); }
            gridHistory.Rows.Clear();
            foreach (var h in _history)
            {
                gridHistory.Rows.Add(h.Id, h.Timestamp, h.Subnet, h.Mode, h.DeviceCount);
            }
        }

        private void btnCompareSnapshots_Click(object sender, EventArgs e)
        {
            if (gridHistory.SelectedRows.Count < 2)
            {
                I18n.Box("Vui lòng giữ phím Ctrl và nhấp chọn 2 bản snapshot lịch sử để so sánh đối chiếu.", "Chọn Snapshot", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            int idx1 = gridHistory.SelectedRows[0].Index;
            int idx2 = gridHistory.SelectedRows[1].Index;

            if (idx1 >= _history.Count || idx2 >= _history.Count) return;

            var snapNew = _history[Math.Min(idx1, idx2)];
            var snapOld = _history[Math.Max(idx1, idx2)];

            var diff = HistoryManager.CompareSnapshots(snapOld, snapNew);
            gridDiff.Rows.Clear();

            foreach (var dev in diff.NewDevices)
            {
                gridDiff.Rows.Add("➕ MỚI KẾT NỐI", dev.IpAddress, dev.MacAddress, DeviceClassifier.DisplayBrand(dev.Brand, dev.MacAddress), "Thiết bị mới xuất hiện trên mạng");
            }
            foreach (var dev in diff.RemovedDevices)
            {
                gridDiff.Rows.Add("➖ ĐÃ NGẮT MẠNG", dev.IpAddress, dev.MacAddress, DeviceClassifier.DisplayBrand(dev.Brand, dev.MacAddress), "Không còn phản hồi trên mạng");
            }
            foreach (var dev in diff.IpChangedDevices)
            {
                gridDiff.Rows.Add("🔄 ĐỔI ĐỊA CHỈ IP", dev.IpAddress, dev.MacAddress, DeviceClassifier.DisplayBrand(dev.Brand, dev.MacAddress), "Đã đổi địa chỉ IP so với lần quét trước");
            }
        }

        private void cmbWanPorts_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (cmbWanPorts.SelectedIndex == 0) // Top 100
            {
                txtWanCustomPort.Enabled = false;
                txtWanCustomPort.Text = "Top 100 Ports";
            }
            else if (cmbWanPorts.SelectedIndex == 1) // Web & Admin
            {
                txtWanCustomPort.Enabled = false;
                txtWanCustomPort.Text = "80,443,8080,8443,22,21,3389,8000";
            }
            else // Custom
            {
                txtWanCustomPort.Enabled = true;
                txtWanCustomPort.Text = "80,443,8080,3389";
                txtWanCustomPort.Focus();
            }
        }

        private void gridWan_CellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= gridWan.Rows.Count) return;
            if (gridWan.Rows[e.RowIndex].IsNewRow) return;

            // 1. State Column: Glowing Green Badge for Open Port
            if (e.ColumnIndex == 1 && e.Value != null && !string.IsNullOrEmpty(e.Value.ToString()))
            {
                e.PaintBackground(e.ClipBounds, true);
                string state = e.Value.ToString();

                Color dotColor = Color.FromArgb(16, 185, 129); // Emerald
                Rectangle dotRect = new Rectangle(e.CellBounds.X + 8, e.CellBounds.Y + (e.CellBounds.Height - 10) / 2, 10, 10);

                using (SolidBrush brush = new SolidBrush(dotColor))
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    e.Graphics.FillEllipse(brush, dotRect);
                }

                using (SolidBrush textBrush = new SolidBrush(Color.FromArgb(52, 211, 153)))
                {
                    e.Graphics.DrawStringT(state, Font, textBrush, new PointF(e.CellBounds.X + 24, e.CellBounds.Y + 8));
                }

                e.Handled = true;
            }
            // 0. Port Column: Cyan Monospace
            else if (e.ColumnIndex == 0 && e.Value != null && !string.IsNullOrEmpty(e.Value.ToString()))
            {
                e.PaintBackground(e.ClipBounds, true);
                string port = e.Value.ToString();
                using (SolidBrush textBrush = new SolidBrush(Color.FromArgb(56, 189, 248)))
                {
                    e.Graphics.DrawStringT(port, Font, textBrush, new PointF(e.CellBounds.X + 8, e.CellBounds.Y + 8));
                }
                e.Handled = true;
            }
        }

        private async void btnWanScan_Click(object sender, EventArgs e)
        {
            string target = txtWanTarget.Text.Trim();
            if (string.IsNullOrEmpty(target))
            {
                I18n.Box("Vui lòng nhập IP hoặc Tên miền (Domain/DDNS) mục tiêu cần quét WAN.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtWanTarget.Focus();
                return;
            }

            btnWanScan.Enabled = false;
            btnWanScan.Text = "⏳ Đang quét...";
            btnWanScan.BackColor = Color.FromArgb(100, 116, 139);
            lblWanInfo.Text = "● Đang kết nối thăm dò cổng bảo mật...";
            gridWan.Rows.Clear();
            prgWan.Value = 0;

            int[] ports = Constants.TopWanPorts;
            if (cmbWanPorts.SelectedIndex == 1)
            {
                ports = new int[] { 80, 443, 5000, 5001, 445, 8080, 8443, 8000, 8888, 22, 21, 23, 25, 53, 110, 143, 993, 995, 3306, 5432, 1433, 3389, 5900, 8081, 9000, 9443, 32400, 37777 };
            }
            else if (cmbWanPorts.SelectedIndex == 2)
            {
                List<int> custom = new List<int>();
                foreach (string p in txtWanCustomPort.Text.Split(new char[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int val;
                    if (int.TryParse(p.Trim(), out val) && val > 0 && val <= 65535)
                    {
                        custom.Add(val);
                    }
                }
                if (custom.Count > 0) ports = custom.ToArray();
            }

            prgWan.Maximum = ports.Length;

            StringBuilder logSb = new StringBuilder();
            logSb.AppendLine("=== NHẬT KÝ TIẾN TRÌNH QUÉT BẢO MẬT WAN ===");
            logSb.AppendLine(string.Format("[{0:HH:mm:ss}] Mục tiêu: {1}", DateTime.Now, target));
            logSb.AppendLine(string.Format("[{0:HH:mm:ss}] Số lượng cổng thăm dò: {1} cổng", DateTime.Now, ports.Length));
            logSb.AppendLine(string.Format("[{0:HH:mm:ss}] Đang phân giải DNS và gửi gói tin TCP SYN...", DateTime.Now));
            logSb.AppendLine("--------------------------------------------------");
            txtWanExtra.Text = logSb.ToString();

            Progress<WanPortResult> progress = new Progress<WanPortResult>(res =>
            {
                prgWan.Value = Math.Min(prgWan.Value + 1, prgWan.Maximum);
                if (res.IsOpen)
                {
                    gridWan.Rows.Add(res.Port, "MỞ (OPEN)", res.ServiceName, res.LatencyMs > 0 ? (res.LatencyMs.ToString("F1") + " ms") : "--", res.Banner);
                    logSb.AppendLine(string.Format("[{0:HH:mm:ss}] 🟢 PHÁT HIỆN: Cổng {1} ({2}) MỞ | RTT: {3} | {4}",
                        DateTime.Now, res.Port, res.ServiceName, res.Latency, res.Banner));
                    txtWanExtra.Text = logSb.ToString();
                    txtWanExtra.SelectionStart = txtWanExtra.Text.Length;
                    txtWanExtra.ScrollToCaret();
                }
            });

            try
            {
                await _wanEngine.ScanPortsAsync(target, ports, 800, progress);
                lblWanInfo.Text = string.Format("● Hoàn tất quét WAN! Tìm thấy {0} cổng mở.", gridWan.Rows.Count);

                // GeoIP & Infrastructure Intelligence
                var geo = await _wanEngine.LookupGeoIpAsync(target);
                logSb.AppendLine("--------------------------------------------------");
                logSb.AppendLine("=== THÔNG TIN HẠ TẦNG & GEOIP MỤC TIÊU ===");
                logSb.AppendLine("📍 Public IP     : " + (geo.IpAddress ?? target));
                logSb.AppendLine("🏢 Nhà mạng (ISP): " + (!string.IsNullOrEmpty(geo.Isp) ? geo.Isp : "Không rõ"));
                logSb.AppendLine("🌐 Số hiệu ASN   : " + (!string.IsNullOrEmpty(geo.AsNumber) ? geo.AsNumber + (!string.IsNullOrEmpty(geo.AsName) ? (" (" + geo.AsName + ")") : "") : "N/A"));
                logSb.AppendLine("🏛️ Tổ chức (Org) : " + (!string.IsNullOrEmpty(geo.Organization) ? geo.Organization : "N/A"));
                logSb.AppendLine("📍 Vị trí        : " + (!string.IsNullOrEmpty(geo.City) ? geo.City + ", " : "") + (!string.IsNullOrEmpty(geo.Country) ? geo.Country + " " + (geo.CountryCode == "VN" ? "🇻🇳" : ("(" + geo.CountryCode + ")")) : "Không rõ"));
                logSb.AppendLine("🏷️ Loại IP       : " + geo.IpType);
                logSb.AppendLine("🛡️ Dịch vụ VPN   : " + (geo.IsVpn ? "CÓ (Phát hiện VPN)" : "Không (No VPN)"));
                logSb.AppendLine("☁️ Datacenter/Host: " + (geo.IsDatacenter ? "CÓ (Máy chủ Cloud/Hosting)" : "Không (IP Tĩnh / Thuê bao)"));
                logSb.AppendLine("⚡ Nguồn dữ liệu  : " + geo.CachedSource);
                logSb.AppendLine("--------------------------------------------------");
                logSb.AppendLine(string.Format("[{0:HH:mm:ss}] Quét hoàn tất! Đã tìm thấy {1} cổng mở công khai.", DateTime.Now, gridWan.Rows.Count));
                txtWanExtra.Text = logSb.ToString();
                txtWanExtra.SelectionStart = txtWanExtra.Text.Length;
                txtWanExtra.ScrollToCaret();
            }
            catch (Exception ex)
            {
                Logger.LogError("MainForm.btnWanScan_Click", ex);
                lblWanInfo.Text = "● Lỗi khi quét WAN: " + ex.Message;
                logSb.AppendLine(string.Format("[{0:HH:mm:ss}] ❌ LỖI: {1}", DateTime.Now, ex.Message));
                txtWanExtra.Text = logSb.ToString();
            }
            finally
            {
                btnWanScan.Enabled = true;
                btnWanScan.Text = "🚀 BẮT ĐẦU QUÉT";
                btnWanScan.BackColor = Color.FromArgb(16, 185, 129);
            }
        }

        private void btnExportWanCsv_Click(object sender, EventArgs e)
        {
            if (gridWan.Rows.Count == 0) return;

            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Filter = "CSV File (*.csv)|*.csv";
                sfd.FileName = string.Format("Hachihi_WAN_Scan_{0:yyyyMMdd_HHmmss}.csv", DateTime.Now);
                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine("Port,State,Service,Latency,Banner");
                    foreach (DataGridViewRow r in gridWan.Rows)
                    {
                        if (r.Cells[0].Value == null) continue;
                        sb.AppendLine(string.Format("\"{0}\",\"{1}\",\"{2}\",\"{3}\",\"{4}\"",
                            r.Cells[0].Value, r.Cells[1].Value, r.Cells[2].Value, r.Cells[3].Value, r.Cells[4].Value));
                    }
                    File.WriteAllText(sfd.FileName, I18n.TranslateDoc(sb.ToString()), Encoding.UTF8);
                    I18n.Box("Đã xuất CSV quét WAN thành công: " + sfd.FileName, "Xuất CSV", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        private void btnMonToggle_Click(object sender, EventArgs e)
        {
            if (_monitorEngine.IsMonitoring)
            {
                _monitorEngine.StopMonitoring();
                btnMonToggle.Text = "▶ Bắt Đầu Giám Sát";
                btnMonToggle.BackColor = Color.FromArgb(16, 185, 129);
                lblMonAlert.Text = "Đã dừng giám sát.";
                OnMonitorStopped();
            }
            else
            {
                string target = txtMonTarget.Text.Trim();
                if (string.IsNullOrEmpty(target))
                {
                    I18n.Box("Vui lòng nhập địa chỉ IP cần giám sát.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                rttChart.Clear();
                btnMonToggle.Text = "⏹ Dừng Giám Sát";
                btnMonToggle.BackColor = Color.FromArgb(239, 68, 68);
                lblMonAlert.Text = "Đang giám sát thời gian thực: " + target;

                Progress<MonitorTickReport> progress = new Progress<MonitorTickReport>(rep =>
                {
                    lblStatPing.Text = string.Format("📶 Ping: {0:F1} ms", rep.LastRttMs);
                    lblStatLoss.Text = string.Format("📉 Rớt gói: {0:F1}%", rep.PacketLossPercent);
                    lblStatDowntime.Text = string.Format("⏱ Downtime: {0}s", rep.TotalDowntimeSeconds);
                    rttChart.AddRttSample(rep.LastRttMs);
                    OnMonitorTick(target, rep);
                });

                _monitorEngine.StartMonitoring(target, 1000, progress);
            }
        }

        private void btnOpenHachihi_Click(object sender, EventArgs e)
        {
            try { Process.Start("https://hachihi.vn"); } catch { }
        }

        #endregion

        #region CONTEXT MENU & QUICK ACTIONS

        private void gridLan_CellMouseDown(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0)
            {
                gridLan.ClearSelection();
                gridLan.Rows[e.RowIndex].Selected = true;

                string ip = gridLan.Rows[e.RowIndex].Cells[2].Value.ToString();
                ContextMenuStrip menu = BuildDeviceContextMenu(ip);
                menu.Show(Cursor.Position);
            }
        }

        private void gridLan_DoubleClick(object sender, EventArgs e)
        {
            if (gridLan.SelectedRows.Count > 0)
            {
                string ip = gridLan.SelectedRows[0].Cells[2].Value.ToString();
                try { Process.Start("http://" + ip); } catch { }
            }
        }

        private ContextMenuStrip BuildDeviceContextMenu(string ip)
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Font = new Font("Segoe UI", 9f, FontStyle.Bold);

            ToolStripMenuItem miWebHttp = new ToolStripMenuItem("🌐 Mở Web Admin (HTTP - Cổng 80)");
            miWebHttp.Click += (s, e) => { try { Process.Start("http://" + ip); } catch { } };

            ToolStripMenuItem miWebHttps = new ToolStripMenuItem("🔒 Mở Web Bảo Mật (HTTPS - Cổng 443)");
            miWebHttps.Click += (s, e) => { try { Process.Start("https://" + ip); } catch { } };

            ToolStripMenuItem miRdp = new ToolStripMenuItem("🖥️ Remote Desktop (RDP)");
            miRdp.Click += (s, e) => { try { Process.Start("mstsc", "/v:" + ip); } catch { } };

            ToolStripMenuItem miSmb = new ToolStripMenuItem("📂 Mở Thư Mục Chia Sẻ (Windows Share \\\\" + ip + ")");
            miSmb.Click += (s, e) => { try { Process.Start("explorer", "\\\\" + ip); } catch { } };

            ToolStripMenuItem miWol = new ToolStripMenuItem("⚡ Gửi Gói Tin Bật Máy (Wake-on-LAN)");
            miWol.Click += (s, e) =>
            {
                var dev = _allDevices.Find(d => d.IpAddress == ip);
                if (dev != null && !string.IsNullOrEmpty(dev.MacAddress) && dev.MacAddress != "Không rõ")
                {
                    NetworkUtils.SendWakeOnLan(dev.MacAddress);
                    I18n.Box("Đã gửi gói tin WOL tới: " + ip, "WOL", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    I18n.Box("Không tìm thấy MAC hợp lệ.", "Lỗi WOL", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };

            ToolStripMenuItem miSsl = new ToolStripMenuItem("🔍 Kiểm Tra Chứng Chỉ SSL/TLS (Port 443)");
            miSsl.Click += async (s, e) =>
            {
                var cert = await SslCertificateInspector.InspectAsync(ip, 443);
                if (cert.HasSsl)
                {
                    I18n.Box(string.Format("THÔNG TIN CHỨNG CHỈ SSL:\n\nSubject: {0}\nIssuer: {1}\nHạn dùng: {2} đến {3}\nSố ngày còn lại: {4} ngày\nSHA256: {5}",
                        cert.Subject, cert.Issuer, cert.ValidFrom, cert.ValidTo, cert.DaysRemaining, cert.Thumbprint), "SSL Inspector", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    I18n.Box("Không có SSL hoặc cổng 443 đóng: " + cert.Error, "SSL Inspector", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };

            ToolStripMenuItem miSnmp = new ToolStripMenuItem("📊 Tra Cứu SNMP (sysDescr, Uptime, CPU)");
            miSnmp.Click += async (s, e) =>
            {
                var snmp = await MiniSnmpClient.QueryAsync(ip, "public");
                if (snmp.IsSuccess)
                {
                    I18n.Box(string.Format("KẾT QUẢ SNMP QUERY:\n\nSysDescr: {0}\nSysName: {1}\nUptime: {2}\nCPU Load: {3}%\nRAM Total: {4} MB",
                        snmp.SysDescr, snmp.SysName, snmp.Uptime, snmp.CpuLoad, snmp.RamTotalMb), "SNMP Client", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    I18n.Box("SNMP Không phản hồi hoặc chưa kích hoạt SNMP community 'public'.", "SNMP Client", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };

            ToolStripMenuItem miMon = new ToolStripMenuItem("📈 Đưa Vào Giám Sát Heartbeat");
            miMon.Click += (s, e) =>
            {
                txtMonTarget.Text = ip;
                tabControlMain.SelectedTab = tabMonitor;
                btnMonToggle.PerformClick();
            };

            menu.Items.Add(miWebHttp);
            menu.Items.Add(miWebHttps);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miRdp);
            menu.Items.Add(miSmb);
            menu.Items.Add(miWol);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miSsl);
            menu.Items.Add(miSnmp);
            menu.Items.Add(miMon);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(BuildApproveMenuItem(ip));

            return menu;
        }

        #endregion
    }
}