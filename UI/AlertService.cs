// AlertService - Trung tam canh bao: luu lich su, hien toast, gui Telegram / Webhook, danh dau badge tren menu.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using HachihiNetworkScanner.Core;
using HachihiNetworkScanner.Models;

namespace HachihiNetworkScanner.UI
{
    enum AlertLevel { Info, Success, Warning, Critical }

    class AlertItem
    {
        public DateTime Time;
        public AlertLevel Level;
        public string Title, Message, Source;
    }

    // ---- Báo cáo quản trị (Smart Admin Notification) ----
    // Dữ liệu hiện trạng do MainForm cung cấp. Là BẢN SAO nên an toàn để đọc ở thread nền khi đang quét/giám sát.
    class AdminSnapshot
    {
        public string MachineName = Environment.MachineName;
        public string AppVersion = HachihiNetworkScanner.Core.AppInfo.FullLabel;
        public DateTime ReportTime = DateTime.Now;

        public List<DeviceInfo> Devices = new List<DeviceInfo>();   // rỗng = chưa có dữ liệu quét LAN
        public bool ScanRunning;
        public string Subnet = "";
        public DateTime? LastScanCompleted;
        public bool LastScanStopped;                // quét bị người dùng dừng giữa chừng -> dữ liệu chưa đầy đủ

        public bool HasSecurityData;                // điểm/số rủi ro lấy từ KPI đang hiển thị trong ứng dụng
        public int SecurityScore, SecurityRisks;

        public bool RogueEvaluated;                 // true = đã có danh sách chuẩn và đã đối chiếu
        public List<RogueFinding> Rogue = new List<RogueFinding>();

        public bool MonitorOn;
        public string MonitorTarget = "";
        public bool MonitorHasTick;
        public int MonitorFails;
    }

    // Kết quả gửi của từng kênh
    class AdminSendResult
    {
        public string Channel;
        public bool Ok;
        public int Parts;        // số tin đã gửi thành công
        public string Message;   // mô tả ngắn, không chứa Token/Webhook URL
    }

    static class AlertService
    {
        static readonly List<AlertItem> history = new List<AlertItem>();
        static readonly Dictionary<string, DateTime> lastByKey = new Dictionary<string, DateTime>();

        public static Control Owner;                       // control de marshal ve UI thread
        public static Action<string, bool> BadgeSetter;    // (source, bat/tat) -> chấm đỏ trên menu
        public static event Action Changed;

        public static List<AlertItem> History
        {
            get { lock (history) return history.ToList(); }
        }

        public static int CountSince(TimeSpan span)
        {
            DateTime from = DateTime.Now - span;
            lock (history) return history.Count(a => a.Time >= from && (a.Level == AlertLevel.Warning || a.Level == AlertLevel.Critical));
        }

        // key: chong lap (cung key chi bao 1 lan trong cooldownSec)
        public static void Raise(AlertLevel level, string title, string message, string source, string key, int cooldownSec)
        {
            if (key != null)
            {
                lock (lastByKey)
                {
                    DateTime t;
                    if (lastByKey.TryGetValue(key, out t) && (DateTime.Now - t).TotalSeconds < cooldownSec) return;
                    lastByKey[key] = DateTime.Now;
                }
            }
            var item = new AlertItem { Time = DateTime.Now, Level = level, Title = title, Message = message, Source = source };
            lock (history)
            {
                history.Add(item);
                if (history.Count > 300) history.RemoveAt(0);
            }

            Action ui = delegate
            {
                if (AppSettings.GetBool("alert.toast", true)) ToastForm.Show(level, title, message);
                if (BadgeSetter != null && source != null && (level == AlertLevel.Warning || level == AlertLevel.Critical))
                    BadgeSetter(source, true);
                if (Changed != null) Changed();
            };
            Post(ui);

            if (level != AlertLevel.Info) SendRemoteAsync(item);
        }

        public static void Raise(AlertLevel level, string title, string message, string source)
        {
            Raise(level, title, message, source, null, 0);
        }

        static void Post(Action a)
        {
            try
            {
                if (Owner != null && Owner.IsHandleCreated && !Owner.IsDisposed)
                {
                    if (Owner.InvokeRequired) Owner.BeginInvoke(a); else a();
                }
            }
            catch { }
        }

        // ---------- gui Telegram / webhook ----------
        static string Prefix(AlertLevel l)
        {
            switch (l)
            {
                case AlertLevel.Critical: return "[NGHIEM TRONG] ";
                case AlertLevel.Warning: return "[CANH BAO] ";
                case AlertLevel.Success: return "[OK] ";
                default: return "";
            }
        }

        static void SendRemoteAsync(AlertItem a)
        {
            bool tg = AppSettings.GetBool("alert.tg.enabled", false);
            bool wh = AppSettings.GetBool("alert.wh.enabled", false);
            if (!tg && !wh) return;
            string text = I18n.T(Prefix(a.Level) + a.Title + "\n" + a.Message) + "\n" + Environment.MachineName + " - " + a.Time.ToString("dd/MM/yyyy HH:mm:ss");
            Task.Run(() =>
            {
                try { if (tg) SendTelegram(text); } catch { }
                try { if (wh) SendWebhook(text); } catch { }
            });
        }

        static void EnsureTls()
        {
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072 | (SecurityProtocolType)768; } catch { }
        }

        static void SendTelegram(string text)
        {
            EnsureTls();
            string token = AppSettings.Get("alert.tg.token", "").Trim();
            string chat = AppSettings.Get("alert.tg.chat", "").Trim();
            if (token.Length == 0 || chat.Length == 0) throw new Exception("Chưa nhập Bot Token / Chat ID.");
            string url = "https://api.telegram.org/bot" + token + "/sendMessage";
            string body = "chat_id=" + Uri.EscapeDataString(chat) + "&text=" + Uri.EscapeDataString(text);
            Post(url, body, "application/x-www-form-urlencoded");
        }

        static void SendWebhook(string text)
        {
            EnsureTls();
            string url = AppSettings.Get("alert.wh.url", "").Trim();
            if (url.Length == 0) throw new Exception("Chưa nhập Webhook URL.");
            string esc = text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", "\\n");
            // 'text' cho Slack/Mattermost/Google Chat, 'content' cho Discord
            Post(url, "{\"text\":\"" + esc + "\",\"content\":\"" + esc + "\"}", "application/json");
        }

        static void Post(string url, string body, string contentType)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "POST";
            req.ContentType = contentType;
            req.Timeout = 10000;
            byte[] bytes = Encoding.UTF8.GetBytes(body);
            req.ContentLength = bytes.Length;
            using (var s = req.GetRequestStream()) s.Write(bytes, 0, bytes.Length);
            using (var resp = (HttpWebResponse)req.GetResponse()) { }
        }


        // ================= BÁO CÁO QUẢN TRỊ (gửi theo yêu cầu, KHÔNG đi qua Raise nên không tạo cảnh báo giả) =================
        public static Func<AdminSnapshot> SnapshotProvider;   // MainForm gán

        /// <summary>Lấy snapshot hiện trạng. Luôn gọi provider trên UI thread để đọc danh sách thiết bị an toàn.</summary>
        public static AdminSnapshot CaptureSnapshot()
        {
            AdminSnapshot snap = null;
            try
            {
                Func<AdminSnapshot> p = SnapshotProvider;
                if (p != null)
                {
                    if (Owner != null && Owner.IsHandleCreated && !Owner.IsDisposed && Owner.InvokeRequired)
                        snap = (AdminSnapshot)Owner.Invoke(p);
                    else
                        snap = p();
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("AlertService.CaptureSnapshot", ex);
            }
            return snap ?? new AdminSnapshot();
        }

        static void L(StringBuilder sb, string s) { sb.Append(s).Append('\n'); }

        static bool IsOnlineStatus(string status)
        {
            // Cùng quy tắc với UpdateKpiMetrics để số liệu khớp với thẻ KPI trên màn hình
            return !string.IsNullOrEmpty(status) &&
                   (status.StartsWith("Online", StringComparison.OrdinalIgnoreCase) || status.Contains("Trực tuyến") ||
                    (!status.Contains("Offline") && !status.Contains("Mất mạng")));
        }

        static string ClassifyForReport(DeviceInfo d)
        {
            string t = (d.DeviceType ?? "").ToLowerInvariant();
            if (t.Contains("router") || t.Contains("gateway") || t.Contains("switch") || t.Contains("access point")) return "net";
            if (t.Contains("camera") || t.Contains("nvr") || t.Contains("dvr") || t.Contains("hikvision") || t.Contains("dahua")) return "cam";
            if (t.Contains("điện thoại") || t.Contains("bảng")) return "other";
            if (t.Contains("windows") || t.Contains("pc") || t.Contains("máy tính") || t.Contains("laptop") || t.Contains("macbook") || t.Contains("server")) return "pc";
            return "other";
        }

        static bool IsUnidentified(DeviceInfo d)
        {
            string brand = d.Brand ?? "";
            string t = (d.DeviceType ?? "").ToLowerInvariant();
            return brand.Length == 0 || brand == "Không rõ" || t.Contains("chưa rõ") || t.Contains("mac ngẫu nhiên");
        }

        internal static string PortLabel(int p)
        {
            switch (p)
            {
                case 21: return "FTP (21)";
                case 23: return "Telnet (23)";
                case 445: return "SMB (445)";
                case 3389: return "RDP (3389)";
                case 5900: return "VNC (5900)";
                default: return "Cổng " + p;
            }
        }

        internal static readonly int[] NotablePorts = { 21, 23, 445, 3389, 5900 };

        static string ChannelStatus(bool enabled, bool configured)
        {
            if (!enabled) return "chưa bật";
            return configured ? "đã bật, đã cấu hình" : "đã bật nhưng chưa nhập đủ thông tin";
        }

        /// <summary>
        /// Tạo nội dung báo cáo (văn bản thuần, dùng chung cho Telegram và Slack/Webhook).
        /// Chỉ dùng dữ liệu thật trong snapshot; mục nào chưa có dữ liệu thì ghi rõ "chưa có dữ liệu", không tự tạo số liệu.
        /// </summary>
        public static string BuildAdminSummary(AdminSnapshot s)
        {
            if (s == null) s = new AdminSnapshot();
            CultureInfo ci = CultureInfo.InvariantCulture;
            List<DeviceInfo> devs = s.Devices ?? new List<DeviceInfo>();
            bool hasLan = devs.Count > 0;
            var sb = new StringBuilder();

            L(sb, "HACHIHI NETWORK SCANNER");
            L(sb, "Báo cáo thủ công");
            L(sb, "");
            L(sb, "BÁO CÁO HIỆN TRẠNG HỆ THỐNG");
            L(sb, "Máy tính: " + s.MachineName + " · " + s.AppVersion + " · " + s.ReportTime.ToString("dd/MM/yyyy HH:mm", ci));
            L(sb, "");

            // 1. LAN
            L(sb, "1. THÔNG TIN QUÉT LAN");
            if (!hasLan)
            {
                if (s.ScanRunning)
                    L(sb, "Đang quét LAN, chưa có thiết bị nào được ghi nhận.");
                else if (s.LastScanCompleted.HasValue)
                    L(sb, "Lần quét gần nhất lúc " + s.LastScanCompleted.Value.ToString("HH:mm dd/MM", ci) + " không ghi nhận thiết bị nào.");
                else
                    L(sb, "Chưa có dữ liệu quét LAN. Vui lòng thực hiện quét để có báo cáo thiết bị mạng chi tiết.");
            }
            else
            {
                int online = 0, offline = 0, net = 0, cam = 0, pc = 0, other = 0, unknown = 0;
                foreach (DeviceInfo d in devs)
                {
                    if (IsOnlineStatus(d.Status)) online++; else offline++;
                    string c = ClassifyForReport(d);
                    if (c == "net") net++; else if (c == "cam") cam++; else if (c == "pc") pc++; else other++;
                    if (IsUnidentified(d)) unknown++;
                }

                L(sb, "- Dải mạng: " + (string.IsNullOrEmpty(s.Subnet) ? "không rõ" : s.Subnet));
                if (s.ScanRunning) L(sb, "- Trạng thái: ĐANG QUÉT, số liệu có thể chưa đầy đủ");
                L(sb, "- Lần quét gần nhất: " + (s.LastScanCompleted.HasValue ? s.LastScanCompleted.Value.ToString("HH:mm dd/MM", ci) : "chưa hoàn tất") +
                    (s.LastScanStopped ? " (đã dừng giữa chừng, dữ liệu chưa đầy đủ)" : ""));
                L(sb, "- Tổng thiết bị: " + devs.Count);
                L(sb, "- Online: " + online);
                L(sb, "- Offline: " + offline);
                L(sb, "");

                // 2. Phân loại
                L(sb, "2. PHÂN LOẠI THIẾT BỊ");
                L(sb, "- Router/Switch: " + net);
                L(sb, "- Camera/NVR: " + cam);
                L(sb, "- Máy tính: " + pc);
                L(sb, "- Khác: " + other);
                L(sb, "- Chưa xác định hãng/loại: " + unknown);
                L(sb, "");

                // 3. Phát hiện bất thường + cổng đáng chú ý
                L(sb, "3. PHÁT HIỆN");
                if (s.RogueEvaluated)
                {
                    List<RogueFinding> rogue = s.Rogue ?? new List<RogueFinding>();
                    int crit = rogue.Count(x => x.Severity == "CRITICAL");
                    int warn = rogue.Count(x => x.Severity == "WARNING");
                    int info = rogue.Count(x => x.Severity == "INFO");
                    if (rogue.Count == 0)
                        L(sb, "- Thiết bị lạ: không có (so với danh sách chuẩn)");
                    else
                    {
                        L(sb, "- Thiết bị lạ: " + (crit + warn) + (info > 0 ? " (+" + info + " MAC ngẫu nhiên chưa duyệt)" : ""));
                        foreach (RogueFinding f in rogue.Where(x => x.Severity != "INFO").Take(5))
                            L(sb, "  · " + f.Device.IpAddress + " (" + (f.Device.Brand ?? "") + ") - " +
                                (f.Kind == RogueKind.GatewayChanged ? "gateway đổi MAC" : "chưa có trong danh sách chuẩn"));
                    }
                }
                else
                {
                    L(sb, "- Thiết bị lạ: chưa có danh sách thiết bị chuẩn nên chưa thể xác định");
                }

                var byPort = new Dictionary<int, List<string>>();
                foreach (DeviceInfo d in devs)
                {
                    foreach (Match m in Regex.Matches(d.OpenPorts ?? "", @"(\d{1,5})\s*\("))
                    {
                        int p;
                        if (!int.TryParse(m.Groups[1].Value, out p) || Array.IndexOf(NotablePorts, p) < 0) continue;
                        List<string> ips;
                        if (!byPort.TryGetValue(p, out ips)) { ips = new List<string>(); byPort[p] = ips; }
                        if (!ips.Contains(d.IpAddress)) ips.Add(d.IpAddress);
                    }
                }
                if (byPort.Count == 0)
                    L(sb, "- Cổng đáng chú ý (FTP/Telnet/SMB/RDP/VNC): không phát hiện trong kết quả quét");
                else
                {
                    L(sb, "- Cổng đáng chú ý:");
                    foreach (int p in NotablePorts)
                    {
                        List<string> ips;
                        if (!byPort.TryGetValue(p, out ips)) continue;
                        // Chỉ liệt kê tối đa 3 IP, phần còn lại thống kê số lượng
                        L(sb, "  · " + PortLabel(p) + ": " + ips.Count + " thiết bị (" + string.Join(", ", ips.Take(3).ToArray()) + (ips.Count > 3 ? ", ..." : "") + ")");
                    }
                }
                L(sb, "");
            }

            // 4. An toàn
            L(sb, hasLan ? "4. AN TOÀN MẠNG" : "2. AN TOÀN MẠNG");
            if (hasLan && s.HasSecurityData)
            {
                L(sb, "- Điểm đánh giá: " + s.SecurityScore + "/100");
                L(sb, "- Số phát hiện rủi ro: " + s.SecurityRisks);
            }
            else
            {
                L(sb, "- Chưa đánh giá an toàn (cần dữ liệu quét LAN). Không có dữ liệu không có nghĩa là không có rủi ro.");
            }
            L(sb, "");

            // 5. Giám sát
            L(sb, hasLan ? "5. GIÁM SÁT" : "3. GIÁM SÁT");
            if (!s.MonitorOn)
            {
                L(sb, "- Giám sát IP: đang tắt");
            }
            else
            {
                L(sb, "- Đang theo dõi IP: " + (string.IsNullOrEmpty(s.MonitorTarget) ? "chưa rõ" : s.MonitorTarget));
                if (!s.MonitorHasTick) L(sb, "- Trạng thái: chưa có kết quả đo");
                else if (s.MonitorFails >= 3) L(sb, "- Trạng thái: MẤT KẾT NỐI (" + s.MonitorFails + " lần ping liên tiếp thất bại)");
                else if (s.MonitorFails > 0) L(sb, "- Trạng thái: có gián đoạn (" + s.MonitorFails + " lần ping thất bại liên tiếp)");
                else L(sb, "- Trạng thái: ổn định");
            }
            L(sb, "");

            // 6. Cảnh báo gần nhất (lịch sử của phiên chạy hiện tại)
            L(sb, hasLan ? "6. CẢNH BÁO GẦN NHẤT" : "4. CẢNH BÁO GẦN NHẤT");
            List<AlertItem> recent = History
                .Where(a => a.Level == AlertLevel.Warning || a.Level == AlertLevel.Critical)
                .OrderByDescending(a => a.Time).Take(5).ToList();
            if (recent.Count == 0)
            {
                L(sb, "- Không có cảnh báo Cảnh báo/Nghiêm trọng nào trong phiên chạy hiện tại.");
            }
            else
            {
                L(sb, "- 24 giờ qua: " + CountSince(TimeSpan.FromHours(24)) + " cảnh báo");
                foreach (AlertItem a in recent)
                {
                    string title = a.Title ?? "";
                    if (title.Length > 100) title = title.Substring(0, 97) + "...";
                    L(sb, "  · " + a.Time.ToString("HH:mm dd/MM", ci) + " [" + (a.Level == AlertLevel.Critical ? "NGHIÊM TRỌNG" : "CẢNH BÁO") + "] " + title);
                }
            }
            L(sb, "");

            // 7. Kênh thông báo
            L(sb, hasLan ? "7. KẾT NỐI THÔNG BÁO" : "5. KẾT NỐI THÔNG BÁO");
            bool tgOn = AppSettings.GetBool("alert.tg.enabled", false);
            bool whOn = AppSettings.GetBool("alert.wh.enabled", false);
            bool tgOk = AppSettings.Get("alert.tg.token", "").Trim().Length > 0 && AppSettings.Get("alert.tg.chat", "").Trim().Length > 0;
            bool whOk = AppSettings.Get("alert.wh.url", "").Trim().Length > 0;
            L(sb, "- Telegram: " + ChannelStatus(tgOn, tgOk));
            L(sb, "- Slack/Webhook: " + ChannelStatus(whOn, whOk));
            L(sb, "- Slack gửi tệp CSV: " + (SlackBot.IsConfigured ? "đã cấu hình" : "chưa cấu hình (không bắt buộc)"));
            L(sb, "");
            L(sb, "Báo cáo được gửi theo yêu cầu của người quản trị.");
            L(sb, "HACHIHI Network Scanner");
            return sb.ToString().TrimEnd('\n');
        }

        /// <summary>Thu thập snapshot (UI thread), dựng báo cáo và gửi cùng một nội dung tới mọi kênh đang bật; mỗi kênh có kết quả riêng.</summary>
        public static Task<List<AdminSendResult>> SendAdminSummaryAsync(AdminSnapshot snap)
        {
            return Task.Run(() =>
            {
                var results = new List<AdminSendResult>();
                bool tg = AppSettings.GetBool("alert.tg.enabled", false);
                bool wh = AppSettings.GetBool("alert.wh.enabled", false);
                if (!tg && !wh) return results;

                string text = I18n.TranslateDoc(BuildAdminSummary(snap));
                // Gửi song song: một kênh chậm/lỗi không làm mất kết quả của kênh kia
                Task<AdminSendResult> tTg = tg ? Task.Run(() => SendOneChannel("Telegram", text, true)) : null;
                // Webhook gửi văn bản như cũ; nếu có thêm Slack Bot Token + Channel ID thì gửi tiếp các file CSV của CÙNG snapshot
                Task<List<AdminSendResult>> tWh = wh ? Task.Run(() => SendWebhookAndSlackFiles(text, snap)) : null;
                if (tTg != null) results.Add(tTg.Result);
                if (tWh != null) results.AddRange(tWh.Result);
                return results;
            });
        }

        static void SlackLog(string msg) { Logger.LogInfo("SLACK", msg); }

        /// <summary>
        /// Webhook (văn bản) rồi - chỉ khi đã cấu hình Slack Bot Token + Channel ID - các file CSV tương ứng với đúng snapshot của báo cáo.
        /// Upload lỗi KHÔNG làm mất báo cáo văn bản (đã gửi trước). Không ghi token vào log.
        /// </summary>
        static List<AdminSendResult> SendWebhookAndSlackFiles(string text, AdminSnapshot snap)
        {
            var list = new List<AdminSendResult>();
            bool files = SlackBot.IsConfigured;
            if (files) SlackLog("Bắt đầu gửi báo cáo quản trị.");

            AdminSendResult t = SendOneChannel("Slack/Webhook", text, false);
            list.Add(t);
            if (!files) return list;   // Trường hợp A: chỉ Webhook - không gửi file, không báo lỗi thiếu Bot Token
            string why = (t.Message ?? "").StartsWith("LỖI - ") ? t.Message.Substring(6) : (t.Message ?? "");
            SlackLog("Gửi báo cáo văn bản: " + (t.Ok ? "SUCCESS." : "FAILED - " + why + "."));

            var fr = new AdminSendResult { Channel = "Slack (file CSV)" };
            int ok = 0, fail = 0;
            try
            {
                List<CsvAttachment> csvs = AdminCsv.BuildAttachments(snap != null ? snap.Devices : null, snap != null ? snap.ReportTime : DateTime.Now, I18n.TranslateDoc);
                if (csvs.Count == 0)
                {
                    fr.Ok = true; fr.Message = "không có dữ liệu CSV để gửi (chỉ gửi báo cáo văn bản)";
                    SlackLog("Không có file CSV nào có dữ liệu để gửi.");
                }
                else
                {
                    string token = SlackBot.GetToken(), channel = SlackBot.Channel;
                    string comment = "Báo cáo quản trị HACHIHI - " + (snap != null ? snap.MachineName + " - " + snap.ReportTime.ToString("HH:mm dd/MM/yyyy") : "");
                    var failedNames = new List<string>();
                    string lastWhy = "", abortCode = null;
                    for (int i = 0; i < csvs.Count; i++)
                    {
                        CsvAttachment c = csvs[i];
                        if (abortCode != null)
                        {
                            // Lỗi chung (token/quyền/channel): các file còn lại chắc chắn cũng lỗi, không gọi thêm Slack
                            fail++; failedNames.Add(c.Name);
                            SlackLog("Upload " + c.Name + ": FAILED - " + abortCode + " (bỏ qua vì lỗi chung ở file trước).");
                            continue;
                        }
                        SlackFileResult r = SlackBot.UploadFile(token, channel, c, i == 0 ? comment : null);
                        if (r.Ok) { ok++; SlackLog("Upload " + c.Name + ": SUCCESS."); }
                        else
                        {
                            fail++; failedNames.Add(c.Name); lastWhy = r.Message;
                            SlackLog("Upload " + c.Name + ": FAILED - " + r.Code + ".");
                            if (r.Fatal) abortCode = r.Code;
                        }
                    }
                    fr.Ok = fail == 0;
                    fr.Parts = ok;
                    fr.Message = fail == 0
                        ? "đã gửi " + ok + " file CSV"
                        : "LỖI - " + ok + " file thành công, " + fail + " file thất bại (" + string.Join(", ", failedNames.ToArray()) + "): " + lastWhy;
                }
            }
            catch (Exception ex)
            {
                fail++; fr.Ok = false;
                fr.Message = "LỖI - không gửi được file CSV: " + Redact(ex.Message);
                SlackLog("Dựng/gửi file CSV: FAILED - " + ex.GetType().Name + ".");
            }
            SlackLog("Hoàn tất: " + (t.Ok ? 1 : 0) + " báo cáo văn bản thành công, " + ok + " file thành công, " + fail + " file thất bại.");
            list.Add(fr);
            return list;
        }

        static AdminSendResult SendOneChannel(string channel, string text, bool telegram)
        {
            var r = new AdminSendResult { Channel = channel };
            int sent = 0;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                int total = telegram ? SendTelegramSummary(text, ref sent) : SendWebhookSummary(text, ref sent);
                r.Ok = true; r.Parts = total;
                r.Message = "gửi thành công" + (total > 1 ? " (" + total + " tin)" : "");
                Logger.LogInfo("AlertService.AdminSummary", channel + " OK parts=" + total + " time=" + sw.ElapsedMilliseconds + "ms");
            }
            catch (Exception ex)
            {
                string why = DescribeSendError(ex);
                r.Ok = false; r.Parts = sent;
                r.Message = "LỖI - " + why + (sent > 0 ? " (đã gửi " + sent + " tin trước khi lỗi)" : "");
                // Không ghi Token / Webhook URL vào log
                Logger.LogWarning("AlertService.AdminSummary", channel + " FAIL " + why + " sent=" + sent + " time=" + sw.ElapsedMilliseconds + "ms");
            }
            return r;
        }

        /// <summary>Gửi báo cáo qua Telegram, tự chia tin nếu vượt giới hạn 4096 ký tự. Trả về tổng số tin; sent = số tin đã gửi được.</summary>
        public static int SendTelegramSummary(string text, ref int sent)
        {
            EnsureTls();
            string token = AppSettings.Get("alert.tg.token", "").Trim();
            string chat = AppSettings.Get("alert.tg.chat", "").Trim();
            if (token.Length == 0 || chat.Length == 0) throw new Exception("Chưa nhập Bot Token / Chat ID.");
            string url = "https://api.telegram.org/bot" + token + "/sendMessage";
            List<string> parts = SplitMessage(text, 3800);
            for (int i = 0; i < parts.Count; i++)
            {
                string part = parts.Count > 1 ? "(" + (i + 1) + "/" + parts.Count + ")\n" + parts[i] : parts[i];
                string body = "chat_id=" + Uri.EscapeDataString(chat) + "&disable_web_page_preview=true&text=" + Uri.EscapeDataString(part);
                HttpPostChecked(url, body, "application/x-www-form-urlencoded");
                sent++;
                if (i < parts.Count - 1) System.Threading.Thread.Sleep(300);
            }
            return parts.Count;
        }

        /// <summary>Gửi báo cáo tới Webhook (Slack dùng trường JSON "text"; "content" giữ cho Discord như cơ chế cảnh báo hiện có).</summary>
        public static int SendWebhookSummary(string text, ref int sent)
        {
            EnsureTls();
            string url = AppSettings.Get("alert.wh.url", "").Trim();
            if (url.Length == 0) throw new Exception("Chưa nhập Webhook URL.");
            List<string> parts = SplitMessage(text, 1900);   // <= 2000 ký tự để Discord cũng nhận được
            for (int i = 0; i < parts.Count; i++)
            {
                string part = parts.Count > 1 ? "(" + (i + 1) + "/" + parts.Count + ")\n" + parts[i] : parts[i];
                string esc = JsonEscape(part);
                HttpPostChecked(url, "{\"text\":\"" + esc + "\",\"content\":\"" + esc + "\"}", "application/json; charset=utf-8");
                sent++;
                if (i < parts.Count - 1) System.Threading.Thread.Sleep(300);
            }
            return parts.Count;
        }

        static List<string> SplitMessage(string text, int max)
        {
            var parts = new List<string>();
            var cur = new StringBuilder();
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw;
                while (line.Length > max)   // dòng quá dài: cắt cứng
                {
                    if (cur.Length > 0) { parts.Add(cur.ToString().TrimEnd('\n')); cur.Length = 0; }
                    parts.Add(line.Substring(0, max));
                    line = line.Substring(max);
                }
                if (cur.Length > 0 && cur.Length + line.Length + 1 > max) { parts.Add(cur.ToString().TrimEnd('\n')); cur.Length = 0; }
                cur.Append(line).Append('\n');
            }
            if (cur.ToString().Trim().Length > 0) parts.Add(cur.ToString().TrimEnd('\n'));
            if (parts.Count == 0) parts.Add(text ?? "");
            return parts;
        }

        static string JsonEscape(string s)
        {
            var sb = new StringBuilder(s.Length + 16);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }

        static void HttpPostChecked(string url, string body, string contentType)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "POST";
            req.ContentType = contentType;
            req.Timeout = 15000;
            req.ReadWriteTimeout = 15000;
            req.UserAgent = HachihiNetworkScanner.Core.AppInfo.UserAgent;
            byte[] bytes = Encoding.UTF8.GetBytes(body);
            req.ContentLength = bytes.Length;
            using (var s = req.GetRequestStream()) s.Write(bytes, 0, bytes.Length);
            using (var resp = (HttpWebResponse)req.GetResponse())
            {
                int code = (int)resp.StatusCode;
                if (code < 200 || code >= 300) throw new Exception("HTTP " + code);
            }
        }

        // Mô tả lỗi gửi (mã HTTP + lý do máy chủ trả về) và xoá Token / Webhook URL khỏi thông báo
        static string DescribeSendError(Exception ex)
        {
            string msg = ex.Message ?? "";
            WebException we = ex as WebException;
            if (we != null)
            {
                HttpWebResponse hr = we.Response as HttpWebResponse;
                if (hr != null)
                {
                    msg = "HTTP " + (int)hr.StatusCode + " " + hr.StatusDescription;
                    try
                    {
                        using (var rs = hr.GetResponseStream())
                        using (var sr = new StreamReader(rs, Encoding.UTF8))
                        {
                            string respBody = sr.ReadToEnd();
                            Match m = Regex.Match(respBody, "\"description\"\\s*:\\s*\"([^\"]{1,120})\"");
                            if (m.Success) msg += " - " + m.Groups[1].Value;
                            else if (respBody.Length > 0 && respBody.Length <= 80 && !respBody.TrimStart().StartsWith("<")) msg += " - " + respBody.Trim();
                        }
                    }
                    catch { }
                    finally { try { hr.Close(); } catch { } }
                }
                else
                {
                    msg = we.Status + ": " + we.Message;
                }
            }
            return Redact(msg);
        }

        static string Redact(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            string[] secrets = { AppSettings.Get("alert.tg.token", "").Trim(), AppSettings.Get("alert.wh.url", "").Trim() };
            foreach (string secret in secrets)
                if (secret.Length >= 6) s = s.Replace(secret, "***");
            return Regex.Replace(s, @"xox[a-z]-[A-Za-z0-9\-]+", "***");   // Slack Bot Token (không lưu trong settings.ini nên khớp theo dạng)
        }

        // (giữ lại cho tương thích) kiểm tra kết nối nhanh bằng câu cố định - nút Cài đặt nay dùng SendAdminSummaryAsync
        public static string TestRemote()
        {
            var sb = new StringBuilder();
            string text = "Hachihi Network Scanner: tin nhắn thử nghiệm từ " + Environment.MachineName;
            if (AppSettings.GetBool("alert.tg.enabled", false))
            {
                try { SendTelegram(text); sb.AppendLine("Telegram: gửi thành công."); }
                catch (Exception ex) { sb.AppendLine("Telegram: LỖI - " + ex.Message); }
            }
            if (AppSettings.GetBool("alert.wh.enabled", false))
            {
                try { SendWebhook(text); sb.AppendLine("Webhook: gửi thành công."); }
                catch (Exception ex) { sb.AppendLine("Webhook: LỖI - " + ex.Message); }
            }
            if (sb.Length == 0) sb.Append("Chưa bật kênh nào (Telegram / Webhook).");
            return sb.ToString().Trim();
        }
    }
}
