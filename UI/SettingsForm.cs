// SettingsForm - Hop thoai cai dat: thong bao, Telegram, Webhook, khoi dong.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace HachihiNetworkScanner.UI
{
    class SettingsForm : Form
    {
        CheckBox chkToast, chkTg, chkWh, chkMonitor, chkOverview;
        TextBox txtToken, txtChat, txtUrl;
        Label lblResult;
        CheckBox chkDpi;
        Button btnTest, btnOui;
        Label lblOui;
        Panel host;                                   // vùng cuộn chứa toàn bộ cài đặt (cửa sổ nhỏ vẫn dùng được)
        TextBox txtSlackToken, txtSlackChannel;       // Slack Bot Token (che ký tự) + Channel ID: gửi kèm file CSV
        Button btnSlackShow, btnSlackSave, btnSlackTest, btnSlackClear;
        Label lblSlackStatus, lblSlackResult;
        ComboBox cmbLang;

        public SettingsForm()
        {
            Text = "Cài đặt";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = AppTheme.Bg; ForeColor = AppTheme.Text;
            Font = new Font("Segoe UI", 9.5f);
            int h = 62 + 1010;
            try { h = Math.Min(h, Screen.PrimaryScreen.WorkingArea.Height - 90); } catch { }
            ClientSize = new Size(640, Math.Max(420, h));

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 62, BackColor = AppTheme.Bg };
            Controls.Add(bottom);
            host = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = AppTheme.Bg };
            Controls.Add(host);
            host.BringToFront();

            int y = 16;
            Section("NGÔN NGỮ / LANGUAGE", ref y);
            cmbLang = new ComboBox { Left = 16, Top = y, Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbLang.Items.AddRange(new object[] { "Tiếng Việt", "English" });
            cmbLang.SelectedIndex = I18n.IsEn ? 1 : 0;
            host.Controls.Add(cmbLang);
            host.Controls.Add(new Label { Left = 226, Top = y + 3, Width = 380, Height = 22, ForeColor = AppTheme.Muted, Text = "Mặc định: Tiếng Việt. Đổi có hiệu lực ngay." });
            y += 40;
            Section("THÔNG BÁO", ref y);
            chkToast = Check("Hiện thông báo nổi ở góc màn hình khi có cảnh báo", AppSettings.GetBool("alert.toast", true), ref y);
            chkMonitor = Check("Cảnh báo khi \"Giám Sát IP\" mất kết nối / phục hồi", AppSettings.GetBool("alert.monitor", true), ref y);
            y += 6;

            Section("TELEGRAM (nhận cảnh báo trên điện thoại)", ref y);
            chkTg = Check("Gửi cảnh báo qua Telegram", AppSettings.GetBool("alert.tg.enabled", false), ref y);
            txtToken = Field("Bot Token", AppSettings.Get("alert.tg.token", ""), ref y);
            txtChat = Field("Chat ID", AppSettings.Get("alert.tg.chat", ""), ref y);
            Hint("Tạo bot bằng @BotFather để lấy Token; nhắn @userinfobot để lấy Chat ID của bạn (hoặc của nhóm).", ref y);
            y += 6;

            Section("WEBHOOK (Slack / Discord / Mattermost / Google Chat)", ref y);
            chkWh = Check("Gửi cảnh báo tới Webhook URL", AppSettings.GetBool("alert.wh.enabled", false), ref y);
            txtUrl = Field("Webhook URL", AppSettings.Get("alert.wh.url", ""), ref y);
            y += 6;

            BuildSlackFileGroup(ref y);

            Section("KHỞI ĐỘNG", ref y);
            chkOverview = Check("Mở ứng dụng ở trang Tổng quan", AppSettings.GetBool("ui.startOverview", true), ref y);
            chkDpi = Check("Màn hình độ phân giải cao: hiển thị sắc nét (thử nghiệm, cần khởi động lại)", AppSettings.GetBool("ui.dpiAware", false), ref y);
            y += 10;

            btnTest = Btn("Gửi báo cáo quản trị", 16, y, 176, AppTheme.Panel);
            btnTest.Click += OnTest;
            lblResult = new Label { Left = 202, Top = y + 2, Width = 402, Height = 64, ForeColor = AppTheme.Muted, Text = "" };
            host.Controls.Add(lblResult);
            y += 68;

            var note = new Label
            {
                Left = 16, Top = y, Width = 588, Height = 48, ForeColor = AppTheme.Dim, Font = new Font("Segoe UI", 8.5f),
                Text = "Token Telegram và Webhook URL được lưu dạng văn bản trong %AppData%\\HachihiNetworkScanner\\settings.ini của tài khoản Windows hiện tại. " +
                       "Riêng Slack Bot Token được mã hoá bằng Windows DPAPI (chỉ giải mã được trên đúng tài khoản Windows này)."
            };
            host.Controls.Add(note);
            y += 54;

            Section("DỮ LIỆU HÃNG SẢN XUẤT (OUI) & CHẨN ĐOÁN", ref y);
            btnOui = Btn("Cập nhật OUI", 16, y, 150, AppTheme.Panel);
            btnOui.Click += OnUpdateOui;
            lblOui = new Label { Left = 176, Top = y + 2, Width = 428, Height = 64, ForeColor = AppTheme.Muted, Text = HachihiNetworkScanner.Core.OuiUpdater.StatusText() };
            host.Controls.Add(lblOui);
            y += 70;

            Section("CẬP NHẬT PHẦN MỀM (GitHub Releases)", ref y);
            var btnUpd = Btn("Kiểm tra cập nhật", 16, y, 150, AppTheme.Blue);
            var lblUpd = new Label { Left = 176, Top = y + 2, Width = 428, Height = 36, ForeColor = AppTheme.Muted, Text = "Đang dùng " + HachihiNetworkScanner.Core.AppInfo.FullLabel + "." };
            host.Controls.Add(lblUpd);
            btnUpd.Click += delegate
            {
                btnUpd.Enabled = false;
                AppUpdater.RunInteractive(this, delegate(string s) { if (!IsDisposed) { lblUpd.Text = s; btnUpd.Enabled = true; } });
            };
            y += 42;
            var chkAuto = Check("Tự kiểm tra bản mới khi mở chương trình (chỉ báo, không tự cài)", AppSettings.GetBool("update.auto", true), ref y);
            chkAuto.CheckedChanged += delegate { AppSettings.SetBool("update.auto", chkAuto.Checked); };
            y += 6;

            var btnLog = Btn("Gửi log lỗi...", 16, y, 150, AppTheme.Panel);
            btnLog.Click += delegate { CrashReporter.SendLog(this, null); };
            var btnLogDir = Btn("Mở thư mục log", 176, y, 150, AppTheme.Panel);
            btnLogDir.Click += delegate
            {
                try { System.Diagnostics.Process.Start("explorer.exe", "\"" + HachihiNetworkScanner.Core.Logger.LogDirectory + "\""); } catch { }
            };
            var lblVer = new Label { Left = 340, Top = y + 7, Width = 264, Height = 22, ForeColor = AppTheme.Dim, TextAlign = ContentAlignment.MiddleRight,
                Text = HachihiNetworkScanner.Core.AppInfo.ProductName + " " + HachihiNetworkScanner.Core.AppInfo.FullLabel };
            host.Controls.Add(lblVer);
            y += 46;

            y += 10;
            host.AutoScrollMinSize = new Size(0, y);

            var ok = Btn("Lưu", 424, 14, 96, AppTheme.Blue, bottom);
            var cancel = Btn("Hủy", 528, 14, 96, AppTheme.Panel, bottom);
            ok.Click += delegate
            {
                string oldLang = I18n.Lang;
                if (!Save()) return;
                string newLang = cmbLang.SelectedIndex == 1 ? I18n.En : I18n.Vi;
                DialogResult = DialogResult.OK; Close();
                if (newLang != oldLang) I18n.Switch(newLang);   // đổi ngay, không cần khởi động lại
            };
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            AcceptButton = ok; CancelButton = cancel;
        }

        void OnUpdateOui(object sender, EventArgs e)
        {
            btnOui.Enabled = false;
            lblOui.ForeColor = AppTheme.Muted;
            lblOui.Text = "Đang tải danh sách hãng từ IEEE và GitHub (vài MB), vui lòng đợi...";
            Task.Run(() => HachihiNetworkScanner.Core.OuiUpdater.Update()).ContinueWith(t =>
            {
                if (IsDisposed) return;
                BeginInvoke((Action)(() =>
                {
                    btnOui.Enabled = true;
                    var r = t.Result;
                    lblOui.ForeColor = r.Success ? AppTheme.Muted : Color.IndianRed;
                    lblOui.Text = r.Success ? r.Message + "  " + HachihiNetworkScanner.Core.OuiUpdater.StatusText() : r.Message;
                }));
            });
        }

        void Section(string text, ref int y)
        {
            host.Controls.Add(new Label { Left = 16, Top = y, Width = 588, Height = 20, Text = text, ForeColor = AppTheme.Accent, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold) });
            y += 24;
        }

        CheckBox Check(string text, bool v, ref int y)
        {
            var c = new CheckBox { Left = 20, Top = y, Width = 580, Height = 24, Text = text, Checked = v, ForeColor = AppTheme.Text };
            host.Controls.Add(c); y += 28; return c;
        }

        TextBox Field(string label, string value, ref int y)
        {
            host.Controls.Add(new Label { Left = 40, Top = y + 4, Width = 100, Height = 20, Text = label, ForeColor = AppTheme.Muted });
            var t = new TextBox { Left = 144, Top = y, Width = 450, BackColor = AppTheme.Panel, ForeColor = AppTheme.Text, BorderStyle = BorderStyle.FixedSingle, Text = value };
            host.Controls.Add(t); y += 32; return t;
        }

        void Hint(string text, ref int y)
        {
            host.Controls.Add(new Label { Left = 40, Top = y, Width = 554, Height = 34, Text = text, ForeColor = AppTheme.Dim, Font = new Font("Segoe UI", 8.5f) });
            y += 36;
        }

        Button Btn(string text, int x, int y, int w, Color back, Control parent = null)
        {
            var b = new Button { Text = text, Left = x, Top = y, Width = w, Height = 34, FlatStyle = FlatStyle.Flat, BackColor = back, ForeColor = Color.White, Cursor = Cursors.Hand };
            b.FlatAppearance.BorderColor = AppTheme.Border;
            (parent ?? host).Controls.Add(b); return b;
        }

        bool Save()
        {
            // Slack Bot Token/Channel ID: chỉ ghi khi người dùng đã nhập/đổi; sai dạng thì không đóng hộp thoại để sửa
            if (SlackFieldsDirty())
            {
                string slackErr;
                if (!SaveSlack(out slackErr))
                {
                    I18n.Box(this, slackErr, "Slack - gửi file đính kèm", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
            }
            AppSettings.SetBool("alert.toast", chkToast.Checked);
            AppSettings.SetBool("alert.monitor", chkMonitor.Checked);
            AppSettings.SetBool("alert.tg.enabled", chkTg.Checked);
            bool dpiBefore = AppSettings.GetBool("ui.dpiAware", false);
            AppSettings.SetBool("ui.dpiAware", chkDpi.Checked);
            if (dpiBefore != chkDpi.Checked)
                I18n.Box(this, "Thiết lập hiển thị sẽ có hiệu lực sau khi khởi động lại ứng dụng.\n\nNếu giao diện bị lệch/chồng chữ, hãy tắt lại tuỳ chọn này.",
                    "Hiển thị", MessageBoxButtons.OK, MessageBoxIcon.Information);
            AppSettings.Set("alert.tg.token", txtToken.Text.Trim());
            AppSettings.Set("alert.tg.chat", txtChat.Text.Trim());
            AppSettings.SetBool("alert.wh.enabled", chkWh.Checked);
            AppSettings.Set("alert.wh.url", txtUrl.Text.Trim());
            AppSettings.SetBool("ui.startOverview", chkOverview.Checked);
            return true;
        }

        // ---------------- Slack: gửi file CSV đính kèm (tuỳ chọn, độc lập với Webhook và Telegram) ----------------
        void BuildSlackFileGroup(ref int y)
        {
            Section("CẤU HÌNH GỬI FILE ĐÍNH KÈM SLACK (không bắt buộc)", ref y);
            Hint("Chỉ nhập khi muốn gửi kèm file CSV. Chỉ dùng Webhook thì để trống. Bot cần scope files:write và phải được mời vào channel (/invite @tên-bot).", ref y);

            txtSlackToken = Field("Slack Bot Token", "", ref y);        // không bao giờ nạp lại token đã lưu lên màn hình
            txtSlackToken.Width = 366;
            txtSlackToken.UseSystemPasswordChar = true;
            btnSlackShow = Btn("Hiện", 516, y - 33, 78, AppTheme.Panel);
            btnSlackShow.Click += delegate
            {
                txtSlackToken.UseSystemPasswordChar = !txtSlackToken.UseSystemPasswordChar;
                btnSlackShow.Text = txtSlackToken.UseSystemPasswordChar ? "Hiện" : "Ẩn";
            };
            txtSlackChannel = Field("Slack Channel ID", SlackBot.Channel, ref y);
            txtSlackChannel.Width = 200;

            lblSlackStatus = new Label { Left = 40, Top = y, Width = 554, Height = 42, ForeColor = AppTheme.Muted };
            host.Controls.Add(lblSlackStatus);
            y += 44;

            btnSlackTest = Btn("Kiểm tra cấu hình", 40, y, 160, AppTheme.Panel);
            btnSlackSave = Btn("Lưu cấu hình", 208, y, 130, AppTheme.Blue);
            btnSlackClear = Btn("Xóa cấu hình", 346, y, 130, AppTheme.Panel);
            btnSlackTest.Click += OnSlackTest;
            btnSlackSave.Click += delegate
            {
                string err;
                if (SaveSlack(out err)) SetSlackResult("Đã lưu cấu hình Slack.", true);
                else SetSlackResult(err, false);
            };
            btnSlackClear.Click += OnSlackClear;
            y += 40;

            lblSlackResult = new Label { Left = 40, Top = y, Width = 554, Height = 52, ForeColor = AppTheme.Muted };
            host.Controls.Add(lblSlackResult);
            y += 58;
            UpdateSlackStatus();
        }

        bool SlackFieldsDirty()
        {
            return txtSlackToken.Text.Trim().Length > 0 || !string.Equals(txtSlackChannel.Text.Trim(), SlackBot.Channel, StringComparison.Ordinal);
        }

        void SetSlackResult(string text, bool good)
        {
            lblSlackResult.ForeColor = good ? AppTheme.Good : AppTheme.Bad;
            lblSlackResult.Text = text;
            UpdateSlackStatus();
        }

        void UpdateSlackStatus()
        {
            bool hasTok = SlackBot.GetToken().Length > 0, hasCh = SlackBot.Channel.Length > 0;
            if (hasTok && hasCh)
            {
                lblSlackStatus.ForeColor = AppTheme.Good;
                lblSlackStatus.Text = "ĐÃ CẤU HÌNH - token đã lưu (mã hoá), Channel " + SlackBot.Channel + ". Để trống ô token nếu muốn giữ token hiện tại. File CSV chỉ gửi kèm khi Webhook đang bật.";
            }
            else if (hasTok || hasCh)
            {
                lblSlackStatus.ForeColor = AppTheme.Amber;
                lblSlackStatus.Text = "CHƯA ĐỦ - còn thiếu " + (hasTok ? "Channel ID" : "Bot Token") + ". Chưa gửi file CSV.";
            }
            else
            {
                lblSlackStatus.ForeColor = AppTheme.Muted;
                lblSlackStatus.Text = "CHƯA CẤU HÌNH - chỉ gửi báo cáo văn bản qua Webhook.";
            }
        }

        /// <summary>Lưu Bot Token (mã hoá DPAPI) + Channel ID. Ô token để trống = giữ token đã lưu.</summary>
        bool SaveSlack(out string error)
        {
            error = null;
            string typed = txtSlackToken.Text.Trim(), ch = txtSlackChannel.Text.Trim();
            if (typed.Length > 0 && !SlackBot.IsValidTokenFormat(typed)) { error = "Bot Token không đúng dạng (phải bắt đầu bằng xoxb-...)."; return false; }
            if (ch.Length > 0 && !SlackBot.IsValidChannelFormat(ch)) { error = "Channel ID không đúng dạng (ví dụ C0123456789; không phải tên #channel)."; return false; }
            string token = typed.Length > 0 ? typed : SlackBot.GetToken();
            if (!SlackBot.Save(token, ch, out error)) return false;
            txtSlackToken.Text = "";                      // token đã lưu mã hoá, không giữ lại trên màn hình
            txtSlackToken.UseSystemPasswordChar = true; btnSlackShow.Text = "Hiện";
            UpdateSlackStatus();
            return true;
        }

        async void OnSlackTest(object sender, EventArgs e)
        {
            string token = txtSlackToken.Text.Trim(); if (token.Length == 0) token = SlackBot.GetToken();
            string ch = txtSlackChannel.Text.Trim();
            btnSlackTest.Enabled = false;
            lblSlackResult.ForeColor = AppTheme.Muted; lblSlackResult.Text = "Đang kiểm tra token, quyền files:write và channel...";
            try
            {
                SlackBot.TestResult r = await Task.Run(() => SlackBot.TestConfig(token, ch));
                if (IsDisposed) return;
                SetSlackResult(r.Message, r.Ok);
            }
            catch (Exception ex)
            {
                HachihiNetworkScanner.Core.Logger.LogWarning("SettingsForm.OnSlackTest", ex.GetType().Name);
                if (!IsDisposed) SetSlackResult("Không kiểm tra được cấu hình Slack.", false);
            }
            finally { if (!IsDisposed) btnSlackTest.Enabled = true; }
        }

        void OnSlackClear(object sender, EventArgs e)
        {
            if (I18n.Box(this, "Xóa Slack Bot Token và Channel ID đã lưu?\n\nWebhook và Telegram không bị ảnh hưởng; từ đó báo cáo chỉ gửi văn bản qua Webhook.",
                    "Xóa cấu hình Slack", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            SlackBot.Clear();
            txtSlackToken.Text = ""; txtSlackChannel.Text = "";
            SetSlackResult("Đã xóa cấu hình gửi file Slack.", true);
        }

        // "Gửi báo cáo quản trị": tự thu thập hiện trạng đang có trong ứng dụng, tổng hợp một báo cáo thống nhất
        // và gửi tới mọi kênh đang bật. Mạng chạy ở thread nền nên không khóa giao diện; kết quả hiện riêng từng kênh.
        async void OnTest(object sender, EventArgs e)
        {
            if (!Save()) return;
            if (!chkTg.Checked && !chkWh.Checked)
            {
                lblResult.ForeColor = AppTheme.Bad;
                lblResult.Text = "Chưa bật kênh nào (Telegram / Slack-Webhook). Hãy tick chọn kênh cần gửi rồi bấm lại.";
                return;
            }

            btnTest.Enabled = false;
            lblResult.ForeColor = AppTheme.Muted;
            lblResult.Text = "Đang thu thập dữ liệu hiện trạng...";
            try
            {
                AdminSnapshot snap = AlertService.CaptureSnapshot();   // chạy trên UI thread, chỉ sao chép dữ liệu nên rất nhanh
                lblResult.Text = "Đang gửi báo cáo...";
                List<AdminSendResult> results = await AlertService.SendAdminSummaryAsync(snap);
                if (IsDisposed) return;

                bool anyFail = results.Any(r => !r.Ok);
                lblResult.ForeColor = anyFail ? AppTheme.Bad : AppTheme.Good;
                lblResult.Text = results.Count == 0
                    ? "Chưa bật kênh nào (Telegram / Slack-Webhook)."
                    : string.Join("\n", results.Select(r => r.Channel + ": " + r.Message).ToArray());
                btnTest.Text = anyFail ? "Gửi lại báo cáo" : "Gửi báo cáo quản trị";   // thất bại -> cho phép gửi lại
            }
            catch (Exception ex)
            {
                HachihiNetworkScanner.Core.Logger.LogError("SettingsForm.OnTest", ex);
                if (!IsDisposed)
                {
                    lblResult.ForeColor = AppTheme.Bad;
                    lblResult.Text = "LỖI - không gửi được báo cáo: " + ex.Message;
                    btnTest.Text = "Gửi lại báo cáo";
                }
            }
            finally
            {
                if (!IsDisposed) btnTest.Enabled = true;
            }
        }
    }
}
