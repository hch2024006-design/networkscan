using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using HachihiNetworkScanner.Core;
using HachihiNetworkScanner.Models;

namespace HachihiNetworkScanner.UI
{
    // Giao dien "pro": menu doc, trang Tong quan, thanh trang thai, Ctrl+K, Cai dat, bao cao, canh bao.
    public partial class MainForm
    {
        private SideNav sideNav;
        private AppStatusBar statusBar;
        private TabPage tabOverview, tabSavedWifi;
        private OverviewPanel overviewPanel;
        private System.Windows.Forms.Timer wanTimer;
        private List<TabPage> navOrder = new List<TabPage>();

        // theo doi Giam Sat IP
        private int _monFails;
        private bool _monAlerted;
        private string _monTarget = "";
        private bool _monHasTick;
        private bool _scanStopRequested, _lastScanStopped;
        private DateTime? _lastScanCompleted;   // thời điểm quét LAN gần nhất hoàn tất (dùng cho báo cáo quản trị)

        private void InitializeSidebar()
        {
            // ---- an thanh tab ngang cua TabControl (van chuyen tab bang code nhu cu) ----
            tabControlMain.Appearance = TabAppearance.FlatButtons;
            tabControlMain.SizeMode = TabSizeMode.Fixed;
            tabControlMain.ItemSize = new Size(0, 1);

            // ---- tab moi: Tong quan + WiFi da luu ----
            var actions = new OverviewActions
            {
                ScanLan = delegate { Goto(tabLan); if (btnScan.Enabled && (btnScan.Text.Contains("BẮT ĐẦU") || btnScan.Text.Contains("START SCAN"))) btnScan.PerformClick(); },
                RunSpeed = delegate { Goto(tabSpeed); speedPanel.RunNow(); },
                OpenWifi = delegate { Goto(tabWifi); },
                Report = delegate { ExportReport(); },
                Settings = delegate { OpenSettings(); }
            };
            overviewPanel = new OverviewPanel(delegate
            {
                try { return _allDevices.ToList(); } catch { return new List<DeviceInfo>(); }
            }, actions) { Dock = DockStyle.Fill };
            tabOverview = MakeTab("\U0001F3E0 TỔNG QUAN", overviewPanel);
            tabSavedWifi = MakeTab("\U0001F511 WIFI ĐÃ LƯU", new SavedWifiPanel { Dock = DockStyle.Fill });
            tabControlMain.TabPages.Add(tabOverview);
            tabControlMain.TabPages.Add(tabSavedWifi);

            // ---- menu doc ----
            var groups = new List<NavGroup>();
            groups.Add(new NavGroup { Title = null, Pages = new TabPage[] { tabOverview } });
            groups.Add(new NavGroup { Title = "THIẾT BỊ & TÀI SẢN", Pages = new TabPage[] { tabLan, tabTopo, tabCameras, tabAssets } });
            groups.Add(new NavGroup { Title = "BẢO MẬT & PHÂN TÍCH", Pages = new TabPage[] { tabSecurityAudit, tabWan, tabHistory } });
            groups.Add(new NavGroup { Title = "GIÁM SÁT & ĐO ĐẠC", Pages = new TabPage[] { tabMonitor, tabWifi, tabSpeed, tabSavedWifi } });
            foreach (var g in groups) navOrder.AddRange(g.Pages);

            sideNav = new SideNav(tabControlMain, groups, tabAbout);
            sideNav.SetIcon(tabOverview, "home");
            sideNav.SetIcon(tabLan, "devices");
            sideNav.SetIcon(tabTopo, "topology");
            sideNav.SetIcon(tabCameras, "camera");
            sideNav.SetIcon(tabAssets, "box");
            sideNav.SetIcon(tabSecurityAudit, "shield");
            sideNav.SetIcon(tabWan, "plug");
            sideNav.SetIcon(tabHistory, "history");
            sideNav.SetIcon(tabMonitor, "pulse");
            sideNav.SetIcon(tabWifi, "wifi");
            sideNav.SetIcon(tabSpeed, "speed");
            sideNav.SetIcon(tabSavedWifi, "key");
            sideNav.SetIcon(tabAbout, "info");
            sideNav.AddAction("report", "Xuất báo cáo", ExportReport);
            sideNav.AddAction("gear", "Cài đặt", OpenSettings);
            sideNav.Collapsed = AppSettings.GetBool("ui.navCollapsed", false);
            sideNav.CollapsedChanged += delegate { AppSettings.SetBool("ui.navCollapsed", sideNav.Collapsed); };

            // ---- thanh trang thai ----
            statusBar = new AppStatusBar();
            statusBar.SegmentClicked += OnStatusClick;
            statusBar.Hint = "Ctrl+K: lệnh nhanh   ·   Ctrl+1…0: chuyển tab";

            // Thu tu dock: header (tren cung) -> thanh trang thai (duoi) -> menu doc (trai) -> tabControl (con lai)
            this.Controls.Add(sideNav);
            this.Controls.SetChildIndex(sideNav, 1);
            this.Controls.Add(statusBar);
            this.Controls.SetChildIndex(statusBar, 2);

            // ---- canh bao: toast + badge tren menu ----
            AlertService.Owner = this;
            AlertService.SnapshotProvider = GetCurrentAdminSnapshot;
            AlertService.BadgeSetter = delegate(string source, bool on)
            {
                TabPage t = source == "monitor" ? tabMonitor : source == "wifi" ? tabWifi : source == "speed" ? tabSpeed : source == "net" ? tabOverview : null;
                if (t != null) sideNav.SetBadge(t, on);
            };

            NetProbe.Updated += RefreshStatusBar;
            SpeedStore.Changed += RefreshStatusBar;
            WifiContext.Changed += RefreshStatusBar;
            wanTimer = new System.Windows.Forms.Timer { Interval = 4000 };
            wanTimer.Tick += delegate { RefreshStatusBar(); };
            wanTimer.Start();

            this.Load += delegate
            {
                RestoreWindow();
                NetProbe.Start(this);
                RefreshStatusBar();
                if (AppSettings.GetBool("ui.startOverview", true)) tabControlMain.SelectedTab = tabOverview;
                sideNav.Invalidate();
            };
            this.FormClosing += delegate { SaveWindow(); };
            this.FormClosed += delegate { NetProbe.Stop(); if (wanTimer != null) wanTimer.Stop(); };
        }

        private TabPage MakeTab(string title, Control content)
        {
            var tp = new TabPage(title);
            tp.Padding = new Padding(0);
            tp.UseVisualStyleBackColor = false;
            tp.BackColor = AppTheme.Bg;
            tp.Controls.Add(content);
            return tp;
        }

        private void Goto(TabPage page)
        {
            if (page != null) tabControlMain.SelectedTab = page;
        }

        // ---------------- thanh trang thai ----------------
        private void RefreshStatusBar()
        {
            if (statusBar == null || statusBar.IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke((Action)RefreshStatusBar); } catch { } return; }

            // WiFi
            if (WifiContext.Connected)
            {
                int r = WifiContext.Rssi;
                Color c = r == 0 ? AppTheme.Muted : r >= -60 ? AppTheme.Good : r >= -72 ? AppTheme.Amber : AppTheme.Bad;
                statusBar.Update("wifi", "WiFi: " + WifiContext.Ssid + (r < 0 ? "  " + r + " dBm" : ""), c);
            }
            else statusBar.Update("wifi", "WiFi: chưa kết nối / mạng có dây", AppTheme.Dim);

            // Internet
            if (NetProbe.InternetMs >= 0)
            {
                double ms = NetProbe.InternetMs;
                statusBar.Update("internet", "Internet: " + ms.ToString("0") + " ms", ms < 60 ? AppTheme.Good : ms < 150 ? AppTheme.Amber : AppTheme.Bad);
            }
            else if (NetProbe.InternetHistory.Count > 0) statusBar.Update("internet", "Internet: MẤT KẾT NỐI", AppTheme.Bad);
            else statusBar.Update("internet", "Internet: đang dò...", AppTheme.Dim);

            // WAN IP (lay tu nhan co san o header)
            string wan = lblMyWan != null ? lblMyWan.Text : "";
            int ix = wan.IndexOf("WAN");
            statusBar.Update("wan", ix >= 0 ? wan.Substring(ix).Replace("WAN IP:", "WAN:").Trim() : "WAN: ...", AppTheme.Accent);

            // toc do
            var sp = SpeedStore.Latest;
            statusBar.Update("speed", sp != null
                ? "↓ " + sp.Down.ToString("0") + "  ↑ " + sp.Up.ToString("0") + " Mbps" + (sp.Bloat >= 0 ? "  ·  " + sp.Grade : "")
                : "Chưa đo tốc độ", sp != null ? AppTheme.Accent : AppTheme.Dim);
        }

        private void OnStatusClick(string key)
        {
            switch (key)
            {
                case "wifi": Goto(tabWifi); break;
                case "internet": Goto(tabOverview); break;
                case "wan": Goto(tabWan); break;
                case "speed": Goto(tabSpeed); break;
                case "monitor": Goto(tabMonitor); break;
            }
        }

        // ---------------- Giam Sat IP: canh bao mat ket noi ----------------
        private void OnMonitorTick(string target, MonitorTickReport rep)
        {
            _monTarget = target; _monHasTick = true;   // lưu cho báo cáo quản trị (không ảnh hưởng cảnh báo tức thời)
            if (statusBar == null) return;
            _monFails = rep.IsAlive ? 0 : _monFails + 1;
            statusBar.Update("monitor", rep.IsAlive
                ? "Giám sát " + target + ": " + rep.LastRttMs.ToString("0") + " ms"
                : "Giám sát " + target + ": MẤT KẾT NỐI", rep.IsAlive ? AppTheme.Good : AppTheme.Bad);

            if (!AppSettings.GetBool("alert.monitor", true)) return;
            if (_monFails >= 3 && !_monAlerted)
            {
                _monAlerted = true;
                AlertService.Raise(AlertLevel.Critical, "Thiết bị " + target + " mất kết nối",
                    "Không ping được " + target + " (" + _monFails + " lần liên tiếp).", "monitor", "monitor." + target, 120);
            }
            else if (_monFails == 0 && _monAlerted)
            {
                _monAlerted = false;
                AlertService.Raise(AlertLevel.Success, "Thiết bị " + target + " đã hoạt động lại",
                    "Tổng thời gian gián đoạn: " + rep.TotalDowntimeSeconds + " giây.", "monitor");
            }
        }

        private void OnMonitorStopped()
        {
            _monFails = 0; _monAlerted = false; _monTarget = ""; _monHasTick = false;
            if (statusBar != null) statusBar.Update("monitor", "Giám sát: tắt", AppTheme.Dim);
        }

        // ---------------- Snapshot hien trang cho "Bao cao quan tri" ----------------
        // Luon goi tren UI thread (AlertService.CaptureSnapshot lo viec nay). Chi SAO CHEP du lieu dang co, khong quet lai,
        // khong tao canh bao, nen an toan ca khi dang quet hoac dang giam sat.
        private AdminSnapshot GetCurrentAdminSnapshot()
        {
            var snap = new AdminSnapshot();
            try
            {
                snap.Devices = _allDevices.ToList();
                snap.ScanRunning = _lanEngine.IsScanning;
                snap.Subnet = _scanSubnetText ?? "";
                snap.LastScanCompleted = _lastScanCompleted;
                snap.LastScanStopped = _lastScanStopped;

                if (snap.Devices.Count > 0)
                {
                    snap.HasSecurityData = true;
                    snap.SecurityScore = kpiSecurity.Score;         // đúng số đang hiển thị trên thẻ KPI
                    snap.SecurityRisks = kpiSecurity.RisksCount;
                }

                snap.RogueEvaluated = _rogueEvaluated;
                if (_rogueEvaluated) snap.Rogue = _rogueByIp.Values.ToList();

                snap.MonitorOn = _monitorEngine.IsMonitoring;
                snap.MonitorTarget = _monTarget;
                snap.MonitorHasTick = _monHasTick;
                snap.MonitorFails = _monFails;
            }
            catch (Exception ex)
            {
                Logger.LogError("MainForm.GetCurrentAdminSnapshot", ex);
            }
            return snap;
        }

        // ---------------- Cai dat / Bao cao ----------------
        private void OpenSettings()
        {
            using (var f = new SettingsForm()) f.ShowDialog(this);
        }

        private async void ExportReport()
        {
            try
            {
                var devices = _allDevices.ToList();
                WifiSnapshot snap = await Task.Run(() => WifiSnapshot.Capture());
                string baseName = "BaoCaoMang_" + Environment.MachineName + "_" + DateTime.Now.ToString("yyyyMMdd_HHmm");
                using (var dlg = new SaveFileDialog
                {
                    Filter = "Báo cáo PDF (*.pdf)|*.pdf|Báo cáo HTML (*.html)|*.html",
                    FilterIndex = 1,
                    AddExtension = true,
                    DefaultExt = "pdf",
                    FileName = baseName
                })
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    string target = dlg.FileName;
                    bool asPdf = string.Equals(Path.GetExtension(target), ".pdf", StringComparison.OrdinalIgnoreCase);

                    if (asPdf)
                    {
                        Cursor = Cursors.WaitCursor;
                        try { await Task.Run(() => PdfReport.Save(target, devices, snap)); }
                        finally { Cursor = Cursors.Default; }
                        AlertService.Raise(AlertLevel.Success, "Đã xuất báo cáo PDF", target, null);
                    }
                    else
                    {
                        string html = ReportBuilder.Build(devices, snap);
                        File.WriteAllText(target, I18n.TranslateDoc(html), new UTF8Encoding(true));
                        AlertService.Raise(AlertLevel.Success, "Đã xuất báo cáo", "Mở file bằng trình duyệt, bấm \"In / Lưu PDF\" nếu cần bản PDF có chữ chọn được.", null);
                    }
                    try { Process.Start(target); } catch { }
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("MainForm.ExportReport", ex);
                I18n.Box("Không xuất được báo cáo: " + ex.Message, "Báo cáo", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ---------------- Ctrl+K / phim tat ----------------
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.K)) { ShowPalette(); return true; }
            if (keyData == (Keys.Control | Keys.B)) { if (sideNav != null) sideNav.Collapsed = !sideNav.Collapsed; return true; }
            if ((keyData & Keys.Control) == Keys.Control && (keyData & Keys.Shift) == 0 && (keyData & Keys.Alt) == 0)
            {
                Keys k = keyData & Keys.KeyCode;
                int idx = k >= Keys.D1 && k <= Keys.D9 ? (int)k - (int)Keys.D1 : (k == Keys.D0 ? 9 : -1);
                if (idx >= 0 && idx < navOrder.Count) { Goto(navOrder[idx]); return true; }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void ShowPalette()
        {
            var items = new List<PaletteItem>();
            string[] groupNames = { "Tổng quan", "Thiết bị & tài sản", "Bảo mật & phân tích", "Giám sát & đo đạc" };
            int[] sizes = { 1, 4, 3, 4 };
            string[] icons = { "home", "devices", "topology", "camera", "box", "shield", "plug", "history", "pulse", "wifi", "speed", "key" };
            int n = 0;
            for (int g = 0; g < sizes.Length; g++)
                for (int j = 0; j < sizes[g] && n < navOrder.Count; j++, n++)
                {
                    TabPage page = navOrder[n];
                    string label = page.Text; int sp = label.IndexOf(' ');
                    if (sp > 0 && label[0] > 0x7F) label = label.Substring(sp + 1);
                    items.Add(new PaletteItem { Title = "Chuyển tới: " + label, Hint = groupNames[g] + (n < 10 ? "  ·  Ctrl+" + ((n + 1) % 10) : ""), Icon = icons[n], Run = delegate { Goto(page); } });
                }
            items.Add(new PaletteItem { Title = "Quét mạng LAN", Hint = "Bắt đầu quét thiết bị", Icon = "lan", Run = delegate { Goto(tabLan); if (btnScan.Enabled && (btnScan.Text.Contains("BẮT ĐẦU") || btnScan.Text.Contains("START SCAN"))) btnScan.PerformClick(); } });
            items.Add(new PaletteItem { Title = "Đo tốc độ Internet ngay", Hint = "Speed Test", Icon = "speed", Run = delegate { Goto(tabSpeed); speedPanel.RunNow(); } });
            items.Add(new PaletteItem { Title = "Đặt kết quả quét làm danh sách thiết bị chuẩn", Hint = "Phát hiện thiết bị lạ", Icon = "shield", Run = ApproveAllScanned });
            items.Add(new PaletteItem { Title = "Xoá danh sách thiết bị chuẩn của mạng này", Hint = "Phát hiện thiết bị lạ", Icon = "shield", Run = ClearBaseline });
            items.Add(new PaletteItem { Title = "Xuất báo cáo khảo sát mạng", Hint = "HTML / PDF", Icon = "report", Run = ExportReport });
            items.Add(new PaletteItem { Title = "Kiểm tra cập nhật phần mềm", Hint = "GitHub Releases", Icon = "gear", Run = delegate { AppUpdater.RunInteractive(this, null); } });
            items.Add(new PaletteItem { Title = "Mở Cài đặt (Telegram, thông báo)", Hint = "Cài đặt", Icon = "gear", Run = OpenSettings });
            items.Add(new PaletteItem { Title = "Thu gọn / mở rộng menu", Hint = "Ctrl+B", Icon = "collapse", Run = delegate { sideNav.Collapsed = !sideNav.Collapsed; } });
            CommandPalette.ShowFor(this, items);
        }

        // ---------------- ghi nho cua so ----------------
        private void RestoreWindow()
        {
            try
            {
                if (!AppSettings.GetBool("win.saved", false)) return;
                var r = new Rectangle(AppSettings.GetInt("win.x", Left), AppSettings.GetInt("win.y", Top),
                    AppSettings.GetInt("win.w", Width), AppSettings.GetInt("win.h", Height));
                bool visible = Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(r) && Rectangle.Intersect(s.WorkingArea, r).Width > 200);
                if (visible && r.Width >= MinimumSize.Width && r.Height >= MinimumSize.Height)
                {
                    StartPosition = FormStartPosition.Manual;
                    Bounds = r;
                }
                if (AppSettings.GetBool("win.max", false)) WindowState = FormWindowState.Maximized;
            }
            catch { }
        }

        private void SaveWindow()
        {
            try
            {
                Rectangle b = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                AppSettings.SetBool("win.saved", true);
                AppSettings.SetInt("win.x", b.X); AppSettings.SetInt("win.y", b.Y);
                AppSettings.SetInt("win.w", b.Width); AppSettings.SetInt("win.h", b.Height);
                AppSettings.SetBool("win.max", WindowState == FormWindowState.Maximized);
            }
            catch { }
        }
    }
}
