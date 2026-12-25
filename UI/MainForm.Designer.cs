namespace HachihiNetworkScanner.UI
{
    partial class MainForm
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            System.Windows.Forms.DataGridViewCellStyle dgvHeaderStyle = new System.Windows.Forms.DataGridViewCellStyle();
            System.Windows.Forms.DataGridViewCellStyle dgvRowStyle = new System.Windows.Forms.DataGridViewCellStyle();
            System.Windows.Forms.DataGridViewCellStyle dgvAltRowStyle = new System.Windows.Forms.DataGridViewCellStyle();

            this.headerPanel = new System.Windows.Forms.Panel();
            this.lblAppTitle = new System.Windows.Forms.Label();
            this.lblSite = new System.Windows.Forms.Label();
            this.cmbSite = new System.Windows.Forms.ComboBox();
            this.lblMyWan = new System.Windows.Forms.Label();
            this.lblLocalIp = new System.Windows.Forms.Label();
            this.tabControlMain = new System.Windows.Forms.TabControl();

            // TAB 1: LAN Scanner
            this.tabLan = new System.Windows.Forms.TabPage();
            this.flowKpiPanel = new System.Windows.Forms.FlowLayoutPanel();
            this.kpiTotal = new HachihiNetworkScanner.UI.KpiCardControl();
            this.kpiOnline = new HachihiNetworkScanner.UI.KpiCardControl();
            this.kpiOffline = new HachihiNetworkScanner.UI.KpiCardControl();
            this.kpiRouters = new HachihiNetworkScanner.UI.KpiCardControl();
            this.kpiCameras = new HachihiNetworkScanner.UI.KpiCardControl();
            this.kpiWorkstations = new HachihiNetworkScanner.UI.KpiCardControl();
            this.kpiSecurity = new HachihiNetworkScanner.UI.SecurityScoreControl();

            this.panelLanCtrl1 = new System.Windows.Forms.Panel();
            this.lblSubnet = new System.Windows.Forms.Label();
            this.txtSubnet = new System.Windows.Forms.TextBox();
            this.lblMode = new System.Windows.Forms.Label();
            this.cmbMode = new System.Windows.Forms.ComboBox();
            this.btnScan = new System.Windows.Forms.Button();
            this.btnExportExcel = new System.Windows.Forms.Button();
            this.btnExportCsv = new System.Windows.Forms.Button();
            this.btnExportHtml = new System.Windows.Forms.Button();
            this.btnWol = new System.Windows.Forms.Button();
            this.lblSearch = new System.Windows.Forms.Label();
            this.txtSearch = new System.Windows.Forms.TextBox();

            this.panelLanCtrl2 = new System.Windows.Forms.Panel();
            this.chkIncludeArp = new System.Windows.Forms.CheckBox();
            this.lblStatus = new System.Windows.Forms.Label();
            this.lblCount = new System.Windows.Forms.Label();
            this.prgLan = new System.Windows.Forms.ProgressBar();
            this.gridLan = new System.Windows.Forms.DataGridView();

            // TAB 2: Topology Pro
            this.tabTopo = new System.Windows.Forms.TabPage();
            this.panelTopoCtrl = new System.Windows.Forms.Panel();
            this.btnRedrawTopo = new System.Windows.Forms.Button();
            this.chkTopoInvert = new System.Windows.Forms.CheckBox();
			this.chkRouterLeft = new System.Windows.Forms.CheckBox();
            this.btnSaveTopoPos = new System.Windows.Forms.Button();
            this.btnExportTopoPng = new System.Windows.Forms.Button();
            this.topologyPanel = new HachihiNetworkScanner.UI.TopologyPanel();

            // TAB 3: Camera Discovery Pro
            this.tabCameras = new System.Windows.Forms.TabPage();
            this.panelCamCtrl = new System.Windows.Forms.Panel();
            this.btnRefreshCameras = new System.Windows.Forms.Button();
            this.lblCamInfo = new System.Windows.Forms.Label();
            this.gridCameras = new System.Windows.Forms.DataGridView();

            // TAB 4: Security Audit & AI
            this.tabSecurityAudit = new System.Windows.Forms.TabPage();
            this.panelSecTop = new System.Windows.Forms.Panel();
            this.btnRunSecurityAudit = new System.Windows.Forms.Button();
            this.lblSecSummary = new System.Windows.Forms.Label();
            this.gridSecIssues = new System.Windows.Forms.DataGridView();
            this.txtSecRecommendations = new System.Windows.Forms.TextBox();

            // TAB 5: Assets Management
            this.tabAssets = new System.Windows.Forms.TabPage();
            this.panelAssetCtrl = new System.Windows.Forms.Panel();
            this.btnSaveAssets = new System.Windows.Forms.Button();
            this.btnExportAssetsCsv = new System.Windows.Forms.Button();
            this.lblAssetHint = new System.Windows.Forms.Label();
            this.gridAssets = new System.Windows.Forms.DataGridView();

            // TAB 6: History & Compare
            this.tabHistory = new System.Windows.Forms.TabPage();
            this.panelHistTop = new System.Windows.Forms.Panel();
            this.btnCompareSnapshots = new System.Windows.Forms.Button();
            this.lblHistoryAlert = new System.Windows.Forms.Label();
            this.gridHistory = new System.Windows.Forms.DataGridView();
            this.gridDiff = new System.Windows.Forms.DataGridView();

            // TAB 7: WAN Scanner
            this.tabWan = new System.Windows.Forms.TabPage();
            this.panelWanTop = new System.Windows.Forms.Panel();
            this.lblWanTarget = new System.Windows.Forms.Label();
            this.txtWanTarget = new System.Windows.Forms.TextBox();
            this.lblWanPorts = new System.Windows.Forms.Label();
            this.cmbWanPorts = new System.Windows.Forms.ComboBox();
            this.txtWanCustomPort = new System.Windows.Forms.TextBox();
            this.btnWanScan = new System.Windows.Forms.Button();
            this.btnExportWanCsv = new System.Windows.Forms.Button();
            this.lblWanInfo = new System.Windows.Forms.Label();
            this.prgWan = new System.Windows.Forms.ProgressBar();
            this.panelWanRight = new System.Windows.Forms.Panel();
            this.lblWanRightTitle = new System.Windows.Forms.Label();
            this.txtWanExtra = new System.Windows.Forms.TextBox();
            this.gridWan = new System.Windows.Forms.DataGridView();

            // TAB 8: Realtime Monitor
            this.tabMonitor = new System.Windows.Forms.TabPage();
            this.panelMonTop = new System.Windows.Forms.Panel();
            this.lblMonTarget = new System.Windows.Forms.Label();
            this.txtMonTarget = new System.Windows.Forms.TextBox();
            this.btnMonToggle = new System.Windows.Forms.Button();
            this.lblMonAlert = new System.Windows.Forms.Label();
            this.panelMonStats = new System.Windows.Forms.Panel();
            this.lblStatPing = new System.Windows.Forms.Label();
            this.lblStatLoss = new System.Windows.Forms.Label();
            this.lblStatDowntime = new System.Windows.Forms.Label();
            this.rttChart = new HachihiNetworkScanner.UI.RttChartControl();

            // TAB 9: About
            this.tabAbout = new System.Windows.Forms.TabPage();
            this.panelAboutMain = new System.Windows.Forms.Panel();
            this.lblAboutTitle = new System.Windows.Forms.Label();
            this.lblAboutSub = new System.Windows.Forms.Label();
            this.btnOpenHachihi = new System.Windows.Forms.Button();

            this.headerPanel.SuspendLayout();
            this.tabControlMain.SuspendLayout();
            this.tabLan.SuspendLayout();
            this.flowKpiPanel.SuspendLayout();
            this.panelLanCtrl1.SuspendLayout();
            this.panelLanCtrl2.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.gridLan)).BeginInit();
            this.tabTopo.SuspendLayout();
            this.panelTopoCtrl.SuspendLayout();
            this.tabCameras.SuspendLayout();
            this.panelCamCtrl.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.gridCameras)).BeginInit();
            this.tabSecurityAudit.SuspendLayout();
            this.panelSecTop.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.gridSecIssues)).BeginInit();
            this.tabAssets.SuspendLayout();
            this.panelAssetCtrl.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.gridAssets)).BeginInit();
            this.tabHistory.SuspendLayout();
            this.panelHistTop.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.gridHistory)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.gridDiff)).BeginInit();
            this.tabWan.SuspendLayout();
            this.panelWanTop.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.gridWan)).BeginInit();
            this.tabMonitor.SuspendLayout();
            this.panelMonTop.SuspendLayout();
            this.panelMonStats.SuspendLayout();
            this.tabAbout.SuspendLayout();
            this.panelAboutMain.SuspendLayout();
            this.SuspendLayout();

            // 
            // Header Panel
            // 
            this.headerPanel.BackColor = System.Drawing.Color.FromArgb(15, 23, 42); // Slate-900
            this.headerPanel.Controls.Add(this.lblAppTitle);
            this.headerPanel.Controls.Add(this.lblSite);
            this.headerPanel.Controls.Add(this.cmbSite);
            this.headerPanel.Controls.Add(this.lblMyWan);
            this.headerPanel.Controls.Add(this.lblLocalIp);
            this.headerPanel.Dock = System.Windows.Forms.DockStyle.Top;
            this.headerPanel.Height = 60;

            this.lblAppTitle.AutoSize = true;
            this.lblAppTitle.Font = new System.Drawing.Font("Segoe UI", 13.5f, System.Drawing.FontStyle.Bold);
            this.lblAppTitle.ForeColor = System.Drawing.Color.FromArgb(248, 250, 252);
            this.lblAppTitle.Location = new System.Drawing.Point(16, 16);
            this.lblAppTitle.Text = "🛡️ HACHIHI NETWORK SCANNER PRO v3.0 (ENTERPRISE EDITION)";

            this.lblSite.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.lblSite.AutoSize = true;
            this.lblSite.Font = new System.Drawing.Font("Segoe UI", 9f, System.Drawing.FontStyle.Bold);
            this.lblSite.ForeColor = System.Drawing.Color.FromArgb(148, 163, 184);
            this.lblSite.Location = new System.Drawing.Point(730, 21);
            this.lblSite.Text = "🏢 Chi Nhánh:";

            this.cmbSite.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.cmbSite.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cmbSite.BackColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.cmbSite.ForeColor = System.Drawing.Color.White;
            this.cmbSite.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.cmbSite.Font = new System.Drawing.Font("Segoe UI", 8.5f, System.Drawing.FontStyle.Bold);
            this.cmbSite.Items.AddRange(new object[] {
                "Trụ sở chính (Hà Nội)",
                "Chi nhánh Đà Nẵng",
                "Chi nhánh TP. Hồ Chí Minh",
                "Nhà máy Bình Dương"
            });
            this.cmbSite.SelectedIndex = 0;
            this.cmbSite.Location = new System.Drawing.Point(820, 18);
            this.cmbSite.Width = 190;

            this.lblMyWan.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.lblMyWan.AutoSize = true;
            this.lblMyWan.Font = new System.Drawing.Font("Segoe UI", 9.5f, System.Drawing.FontStyle.Bold);
            this.lblMyWan.ForeColor = System.Drawing.Color.FromArgb(245, 158, 11);
            this.lblMyWan.Location = new System.Drawing.Point(1030, 20);
            this.lblMyWan.Text = "🌐 WAN IP: Đang lấy...";
            this.lblMyWan.Cursor = System.Windows.Forms.Cursors.Hand;
            this.lblMyWan.Click += new System.EventHandler(this.lblMyWan_Click);

            this.lblLocalIp.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.lblLocalIp.AutoSize = true;
            this.lblLocalIp.Font = new System.Drawing.Font("Segoe UI", 9.5f, System.Drawing.FontStyle.Bold);
            this.lblLocalIp.ForeColor = System.Drawing.Color.FromArgb(56, 189, 248);
            this.lblLocalIp.Location = new System.Drawing.Point(1250, 20);
            this.lblLocalIp.Text = "IP Máy: Đang dò...";

            // 
            // TabControl
            // 
            this.tabControlMain.Controls.Add(this.tabLan);
            this.tabControlMain.Controls.Add(this.tabTopo);
            this.tabControlMain.Controls.Add(this.tabCameras);
            this.tabControlMain.Controls.Add(this.tabSecurityAudit);
            this.tabControlMain.Controls.Add(this.tabAssets);
            this.tabControlMain.Controls.Add(this.tabHistory);
            this.tabControlMain.Controls.Add(this.tabWan);
            this.tabControlMain.Controls.Add(this.tabMonitor);
            this.tabControlMain.Controls.Add(this.tabAbout);
            this.tabControlMain.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tabControlMain.Font = new System.Drawing.Font("Segoe UI", 9.5f, System.Drawing.FontStyle.Bold);
            this.tabControlMain.Padding = new System.Drawing.Point(14, 8);

            // 
            // TAB 1: LAN SCANNER
            // 
            this.tabLan.Controls.Add(this.gridLan);
            this.tabLan.Controls.Add(this.prgLan);
            this.tabLan.Controls.Add(this.panelLanCtrl2);
            this.tabLan.Controls.Add(this.panelLanCtrl1);
            this.tabLan.Controls.Add(this.flowKpiPanel);
            this.tabLan.Text = "📋 SCAN IP";
            this.tabLan.BackColor = System.Drawing.Color.FromArgb(15, 23, 42);

            // KPI Dashboard Row
            this.flowKpiPanel.Dock = System.Windows.Forms.DockStyle.Top;
            this.flowKpiPanel.Height = 96;
            this.flowKpiPanel.BackColor = System.Drawing.Color.FromArgb(15, 23, 42);
            this.flowKpiPanel.Padding = new System.Windows.Forms.Padding(10, 6, 10, 6);
            this.flowKpiPanel.Controls.Add(this.kpiTotal);
            this.flowKpiPanel.Controls.Add(this.kpiOnline);
            this.flowKpiPanel.Controls.Add(this.kpiOffline);
            this.flowKpiPanel.Controls.Add(this.kpiRouters);
            this.flowKpiPanel.Controls.Add(this.kpiCameras);
            this.flowKpiPanel.Controls.Add(this.kpiWorkstations);
            this.flowKpiPanel.Controls.Add(this.kpiSecurity);

            this.kpiTotal.CardTitle = "TỔNG THIẾT BỊ";
            this.kpiTotal.CardValue = "0";
            this.kpiTotal.CardSubtext = "Ready";
            this.kpiTotal.CardIcon = "📊";
            this.kpiTotal.AccentColor = System.Drawing.Color.FromArgb(59, 130, 246);

            this.kpiOnline.CardTitle = "TRỰC TUYẾN";
            this.kpiOnline.CardValue = "0";
            this.kpiOnline.CardSubtext = "Online";
            this.kpiOnline.CardIcon = "🟢";
            this.kpiOnline.AccentColor = System.Drawing.Color.FromArgb(16, 185, 129);

            this.kpiOffline.CardTitle = "MẤT MẠNG";
            this.kpiOffline.CardValue = "0";
            this.kpiOffline.CardSubtext = "Trong bộ đệm ARP";
            this.kpiOffline.CardIcon = "🔴";
            this.kpiOffline.AccentColor = System.Drawing.Color.FromArgb(239, 68, 68);

            this.kpiRouters.CardTitle = "ROUTER / SWITCH";
            this.kpiRouters.CardValue = "0";
            this.kpiRouters.CardSubtext = "Hạ tầng mạng";
            this.kpiRouters.CardIcon = "🖧";
            this.kpiRouters.AccentColor = System.Drawing.Color.FromArgb(139, 92, 246);

            this.kpiCameras.CardTitle = "CAMERA AN NINH";
            this.kpiCameras.CardValue = "0";
            this.kpiCameras.CardSubtext = "Hikvision / Dahua / ONVIF";
            this.kpiCameras.CardIcon = "🎥";
            this.kpiCameras.AccentColor = System.Drawing.Color.FromArgb(245, 158, 11);

            this.kpiWorkstations.CardTitle = "MÁY TRẠM & IOT";
            this.kpiWorkstations.CardValue = "0";
            this.kpiWorkstations.CardSubtext = "PC / Mobile / Printer";
            this.kpiWorkstations.CardIcon = "💻";
            this.kpiWorkstations.AccentColor = System.Drawing.Color.FromArgb(6, 182, 212);

            // Control Bar 1
            this.panelLanCtrl1.Dock = System.Windows.Forms.DockStyle.Top;
            this.panelLanCtrl1.Height = 48;
            this.panelLanCtrl1.BackColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.panelLanCtrl1.Controls.Add(this.lblSubnet);
            this.panelLanCtrl1.Controls.Add(this.txtSubnet);
            this.panelLanCtrl1.Controls.Add(this.lblMode);
            this.panelLanCtrl1.Controls.Add(this.cmbMode);
            this.panelLanCtrl1.Controls.Add(this.btnScan);
            this.panelLanCtrl1.Controls.Add(this.btnExportExcel);
            this.panelLanCtrl1.Controls.Add(this.btnExportCsv);
            this.panelLanCtrl1.Controls.Add(this.btnExportHtml);
            this.panelLanCtrl1.Controls.Add(this.btnWol);
            this.panelLanCtrl1.Controls.Add(this.lblSearch);
            this.panelLanCtrl1.Controls.Add(this.txtSearch);

            this.lblSubnet.Text = "Dải IP";
            this.lblSubnet.Location = new System.Drawing.Point(12, 14);
            this.lblSubnet.AutoSize = true;
            this.lblSubnet.ForeColor = System.Drawing.Color.FromArgb(226, 232, 240);

            this.txtSubnet.Location = new System.Drawing.Point(65, 11);
            this.txtSubnet.Width = 130;
            this.txtSubnet.BackColor = System.Drawing.Color.FromArgb(15, 23, 42);
            this.txtSubnet.ForeColor = System.Drawing.Color.FromArgb(56, 189, 248);
            this.txtSubnet.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.txtSubnet.Font = new System.Drawing.Font("Consolas", 10f, System.Drawing.FontStyle.Bold);

            this.lblMode.Text = "Chế độ";
            this.lblMode.Location = new System.Drawing.Point(200, 14);
            this.lblMode.AutoSize = true;
            this.lblMode.ForeColor = System.Drawing.Color.FromArgb(226, 232, 240);

            this.cmbMode.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cmbMode.Items.AddRange(new object[] { "⚡Nhanh (Ping+ARP)", "🔬 Sâu (Port+OS+AI)" });
            this.cmbMode.SelectedIndex = 1;
            this.cmbMode.BackColor = System.Drawing.Color.FromArgb(15, 23, 42);
            this.cmbMode.ForeColor = System.Drawing.Color.White;
            this.cmbMode.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.cmbMode.Location = new System.Drawing.Point(260, 11);
            this.cmbMode.Width = 175;

            this.btnScan.Text = "🚀 SCAN IP";
            this.btnScan.Location = new System.Drawing.Point(445, 8);
            this.btnScan.Size = new System.Drawing.Size(130, 32);
            this.btnScan.BackColor = System.Drawing.Color.FromArgb(16, 185, 129);
            this.btnScan.ForeColor = System.Drawing.Color.White;
            this.btnScan.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnScan.FlatAppearance.BorderSize = 0;
            this.btnScan.Font = new System.Drawing.Font("Segoe UI", 9.5f, System.Drawing.FontStyle.Bold);
            this.btnScan.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnScan.Click += new System.EventHandler(this.btnScan_Click);

            this.btnExportExcel.Text = "📊 Xuất Excel (6)";
            this.btnExportExcel.Location = new System.Drawing.Point(585, 8);
            this.btnExportExcel.Size = new System.Drawing.Size(145, 32);
            this.btnExportExcel.BackColor = System.Drawing.Color.FromArgb(37, 99, 235);
            this.btnExportExcel.ForeColor = System.Drawing.Color.White;
            this.btnExportExcel.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnExportExcel.FlatAppearance.BorderSize = 0;
            this.btnExportExcel.Font = new System.Drawing.Font("Segoe UI", 9f, System.Drawing.FontStyle.Bold);
            this.btnExportExcel.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnExportExcel.Enabled = false;
            this.btnExportExcel.Click += new System.EventHandler(this.btnExportExcel_Click);

            this.btnExportCsv.Text = "📄 CSV";
            this.btnExportCsv.Location = new System.Drawing.Point(740, 8);
            this.btnExportCsv.Size = new System.Drawing.Size(85, 32);
            this.btnExportCsv.BackColor = System.Drawing.Color.FromArgb(51, 65, 85);
            this.btnExportCsv.ForeColor = System.Drawing.Color.White;
            this.btnExportCsv.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnExportCsv.FlatAppearance.BorderSize = 0;
            this.btnExportCsv.Enabled = false;
            this.btnExportCsv.Click += new System.EventHandler(this.btnExportCsv_Click);

            this.btnExportHtml.Text = "🌐 HTML";
            this.btnExportHtml.Location = new System.Drawing.Point(830, 8);
            this.btnExportHtml.Size = new System.Drawing.Size(90, 32);
            this.btnExportHtml.BackColor = System.Drawing.Color.FromArgb(51, 65, 85);
            this.btnExportHtml.ForeColor = System.Drawing.Color.White;
            this.btnExportHtml.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnExportHtml.FlatAppearance.BorderSize = 0;
            this.btnExportHtml.Enabled = false;
            this.btnExportHtml.Click += new System.EventHandler(this.btnExportHtml_Click);

            this.btnWol.Text = "⚡ Bật Máy (WOL)";
            this.btnWol.Location = new System.Drawing.Point(925, 8);
            this.btnWol.Size = new System.Drawing.Size(170, 32);
            this.btnWol.BackColor = System.Drawing.Color.FromArgb(124, 58, 237);
            this.btnWol.ForeColor = System.Drawing.Color.White;
            this.btnWol.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnWol.FlatAppearance.BorderSize = 0;
            this.btnWol.Click += new System.EventHandler(this.btnWol_Click);

            this.lblSearch.Text = "🔍 Lọc:";
            this.lblSearch.Location = new System.Drawing.Point(1100, 14);
            this.lblSearch.AutoSize = true;
            this.lblSearch.ForeColor = System.Drawing.Color.FromArgb(226, 232, 240);

            this.txtSearch.Location = new System.Drawing.Point(1170, 11);
            this.txtSearch.Width = 180;
            this.txtSearch.BackColor = System.Drawing.Color.FromArgb(15, 23, 42);
            this.txtSearch.ForeColor = System.Drawing.Color.White;
            this.txtSearch.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.txtSearch.TextChanged += new System.EventHandler(this.txtSearch_TextChanged);

            // Control Bar 2
            this.panelLanCtrl2.Dock = System.Windows.Forms.DockStyle.Top;
            this.panelLanCtrl2.Height = 32;
            this.panelLanCtrl2.BackColor = System.Drawing.Color.FromArgb(15, 23, 42);
            this.panelLanCtrl2.Controls.Add(this.chkIncludeArp);
            this.panelLanCtrl2.Controls.Add(this.lblStatus);
            this.panelLanCtrl2.Controls.Add(this.lblCount);

            this.chkIncludeArp.Text = "Bao gồm thiết bị chỉ có trong ARP Cache (có thể đã tắt máy)";
            this.chkIncludeArp.Location = new System.Drawing.Point(12, 6);
            this.chkIncludeArp.AutoSize = true;
            this.chkIncludeArp.Font = new System.Drawing.Font("Segoe UI", 8.5f);
            this.chkIncludeArp.ForeColor = System.Drawing.Color.FromArgb(148, 163, 184);

            this.lblStatus.Text = "Sẵn sàng quét hệ thống mạng.";
            this.lblStatus.Location = new System.Drawing.Point(440, 7);
            this.lblStatus.AutoSize = true;
            this.lblStatus.Font = new System.Drawing.Font("Segoe UI", 8.5f, System.Drawing.FontStyle.Italic);
            this.lblStatus.ForeColor = System.Drawing.Color.FromArgb(203, 213, 225);

            this.lblCount.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.lblCount.Text = "Số thiết bị: 0";
            this.lblCount.Location = new System.Drawing.Point(1280, 7);
            this.lblCount.AutoSize = true;
            this.lblCount.Font = new System.Drawing.Font("Segoe UI", 9.5f, System.Drawing.FontStyle.Bold);
            this.lblCount.ForeColor = System.Drawing.Color.FromArgb(56, 189, 248);

            this.prgLan.Dock = System.Windows.Forms.DockStyle.Top;
            this.prgLan.Height = 4;

            // Grid LAN
            dgvHeaderStyle.BackColor = System.Drawing.Color.FromArgb(15, 23, 42);
            dgvHeaderStyle.ForeColor = System.Drawing.Color.FromArgb(248, 250, 252);
            dgvHeaderStyle.Font = new System.Drawing.Font("Segoe UI", 9.5f, System.Drawing.FontStyle.Bold);
            dgvHeaderStyle.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft;
            dgvHeaderStyle.Padding = new System.Windows.Forms.Padding(6, 4, 6, 4);

            dgvRowStyle.BackColor = System.Drawing.Color.FromArgb(30, 41, 59);
            dgvRowStyle.ForeColor = System.Drawing.Color.FromArgb(241, 245, 249);
            dgvRowStyle.SelectionBackColor = System.Drawing.Color.FromArgb(29, 78, 216);
            dgvRowStyle.SelectionForeColor = System.Drawing.Color.White;
            dgvRowStyle.Padding = new System.Windows.Forms.Padding(4, 2, 4, 2);

            dgvAltRowStyle.BackColor = System.Drawing.Color.FromArgb(15, 23, 42);
            dgvAltRowStyle.ForeColor = System.Drawing.Color.FromArgb(241, 245, 249);
            dgvAltRowStyle.SelectionBackColor = System.Drawing.Color.FromArgb(29, 78, 216);
            dgvAltRowStyle.SelectionForeColor = System.Drawing.Color.White;
            dgvAltRowStyle.Padding = new System.Windows.Forms.Padding(4, 2, 4, 2);

            this.gridLan.Dock = System.Windows.Forms.DockStyle.Fill;
            this.gridLan.BackgroundColor = System.Drawing.Color.FromArgb(15, 23, 42);
            this.gridLan.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this.gridLan.CellBorderStyle = System.Windows.Forms.DataGridViewCellBorderStyle.SingleHorizontal;
            this.gridLan.GridColor = System.Drawing.Color.FromArgb(51, 65, 85);
            this.gridLan.ColumnHeadersDefaultCellStyle = dgvHeaderStyle;
			
            this.gridLan.DefaultCellStyle = dgvRowStyle;
            this.gridLan.AlternatingRowsDefaultCellStyle = dgvAltRowStyle;
            this.gridLan.ColumnHeadersHeight = 36;
            this.gridLan.RowTemplate.Height = 32;
            this.gridLan.EnableHeadersVisualStyles = false;
            this.gridLan.AllowUserToAddRows = false;
            this.gridLan.AllowUserToDeleteRows = false;
            this.gridLan.ReadOnly = true;
            this.gridLan.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            this.gridLan.RowHeadersVisible = false;
            this.gridLan.Font = new System.Drawing.Font("Segoe UI", 9f);
            this.gridLan.CellMouseDown += new System.Windows.Forms.DataGridViewCellMouseEventHandler(this.gridLan_CellMouseDown);
            this.gridLan.CellPainting += new System.Windows.Forms.DataGridViewCellPaintingEventHandler(this.gridLan_CellPainting);
            this.gridLan.DoubleClick += new System.EventHandler(this.gridLan_DoubleClick);

            this.gridLan.Columns.Add("stt", "STT");
            this.gridLan.Columns.Add("status", "Trạng thái");
            this.gridLan.Columns.Add("ip", "Địa chỉ IP");
            this.gridLan.Columns.Add("mac", "Địa chỉ MAC");
            this.gridLan.Columns.Add("brand", "Hãng SX");
            this.gridLan.Columns.Add("type", "Loại thiết bị");
            this.gridLan.Columns.Add("os", "Hệ điều hành");
            this.gridLan.Columns.Add("ports", "Cổng mở");
            this.gridLan.Columns.Add("http", "Web Title");
            this.gridLan.Columns.Add("hostname", "Tên máy (Host)");
            this.gridLan.Columns.Add("ping", "Ping");
            //this.gridLan.Columns.Add("note", "Ghi chú / Tài sản");

            this.gridLan.Columns[0].Width = 45;
            this.gridLan.Columns[1].Width = 90;
            this.gridLan.Columns[2].Width = 115;
            this.gridLan.Columns[3].Width = 135;
            this.gridLan.Columns[4].Width = 110;
            this.gridLan.Columns[5].Width = 150;
            this.gridLan.Columns[6].Width = 110;
            this.gridLan.Columns[7].Width = 160;
            this.gridLan.Columns[8].Width = 140;
            this.gridLan.Columns[9].Width = 120;
            this.gridLan.Columns[10].Width = 75;
            //this.gridLan.Columns[11].Width = 150;

            // 
            // TAB 2: TOPOLOGY PRO
            // 
            this.tabTopo.Controls.Add(this.topologyPanel);
            this.tabTopo.Controls.Add(this.panelTopoCtrl);
            this.tabTopo.Text = "🗺️ Sơ Đồ";
            this.tabTopo.BackColor = System.Drawing.Color.FromArgb(15, 23, 42);

            this.panelTopoCtrl.Dock = System.Windows.Forms.DockStyle.Top;
            this.panelTopoCtrl.Height = 48;
            this.panelTopoCtrl.BackColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.panelTopoCtrl.Controls.Add(this.btnRedrawTopo);
            this.panelTopoCtrl.Controls.Add(this.chkTopoInvert);
			this.panelTopoCtrl.Controls.Add(this.chkRouterLeft);
            this.panelTopoCtrl.Controls.Add(this.btnSaveTopoPos);
            this.panelTopoCtrl.Controls.Add(this.btnExportTopoPng);

            this.btnRedrawTopo.Text = "🔄 Vẽ Lại Sơ Đồ Chuẩn";
            this.btnRedrawTopo.Location = new System.Drawing.Point(12, 8);
            this.btnRedrawTopo.Size = new System.Drawing.Size(160, 32);
            this.btnRedrawTopo.BackColor = System.Drawing.Color.FromArgb(37, 99, 235);
            this.btnRedrawTopo.ForeColor = System.Drawing.Color.White;
            this.btnRedrawTopo.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnRedrawTopo.FlatAppearance.BorderSize = 0;
            this.btnRedrawTopo.Click += new System.EventHandler(this.btnRedrawTopo_Click);

            this.chkTopoInvert.Text = "⬆ ⬇ Đảo";
            this.chkTopoInvert.Checked = true;
            this.chkTopoInvert.Location = new System.Drawing.Point(190, 14);
            this.chkTopoInvert.AutoSize = true;
            this.chkTopoInvert.ForeColor = System.Drawing.Color.White;
            this.chkTopoInvert.CheckedChanged += new System.EventHandler(this.chkTopoInvert_CheckedChanged);
			
			
// Thêm đoạn này vào phần InitializeComponent (đặt gần chỗ chkTopoInvert cũ)
//this.chkRouterLeft = new System.Windows.Forms.CheckBox();
this.chkRouterLeft.Text = "👈 Router Trái";
this.chkRouterLeft.Checked = false;
this.chkRouterLeft.Location = new System.Drawing.Point(310, 14); // Đặt lệch sang phải so với nút cũ
this.chkRouterLeft.AutoSize = true;
this.chkRouterLeft.ForeColor = System.Drawing.Color.White;
this.chkRouterLeft.UseVisualStyleBackColor = true;
this.chkRouterLeft.CheckedChanged += new System.EventHandler(this.chkRouterLeft_CheckedChanged);



            this.btnSaveTopoPos.Text = "💾 Lưu Vị Trí Node";
            this.btnSaveTopoPos.Location = new System.Drawing.Point(460, 8);
            this.btnSaveTopoPos.Size = new System.Drawing.Size(130, 32);
            this.btnSaveTopoPos.BackColor = System.Drawing.Color.FromArgb(51, 65, 85);
            this.btnSaveTopoPos.ForeColor = System.Drawing.Color.White;
            this.btnSaveTopoPos.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnSaveTopoPos.FlatAppearance.BorderSize = 0;
            this.btnSaveTopoPos.Click += new System.EventHandler(this.btnSaveTopoPos_Click);

            this.btnExportTopoPng.Text = "🖼️ Xuất Ảnh PNG";
            this.btnExportTopoPng.Location = new System.Drawing.Point(600, 8);
            this.btnExportTopoPng.Size = new System.Drawing.Size(130, 32);
            this.btnExportTopoPng.BackColor = System.Drawing.Color.FromArgb(51, 65, 85);
            this.btnExportTopoPng.ForeColor = System.Drawing.Color.White;
            this.btnExportTopoPng.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnExportTopoPng.FlatAppearance.BorderSize = 0;
            this.btnExportTopoPng.Click += new System.EventHandler(this.btnExportTopoPng_Click);

            this.topologyPanel.Dock = System.Windows.Forms.DockStyle.Fill;

            // 
            // TAB 3: CAMERA PRO
            // 
            this.tabCameras.Controls.Add(this.gridCameras);
            this.tabCameras.Controls.Add(this.panelCamCtrl);
            this.tabCameras.Text = "🎥 IP Camera";
            this.tabCameras.BackColor = System.Drawing.Color.FromArgb(15, 23, 42);

            this.panelCamCtrl.Dock = System.Windows.Forms.DockStyle.Top;
            this.panelCamCtrl.Height = 48;
            this.panelCamCtrl.BackColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.panelCamCtrl.Controls.Add(this.btnRefreshCameras);
            this.panelCamCtrl.Controls.Add(this.lblCamInfo);

            this.btnRefreshCameras.Text = "🔍 Quét Lại Camera (SADP / ONVIF)";
            this.btnRefreshCameras.Location = new System.Drawing.Point(12, 8);
            this.btnRefreshCameras.Size = new System.Drawing.Size(220, 32);
            this.btnRefreshCameras.BackColor = System.Drawing.Color.FromArgb(245, 158, 11);
            this.btnRefreshCameras.ForeColor = System.Drawing.Color.White;
            this.btnRefreshCameras.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnRefreshCameras.FlatAppearance.BorderSize = 0;
            this.btnRefreshCameras.Click += new System.EventHandler(this.btnRefreshCameras_Click);

            this.lblCamInfo.AutoSize = true;
            this.lblCamInfo.ForeColor = System.Drawing.Color.FromArgb(203, 213, 225);
            this.lblCamInfo.Location = new System.Drawing.Point(250, 14);
            this.lblCamInfo.Text = "Hỗ trợ tự động nhận diện Hikvision SADP (UDP 9988), Dahua và ONVIF Profile S.";

            this.gridCameras.Dock = System.Windows.Forms.DockStyle.Fill;
            this.gridCameras.BackgroundColor = System.Drawing.Color.FromArgb(15, 23, 42);
            this.gridCameras.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this.gridCameras.ColumnHeadersDefaultCellStyle = dgvHeaderStyle;
            this.gridCameras.DefaultCellStyle = dgvRowStyle;
            this.gridCameras.AlternatingRowsDefaultCellStyle = dgvAltRowStyle;
            this.gridCameras.EnableHeadersVisualStyles = false;
            this.gridCameras.AllowUserToAddRows = false;
            this.gridCameras.AllowUserToDeleteRows = false;
            this.gridCameras.ReadOnly = true;
            this.gridCameras.RowHeadersVisible = false;
            this.gridCameras.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            this.gridCameras.RowTemplate.Height = 32;

            this.gridCameras.Columns.Add("camStt", "STT");
            this.gridCameras.Columns.Add("camIp", "Địa chỉ IP");
            this.gridCameras.Columns.Add("camMac", "Địa chỉ MAC");
            this.gridCameras.Columns.Add("camBrand", "Hãng SX");
            this.gridCameras.Columns.Add("camModel", "Model Camera");
            this.gridCameras.Columns.Add("camSerial", "Serial Number");
            this.gridCameras.Columns.Add("camFirmware", "Phiên bản Firmware");
            this.gridCameras.Columns.Add("camRtsp", "Luồng RTSP Stream");
            this.gridCameras.Columns.Add("camAction", "Thao tác");

            this.gridCameras.Columns[0].Width = 45;
            this.gridCameras.Columns[1].Width = 120;
            this.gridCameras.Columns[2].Width = 135;
            this.gridCameras.Columns[3].Width = 100;
            this.gridCameras.Columns[4].Width = 130;
            this.gridCameras.Columns[5].Width = 140;
            this.gridCameras.Columns[6].Width = 120;
            this.gridCameras.Columns[7].Width = 220;
            this.gridCameras.Columns[8].Width = 130;
            this.gridCameras.CellContentClick += new System.Windows.Forms.DataGridViewCellEventHandler(this.gridCameras_CellContentClick);

            // 
            // TAB 4: SECURITY AUDIT & AI
            // 
            this.tabSecurityAudit.Controls.Add(this.gridSecIssues);
            this.tabSecurityAudit.Controls.Add(this.txtSecRecommendations);
            this.tabSecurityAudit.Controls.Add(this.panelSecTop);
            this.tabSecurityAudit.Text = "🛡️ Đánh Giá";
            this.tabSecurityAudit.BackColor = System.Drawing.Color.FromArgb(15, 23, 42);

            this.panelSecTop.Dock = System.Windows.Forms.DockStyle.Top;
            this.panelSecTop.Height = 48;
            this.panelSecTop.BackColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.panelSecTop.Controls.Add(this.btnRunSecurityAudit);
            this.panelSecTop.Controls.Add(this.lblSecSummary);

            this.btnRunSecurityAudit.Text = "🔍 Quét Lỗ Hổng Bảo Mật AI";
            this.btnRunSecurityAudit.Location = new System.Drawing.Point(12, 8);
            this.btnRunSecurityAudit.Size = new System.Drawing.Size(200, 32);
            this.btnRunSecurityAudit.BackColor = System.Drawing.Color.FromArgb(239, 68, 68);
            this.btnRunSecurityAudit.ForeColor = System.Drawing.Color.White;
            this.btnRunSecurityAudit.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnRunSecurityAudit.FlatAppearance.BorderSize = 0;
            this.btnRunSecurityAudit.Click += new System.EventHandler(this.btnRunSecurityAudit_Click);

            this.lblSecSummary.AutoSize = true;
            this.lblSecSummary.ForeColor = System.Drawing.Color.FromArgb(203, 213, 225);
            this.lblSecSummary.Location = new System.Drawing.Point(230, 14);
            this.lblSecSummary.Text = "Rà soát cổng dịch vụ rủi ro cao (Telnet, SMB 445, RDP 3389, HTTP không mã hóa).";

            this.gridSecIssues.Dock = System.Windows.Forms.DockStyle.Fill;
            this.gridSecIssues.BackgroundColor = System.Drawing.Color.FromArgb(15, 23, 42);
            this.gridSecIssues.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this.gridSecIssues.ColumnHeadersDefaultCellStyle = dgvHeaderStyle;
            this.gridSecIssues.DefaultCellStyle = dgvRowStyle;
            this.gridSecIssues.AlternatingRowsDefaultCellStyle = dgvAltRowStyle;
            this.gridSecIssues.EnableHeadersVisualStyles = false;
            this.gridSecIssues.AllowUserToAddRows = false;
            this.gridSecIssues.AllowUserToDeleteRows = false;
            this.gridSecIssues.ReadOnly = true;
            this.gridSecIssues.RowHeadersVisible = false;
            this.gridSecIssues.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            this.gridSecIssues.RowTemplate.Height = 32;

            this.gridSecIssues.Columns.Add("secLevel", "Mức độ");
            this.gridSecIssues.Columns.Add("secTarget", "Thiết bị mục tiêu");
            this.gridSecIssues.Columns.Add("secIssue", "Lỗ hổng / Rủi ro phát hiện");
            this.gridSecIssues.Columns.Add("secPort", "Cổng liên quan");
            this.gridSecIssues.Columns.Add("secAdvice", "Khuyến nghị xử lý ngay");

            this.gridSecIssues.Columns[0].Width = 90;
            this.gridSecIssues.Columns[1].Width = 140;
            this.gridSecIssues.Columns[2].Width = 240;
            this.gridSecIssues.Columns[3].Width = 90;
            this.gridSecIssues.Columns[4].Width = 350;

            this.txtSecRecommendations.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.txtSecRecommendations.Height = 110;
            this.txtSecRecommendations.BackColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.txtSecRecommendations.ForeColor = System.Drawing.Color.FromArgb(248, 250, 252);
            this.txtSecRecommendations.Multiline = true;
            this.txtSecRecommendations.ReadOnly = true;
            this.txtSecRecommendations.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            this.txtSecRecommendations.Font = new System.Drawing.Font("Consolas", 9f);

            // 
            // TAB 5: ASSETS
            // 
            this.tabAssets.Controls.Add(this.gridAssets);
            this.tabAssets.Controls.Add(this.panelAssetCtrl);
            this.tabAssets.Text = "📝 Tài Sản IT";
            this.tabAssets.BackColor = System.Drawing.Color.FromArgb(15, 23, 42);

            this.panelAssetCtrl.Dock = System.Windows.Forms.DockStyle.Top;
            this.panelAssetCtrl.Height = 48;
            this.panelAssetCtrl.BackColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.panelAssetCtrl.Controls.Add(this.btnSaveAssets);
            this.panelAssetCtrl.Controls.Add(this.btnExportAssetsCsv);
            this.panelAssetCtrl.Controls.Add(this.lblAssetHint);

            this.btnSaveAssets.Text = "💾 Lưu Hồ Sơ Tài Sản";
            this.btnSaveAssets.Location = new System.Drawing.Point(12, 8);
            this.btnSaveAssets.Size = new System.Drawing.Size(160, 32);
            this.btnSaveAssets.BackColor = System.Drawing.Color.FromArgb(16, 185, 129);
            this.btnSaveAssets.ForeColor = System.Drawing.Color.White;
            this.btnSaveAssets.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnSaveAssets.FlatAppearance.BorderSize = 0;
            this.btnSaveAssets.Click += new System.EventHandler(this.btnSaveAssets_Click);

            this.btnExportAssetsCsv.Text = "📊 Xuất CSV Tài Sản";
            this.btnExportAssetsCsv.Location = new System.Drawing.Point(180, 8);
            this.btnExportAssetsCsv.Size = new System.Drawing.Size(150, 32);
            this.btnExportAssetsCsv.BackColor = System.Drawing.Color.FromArgb(51, 65, 85);
            this.btnExportAssetsCsv.ForeColor = System.Drawing.Color.White;
            this.btnExportAssetsCsv.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnExportAssetsCsv.FlatAppearance.BorderSize = 0;
            this.btnExportAssetsCsv.Click += new System.EventHandler(this.btnExportAssetsCsv_Click);

            this.lblAssetHint.AutoSize = true;
            this.lblAssetHint.ForeColor = System.Drawing.Color.FromArgb(203, 213, 225);
            this.lblAssetHint.Location = new System.Drawing.Point(350, 14);
            this.lblAssetHint.Text = "Nhấp đúp chuột vào ô bất kỳ để chỉnh sửa Người dùng, Phòng ban, Tủ Rack, Mã tài sản.";

            this.gridAssets.Dock = System.Windows.Forms.DockStyle.Fill;
            this.gridAssets.BackgroundColor = System.Drawing.Color.FromArgb(15, 23, 42);
            this.gridAssets.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this.gridAssets.ColumnHeadersDefaultCellStyle = dgvHeaderStyle;
            this.gridAssets.DefaultCellStyle = dgvRowStyle;
            this.gridAssets.AlternatingRowsDefaultCellStyle = dgvAltRowStyle;
            this.gridAssets.EnableHeadersVisualStyles = false;
            this.gridAssets.RowHeadersVisible = false;
            this.gridAssets.RowTemplate.Height = 32;

            this.gridAssets.Columns.Add("asIp", "Địa chỉ IP");
            this.gridAssets.Columns.Add("asMac", "Địa chỉ MAC");
            this.gridAssets.Columns.Add("asDevice", "Loại / Tên máy");
            this.gridAssets.Columns.Add("asOwner", "Người sử dụng (Owner)");
            this.gridAssets.Columns.Add("asDept", "Phòng ban");
            this.gridAssets.Columns.Add("asLoc", "Vị trí / Tủ Rack");
            this.gridAssets.Columns.Add("asCode", "Mã tài sản (Asset Tag)");
            this.gridAssets.Columns.Add("asWarranty", "Hạn bảo hành");
            this.gridAssets.Columns.Add("asNotes", "Ghi chú kỹ thuật");

            this.gridAssets.Columns[0].Width = 110;
            this.gridAssets.Columns[1].Width = 135;
            this.gridAssets.Columns[2].Width = 130;
            this.gridAssets.Columns[3].Width = 130;
            this.gridAssets.Columns[4].Width = 110;
            this.gridAssets.Columns[5].Width = 120;
            this.gridAssets.Columns[6].Width = 110;
            this.gridAssets.Columns[7].Width = 100;
            this.gridAssets.Columns[8].Width = 160;

            // 
            // TAB 6: HISTORY & COMPARE
            // 
            this.tabHistory.Controls.Add(this.gridDiff);
            this.tabHistory.Controls.Add(this.gridHistory);
            this.tabHistory.Controls.Add(this.panelHistTop);
            this.tabHistory.Text = "📈 So sánh lần quét";   // nhãn menu ngắn (menu dọc chỉ rộng ~126px); tiêu đề đầy đủ "So sánh các lần quét" nằm trong màn hình
            this.tabHistory.BackColor = System.Drawing.Color.FromArgb(15, 23, 42);

            this.panelHistTop.Dock = System.Windows.Forms.DockStyle.Top;
            this.panelHistTop.Height = 48;
            this.panelHistTop.BackColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.panelHistTop.Controls.Add(this.btnCompareSnapshots);
            this.panelHistTop.Controls.Add(this.lblHistoryAlert);

            this.btnCompareSnapshots.Text = "🔍 So Sánh 2 Lần Quét Được Chọn";
            this.btnCompareSnapshots.Location = new System.Drawing.Point(12, 8);
            this.btnCompareSnapshots.Size = new System.Drawing.Size(220, 32);
            this.btnCompareSnapshots.BackColor = System.Drawing.Color.FromArgb(37, 99, 235);
            this.btnCompareSnapshots.ForeColor = System.Drawing.Color.White;
            this.btnCompareSnapshots.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnCompareSnapshots.FlatAppearance.BorderSize = 0;
            this.btnCompareSnapshots.Click += new System.EventHandler(this.btnCompareSnapshots_Click);

            this.lblHistoryAlert.AutoSize = true;
            this.lblHistoryAlert.ForeColor = System.Drawing.Color.FromArgb(203, 213, 225);
            this.lblHistoryAlert.Location = new System.Drawing.Point(250, 14);
            this.lblHistoryAlert.Text = "Chọn 2 bản snapshot ở bảng trên để đối chiếu thiết bị mới, mất kết nối hoặc đổi IP.";

            this.gridHistory.Dock = System.Windows.Forms.DockStyle.Top;
            this.gridHistory.Height = 150;
            this.gridHistory.BackgroundColor = System.Drawing.Color.FromArgb(15, 23, 42);
            this.gridHistory.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this.gridHistory.ColumnHeadersDefaultCellStyle = dgvHeaderStyle;
            this.gridHistory.DefaultCellStyle = dgvRowStyle;
            this.gridHistory.AlternatingRowsDefaultCellStyle = dgvAltRowStyle;
            this.gridHistory.EnableHeadersVisualStyles = false;
            this.gridHistory.ReadOnly = true;
            this.gridHistory.RowHeadersVisible = false;
            this.gridHistory.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;

            this.gridHistory.Columns.Add("hId", "Mã Snapshot");
            this.gridHistory.Columns.Add("hTime", "Thời gian quét");
            this.gridHistory.Columns.Add("hSubnet", "Dải IP");
            this.gridHistory.Columns.Add("hMode", "Chế độ");
            this.gridHistory.Columns.Add("hCount", "Số thiết bị");

            this.gridDiff.Dock = System.Windows.Forms.DockStyle.Fill;
            this.gridDiff.BackgroundColor = System.Drawing.Color.FromArgb(15, 23, 42);
            this.gridDiff.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this.gridDiff.ColumnHeadersDefaultCellStyle = dgvHeaderStyle;
            this.gridDiff.DefaultCellStyle = dgvRowStyle;
            this.gridDiff.AlternatingRowsDefaultCellStyle = dgvAltRowStyle;
            this.gridDiff.EnableHeadersVisualStyles = false;
            this.gridDiff.ReadOnly = true;
            this.gridDiff.RowHeadersVisible = false;
            this.gridDiff.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            this.gridDiff.CellPainting += new System.Windows.Forms.DataGridViewCellPaintingEventHandler(this.gridDiff_CellPainting);

            this.gridDiff.Columns.Add("diffType", "Loại thay đổi");
            this.gridDiff.Columns.Add("diffIp", "Địa chỉ IP");
            this.gridDiff.Columns.Add("diffMac", "Địa chỉ MAC");
            this.gridDiff.Columns.Add("diffBrand", "Hãng SX");
            this.gridDiff.Columns.Add("diffDetail", "Chi tiết thay đổi");

            // 
            // TAB 7: WAN SCANNER
            // 
            this.tabWan.Controls.Add(this.gridWan);
            this.tabWan.Controls.Add(this.panelWanRight);
            this.tabWan.Controls.Add(this.prgWan);
            this.tabWan.Controls.Add(this.panelWanTop);
            this.tabWan.Text = "🌐 Check Port";
            this.tabWan.BackColor = System.Drawing.Color.FromArgb(15, 23, 42);

            this.panelWanTop.Dock = System.Windows.Forms.DockStyle.Top;
            this.panelWanTop.Height = 60;
            this.panelWanTop.BackColor = System.Drawing.Color.FromArgb(30, 41, 59);

            this.lblWanTarget.Text = "Mục tiêu (IP / Domain):";
            this.lblWanTarget.Font = new System.Drawing.Font("Segoe UI", 9f, System.Drawing.FontStyle.Bold);
            this.lblWanTarget.Location = new System.Drawing.Point(12, 20);
            this.lblWanTarget.AutoSize = true;
            this.lblWanTarget.ForeColor = System.Drawing.Color.FromArgb(241, 245, 249);

            this.txtWanTarget.Location = new System.Drawing.Point(165, 16);
            this.txtWanTarget.Size = new System.Drawing.Size(220, 26);
            this.txtWanTarget.Font = new System.Drawing.Font("Segoe UI", 9.5f);
            this.txtWanTarget.BackColor = System.Drawing.Color.FromArgb(15, 23, 42);
            this.txtWanTarget.ForeColor = System.Drawing.Color.FromArgb(56, 189, 248);
            this.txtWanTarget.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;

            this.lblWanPorts.Text = "Dải cổng:";
            this.lblWanPorts.Font = new System.Drawing.Font("Segoe UI", 9f, System.Drawing.FontStyle.Bold);
            this.lblWanPorts.Location = new System.Drawing.Point(395, 20);
            this.lblWanPorts.AutoSize = true;
            this.lblWanPorts.ForeColor = System.Drawing.Color.FromArgb(241, 245, 249);

            this.cmbWanPorts.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cmbWanPorts.Items.AddRange(new object[] { "Top 100 Cổng phổ biến", "Toàn bộ cổng Web & Admin", "Tự nhập cổng..." });
            this.cmbWanPorts.SelectedIndex = 0;
            this.cmbWanPorts.Font = new System.Drawing.Font("Segoe UI", 9f);
            this.cmbWanPorts.BackColor = System.Drawing.Color.FromArgb(15, 23, 42);
            this.cmbWanPorts.ForeColor = System.Drawing.Color.White;
            this.cmbWanPorts.Location = new System.Drawing.Point(460, 17);
            this.cmbWanPorts.Size = new System.Drawing.Size(185, 25);
            this.cmbWanPorts.SelectedIndexChanged += new System.EventHandler(this.cmbWanPorts_SelectedIndexChanged);

            this.txtWanCustomPort.Location = new System.Drawing.Point(655, 17);
            this.txtWanCustomPort.Size = new System.Drawing.Size(125, 25);
            this.txtWanCustomPort.Font = new System.Drawing.Font("Segoe UI", 9f);
            this.txtWanCustomPort.BackColor = System.Drawing.Color.FromArgb(15, 23, 42);
            this.txtWanCustomPort.ForeColor = System.Drawing.Color.FromArgb(226, 232, 240);
            this.txtWanCustomPort.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.txtWanCustomPort.Text = "5000,5001,445,80,443";

            this.btnWanScan.Text = "🚀 BẮT ĐẦU QUÉT";
            this.btnWanScan.Font = new System.Drawing.Font("Segoe UI", 9f, System.Drawing.FontStyle.Bold);
            this.btnWanScan.Location = new System.Drawing.Point(790, 13);
            this.btnWanScan.Size = new System.Drawing.Size(145, 34);
            this.btnWanScan.BackColor = System.Drawing.Color.FromArgb(16, 185, 129);
            this.btnWanScan.ForeColor = System.Drawing.Color.White;
            this.btnWanScan.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnWanScan.FlatAppearance.BorderSize = 0;
            this.btnWanScan.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnWanScan.Click += new System.EventHandler(this.btnWanScan_Click);

            this.btnExportWanCsv.Text = "📄 Xuất CSV";
            this.btnExportWanCsv.Font = new System.Drawing.Font("Segoe UI", 9f, System.Drawing.FontStyle.Bold);
            this.btnExportWanCsv.Location = new System.Drawing.Point(945, 13);
            this.btnExportWanCsv.Size = new System.Drawing.Size(95, 34);
            this.btnExportWanCsv.BackColor = System.Drawing.Color.FromArgb(51, 65, 85);
            this.btnExportWanCsv.ForeColor = System.Drawing.Color.White;
            this.btnExportWanCsv.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnExportWanCsv.FlatAppearance.BorderSize = 0;
            this.btnExportWanCsv.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnExportWanCsv.Click += new System.EventHandler(this.btnExportWanCsv_Click);

            this.lblWanInfo.AutoSize = true;
            this.lblWanInfo.Font = new System.Drawing.Font("Segoe UI", 9f, System.Drawing.FontStyle.Bold);
            this.lblWanInfo.ForeColor = System.Drawing.Color.FromArgb(52, 211, 153);
            this.lblWanInfo.Location = new System.Drawing.Point(1050, 21);
            this.lblWanInfo.Text = "● Sẵn sàng quét bảo mật WAN.";

            this.panelWanTop.Controls.Add(this.lblWanTarget);
            this.panelWanTop.Controls.Add(this.txtWanTarget);
            this.panelWanTop.Controls.Add(this.lblWanPorts);
            this.panelWanTop.Controls.Add(this.cmbWanPorts);
            this.panelWanTop.Controls.Add(this.txtWanCustomPort);
            this.panelWanTop.Controls.Add(this.btnWanScan);
            this.panelWanTop.Controls.Add(this.btnExportWanCsv);
            this.panelWanTop.Controls.Add(this.lblWanInfo);

            this.prgWan.Dock = System.Windows.Forms.DockStyle.Top;
            this.prgWan.Height = 4;

            // RIGHT PANEL: 30% Width for Info and Progress Logs
            this.panelWanRight.Dock = System.Windows.Forms.DockStyle.Right;
            this.panelWanRight.Width = 380;
            this.panelWanRight.BackColor = System.Drawing.Color.FromArgb(15, 23, 42);
            this.panelWanRight.Padding = new System.Windows.Forms.Padding(6, 4, 6, 6);
            this.panelWanRight.Controls.Add(this.txtWanExtra);
            this.panelWanRight.Controls.Add(this.lblWanRightTitle);

            this.lblWanRightTitle.Dock = System.Windows.Forms.DockStyle.Top;
            this.lblWanRightTitle.Height = 32;
            this.lblWanRightTitle.BackColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.lblWanRightTitle.ForeColor = System.Drawing.Color.FromArgb(56, 189, 248);
            this.lblWanRightTitle.Font = new System.Drawing.Font("Segoe UI", 9f, System.Drawing.FontStyle.Bold);
            this.lblWanRightTitle.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.lblWanRightTitle.Text = "🌍 THÔNG TIN MỤC TIÊU & TIẾN TRÌNH";

            this.txtWanExtra.Dock = System.Windows.Forms.DockStyle.Fill;
            this.txtWanExtra.BackColor = System.Drawing.Color.FromArgb(20, 29, 47);
            this.txtWanExtra.ForeColor = System.Drawing.Color.FromArgb(248, 250, 252);
            this.txtWanExtra.Multiline = true;
            this.txtWanExtra.ReadOnly = true;
            this.txtWanExtra.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            this.txtWanExtra.Font = new System.Drawing.Font("Consolas", 9f);
            this.txtWanExtra.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.txtWanExtra.Text = "=== THÔNG TIN MỤC TIÊU & NHẬT KÝ QUÉT ===\r\nNhập IP hoặc Tên miền (Domain/DDNS) và bấm 'BẮT ĐẦU QUÉT' để kiểm tra kết nối chi tiết.";

            // LEFT AREA: 70% Width Grid
            this.gridWan.Dock = System.Windows.Forms.DockStyle.Fill;
            this.gridWan.BackgroundColor = System.Drawing.Color.FromArgb(15, 23, 42);
            this.gridWan.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this.gridWan.ColumnHeadersDefaultCellStyle = dgvHeaderStyle;
            this.gridWan.DefaultCellStyle = dgvRowStyle;
            this.gridWan.AlternatingRowsDefaultCellStyle = dgvAltRowStyle;
            this.gridWan.EnableHeadersVisualStyles = false;
            this.gridWan.AllowUserToAddRows = false;
            this.gridWan.AllowUserToDeleteRows = false;
            this.gridWan.ReadOnly = true;
            this.gridWan.RowHeadersVisible = false;
            this.gridWan.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            this.gridWan.CellPainting += new System.Windows.Forms.DataGridViewCellPaintingEventHandler(this.gridWan_CellPainting);

            this.gridWan.Columns.Add("wPort", "Cổng");
            this.gridWan.Columns.Add("wState", "Trạng thái");
            this.gridWan.Columns.Add("wSvc", "Dịch vụ");
            this.gridWan.Columns.Add("wLatency", "Độ trễ");
            this.gridWan.Columns.Add("wBanner", "Banner / HTTP Title");

            this.gridWan.Columns[0].Width = 85;
            this.gridWan.Columns[1].Width = 115;
            this.gridWan.Columns[2].Width = 150;
            this.gridWan.Columns[3].Width = 90;
            this.gridWan.Columns[4].Width = 350;

            // 
            // TAB 8: REALTIME MONITOR
            // 
            this.tabMonitor.Controls.Add(this.rttChart);
            this.tabMonitor.Controls.Add(this.panelMonStats);
            this.tabMonitor.Controls.Add(this.panelMonTop);
            this.tabMonitor.Text = "⚡ Giám Sát IP";
            this.tabMonitor.BackColor = System.Drawing.Color.FromArgb(15, 23, 42);

            this.panelMonTop.Dock = System.Windows.Forms.DockStyle.Top;
            this.panelMonTop.Height = 48;
            this.panelMonTop.BackColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.panelMonTop.Controls.Add(this.lblMonTarget);
            this.panelMonTop.Controls.Add(this.txtMonTarget);
            this.panelMonTop.Controls.Add(this.btnMonToggle);
            this.panelMonTop.Controls.Add(this.lblMonAlert);

            this.lblMonTarget.Text = "IP Mục tiêu:";
            this.lblMonTarget.Location = new System.Drawing.Point(12, 14);
            this.lblMonTarget.AutoSize = true;
            this.lblMonTarget.ForeColor = System.Drawing.Color.White;

            this.txtMonTarget.Location = new System.Drawing.Point(95, 11);
            this.txtMonTarget.Width = 140;
            this.txtMonTarget.BackColor = System.Drawing.Color.FromArgb(15, 23, 42);
            this.txtMonTarget.ForeColor = System.Drawing.Color.FromArgb(56, 189, 248);
            this.txtMonTarget.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
			this.txtMonTarget.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
            this.txtMonTarget.Text = "192.168.1.1";

            this.btnMonToggle.Text = "▶ Bắt Đầu Giám Sát";
            this.btnMonToggle.Location = new System.Drawing.Point(245, 8);
            this.btnMonToggle.Size = new System.Drawing.Size(150, 32);
            this.btnMonToggle.BackColor = System.Drawing.Color.FromArgb(16, 185, 129);
            this.btnMonToggle.ForeColor = System.Drawing.Color.White;
            this.btnMonToggle.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnMonToggle.FlatAppearance.BorderSize = 0;
            this.btnMonToggle.Click += new System.EventHandler(this.btnMonToggle_Click);

            this.lblMonAlert.AutoSize = true;
            this.lblMonAlert.ForeColor = System.Drawing.Color.FromArgb(203, 213, 225);
            this.lblMonAlert.Location = new System.Drawing.Point(410, 14);
            this.lblMonAlert.Text = "Đang chờ bắt đầu kiểm tra độ trễ định kỳ...";

            this.panelMonStats.Dock = System.Windows.Forms.DockStyle.Top;
            this.panelMonStats.Height = 44;
            this.panelMonStats.BackColor = System.Drawing.Color.FromArgb(15, 23, 42);
            this.panelMonStats.Controls.Add(this.lblStatPing);
            this.panelMonStats.Controls.Add(this.lblStatLoss);
            this.panelMonStats.Controls.Add(this.lblStatDowntime);

            this.lblStatPing.Text = "📶 Ping: -- ms";
            this.lblStatPing.Location = new System.Drawing.Point(20, 12);
            this.lblStatPing.AutoSize = true;
            this.lblStatPing.ForeColor = System.Drawing.Color.FromArgb(56, 189, 248);

            this.lblStatLoss.Text = "📉 Rớt gói: 0%";
            this.lblStatLoss.Location = new System.Drawing.Point(200, 12);
            this.lblStatLoss.AutoSize = true;
            this.lblStatLoss.ForeColor = System.Drawing.Color.FromArgb(245, 158, 11);

            this.lblStatDowntime.Text = "⏱ Downtime: 0s";
            this.lblStatDowntime.Location = new System.Drawing.Point(380, 12);
            this.lblStatDowntime.AutoSize = true;
            this.lblStatDowntime.ForeColor = System.Drawing.Color.FromArgb(239, 68, 68);

            this.rttChart.Dock = System.Windows.Forms.DockStyle.Fill;

            // 
            // TAB 9: ABOUT
            // 
            this.tabAbout.Controls.Add(this.panelAboutMain);
            this.tabAbout.Text = "ℹ️ Về HACHIHI";
            this.tabAbout.BackColor = System.Drawing.Color.FromArgb(15, 23, 42);

            this.panelAboutMain.Dock = System.Windows.Forms.DockStyle.Fill;
            this.panelAboutMain.Controls.Add(this.lblAboutTitle);
            this.panelAboutMain.Controls.Add(this.lblAboutSub);
            this.panelAboutMain.Controls.Add(this.btnOpenHachihi);

            this.lblAboutTitle.Text = "HACHIHI NETWORK SCANNER ENTERPRISE";
            this.lblAboutTitle.Font = new System.Drawing.Font("Segoe UI", 16f, System.Drawing.FontStyle.Bold);
            this.lblAboutTitle.ForeColor = System.Drawing.Color.FromArgb(248, 250, 252);
            this.lblAboutTitle.Location = new System.Drawing.Point(40, 40);
            this.lblAboutTitle.AutoSize = true;

            this.lblAboutSub.Text = "Giải pháp hạ tầng mạng & bảo mật thông tin dành cho doanh nghiệp.\r\nPhát triển bởi HACHIHI Ecosystem (2026).\r\nWebsite: https://hachihi.vn\r\nHotline kỹ thuật: 1900 xxxx";
            this.lblAboutSub.Font = new System.Drawing.Font("Segoe UI", 11f);
            this.lblAboutSub.ForeColor = System.Drawing.Color.FromArgb(148, 163, 184);
            this.lblAboutSub.Location = new System.Drawing.Point(40, 90);
            this.lblAboutSub.AutoSize = true;

            this.btnOpenHachihi.Text = "🌐 Truy Cập Hachihi.vn";
            this.btnOpenHachihi.Location = new System.Drawing.Point(40, 190);
            this.btnOpenHachihi.Size = new System.Drawing.Size(200, 38);
            this.btnOpenHachihi.BackColor = System.Drawing.Color.FromArgb(37, 99, 235);
            this.btnOpenHachihi.ForeColor = System.Drawing.Color.White;
            this.btnOpenHachihi.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnOpenHachihi.FlatAppearance.BorderSize = 0;
            this.btnOpenHachihi.Click += new System.EventHandler(this.btnOpenHachihi_Click);

            // 
            // Form Setup
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1420, 820);
            this.Controls.Add(this.tabControlMain);
            this.Controls.Add(this.headerPanel);
            this.MinimumSize = new System.Drawing.Size(1100, 680);
            this.Name = "MainForm";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "Hachihi Network Scanner Enterprise v3.0";
            this.Load += new System.EventHandler(this.MainForm_Load);

            this.headerPanel.ResumeLayout(false);
            this.headerPanel.PerformLayout();
            this.tabControlMain.ResumeLayout(false);
            this.tabLan.ResumeLayout(false);
            this.flowKpiPanel.ResumeLayout(false);
            this.panelLanCtrl1.ResumeLayout(false);
            this.panelLanCtrl1.PerformLayout();
            this.panelLanCtrl2.ResumeLayout(false);
            this.panelLanCtrl2.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.gridLan)).EndInit();
            this.tabTopo.ResumeLayout(false);
            this.panelTopoCtrl.ResumeLayout(false);
            this.panelTopoCtrl.PerformLayout();
            this.tabCameras.ResumeLayout(false);
            this.panelCamCtrl.ResumeLayout(false);
            this.panelCamCtrl.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.gridCameras)).EndInit();
            this.tabSecurityAudit.ResumeLayout(false);
            this.tabSecurityAudit.PerformLayout();
            this.panelSecTop.ResumeLayout(false);
            this.panelSecTop.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.gridSecIssues)).EndInit();
            this.tabAssets.ResumeLayout(false);
            this.panelAssetCtrl.ResumeLayout(false);
            this.panelAssetCtrl.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.gridAssets)).EndInit();
            this.tabHistory.ResumeLayout(false);
            this.panelHistTop.ResumeLayout(false);
            this.panelHistTop.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.gridHistory)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.gridDiff)).EndInit();
            this.tabWan.ResumeLayout(false);
            this.tabWan.PerformLayout();
            this.panelWanTop.ResumeLayout(false);
            this.panelWanTop.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.gridWan)).EndInit();
            this.tabMonitor.ResumeLayout(false);
            this.panelMonTop.ResumeLayout(false);
            this.panelMonTop.PerformLayout();
            this.panelMonStats.ResumeLayout(false);
            this.panelMonStats.PerformLayout();
            this.tabAbout.ResumeLayout(false);
            this.panelAboutMain.ResumeLayout(false);
            this.panelAboutMain.PerformLayout();
            this.ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.Panel headerPanel;
        private System.Windows.Forms.Label lblAppTitle;
        private System.Windows.Forms.Label lblSite;
        private System.Windows.Forms.ComboBox cmbSite;
        private System.Windows.Forms.Label lblMyWan;
        private System.Windows.Forms.Label lblLocalIp;
        private System.Windows.Forms.TabControl tabControlMain;

        private System.Windows.Forms.TabPage tabLan;
        private System.Windows.Forms.FlowLayoutPanel flowKpiPanel;
        private HachihiNetworkScanner.UI.KpiCardControl kpiTotal;
        private HachihiNetworkScanner.UI.KpiCardControl kpiOnline;
        private HachihiNetworkScanner.UI.KpiCardControl kpiOffline;
        private HachihiNetworkScanner.UI.KpiCardControl kpiRouters;
        private HachihiNetworkScanner.UI.KpiCardControl kpiCameras;
        private HachihiNetworkScanner.UI.KpiCardControl kpiWorkstations;
        private HachihiNetworkScanner.UI.SecurityScoreControl kpiSecurity;

        private System.Windows.Forms.Panel panelLanCtrl1;
        private System.Windows.Forms.Label lblSubnet;
        private System.Windows.Forms.TextBox txtSubnet;
        private System.Windows.Forms.Label lblMode;
        private System.Windows.Forms.ComboBox cmbMode;
        private System.Windows.Forms.Button btnScan;
        private System.Windows.Forms.Button btnExportExcel;
        private System.Windows.Forms.Button btnExportCsv;
        private System.Windows.Forms.Button btnExportHtml;
        private System.Windows.Forms.Button btnWol;
        private System.Windows.Forms.Label lblSearch;
        private System.Windows.Forms.TextBox txtSearch;

        private System.Windows.Forms.Panel panelLanCtrl2;
        private System.Windows.Forms.CheckBox chkIncludeArp;
        private System.Windows.Forms.Label lblStatus;
        private System.Windows.Forms.Label lblCount;
        private System.Windows.Forms.ProgressBar prgLan;
        private System.Windows.Forms.DataGridView gridLan;

        private System.Windows.Forms.TabPage tabTopo;
        private System.Windows.Forms.Panel panelTopoCtrl;
        private System.Windows.Forms.Button btnRedrawTopo;
        private System.Windows.Forms.CheckBox chkTopoInvert;
		private System.Windows.Forms.CheckBox chkRouterLeft;
        private System.Windows.Forms.Button btnSaveTopoPos;
        private System.Windows.Forms.Button btnExportTopoPng;
        private HachihiNetworkScanner.UI.TopologyPanel topologyPanel;

        private System.Windows.Forms.TabPage tabCameras;
        private System.Windows.Forms.Panel panelCamCtrl;
        private System.Windows.Forms.Button btnRefreshCameras;
        private System.Windows.Forms.Label lblCamInfo;
        private System.Windows.Forms.DataGridView gridCameras;

        private System.Windows.Forms.TabPage tabSecurityAudit;
        private System.Windows.Forms.Panel panelSecTop;
        private System.Windows.Forms.Button btnRunSecurityAudit;
        private System.Windows.Forms.Label lblSecSummary;
        private System.Windows.Forms.DataGridView gridSecIssues;
        private System.Windows.Forms.TextBox txtSecRecommendations;

        private System.Windows.Forms.TabPage tabAssets;
        private System.Windows.Forms.Panel panelAssetCtrl;
        private System.Windows.Forms.Button btnSaveAssets;
        private System.Windows.Forms.Button btnExportAssetsCsv;
        private System.Windows.Forms.Label lblAssetHint;
        private System.Windows.Forms.DataGridView gridAssets;

        private System.Windows.Forms.TabPage tabHistory;
        private System.Windows.Forms.Panel panelHistTop;
        private System.Windows.Forms.Button btnCompareSnapshots;
        private System.Windows.Forms.Label lblHistoryAlert;
        private System.Windows.Forms.DataGridView gridHistory;
        private System.Windows.Forms.DataGridView gridDiff;

        private System.Windows.Forms.TabPage tabWan;
        private System.Windows.Forms.Panel panelWanTop;
        private System.Windows.Forms.Label lblWanTarget;
        private System.Windows.Forms.TextBox txtWanTarget;
        private System.Windows.Forms.Label lblWanPorts;
        private System.Windows.Forms.ComboBox cmbWanPorts;
        private System.Windows.Forms.TextBox txtWanCustomPort;
        private System.Windows.Forms.Button btnWanScan;
        private System.Windows.Forms.Button btnExportWanCsv;
        private System.Windows.Forms.Label lblWanInfo;
        private System.Windows.Forms.ProgressBar prgWan;
        private System.Windows.Forms.Panel panelWanRight;
        private System.Windows.Forms.Label lblWanRightTitle;
        private System.Windows.Forms.TextBox txtWanExtra;
        private System.Windows.Forms.DataGridView gridWan;

        private System.Windows.Forms.TabPage tabMonitor;
        private System.Windows.Forms.Panel panelMonTop;
        private System.Windows.Forms.Label lblMonTarget;
        private System.Windows.Forms.TextBox txtMonTarget;
        private System.Windows.Forms.Button btnMonToggle;
        private System.Windows.Forms.Label lblMonAlert;
        private System.Windows.Forms.Panel panelMonStats;
        private System.Windows.Forms.Label lblStatPing;
        private System.Windows.Forms.Label lblStatLoss;
        private System.Windows.Forms.Label lblStatDowntime;
        private HachihiNetworkScanner.UI.RttChartControl rttChart;

        private System.Windows.Forms.TabPage tabAbout;
        private System.Windows.Forms.Panel panelAboutMain;
        private System.Windows.Forms.Label lblAboutTitle;
        private System.Windows.Forms.Label lblAboutSub;
        private System.Windows.Forms.Button btnOpenHachihi;
    }
}
