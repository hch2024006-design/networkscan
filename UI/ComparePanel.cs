// ComparePanel - Giao diện "So sánh các lần quét": chọn hai lần quét -> SO SÁNH NGAY -> thẻ tổng quan, kết luận tự động,
// danh sách thay đổi (tab, tìm kiếm, sắp xếp), chi tiết trước/sau, xuất CSV. Toàn bộ logic nằm ở Engine\SnapshotComparer
// (panel này chỉ hiển thị). Không quét lại mạng, không sửa dữ liệu lịch sử.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using HachihiNetworkScanner.Core;
using HachihiNetworkScanner.Engine;
using HachihiNetworkScanner.Models;

namespace HachihiNetworkScanner.UI
{
    class ComparePanel : UserControl
    {
        // ---- màu theo nhóm (thống nhất giữa thẻ, tab và nhãn trạng thái) ----
        static readonly Color CNew = Color.FromArgb(34, 197, 94);       // xanh lá
        static readonly Color CMissing = Color.FromArgb(249, 115, 22);  // cam
        static readonly Color CChanged = Color.FromArgb(59, 130, 246);  // xanh dương
        static readonly Color CSame = Color.FromArgb(148, 163, 184);    // xám
        static readonly Color CUnmatched = Color.FromArgb(251, 191, 36);// vàng: cần kiểm tra

        static Color ColorOf(ChangeKind k)
        {
            switch (k)
            {
                case ChangeKind.New: return CNew;
                case ChangeKind.Missing: return CMissing;
                case ChangeKind.Changed: return CChanged;
                case ChangeKind.Unchanged: return CSame;
                default: return CUnmatched;
            }
        }

        static string BadgeOf(ChangeKind k)
        {
            switch (k)
            {
                case ChangeKind.New: return "MỚI PHÁT HIỆN";
                case ChangeKind.Missing: return "KHÔNG CÒN PHÁT HIỆN";
                case ChangeKind.Changed: return "CÓ THAY ĐỔI";
                case ChangeKind.Unchanged: return "KHÔNG THAY ĐỔI";
                default: return "CHƯA XÁC ĐỊNH";
            }
        }

        // ---- dữ liệu ----
        List<ScanSnapshot> valid = new List<ScanSnapshot>();
        int hiddenInvalid;
        SnapshotComparison result;
        List<DeviceComparison> view = new List<DeviceComparison>();
        ChangeKind? filter;                 // null = tất cả
        bool busy;

        // ---- điều khiển ----
        Panel scroller;
        Label lblTitle, lblSub;
        Panel pickCard, guideCard, warnBox, conclBox, listHead, detailBox;
        Label capOld, capNew;
        Label lblGuide, lblPickMsg, lblWarn, lblConcl, lblObs, lblHistErr, lblBusy;
        ComboBox cmbOld, cmbNew;
        Label[] infoOld = new Label[4], infoNew = new Label[4];
        Label[] infoCaption = new Label[4];
        Button btnCompare, btnRefresh, btnExport;
        StatCard[] cards = new StatCard[5];
        Chip[] chips = new Chip[6];
        TextBox txtSearch;
        ComboBox cmbSort;
        DataGridView grid, gridDetail;
        Label lblDetailTitle, lblDetailText;
        System.Windows.Forms.Timer searchTimer;
        ContextMenuStrip exportMenu;
        int prevOldIdx = -1, prevNewIdx = -1;
        Font fBold = new Font("Segoe UI", 9f, FontStyle.Bold);
        Font fBadge = new Font("Segoe UI", 8f, FontStyle.Bold);
        Font fCell = new Font("Segoe UI", 9.5f);   // đặt tường minh cho ô lưới (không phụ thuộc kế thừa font của DataGridView)

        public ComparePanel()
        {
            DoubleBuffered = true;
            BackColor = AppTheme.Bg; ForeColor = AppTheme.Text;
            Font = new Font("Segoe UI", 9.5f);
            Dock = DockStyle.Fill;
            Build();
            Disposed += delegate { fBold.Dispose(); fBadge.Dispose(); fCell.Dispose(); };
        }

        // =============================================================================================
        // Dựng giao diện
        // =============================================================================================
        void Build()
        {
            scroller = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = AppTheme.Bg };
            Controls.Add(scroller);

            lblTitle = new Label { Text = "So sánh các lần quét", Font = new Font("Segoe UI", 15f, FontStyle.Bold), ForeColor = Color.White, AutoSize = false, Height = 30 };
            lblSub = new Label { Text = "Chọn hai lần quét rồi nhấn \"So sánh ngay\" - ứng dụng sẽ tự cho biết mạng đã thay đổi những gì.", ForeColor = AppTheme.Muted, AutoSize = false, Height = 22 };
            scroller.Controls.Add(lblTitle); scroller.Controls.Add(lblSub);

            lblHistErr = new Label { ForeColor = AppTheme.Amber, AutoSize = false, Height = 20, Visible = false };
            scroller.Controls.Add(lblHistErr);

            // ---- Khu vực A: chọn hai lần quét ----
            pickCard = Card();
            string[] caps = { "Thời gian", "Thiết bị phát hiện", "Dải mạng", "Trạng thái" };
            capOld = new Label { Name = "capOld", Text = "LẦN QUÉT CŨ", Font = fBold, ForeColor = CMissing, AutoSize = true, Left = 16, Top = 12 };
            capNew = new Label { Name = "capNew", Text = "LẦN QUÉT MỚI", Font = fBold, ForeColor = CNew, AutoSize = true, Top = 12 };
            pickCard.Controls.Add(capOld); pickCard.Controls.Add(capNew);
            cmbOld = MakeCombo(); cmbNew = MakeCombo();
            pickCard.Controls.Add(cmbOld); pickCard.Controls.Add(cmbNew);
            for (int i = 0; i < 4; i++)
            {
                infoCaption[i] = new Label { Text = caps[i], ForeColor = AppTheme.Dim, AutoSize = false, Height = 20 };
                infoOld[i] = new Label { ForeColor = AppTheme.Text, AutoSize = false, Height = 20 };
                infoNew[i] = new Label { ForeColor = AppTheme.Text, AutoSize = false, Height = 20 };
                pickCard.Controls.Add(infoCaption[i]); pickCard.Controls.Add(infoOld[i]); pickCard.Controls.Add(infoNew[i]);
            }
            btnCompare = new Button
            {
                Text = "SO SÁNH NGAY", Height = 44, Width = 240, FlatStyle = FlatStyle.Flat, BackColor = AppTheme.Blue, ForeColor = Color.White,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold), Cursor = Cursors.Hand
            };
            btnCompare.FlatAppearance.BorderSize = 0;
            btnCompare.Click += delegate { DoCompare(true); };
            pickCard.Controls.Add(btnCompare);
            lblPickMsg = new Label { AutoSize = false, Height = 40, ForeColor = AppTheme.Muted };
            pickCard.Controls.Add(lblPickMsg);
            cmbOld.SelectionChangeCommitted += delegate { OnPickChanged(true); };
            cmbNew.SelectionChangeCommitted += delegate { OnPickChanged(false); };
            scroller.Controls.Add(pickCard);

            guideCard = Card();
            lblGuide = new Label { Dock = DockStyle.Fill, ForeColor = AppTheme.Text, Font = new Font("Segoe UI", 11f), Padding = new Padding(20, 16, 20, 16), TextAlign = ContentAlignment.MiddleLeft };
            guideCard.Controls.Add(lblGuide);
            guideCard.Visible = false;
            scroller.Controls.Add(guideCard);

            lblBusy = new Label { AutoSize = false, Height = 22, ForeColor = AppTheme.Accent, Visible = false };
            scroller.Controls.Add(lblBusy);

            // ---- Cảnh báo phạm vi / dữ liệu ----
            warnBox = Card(); warnBox.Visible = false;
            warnBox.BackColor = Color.FromArgb(60, 45, 12);
            lblWarn = new Label { Dock = DockStyle.Fill, ForeColor = Color.FromArgb(253, 224, 71), Padding = new Padding(14, 10, 14, 10) };
            warnBox.Controls.Add(lblWarn);
            scroller.Controls.Add(warnBox);

            // ---- Khu vực B: thẻ tổng quan ----
            string[] cardTitles = { "Thiết bị mới", "Không còn phát hiện", "Có thay đổi", "Không thay đổi", "Chưa xác định" };
            Color[] cardColors = { CNew, CMissing, CChanged, CSame, CUnmatched };
            ChangeKind[] kinds = { ChangeKind.New, ChangeKind.Missing, ChangeKind.Changed, ChangeKind.Unchanged, ChangeKind.Unmatched };
            for (int i = 0; i < 5; i++)
            {
                cards[i] = new StatCard { Title = cardTitles[i], Accent = cardColors[i], Visible = false, Height = 98 };
                ChangeKind k = kinds[i];
                cards[i].Click += delegate { SelectFilter(k); };
                scroller.Controls.Add(cards[i]);
            }
            conclBox = Card(); conclBox.Visible = false;
            var conclHead = new Label { Text = "KẾT LUẬN", Font = fBold, ForeColor = AppTheme.Accent, AutoSize = true, Left = 16, Top = 10 };
            lblConcl = new Label { Left = 16, Top = 32, AutoSize = false, ForeColor = Color.White, Font = new Font("Segoe UI", 10.5f) };
            lblObs = new Label { Left = 16, AutoSize = false, ForeColor = AppTheme.Muted };
            conclBox.Controls.Add(conclHead); conclBox.Controls.Add(lblConcl); conclBox.Controls.Add(lblObs);
            scroller.Controls.Add(conclBox);

            // ---- Khu vực C: danh sách thay đổi ----
            listHead = new Panel { BackColor = AppTheme.Bg, Visible = false };
            string[] chipNames = { "Tất cả thay đổi", "Thiết bị mới", "Không còn phát hiện", "Thiết bị có thay đổi", "Không thay đổi", "Chưa xác định" };
            Color[] chipColors = { AppTheme.Accent, CNew, CMissing, CChanged, CSame, CUnmatched };
            for (int i = 0; i < 6; i++)
            {
                chips[i] = new Chip { Text = chipNames[i], Accent = chipColors[i], Height = 32 };
                int idx = i;
                chips[i].Click += delegate { SelectFilter(idx == 0 ? (ChangeKind?)null : kinds[idx - 1]); };
                listHead.Controls.Add(chips[i]);
            }
            txtSearch = new TextBox { BackColor = AppTheme.Panel, ForeColor = AppTheme.Text, BorderStyle = BorderStyle.FixedSingle, Width = 260 };
            searchTimer = new System.Windows.Forms.Timer { Interval = 250 };
            searchTimer.Tick += delegate { searchTimer.Stop(); ApplyView(); };
            txtSearch.TextChanged += delegate { searchTimer.Stop(); searchTimer.Start(); };
            txtSearch.HandleCreated += delegate { SetCue(txtSearch, "Tìm theo tên, IP hoặc MAC..."); };
            cmbSort = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = AppTheme.Panel, ForeColor = AppTheme.Text, Width = 190 };
            cmbSort.Items.AddRange(new object[] { "Sắp xếp: mức độ thay đổi", "Sắp xếp: tên thiết bị", "Sắp xếp: địa chỉ IP" });
            cmbSort.SelectedIndex = 0;
            cmbSort.SelectedIndexChanged += delegate { ApplyView(); };
            btnRefresh = SmallButton("Làm mới kết quả", 150);
            btnRefresh.Click += delegate { DoCompare(false); };
            btnExport = SmallButton("Xuất báo cáo ▾", 120);
            btnExport.Click += delegate { exportMenu.Show(btnExport, new Point(0, btnExport.Height)); };
            exportMenu = new ContextMenuStrip();
            exportMenu.Items.Add("Toàn bộ kết quả so sánh", null, delegate { ExportCsv(null, "toan_bo"); });
            exportMenu.Items.Add("Danh sách đang hiển thị (theo bộ lọc / tìm kiếm)", null, delegate { ExportCsv(view, "dang_hien_thi"); });
            exportMenu.Items.Add(new ToolStripSeparator());
            exportMenu.Items.Add("Thiết bị mới", null, delegate { ExportKind(ChangeKind.New, "thiet_bi_moi"); });
            exportMenu.Items.Add("Không còn phát hiện", null, delegate { ExportKind(ChangeKind.Missing, "khong_con_phat_hien"); });
            exportMenu.Items.Add("Thiết bị có thay đổi", null, delegate { ExportKind(ChangeKind.Changed, "thiet_bi_thay_doi"); });
            exportMenu.Items.Add(new ToolStripSeparator());
            exportMenu.Items.Add("Báo cáo tổng quan", null, delegate { ExportSummaryCsv(); });
            exportMenu.Items.Add(new ToolStripSeparator());
            exportMenu.Items.Add("Báo cáo HTML (toàn bộ kết quả, in / lưu PDF được)", null, delegate { ExportHtml(); });
            listHead.Controls.Add(txtSearch); listHead.Controls.Add(cmbSort); listHead.Controls.Add(btnRefresh); listHead.Controls.Add(btnExport);
            scroller.Controls.Add(listHead);

            grid = MakeGrid();
            grid.VirtualMode = true;
            grid.Visible = false;
            grid.Columns.Add("cBadge", "Trạng thái");
            grid.Columns.Add("cName", "Tên thiết bị");
            grid.Columns.Add("cIp", "Địa chỉ IP");
            grid.Columns.Add("cMac", "Địa chỉ MAC");
            grid.Columns.Add("cBrand", "Nhà sản xuất");
            grid.Columns.Add("cInfo", "Chi tiết / thời điểm");
            grid.Columns[0].Width = 170; grid.Columns[0].MinimumWidth = 150;
            grid.Columns[1].Width = 170; grid.Columns[2].Width = 215; grid.Columns[3].Width = 140; grid.Columns[4].Width = 130;
            grid.Columns[5].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill; grid.Columns[5].MinimumWidth = 200;
            foreach (DataGridViewColumn c in grid.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;
            grid.CellValueNeeded += GridCellValueNeeded;
            grid.CellPainting += GridCellPainting;
            grid.SelectionChanged += delegate { ShowDetail(); };
            scroller.Controls.Add(grid);

            detailBox = Card(); detailBox.Visible = false;
            lblDetailTitle = new Label { Left = 16, Top = 10, AutoSize = false, Height = 24, Font = new Font("Segoe UI", 11f, FontStyle.Bold), ForeColor = Color.White };
            gridDetail = MakeGrid();
            gridDetail.Columns.Add("dField", "Thông tin"); gridDetail.Columns.Add("dOld", "Lần quét cũ"); gridDetail.Columns.Add("dNew", "Lần quét mới");
            gridDetail.Columns[0].Width = 150;
            gridDetail.Columns[1].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill; gridDetail.Columns[2].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            gridDetail.SelectionMode = DataGridViewSelectionMode.CellSelect;
            gridDetail.ScrollBars = ScrollBars.Vertical;
            lblDetailText = new Label { AutoSize = false, ForeColor = AppTheme.Text };
            detailBox.Controls.Add(lblDetailTitle); detailBox.Controls.Add(gridDetail); detailBox.Controls.Add(lblDetailText);
            scroller.Controls.Add(detailBox);

            scroller.Resize += delegate { Relayout(); };
            Relayout();
        }

        Panel Card()
        {
            var p = new Panel { BackColor = AppTheme.Panel };
            p.Paint += delegate(object s, PaintEventArgs e)
            {
                var c = (Control)s;
                using (var pen = new Pen(AppTheme.Border)) e.Graphics.DrawRectangle(pen, 0, 0, c.Width - 1, c.Height - 1);
            };
            return p;
        }

        ComboBox MakeCombo()
        {
            return new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = AppTheme.Bg, ForeColor = AppTheme.Text, Top = 36 };
        }

        Button SmallButton(string text, int w)
        {
            var b = new Button { Text = text, Width = w, Height = 28, FlatStyle = FlatStyle.Flat, BackColor = AppTheme.Panel, ForeColor = Color.White, Cursor = Cursors.Hand };
            b.FlatAppearance.BorderColor = AppTheme.Border;
            return b;
        }

        DataGridView MakeGrid()
        {
            var g = new DataGridView
            {
                BackgroundColor = AppTheme.Bg, BorderStyle = BorderStyle.None, EnableHeadersVisualStyles = false, ReadOnly = true,
                RowHeadersVisible = false, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, GridColor = AppTheme.Border,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = 32, RowTemplate = { Height = 30 }, ScrollBars = ScrollBars.Both
            };
            g.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = AppTheme.Bg, ForeColor = Color.FromArgb(248, 250, 252), Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Alignment = DataGridViewContentAlignment.MiddleLeft, Padding = new Padding(6, 4, 6, 4)
            };
            g.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = AppTheme.Panel, ForeColor = Color.FromArgb(241, 245, 249), SelectionBackColor = Color.FromArgb(29, 78, 216),
                SelectionForeColor = Color.White, Padding = new Padding(4, 2, 4, 2), Font = fCell
            };
            g.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = AppTheme.Bg, ForeColor = Color.FromArgb(241, 245, 249), SelectionBackColor = Color.FromArgb(29, 78, 216),
                SelectionForeColor = Color.White, Padding = new Padding(4, 2, 4, 2), Font = fCell
            };
            return g;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        static void SetCue(TextBox t, string text)
        {
            try { SendMessage(t.Handle, 0x1501, (IntPtr)1, text); } catch { }   // EM_SETCUEBANNER (chỉ Windows)
        }

        // =============================================================================================
        // Bố cục (co giãn theo cửa sổ nhỏ/lớn; cả trang cuộn dọc khi chật)
        // =============================================================================================
        void Relayout()
        {
            if (scroller == null || detailBox == null) return;   // Build() chưa dựng xong (sự kiện bắn sớm) -> bỏ qua, Build() sẽ tự bố trí cuối cùng
            int W = Math.Max(560, scroller.ClientSize.Width - 2);
            const int M = 16;   // lề
            int inner = W - 2 * M;
            int y = 14;
            scroller.SuspendLayout();

            lblTitle.SetBounds(M, y, inner, 30); y += 30;
            lblSub.SetBounds(M, y, inner, 22); y += 26;
            if (lblHistErr.Visible) { lblHistErr.SetBounds(M, y, inner, 20); y += 24; }

            if (pickCard.Visible)
            {
                int colW = Math.Max(220, (inner - 32 - 40) / 2);
                int xOld = 16, xNew = 16 + colW + 40;
                capOld.Left = xOld; capNew.Left = xNew;
                cmbOld.SetBounds(xOld, 36, colW, 26); cmbNew.SetBounds(xNew, 36, colW, 26);
                int ry = 74;
                for (int i = 0; i < 4; i++)
                {
                    int cw = Math.Min(130, colW / 2 - 4);
                    infoCaption[i].SetBounds(xOld, ry, cw, 20);
                    infoOld[i].SetBounds(xOld + cw, ry, colW - cw, 20);
                    infoNew[i].SetBounds(xNew + cw, ry, colW - cw, 20);
                    ry += 24;
                }
                // nhãn mô tả cho cột mới nằm trong lưới hai cột: vẽ lại caption ở cột mới
                EnsureNewCaptions(xNew, Math.Min(130, colW / 2 - 4), 74);
                btnCompare.SetBounds(16, ry + 12, 240, 44);
                lblPickMsg.SetBounds(16 + 240 + 16, ry + 12, Math.Max(120, inner - 32 - 256), 44);
                int ph = ry + 12 + 44 + 16;
                pickCard.SetBounds(M, y, inner, ph); y += ph + 10;
            }
            else if (guideCard.Visible)
            {
                guideCard.SetBounds(M, y, inner, 110); y += 120;
            }

            if (lblBusy.Visible) { lblBusy.SetBounds(M, y, inner, 22); y += 26; }

            if (warnBox.Visible)
            {
                int h = Math.Max(44, 20 + EstimateHeight(lblWarn.Text, inner - 28, 20));
                warnBox.SetBounds(M, y, inner, h); y += h + 10;
            }

            if (result != null && cards[0].Visible)
            {
                int n = cards[4].Visible ? 5 : 4, gap = 12;
                int cw = (inner - gap * (n - 1)) / n;
                while (cw < 175 && n > 2) { n--; cw = (inner - gap * (n - 1)) / n; }   // cửa sổ nhỏ: bớt cột để tiêu đề thẻ không bị cắt
                int row = 0, col = 0;
                for (int i = 0; i < 5; i++)
                {
                    if (!cards[i].Visible) continue;
                    if (col >= n) { col = 0; row++; }
                    cards[i].SetBounds(M + col * (cw + gap), y + row * 110, cw, 98);
                    col++;
                }
                y += (row + 1) * 110 + 4;

                int ch = EstimateHeight(lblConcl.Text, inner - 32, 22);
                int oh = lblObs.Text.Length == 0 ? 0 : EstimateHeight(lblObs.Text, inner - 32, 20) + 4;
                lblConcl.SetBounds(16, 32, inner - 32, ch);
                lblObs.SetBounds(16, 32 + ch + 6, inner - 32, oh);
                int bh = 32 + ch + 6 + oh + 14;
                conclBox.SetBounds(M, y, inner, bh); y += bh + 14;

                // thanh bộ lọc: hàng chip + hàng tìm kiếm
                int chipW = 0; foreach (Chip c in chips) if (c.Visible) chipW += c.PreferredWidth + 6;
                bool oneRow = chipW + 6 <= inner;
                int cx = 0, cy = 0;
                foreach (Chip c in chips)
                {
                    if (!c.Visible) continue;
                    int w = c.PreferredWidth;
                    if (cx + w > inner && cx > 0) { cx = 0; cy += 36; }
                    c.SetBounds(cx, cy, w, 32); cx += w + 6;
                }
                int toolY = cy + 40;
                txtSearch.SetBounds(0, toolY + 3, Math.Min(280, Math.Max(150, inner - 190 - 150 - 110 - 24)), 24);
                int rx = txtSearch.Right + 8;
                cmbSort.SetBounds(rx, toolY + 2, 190, 26); rx += 198;
                if (rx + 150 + 110 + 8 > inner) { toolY += 36; rx = 0; }
                btnRefresh.SetBounds(rx, toolY, 150, 28); btnExport.SetBounds(rx + 158, toolY, 120, 28);
                int lh = toolY + 36;
                listHead.SetBounds(M, y, inner, lh); y += lh + 6;

                int gh = Math.Max(200, Math.Min(360, 30 * Math.Min(view.Count, 10) + 36));
                grid.SetBounds(M, y, inner, gh); y += gh + 12;

                if (detailBox.Visible)
                {
                    int dh = 230;
                    detailBox.SetBounds(M, y, inner, dh);
                    lblDetailTitle.SetBounds(16, 10, inner - 32, 24);
                    bool wide = inner >= 820;
                    int tableW = wide ? (int)(inner * 0.62) - 24 : inner - 32;
                    int tableH = wide ? dh - 56 : 8 * 28 + 8;
                    gridDetail.SetBounds(16, 40, tableW, Math.Min(tableH, dh - 56));
                    if (wide) { lblDetailText.SetBounds(16 + tableW + 16, 40, inner - tableW - 48, dh - 56); }
                    else { dh = 40 + Math.Min(tableH, 8 * 28 + 8) + 8 + 70; detailBox.Height = dh; lblDetailText.SetBounds(16, 40 + Math.Min(tableH, 8 * 28 + 8) + 8, inner - 32, 60); }
                    y += dh + 16;
                }
            }
            scroller.AutoScrollMinSize = new Size(0, y + 8);
            scroller.ResumeLayout();
        }

        Label[] newCaptions;   // nhãn cho cột "mới" (cột cũ dùng infoCaption)
        void EnsureNewCaptions(int xNew, int cw, int top)
        {
            if (newCaptions == null)
            {
                newCaptions = new Label[4];
                for (int i = 0; i < 4; i++)
                {
                    newCaptions[i] = new Label { Text = infoCaption[i].Text, ForeColor = AppTheme.Dim, AutoSize = false, Height = 20 };
                    pickCard.Controls.Add(newCaptions[i]);
                }
            }
            for (int i = 0; i < 4; i++) newCaptions[i].SetBounds(xNew, top + i * 24, cw, 20);
        }

        int EstimateHeight(string text, int width, int lineH)
        {
            if (string.IsNullOrEmpty(text)) return lineH;
            int total = 0;
            using (Graphics g = CreateGraphics())
                foreach (string line in text.Split('\n'))
                {
                    SizeF sz = g.MeasureStringT(line.Length == 0 ? " " : line, lblConcl.Font, Math.Max(100, width));
                    total += (int)Math.Ceiling(sz.Height) + 2;
                }
            return Math.Max(lineH, total);
        }

        // =============================================================================================
        // Dữ liệu lịch sử
        // =============================================================================================
        /// <summary>MainForm gọi khi nạp lịch sử hoặc có thêm lần quét mới. Chỉ ĐỌC danh sách, không sửa.</summary>
        public void SetHistory(List<ScanSnapshot> history)
        {
            string keepOld = SelOld != null ? SelOld.Id : null, keepNew = SelNew != null ? SelNew.Id : null;
            valid = (history ?? new List<ScanSnapshot>()).Where(SnapshotComparer.HasValidData).ToList();
            hiddenInvalid = (history ?? new List<ScanSnapshot>()).Count - valid.Count;

            lblHistErr.Visible = HistoryManager.LastLoadError != null;
            lblHistErr.Text = HistoryManager.LastLoadError ?? "";

            bool enough = valid.Count >= 2;
            pickCard.Visible = enough; guideCard.Visible = !enough;
            if (!enough)
            {
                lblGuide.Text = valid.Count == 0
                    ? "Chưa có lịch sử quét.\n\nHãy vào tab \"Quét LAN\", thực hiện quét mạng - kết quả sẽ tự được lưu để so sánh về sau."
                    : "Mới có 1 lần quét.\n\nHãy thực hiện thêm một lần quét nữa ở tab \"Quét LAN\" để có thể so sánh hai lần quét.";
                ClearResult();
                Relayout();
                return;
            }

            cmbOld.Items.Clear(); cmbNew.Items.Clear();
            foreach (ScanSnapshot s in valid) { cmbOld.Items.Add(new SnapItem(s)); cmbNew.Items.Add(new SnapItem(s)); }

            int iNew = keepNew == null ? -1 : valid.FindIndex(s => s.Id == keepNew);
            int iOld = keepOld == null ? -1 : valid.FindIndex(s => s.Id == keepOld);
            bool keep = iNew >= 0 && iOld >= 0 && iNew != iOld;
            if (!keep) { iNew = 0; iOld = 1; ClearResult(); }   // mặc định: hai lần quét gần nhất (danh sách xếp mới nhất lên đầu)
            cmbNew.SelectedIndex = iNew; cmbOld.SelectedIndex = iOld;
            prevNewIdx = iNew; prevOldIdx = iOld;
            RefreshInfo();
            Relayout();
        }

        ScanSnapshot SelOld { get { var i = cmbOld == null ? null : cmbOld.SelectedItem as SnapItem; return i == null ? null : i.S; } }
        ScanSnapshot SelNew { get { var i = cmbNew == null ? null : cmbNew.SelectedItem as SnapItem; return i == null ? null : i.S; } }

        void OnPickChanged(bool oldSide)
        {
            ComboBox me = oldSide ? cmbOld : cmbNew, other = oldSide ? cmbNew : cmbOld;
            if (me.SelectedIndex == other.SelectedIndex)
            {
                // Không cho chọn cùng một lần quét ở hai vị trí: trả về lựa chọn trước đó
                me.SelectedIndex = oldSide ? prevOldIdx : prevNewIdx;
                SetPickMsg("Hai vị trí phải là hai lần quét khác nhau.", true);
                return;
            }
            prevOldIdx = cmbOld.SelectedIndex; prevNewIdx = cmbNew.SelectedIndex;
            ClearResult();   // đổi mốc -> kết quả cũ không còn đúng, người dùng nhấn So sánh để tính lại
            RefreshInfo();
            Relayout();
        }

        void RefreshInfo()
        {
            FillInfo(infoOld, SelOld); FillInfo(infoNew, SelNew);
            ScanSnapshot a = SelOld, b = SelNew;
            string warn = null;
            if (a != null && b != null && !SnapshotComparer.SameSubnet(a, b)) warn = "Hai lần quét khác dải mạng - kết quả có thể không phản ánh thay đổi thực tế.";
            if (hiddenInvalid > 0) warn = (warn == null ? "" : warn + " ") + hiddenInvalid + " lần quét không có dữ liệu thiết bị nên không hiển thị trong danh sách.";
            SetPickMsg(warn ?? "Mặc định đang chọn hai lần quét gần nhất. Bạn có thể đổi từng mốc bằng danh sách phía trên.", warn != null);
        }

        void SetPickMsg(string text, bool warn)
        {
            lblPickMsg.ForeColor = warn ? AppTheme.Amber : AppTheme.Muted;
            lblPickMsg.Text = text;
        }

        void FillInfo(Label[] l, ScanSnapshot s)
        {
            if (s == null) { foreach (Label x in l) x.Text = ""; return; }
            l[0].Text = NiceTime(s.Timestamp);
            l[1].Text = (s.Devices != null ? s.Devices.Count : s.DeviceCount) + " thiết bị";
            l[2].Text = string.IsNullOrWhiteSpace(s.Subnet) ? "không rõ" : s.Subnet;
            bool inc = SnapshotComparer.IsIncomplete(s);
            l[3].Text = inc ? "Dữ liệu chưa đầy đủ" : "Hoàn tất";
            l[3].ForeColor = inc ? AppTheme.Amber : AppTheme.Good;
        }

        internal static string NiceTime(string ts)
        {
            DateTime t;
            return SnapshotComparer.TryParseTime(ts, out t) ? t.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) : (ts ?? "");
        }

        class SnapItem
        {
            public readonly ScanSnapshot S;
            public SnapItem(ScanSnapshot s) { S = s; }
            public override string ToString()
            {
                int n = S.Devices != null ? S.Devices.Count : S.DeviceCount;
                return NiceTime(S.Timestamp) + "  ·  " + n + " thiết bị" + (string.IsNullOrWhiteSpace(S.Subnet) ? "" : "  ·  " + S.Subnet);
            }
        }

        // =============================================================================================
        // So sánh
        // =============================================================================================
        async void DoCompare(bool confirmRange)
        {
            if (busy) return;
            ScanSnapshot a = SelOld, b = SelNew;
            string invalid = SnapshotComparer.ValidatePair(a, b);
            if (invalid != null) { SetPickMsg(invalid, true); return; }
            if (confirmRange && !SnapshotComparer.SameSubnet(a, b))
            {
                if (I18n.Box(FindForm(),
                        "Hai lần quét thuộc hai dải mạng khác nhau:\n\n  • Cũ: " + (a.Subnet ?? "không rõ") + "\n  • Mới: " + (b.Subnet ?? "không rõ") +
                        "\n\nKết quả có thể không phản ánh thay đổi thực tế của cùng một mạng. Bạn vẫn muốn so sánh?",
                        "Khác phạm vi quét", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            }

            SetBusy(true);
            try
            {
                SnapshotComparison res = await Task.Run(() => SnapshotComparer.Compare(a, b));
                if (IsDisposed) return;
                // Người dùng đổi lựa chọn trong lúc đang tính -> bỏ kết quả cũ
                if (!ReferenceEquals(a, SelOld) || !ReferenceEquals(b, SelNew)) return;
                ApplyResult(res);
            }
            catch (Exception ex)
            {
                Logger.LogError("ComparePanel.DoCompare", ex);
                if (!IsDisposed)
                    SetPickMsg("Không thể so sánh hai lần quét này (dữ liệu có thể bị lỗi). Chi tiết đã được ghi vào nhật ký, ứng dụng vẫn hoạt động bình thường.", true);
            }
            finally { SetBusy(false); }
        }

        void SetBusy(bool on)
        {
            busy = on;
            btnCompare.Enabled = !on; btnRefresh.Enabled = !on; cmbOld.Enabled = !on; cmbNew.Enabled = !on;
            lblBusy.Visible = on; lblBusy.Text = on ? "⏳ Đang so sánh, vui lòng đợi..." : "";
            Cursor = on ? Cursors.WaitCursor : Cursors.Default;
            Relayout();
        }

        void ClearResult()
        {
            result = null; view = new List<DeviceComparison>();
            foreach (StatCard c in cards) c.Visible = false;
            foreach (Chip c in chips) c.Visible = false;
            conclBox.Visible = false; warnBox.Visible = false; listHead.Visible = false; grid.Visible = false; detailBox.Visible = false;
            grid.RowCount = 0;
        }

        void ApplyResult(SnapshotComparison r)
        {
            result = r;
            cards[0].Value = r.NewCount; cards[1].Value = r.MissingCount; cards[2].Value = r.ChangedCount; cards[3].Value = r.UnchangedCount; cards[4].Value = r.UnmatchedCount;
            cards[0].Caption = "Có ở lần quét mới, chưa thấy ở lần cũ";
            cards[1].Caption = "Có ở lần quét cũ, chưa thấy ở lần mới";
            cards[2].Caption = "Vẫn được phát hiện nhưng thông tin khác";
            cards[3].Caption = "Thông tin so sánh giữ nguyên";
            cards[4].Caption = "Thiếu thông tin định danh, cần kiểm tra";
            for (int i = 0; i < 4; i++) { cards[i].Visible = true; cards[i].Invalidate(); }
            cards[4].Visible = r.UnmatchedCount > 0;

            lblConcl.Text = r.Conclusion;
            lblObs.Text = string.Join("\n", r.Observations.Select(o => "•  " + o).ToArray());
            conclBox.Visible = true;

            warnBox.Visible = r.Warnings.Count > 0;
            lblWarn.Text = string.Join("\n", r.Warnings.Select(w => "⚠  " + w).ToArray());

            chips[0].Count = r.Items.Count; chips[1].Count = r.NewCount; chips[2].Count = r.MissingCount;
            chips[3].Count = r.ChangedCount; chips[4].Count = r.UnchangedCount; chips[5].Count = r.UnmatchedCount;
            for (int i = 0; i < 6; i++) chips[i].Visible = true;
            chips[5].Visible = r.UnmatchedCount > 0;

            listHead.Visible = true; grid.Visible = true;
            txtSearch.Text = "";
            // Mặc định: nhóm "không thay đổi" được thu gọn (chỉ hiện khi bấm tab) -> mở ở "Tất cả thay đổi"
            SelectFilter(null);
        }

        void SelectFilter(ChangeKind? k)
        {
            if (result == null) return;
            filter = k;
            for (int i = 0; i < 6; i++)
                chips[i].Selected = (i == 0 && k == null) || (i > 0 && k.HasValue && ChipKind(i) == k.Value);
            ApplyView();
        }

        static ChangeKind ChipKind(int i)
        {
            switch (i)
            {
                case 1: return ChangeKind.New;
                case 2: return ChangeKind.Missing;
                case 3: return ChangeKind.Changed;
                case 4: return ChangeKind.Unchanged;
                default: return ChangeKind.Unmatched;
            }
        }

        void ApplyView()
        {
            if (result == null) return;
            IEnumerable<DeviceComparison> q = result.Items;
            if (filter.HasValue) q = q.Where(i => i.Kind == filter.Value);
            else q = q.Where(i => i.Kind != ChangeKind.Unchanged);   // "Tất cả thay đổi" = mọi thay đổi, không kèm nhóm không đổi
            string s = txtSearch.Text;
            if (!string.IsNullOrWhiteSpace(s)) q = q.Where(i => SnapshotComparer.Matches(i, s));

            List<DeviceComparison> list = q.ToList();
            switch (cmbSort.SelectedIndex)
            {
                case 1: list = list.OrderBy(i => NameOf(i.Any), StringComparer.CurrentCultureIgnoreCase).ToList(); break;
                case 2: list = list.OrderBy(i => IpKey(i.Any.IpAddress)).ToList(); break;
                default: list = list.OrderByDescending(i => SnapshotComparer.Severity(i)).ThenBy(i => IpKey(i.Any.IpAddress)).ToList(); break;
            }
            view = list;
            grid.RowCount = 0;
            grid.RowCount = view.Count;
            grid.Invalidate();
            if (view.Count > 0) { grid.ClearSelection(); grid.Rows[0].Selected = true; if (grid.Columns.Count > 1) grid.CurrentCell = grid.Rows[0].Cells[1]; }
            ShowDetail();
            Relayout();
        }

        static long IpKey(string ip)
        {
            string[] p = (ip ?? "").Split('.');
            long k = 0;
            for (int i = 0; i < 4; i++) { int v; k = k * 256 + (i < p.Length && int.TryParse(p[i], out v) ? v : 0); }
            return k;
        }

        // =============================================================================================
        // Hiển thị danh sách (VirtualMode: danh sách lớn không làm treo giao diện)
        // =============================================================================================
        static bool Known(string v)
        {
            if (string.IsNullOrWhiteSpace(v)) return false;
            string t = v.Trim().ToLowerInvariant();
            return t != "không rõ" && t != "không xác định" && t != "n/a" && t != "--" && t != "xem arp";
        }

        internal static string NameOf(DeviceInfo d)
        {
            if (d == null) return "";
            if (Known(d.Hostname)) return d.Hostname.Trim();
            string type = Known(d.DeviceType) ? d.DeviceType.Trim() : "Thiết bị";
            string brand = DeviceClassifier.DisplayBrand(d.Brand, d.MacAddress);
            return Known(brand) && !type.Contains(brand) ? type + " " + brand : type;
        }

        internal static string BrandOf(DeviceInfo d)
        {
            if (d == null) return "";
            string b = DeviceClassifier.DisplayBrand(d.Brand, d.MacAddress);
            return Known(b) ? b : "Chưa xác định";
        }

        internal static string MacOf(DeviceInfo d)
        {
            if (d == null) return "";
            string m = SnapshotComparer.NormalizeMac(d.MacAddress);
            return m ?? "Không có";
        }

        string InfoOf(DeviceComparison it)
        {
            switch (it.Kind)
            {
                case ChangeKind.New: return "Phát hiện ở lần quét lúc " + NiceTime(result.NewSnap.Timestamp);
                case ChangeKind.Missing: return "Thấy lần cuối ở lần quét lúc " + NiceTime(result.OldSnap.Timestamp);
                case ChangeKind.Changed: return "Đổi: " + string.Join(", ", it.Changes.Select(c => c.Label).ToArray());
                case ChangeKind.Unmatched: return "Cần kiểm tra thủ công";
                default: return "Không có thay đổi";
            }
        }

        void GridCellValueNeeded(object sender, DataGridViewCellValueEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= view.Count) return;
            DeviceComparison it = view[e.RowIndex];
            DeviceInfo d = it.Any;
            switch (e.ColumnIndex)
            {
                case 0: e.Value = BadgeOf(it.Kind); break;
                case 1: e.Value = NameOf(d); break;
                case 2:
                    {
                        FieldChange ip = it.Changes.FirstOrDefault(c => c.Key == "ip");
                        e.Value = ip != null ? ip.OldValue + "  →  " + ip.NewValue : (it.Kind == ChangeKind.Missing ? it.Old.IpAddress + " (cũ)" : d.IpAddress);
                        break;
                    }
                case 3: e.Value = MacOf(d); break;
                case 4: e.Value = BrandOf(d); break;
                default: e.Value = InfoOf(it); break;
            }
        }

        void GridCellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex != 0 || e.RowIndex >= view.Count) return;
            e.PaintBackground(e.ClipBounds, true);
            Color c = ColorOf(view[e.RowIndex].Kind);
            string text = BadgeOf(view[e.RowIndex].Kind);
            Rectangle rect = new Rectangle(e.CellBounds.X + 6, e.CellBounds.Y + 5, e.CellBounds.Width - 12, e.CellBounds.Height - 10);
            using (GraphicsPath path = AppTheme.RoundRect(rect, 8))
            using (var bg = new SolidBrush(Color.FromArgb(48, c)))
            using (var fg = new SolidBrush(c))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.FillPath(bg, path);
                e.Graphics.DrawStringT(text, fBadge, fg, rect, sf);
            }
            e.Handled = true;
        }

        // =============================================================================================
        // Chi tiết một thiết bị: thông tin trước / sau
        // =============================================================================================
        void ShowDetail()
        {
            if (detailBox == null || gridDetail == null || lblDetailText == null) return;
            DeviceComparison it = null;
            if (grid.SelectedRows.Count > 0 && grid.SelectedRows[0].Index < view.Count) it = view[grid.SelectedRows[0].Index];
            detailBox.Visible = it != null && result != null;
            if (it == null) { Relayout(); return; }

            lblDetailTitle.Text = NameOf(it.Any) + "   —   " + BadgeOf(it.Kind);
            lblDetailTitle.ForeColor = ColorOf(it.Kind);
            gridDetail.Rows.Clear();
            DeviceInfo o = it.Old, n = it.New;
            AddDetail(it, "Tên thiết bị", o == null ? "—" : (Known(o.Hostname) ? o.Hostname.Trim() : "Không xác định"), n == null ? "—" : (Known(n.Hostname) ? n.Hostname.Trim() : "Không xác định"), "name");
            AddDetail(it, "Địa chỉ IP", o == null ? "—" : o.IpAddress, n == null ? "—" : n.IpAddress, "ip");
            AddDetail(it, "Địa chỉ MAC", o == null ? "—" : MacOf(o), n == null ? "—" : MacOf(n), "mac");
            AddDetail(it, "Nhà sản xuất", o == null ? "—" : BrandOf(o), n == null ? "—" : BrandOf(n), "brand");
            AddDetail(it, "Hệ điều hành", o == null ? "—" : (Known(o.OperatingSystem) ? o.OperatingSystem : "Không rõ"), n == null ? "—" : (Known(n.OperatingSystem) ? n.OperatingSystem : "Không rõ"), "os");
            AddDetail(it, "Trạng thái", o == null ? "—" : (SnapshotComparer.IsOnline(o.Status) ? "Online" : "Offline"), n == null ? "—" : (SnapshotComparer.IsOnline(n.Status) ? "Online" : "Offline"), "status");
            AddDetail(it, "Cổng đang mở", o == null ? "—" : PortsText(o), n == null ? "—" : PortsText(n), "ports");

            var sb = new StringBuilder();
            sb.Append(it.Summary);
            if (it.Note.Length > 0) sb.Append("\n\n").Append(it.Note);
            if (it.MatchBasis.Length > 0) sb.Append("\n\nCách nhận diện cùng thiết bị: ").Append(it.MatchBasis).Append('.');
            lblDetailText.Text = sb.ToString();
            Relayout();
        }

        static string PortsText(DeviceInfo d)
        {
            string p = d.OpenPorts ?? "";
            if (p.Length == 0 || p.IndexOf("Chưa kết nối", StringComparison.OrdinalIgnoreCase) >= 0) return "Chưa có dữ liệu";
            var set = SnapshotComparer.ParsePorts(p);
            return set.Count == 0 ? "Không có cổng mở" : string.Join(", ", set.Select(x => x.ToString()).ToArray());
        }

        void AddDetail(DeviceComparison it, string label, string a, string b, string key)
        {
            bool changed = it.Changes.Any(c => c.Key == key);
            int idx = gridDetail.Rows.Add(changed ? "●  " + label : label, a, b);
            if (changed)
                foreach (DataGridViewCell c in gridDetail.Rows[idx].Cells) { c.Style.ForeColor = CChanged; c.Style.Font = fBold; }
        }

        // =============================================================================================
        // Xuất CSV (dữ liệu xuất khớp đúng kết quả đang có; UTF-8 BOM)
        // =============================================================================================
        internal static string KindText(ChangeKind k)
        {
            switch (k)
            {
                case ChangeKind.New: return "Thiết bị mới";
                case ChangeKind.Missing: return "Không còn phát hiện";
                case ChangeKind.Changed: return "Có thay đổi";
                case ChangeKind.Unchanged: return "Không thay đổi";
                default: return "Chưa xác định";
            }
        }

        public static string BuildCsv(SnapshotComparison r, IEnumerable<DeviceComparison> items)
        {
            var sb = new StringBuilder();
            sb.Append("PhanLoai,TenThietBi,IPCu,IPMoi,MAC,NhaSanXuat,LanQuetCu,LanQuetMoi,CacThayDoi,DienGiai,GhiChu\r\n");
            foreach (DeviceComparison it in items)
            {
                string changes = string.Join("; ", it.Changes.Select(c => c.Label + ": " + c.OldValue + " -> " + c.NewValue).ToArray());
                DeviceInfo d = it.Any;
                string[] cells =
                {
                    KindText(it.Kind), NameOf(d), it.Old == null ? "" : it.Old.IpAddress, it.New == null ? "" : it.New.IpAddress,
                    MacOf(d), BrandOf(d), NiceTime(r.OldSnap.Timestamp), NiceTime(r.NewSnap.Timestamp), changes, it.Summary, it.Note
                };
                sb.Append(string.Join(",", cells.Select(c => AdminCsv.Q(c)).ToArray())).Append("\r\n");
            }
            return sb.ToString();
        }

        public static string BuildSummaryCsv(SnapshotComparison r)
        {
            var sb = new StringBuilder();
            sb.Append("ChiTieu,GiaTri\r\n");
            Action<string, object> row = (k, v) => sb.Append(AdminCsv.Q(Convert.ToString(k, CultureInfo.InvariantCulture))).Append(',').Append(AdminCsv.Q(Convert.ToString(v, CultureInfo.InvariantCulture))).Append("\r\n");
            row("Lần quét cũ", NiceTime(r.OldSnap.Timestamp) + " - " + r.OldTotal + " thiết bị - " + r.OldSnap.Subnet);
            row("Lần quét mới", NiceTime(r.NewSnap.Timestamp) + " - " + r.NewTotal + " thiết bị - " + r.NewSnap.Subnet);
            row("Thiết bị mới", r.NewCount);
            row("Không còn phát hiện", r.MissingCount);
            row("Có thay đổi", r.ChangedCount);
            row("Không thay đổi", r.UnchangedCount);
            row("Chưa xác định", r.UnmatchedCount);
            row("Kết luận", r.Conclusion);
            foreach (string w in r.Warnings) row("Cảnh báo", w);
            foreach (string o in r.Observations) row("Diễn giải", o);
            return sb.ToString();
        }

        void ExportKind(ChangeKind k, string tag)
        {
            if (result == null) return;
            ExportCsv(result.Items.Where(i => i.Kind == k).ToList(), tag);
        }

        void ExportCsv(List<DeviceComparison> items, string tag)
        {
            if (result == null) return;
            List<DeviceComparison> list = items ?? result.Items;
            if (list.Count == 0) { I18n.Box(FindForm(), "Không có dữ liệu để xuất.", "Xuất CSV", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            SaveCsv("Hachihi_SoSanh_" + tag + "_{0:yyyyMMdd_HHmmss}.csv", BuildCsv(result, list));
        }

        void ExportHtml()
        {
            if (result == null) return;
            try
            {
                using (var sfd = new SaveFileDialog { Filter = "Báo cáo HTML (*.html)|*.html", FileName = string.Format("Hachihi_SoSanh_{0:yyyyMMdd_HHmmss}.html", DateTime.Now) })
                {
                    if (sfd.ShowDialog(FindForm()) != DialogResult.OK) return;
                    File.WriteAllText(sfd.FileName, I18n.TranslateDoc(CompareHtml.Build(result)), new UTF8Encoding(true));
                    I18n.Box(FindForm(), "Đã xuất báo cáo HTML: " + sfd.FileName + "\nMở bằng trình duyệt; bấm \"In / Lưu PDF\" trong báo cáo nếu cần file PDF.", "Xuất báo cáo HTML", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("ComparePanel.ExportHtml", ex);
                I18n.Box(FindForm(), "Không ghi được file HTML (file đang mở hoặc không có quyền ghi). Hãy chọn vị trí khác.", "Xuất báo cáo HTML", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void ExportSummaryCsv()
        {
            if (result == null) return;
            SaveCsv("Hachihi_SoSanh_tong_quan_{0:yyyyMMdd_HHmmss}.csv", BuildSummaryCsv(result));
        }

        void SaveCsv(string nameFormat, string text)
        {
            try
            {
                using (var sfd = new SaveFileDialog { Filter = "CSV File (*.csv)|*.csv", FileName = string.Format(nameFormat, DateTime.Now) })
                {
                    if (sfd.ShowDialog(FindForm()) != DialogResult.OK) return;
                    File.WriteAllBytes(sfd.FileName, AdminCsv.ToBytesWithBom(I18n.TranslateDoc(text)));
                    I18n.Box(FindForm(), "Đã xuất file CSV thành công: " + sfd.FileName, "Xuất CSV", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("ComparePanel.SaveCsv", ex);
                I18n.Box(FindForm(), "Không ghi được file CSV (file đang mở hoặc không có quyền ghi). Hãy chọn vị trí khác.", "Xuất CSV", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // =============================================================================================
        // Điều khiển vẽ tay: thẻ thống kê và tab lọc
        // =============================================================================================
        class StatCard : Control
        {
            public string Title = "", Caption = "";
            public int Value;
            public Color Accent = Color.Gray;
            bool hot;

            public StatCard()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                Cursor = Cursors.Hand;
            }
            protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(AppTheme.Bg);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var r = new Rectangle(0, 0, Width - 1, Height - 1);
                using (GraphicsPath p = AppTheme.RoundRect(r, 10))
                {
                    using (var b = new SolidBrush(hot ? Color.FromArgb(36, 49, 70) : AppTheme.Panel)) g.FillPath(b, p);
                    using (var pen = new Pen(Color.FromArgb(hot ? 200 : 90, Accent))) g.DrawPath(pen, p);
                }
                using (var b = new SolidBrush(Accent)) g.FillRectangle(b, 0, 14, 4, Height - 28);
                using (var f = new Font("Segoe UI", 22f, FontStyle.Bold))
                using (var b = new SolidBrush(Accent)) g.DrawStringT(Value.ToString(), f, b, 14, 4);
                using (var f = new Font("Segoe UI", 9.5f, FontStyle.Bold))
                using (var b = new SolidBrush(Color.White)) g.DrawStringT(Title, f, b, 14, 44);
                using (var f = new Font("Segoe UI", 8f))
                using (var b = new SolidBrush(AppTheme.Muted))
                using (var sf = new StringFormat { Trimming = StringTrimming.EllipsisWord })   // phụ đề được xuống dòng (tối đa 2 dòng) thay vì bị cắt
                    g.DrawStringT(Caption, f, b, new RectangleF(14, 62, Width - 22, 32), sf);
            }
        }

        class Chip : Control
        {
            public Color Accent = Color.Gray;
            public int Count;
            bool selected, hot;
            public bool Selected { get { return selected; } set { selected = value; Invalidate(); } }

            public Chip()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                Cursor = Cursors.Hand;
            }

            string Label { get { return Text + "  " + Count; } }

            public int PreferredWidth
            {
                get
                {
                    using (Graphics g = CreateGraphics())
                    using (var f = new Font("Segoe UI", 9f, FontStyle.Bold))
                        return (int)g.MeasureStringT(Label, f).Width + 28;
                }
            }

            protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(AppTheme.Bg);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var r = new Rectangle(0, 0, Width - 1, Height - 1);
                using (GraphicsPath p = AppTheme.RoundRect(r, 14))
                {
                    using (var b = new SolidBrush(selected ? Color.FromArgb(60, Accent) : (hot ? AppTheme.PanelHover : AppTheme.Panel))) g.FillPath(b, p);
                    using (var pen = new Pen(selected ? Accent : AppTheme.Border, selected ? 1.6f : 1f)) g.DrawPath(pen, p);
                }
                using (var f = new Font("Segoe UI", 9f, FontStyle.Bold))
                using (var b = new SolidBrush(selected ? Color.White : AppTheme.Muted))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
                    g.DrawStringT(Label, f, b, new RectangleF(0, 0, Width, Height), sf);
            }
        }
    }
}
