// SavedWifiPanel - Tab "WIFI DA LUU": liet ke cac mang WiFi da luu trong may + mat khau (neu duoc phep),
// tim kiem, sao chep, xuat CSV / Excel. Chi doc du lieu tren CHINH may nay qua WLAN API cua Windows.
// C# 5, .NET Framework 4.5+.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using WifiPro;

namespace HachihiNetworkScanner.UI
{
    class SavedWifiPanel : UserControl
    {
        const string Mask = "●●●●●●●●";

        readonly ListView lv;
        readonly Panel banner;
        readonly Label lblBanner, lblStatus;
        readonly Button btnRefresh, btnShow, btnCopy, btnCsv, btnXlsx, btnAdmin;
        readonly TextBox txtFilter;
        readonly System.Windows.Forms.Timer clipTimer = new System.Windows.Forms.Timer { Interval = 30000 };
        List<SavedProfile> all = new List<SavedProfile>();
        bool showPw, loaded, loading;
        string clipText;

        public SavedWifiPanel()
        {
            BackColor = AppTheme.Bg; ForeColor = AppTheme.Text;
            Font = new Font("Segoe UI", 9f);

            lblStatus = new Label
            {
                Dock = DockStyle.Bottom, Height = 26, TextAlign = ContentAlignment.MiddleLeft, BackColor = AppTheme.Panel,
                ForeColor = AppTheme.Muted, Padding = new Padding(8, 0, 0, 0), Text = "Mở tab này để đọc danh sách WiFi đã lưu."
            };

            lv = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = true, HideSelection = false,
                OwnerDraw = true, BorderStyle = BorderStyle.None, BackColor = AppTheme.Bg, ForeColor = AppTheme.Text,
                Font = new Font("Segoe UI", 10f)
            };
            string[] cols = { "#", "Tên mạng (SSID)", "Mật khẩu", "Bảo mật", "Mã hóa", "Kết nối", "SSID ẩn", "Phạm vi", "Đang dùng" };
            int[] w = { 44, 230, 230, 140, 100, 80, 70, 130, 90 };
            for (int i = 0; i < cols.Length; i++) lv.Columns.Add(cols[i], w[i]);
            lv.DrawColumnHeader += (s, e) =>
            {
                using (var b = new SolidBrush(AppTheme.Panel)) e.Graphics.FillRectangle(b, e.Bounds);
                using (var p = new Pen(AppTheme.Border)) e.Graphics.DrawRectangle(p, e.Bounds.X, e.Bounds.Y, e.Bounds.Width - 1, e.Bounds.Height - 1);
                I18n.DrawText(e.Graphics, e.Header.Text, lv.Font, e.Bounds, AppTheme.Muted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            };
            lv.DrawItem += (s, e) => { e.DrawDefault = true; };
            lv.DrawSubItem += (s, e) => { e.DrawDefault = true; };
            lv.DoubleClick += (s, e) => CopyPassword();

            var menu = new ContextMenuStrip();
            menu.Items.Add("Sao chép mật khẩu", null, (s, e) => CopyPassword());
            menu.Items.Add("Sao chép tên mạng", null, (s, e) => CopySsid());
            lv.ContextMenuStrip = menu;

            // ---- banner quyen Admin ----
            lblBanner = new Label
            {
                Left = 14, Top = 8, Height = 40, Width = 600, ForeColor = Color.FromArgb(253, 230, 138),
                TextAlign = ContentAlignment.MiddleLeft, Text = ""
            };
            btnAdmin = MakeButton("Chạy lại với quyền Admin", 0, 8, 210, AppTheme.Amber);
            btnAdmin.ForeColor = Color.FromArgb(30, 20, 0);
            btnAdmin.Click += (s, e) => Elevate();
            banner = new Panel { Dock = DockStyle.Top, Height = 56, BackColor = Color.FromArgb(58, 45, 12), Visible = false };
            banner.Controls.Add(lblBanner);
            banner.Controls.Add(btnAdmin);
            banner.Resize += (s, e) =>
            {
                btnAdmin.Left = banner.Width - btnAdmin.Width - 14;
                lblBanner.Width = Math.Max(100, btnAdmin.Left - 24);
            };

            // ---- thanh cong cu ----
            btnRefresh = MakeButton("Làm mới", 14, 10, 110, AppTheme.Panel, "refresh");
            btnRefresh.Click += (s, e) => LoadAsync();
            btnShow = MakeButton("Hiện mật khẩu", 132, 10, 150, AppTheme.Panel, "shield");
            btnShow.Click += (s, e) => { showPw = !showPw; btnShow.Text = showPw ? "Ẩn mật khẩu" : "Hiện mật khẩu"; Fill(); };
            btnCopy = MakeButton("Sao chép MK", 290, 10, 130, AppTheme.Panel);
            btnCopy.Click += (s, e) => CopyPassword();
            btnCsv = MakeButton("Xuất CSV", 428, 10, 110, AppTheme.Blue, "report");
            btnCsv.Click += (s, e) => Export(false);
            btnXlsx = MakeButton("Xuất Excel", 546, 10, 120, AppTheme.Good, "report");
            btnXlsx.Click += (s, e) => Export(true);
            var lblF = new Label { Text = "Tìm:", AutoSize = true, Left = 684, Top = 18, ForeColor = AppTheme.Muted };
            txtFilter = new TextBox { Left = 722, Top = 14, Width = 180, BackColor = AppTheme.Bg, ForeColor = AppTheme.Text, BorderStyle = BorderStyle.FixedSingle };
            txtFilter.TextChanged += (s, e) => Fill();
            var bar = new Panel { Dock = DockStyle.Top, Height = 54, BackColor = AppTheme.Panel };
            bar.Controls.AddRange(new Control[] { btnRefresh, btnShow, btnCopy, btnCsv, btnXlsx, lblF, txtFilter });

            Controls.Add(lv);
            Controls.Add(lblStatus);
            Controls.Add(banner);
            Controls.Add(bar);

            clipTimer.Tick += delegate
            {
                clipTimer.Stop();
                try { if (clipText != null && Clipboard.ContainsText() && Clipboard.GetText() == clipText) Clipboard.Clear(); } catch { }
                clipText = null;
            };
            // chi doc mat khau khi nguoi dung mo tab lan dau
            VisibleChanged += delegate { if (Visible && !loaded && !loading) LoadAsync(); };
        }

        Button MakeButton(string text, int x, int y, int w, Color back) { return MakeButton(text, x, y, w, back, null); }

        Button MakeButton(string text, int x, int y, int w, Color back, string icon)
        {
            var b = new Button
            {
                Text = text, Left = x, Top = y, Width = w, Height = 34, FlatStyle = FlatStyle.Flat, BackColor = back,
                ForeColor = Color.White, Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = AppTheme.Border;
            if (icon != null)
            {
                b.Image = Icons.ToBitmap(icon, 16, Color.White);
                b.ImageAlign = ContentAlignment.MiddleLeft;
                b.TextAlign = ContentAlignment.MiddleCenter;
                b.Padding = new Padding(6, 0, 0, 0);
            }
            return b;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { clipTimer.Stop(); clipTimer.Dispose(); }
            base.Dispose(disposing);
        }

        public static bool IsAdmin()
        {
            try { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }
            catch { return false; }
        }

        void Elevate()
        {
            if (I18n.Box("Ứng dụng sẽ khởi động lại với quyền Administrator (Windows sẽ hỏi xác nhận UAC).\nTiếp tục?",
                "Quyền Administrator", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try
            {
                var psi = new ProcessStartInfo(Application.ExecutablePath) { UseShellExecute = true, Verb = "runas" };
                Process.Start(psi);
                Application.Exit();
            }
            catch { /* nguoi dung huy UAC */ }
        }

        // =====================================================================
        //  NAP DU LIEU
        // =====================================================================
        async void LoadAsync()
        {
            if (loading) return;
            loading = true;
            btnRefresh.Enabled = false;
            lblStatus.ForeColor = AppTheme.Muted;
            lblStatus.Text = "Đang đọc danh sách WiFi đã lưu...";
            try
            {
                List<SavedProfile> res = await Task.Run(() => ReadProfiles());
                if (IsDisposed) return;
                all = res;
                loaded = true;
                Fill();
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                lblStatus.ForeColor = AppTheme.Bad;
                lblStatus.Text = "Lỗi: " + ex.Message;
            }
            finally
            {
                loading = false;
                if (!IsDisposed) btnRefresh.Enabled = true;
            }
        }

        static List<SavedProfile> ReadProfiles()
        {
            var result = new List<SavedProfile>();
            using (var c = new WlanClient())
            {
                var ifs = c.GetInterfaces();
                if (ifs.Count == 0) throw new Exception("Máy này không có card WiFi.");
                foreach (var i in ifs)
                    foreach (var p in c.GetSavedProfiles(i))
                        if (!result.Any(x => x.Name == p.Name && x.Scope == p.Scope)) result.Add(p);
            }
            return result.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        string PwText(SavedProfile p, bool reveal)
        {
            if (p.Password != null) return reveal ? p.Password : Mask;
            if (p.IsOpen) return "(mạng mở - không có mật khẩu)";
            if (p.IsEnterprise) return "(802.1X - dùng tài khoản)";
            if (p.KeyDenied) return "(cần quyền Admin)";
            return "(không đọc được)";
        }

        List<SavedProfile> Filtered()
        {
            string f = txtFilter.Text.Trim().ToLowerInvariant();
            return all.Where(p => f.Length == 0 || p.Name.ToLowerInvariant().Contains(f) || p.Ssid.ToLowerInvariant().Contains(f)).ToList();
        }

        void Fill()
        {
            var view = Filtered();
            string cur = WifiContext.Connected ? WifiContext.Ssid : null;
            lv.BeginUpdate();
            lv.Items.Clear();
            int n = 0;
            foreach (var p in view)
            {
                n++;
                var it = new ListViewItem(n.ToString()) { Tag = p };
                it.SubItems.Add(p.Ssid);
                it.SubItems.Add(PwText(p, showPw));
                it.SubItems.Add(p.Auth);
                it.SubItems.Add(p.Encryption);
                it.SubItems.Add(p.Connection);
                it.SubItems.Add(p.Hidden ? "Có" : "");
                it.SubItems.Add(p.Scope);
                bool now = cur != null && string.Equals(cur, p.Ssid, StringComparison.Ordinal);
                it.SubItems.Add(now ? "★ Đang dùng" : "");
                if (now) it.ForeColor = AppTheme.Accent;
                else if (p.Password == null && !p.IsOpen && !p.IsEnterprise) it.ForeColor = AppTheme.Muted;
                lv.Items.Add(it);
            }
            lv.EndUpdate();

            int withPw = all.Count(p => p.Password != null);
            bool denied = all.Any(p => p.KeyDenied);
            lblStatus.ForeColor = AppTheme.Muted;
            lblStatus.Text = all.Count + " mạng đã lưu  ·  " + withPw + " có mật khẩu đọc được"
                + (view.Count != all.Count ? "  ·  đang lọc " + view.Count : "") + "  ·  Nhấp đúp một dòng để sao chép mật khẩu.";

            banner.Visible = denied && !IsAdmin();
            if (banner.Visible)
            {
                lblBanner.Text = "Windows không cho đọc mật khẩu vì ứng dụng chưa chạy bằng quyền Administrator. "
                    + "Bấm nút bên phải để khởi động lại với quyền Admin.";
                banner.PerformLayout();
                btnAdmin.Left = banner.Width - btnAdmin.Width - 14;
                lblBanner.Width = Math.Max(100, btnAdmin.Left - 24);
            }
        }

        // =====================================================================
        //  SAO CHEP / XUAT
        // =====================================================================
        List<SavedProfile> Selected()
        {
            return lv.SelectedItems.Cast<ListViewItem>().Select(i => i.Tag as SavedProfile).Where(p => p != null).ToList();
        }

        void CopyPassword()
        {
            var sel = Selected();
            if (sel.Count == 0) { lblStatus.Text = "Chọn một mạng trước."; return; }
            var p = sel[0];
            if (p.Password == null) { lblStatus.ForeColor = AppTheme.Amber; lblStatus.Text = "Mạng \"" + p.Ssid + "\" không có mật khẩu đọc được."; return; }
            SetClip(p.Password);
            lblStatus.ForeColor = AppTheme.Good;
            lblStatus.Text = "Đã sao chép mật khẩu của \"" + p.Ssid + "\" (tự xóa khỏi clipboard sau 30 giây).";
        }

        void CopySsid()
        {
            var sel = Selected();
            if (sel.Count == 0) return;
            try { Clipboard.SetText(sel[0].Ssid); lblStatus.ForeColor = AppTheme.Good; lblStatus.Text = "Đã sao chép tên mạng."; } catch { }
        }

        void SetClip(string text)
        {
            try
            {
                Clipboard.SetText(text);
                clipText = text;
                clipTimer.Stop(); clipTimer.Start();
            }
            catch { }
        }

        static string Csv(string v, bool guardFormula)
        {
            v = v ?? "";
            // chong "CSV injection": Excel coi o bat dau bang = + - @ la cong thuc (khong ap dung cho cot mat khau de giu dung gia tri)
            if (guardFormula && v.Length > 0 && "=+-@".IndexOf(v[0]) >= 0) v = "'" + v;
            if (v.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0) v = "\"" + v.Replace("\"", "\"\"") + "\"";
            return v;
        }

        void Export(bool xlsx)
        {
            var list = Filtered();
            if (list.Count == 0) { I18n.Box("Chưa có dữ liệu để xuất. Bấm \"Làm mới\" trước.", "WiFi đã lưu"); return; }

            bool withPw = true;
            if (list.Any(p => p.Password != null))
            {
                var dr = I18n.Box(
                    "File xuất ra sẽ chứa MẬT KHẨU WiFi dưới dạng văn bản thường.\nHãy lưu ở nơi an toàn và không gửi cho người lạ.\n\n" +
                    "Yes  = Xuất KÈM mật khẩu\nNo   = Xuất KHÔNG kèm mật khẩu\nCancel = Hủy",
                    "Xuất danh sách WiFi", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
                if (dr == DialogResult.Cancel) return;
                withPw = dr == DialogResult.Yes;
            }

            string ext = xlsx ? "xlsx" : "csv";
            using (var dlg = new SaveFileDialog
            {
                Filter = xlsx ? "Excel (*.xlsx)|*.xlsx" : "CSV (*.csv)|*.csv",
                FileName = "wifi_da_luu_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + "." + ext
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    string[] headers = { "STT", "Tên mạng (SSID)", "Mật khẩu", "Bảo mật", "Mã hóa", "Kiểu kết nối", "SSID ẩn", "Phạm vi", "Máy tính" };
                    var rows = new List<string[]>();
                    int n = 0;
                    foreach (var p in list)
                    {
                        n++;
                        rows.Add(new[] {
                            n.ToString(), p.Ssid, withPw ? (p.Password ?? PwText(p, true)) : "(không xuất)",
                            p.Auth, p.Encryption, p.Connection, p.Hidden ? "Có" : "Không", p.Scope, Environment.MachineName });
                    }
                    if (xlsx)
                        SimpleXlsx.Write(dlg.FileName, "WiFi đã lưu", headers, rows, new double[] { 6, 32, 30, 20, 14, 14, 10, 20, 20 }, new[] { 0 });
                    else
                    {
                        var sb = new StringBuilder();
                        sb.AppendLine(string.Join(",", headers.Select(h => Csv(h, false)).ToArray()));
                        foreach (var r in rows)
                            sb.AppendLine(string.Join(",", r.Select((v, i) => Csv(v, i != 2)).ToArray()));
                        File.WriteAllText(dlg.FileName, I18n.TranslateDoc(sb.ToString()), new UTF8Encoding(true)); // BOM de Excel doc dung tieng Viet
                    }
                    lblStatus.ForeColor = AppTheme.Good;
                    lblStatus.Text = "Đã xuất " + list.Count + " mạng" + (withPw ? " (kèm mật khẩu)" : " (không kèm mật khẩu)") + ": " + dlg.FileName;
                }
                catch (Exception ex) { I18n.Box(ex.Message, "WiFi đã lưu", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }
    }
}
