// Kiểm thử luồng gửi báo cáo + file CSV lên Slack bằng máy chủ Slack GIẢ LẬP chạy trên 127.0.0.1 (không gọi Slack thật, không cần token thật).
// Bao phủ tiêu chí nghiệm thu 1-7 của đặc tả Slack Bot Token. Chạy: tests\run-slack-tests.bat (cần .NET Framework; Windows DPAPI thật; trên Linux/Mono đặt HACHIHI_FAKE_DPAPI=1).
// Chỉ biên dịch khi có /define:SLACK_MOCK_TESTS để không lọt vào bản build chính (build dùng /recurse:*.cs).
#if SLACK_MOCK_TESTS
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using HachihiNetworkScanner.Models;
using HachihiNetworkScanner.UI;

static class SlackTest
{
    static int pass, fail;
    static void Ck(bool ok, string n) { if (ok) pass++; else { fail++; Console.WriteLine("  [FAIL] " + n); } }
    static List<string> reqs = new List<string>();
    static List<byte[]> uploads = new List<byte[]>();
    static List<string> completes = new List<string>();
    static string anyToken = "";

    static void Serve(HttpListener l)
    {
        while (true)
        {
            HttpListenerContext c; try { c = l.GetContext(); } catch { return; }
            string path = c.Request.Url.AbsolutePath;
            byte[] body; using (var ms = new MemoryStream()) { c.Request.InputStream.CopyTo(ms); body = ms.ToArray(); }
            string auth = c.Request.Headers["Authorization"] ?? "";
            lock (reqs) reqs.Add(path + (auth.Length > 0 ? " [auth]" : ""));
            string resp = "{\"ok\":true}"; int code = 200;
            string text = Encoding.UTF8.GetString(body);
            if (path == "/webhook") { resp = "ok"; }
            else if (path.StartsWith("/upload/")) { lock (uploads) uploads.Add(body); resp = "OK - " + body.Length; }
            else
            {
                bool bad = auth.Contains("bad"), noscope = auth.Contains("noscope");
                if (bad) resp = "{\"ok\":false,\"error\":\"invalid_auth\"}";
                else if (path.EndsWith("auth.test")) { resp = "{\"ok\":true,\"user\":\"hachihi-bot\",\"team\":\"Cty\"}"; c.Response.Headers["x-oauth-scopes"] = noscope ? "chat:write" : "chat:write,files:write"; }
                else if (path.EndsWith("conversations.info")) resp = text.Contains("CNOTMEMBER") ? "{\"ok\":true,\"channel\":{\"is_member\":false}}" : "{\"ok\":true,\"channel\":{\"is_member\":true}}";
                else if (path.EndsWith("getUploadURLExternal"))
                {
                    if (noscope) resp = "{\"ok\":false,\"error\":\"missing_scope\",\"needed\":\"files:write\"}";
                    else resp = "{\"ok\":true,\"upload_url\":\"http://127.0.0.1:" + c.Request.Url.Port + "/upload/" + Guid.NewGuid().ToString("N").Substring(0, 6) + "\",\"file_id\":\"F" + Guid.NewGuid().ToString("N").Substring(0, 8) + "\"}";
                }
                else if (path.EndsWith("completeUploadExternal"))
                {
                    lock (completes) completes.Add(text);
                    resp = text.Contains("CWRONG0000") ? "{\"ok\":false,\"error\":\"channel_not_found\"}" : "{\"ok\":true}";
                }
            }
            var b = Encoding.UTF8.GetBytes(resp);
            c.Response.StatusCode = code; c.Response.OutputStream.Write(b, 0, b.Length); c.Response.Close();
        }
    }

    static DeviceInfo D(string ip, string mac, string host, string ports) { return new DeviceInfo { IpAddress = ip, MacAddress = mac, Hostname = host, OpenPorts = ports, Brand = "Hãng Việt", DeviceType = "Windows PC" }; }

    static void Reset() { lock (reqs) reqs.Clear(); lock (uploads) uploads.Clear(); lock (completes) completes.Clear(); }

    static List<AdminSendResult> Send(AdminSnapshot s) { return AlertService.SendAdminSummaryAsync(s).Result; }

    static void Main()
    {
        int port = 18080 + new Random().Next(500);
        var l = new HttpListener(); l.Prefixes.Add("http://127.0.0.1:" + port + "/"); l.Start();
        new Thread(() => Serve(l)) { IsBackground = true }.Start();
        SlackBot.Api = "http://127.0.0.1:" + port + "/api/";
        AppSettings.SetBool("alert.wh.enabled", true); AppSettings.Set("alert.wh.url", "http://127.0.0.1:" + port + "/webhook");
        AppSettings.SetBool("alert.tg.enabled", false);

        var snap = new AdminSnapshot { ReportTime = new DateTime(2026, 12, 7, 14, 30, 5), Subnet = "192.168.1.", LastScanCompleted = DateTime.Now };
        snap.Devices.Add(D("192.168.1.10", "AA:BB:CC:00:00:01", "PC-VANPHONG", "445 (SMB), 3389 (RDP)"));
        snap.Devices.Add(D("192.168.1.11", "AA:BB:CC:00:00:02", "=HYPERLINK(\"x\")", "80 (HTTP)"));

        // Biến môi trường HACHIHI_FAKE_DPAPI=1: dùng bộ mã hoá giả (base64) để chạy trên máy không có Windows DPAPI (vd. Linux/Mono). Trên Windows KHÔNG đặt biến này.
        if (Environment.GetEnvironmentVariable("HACHIHI_FAKE_DPAPI") == "1")
        {
            SlackBot.Protector = s => "fake:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(s));
            SlackBot.Unprotector = s => s.StartsWith("fake:") ? Encoding.UTF8.GetString(Convert.FromBase64String(s.Substring(5))) : "";
        }

        // upload_url chỉ chấp nhận https tới *.slack.com (khi Api là https thật)
        {
            string savedApi = SlackBot.Api; SlackBot.Api = "https://slack.com/api/";
            var mi = typeof(SlackBot).GetMethod("IsAllowedUploadUrl", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Func<string, bool> allowed = s => (bool)mi.Invoke(null, new object[] { new Uri(s) });
            Ck(allowed("https://files.slack.com/upload/v1/abc") && allowed("https://slack.com/x"), "upload_url *.slack.com được chấp nhận");
            Ck(!allowed("https://evil.example.com/x") && !allowed("https://slack.com.evil.com/x") && !allowed("http://files.slack.com/x"), "upload_url lạ / http bị từ chối");
            SlackBot.Api = savedApi;
        }

        // DPAPI có chạy được trên nền tảng này không?
        string e0;
        bool dpapi = SlackBot.Save("xoxb-good-token-1234567890", "C0123456789", out e0);
        Console.WriteLine("DPAPI khả dụng: " + dpapi + (dpapi ? "" : " - " + e0));
        if (!dpapi) { Console.WriteLine("Không thể kiểm thử Save/GetToken trên nền tảng này"); }

        // --- #1 chỉ Webhook ---
        SlackBot.Clear(); Reset();
        var r = Send(snap);
        Ck(r.Count == 1 && r[0].Ok, "#1 chỉ webhook: gửi văn bản OK, không kết quả lỗi nào (" + string.Join("; ", r.Select(x => x.Channel + ":" + x.Message).ToArray()) + ")");
        Ck(!reqs.Any(x => x.Contains("/api/")), "#1 không gọi Slack API khi thiếu Bot Token");

        if (dpapi)
        {
            // --- #2 Webhook + token + channel ---
            SlackBot.Save("xoxb-good-token-1234567890", "C0123456789", out e0); Reset();
            r = Send(snap);
            Console.WriteLine("  " + string.Join(" | ", r.Select(x => x.Channel + ": " + x.Message).ToArray()));
            Ck(r.Count == 2 && r.All(x => x.Ok), "#2 văn bản + file đều OK");
            Ck(uploads.Count == 3 && completes.Count == 3, "#2 3 file đã upload & hoàn tất (" + uploads.Count + "/" + completes.Count + ")");
            Ck(uploads.All(u => u.Length > 3 && u[0] == 0xEF && u[1] == 0xBB && u[2] == 0xBF), "#2 CSV có UTF-8 BOM");
            Ck(completes.All(c => c.Contains("C0123456789")), "#2 chia sẻ đúng channel");
            Ck(completes.Any(c => c.Contains("network_devices_20261207_1430.csv")) && completes.Any(c => c.Contains("open_ports_")) && completes.Any(c => c.Contains("security_findings_")), "#2 tên file có thời gian");
            string net = Encoding.UTF8.GetString(uploads[0]);
            Ck(net.Contains("'=HYPERLINK") && !net.Contains(",\"=HYPERLINK"), "CSV chặn công thức Excel");
            Ck(completes[0].Contains("initial_comment") && !completes[1].Contains("initial_comment"), "chỉ file đầu có ghi chú");
            Ck(reqs.IndexOf("/webhook") < reqs.FindIndex(x => x.Contains("getUploadURLExternal")), "văn bản gửi trước file");

            // --- #3 token sai ---
            SlackBot.Save("xoxb-bad-token-1234567890", "C0123456789", out e0); Reset();
            r = Send(snap);
            Console.WriteLine("  " + string.Join(" | ", r.Select(x => x.Channel + ": " + x.Message).ToArray()));
            Ck(r[0].Ok && !r[1].Ok && r[1].Message.Contains("không hợp lệ"), "#3 token sai: văn bản vẫn OK, file báo lỗi xác thực");
            Ck(reqs.Count(x => x.Contains("getUploadURLExternal")) == 1, "#3 lỗi chung -> không gọi lại cho các file còn lại");

            // --- #4 thiếu files:write ---
            SlackBot.Save("xoxb-noscope-token-12345678", "C0123456789", out e0); Reset();
            r = Send(snap);
            Console.WriteLine("  " + string.Join(" | ", r.Select(x => x.Channel + ": " + x.Message).ToArray()));
            Ck(r[0].Ok && !r[1].Ok && r[1].Message.Contains("files:write"), "#4 thiếu quyền: báo lỗi quyền, văn bản vẫn OK");

            // --- #5 channel sai ---
            SlackBot.Save("xoxb-good-token-1234567890", "CWRONG0000", out e0); Reset();
            r = Send(snap);
            Console.WriteLine("  " + string.Join(" | ", r.Select(x => x.Channel + ": " + x.Message).ToArray()));
            Ck(r[0].Ok && !r[1].Ok && r[1].Message.Contains("channel"), "#5 channel sai: báo lỗi rõ");
            Ck(!r[1].Message.Contains("đã gửi"), "không báo thành công khi Slack chưa xác nhận");
            var t5 = SlackBot.TestConfig("xoxb-good-token-1234567890", "CNOTMEMBER0");
            Ck(!t5.Ok && t5.Message.Contains("CHƯA được mời"), "#5 TestConfig: bot chưa vào channel -> " + t5.Message);
            var t4 = SlackBot.TestConfig("xoxb-noscope-token-12345678", "C0123456789");
            Ck(!t4.Ok && t4.Message.Contains("THIẾU quyền files:write"), "TestConfig thiếu scope");
            var t3 = SlackBot.TestConfig("xoxb-bad-token-1234567890", "C0123456789");
            Ck(!t3.Ok, "TestConfig token sai: " + t3.Message);
            var t2 = SlackBot.TestConfig("xoxb-good-token-1234567890", "C0123456789");
            Ck(t2.Ok, "TestConfig OK: " + t2.Message);

            // --- #6 không có CSV ---
            SlackBot.Save("xoxb-good-token-1234567890", "C0123456789", out e0); Reset();
            r = Send(new AdminSnapshot());
            Console.WriteLine("  " + string.Join(" | ", r.Select(x => x.Channel + ": " + x.Message).ToArray()));
            Ck(r.All(x => x.Ok) && uploads.Count == 0, "#6/#7 không có dữ liệu: chỉ văn bản, không upload");
            // --- #7 CSV rỗng: có thiết bị nhưng không có cổng -> chỉ 1 file
            var s7 = new AdminSnapshot(); s7.Devices.Add(D("192.168.1.9", "AA:BB:CC:00:00:09", "PC9", "Không có cổng mở")); Reset();
            r = Send(s7);
            Ck(uploads.Count == 1 && completes[0].Contains("network_devices"), "#7 không upload file rỗng (open_ports/security_findings) -> " + uploads.Count);

            // token không lọt vào cấu hình dạng văn bản / log
            string ini = File.ReadAllText(Path.Combine(AppSettings.Dir, "settings.ini"));
            Ck(!ini.Contains("xoxb-"), "settings.ini không chứa token thuần");
            SlackBot.Clear();
            ini = File.ReadAllText(Path.Combine(AppSettings.Dir, "settings.ini"));
            Ck(!ini.Contains("alert.slack.token.enc=A") && SlackBot.GetToken() == "" && SlackBot.Channel == "", "Xóa cấu hình xóa token đã lưu");
        }
        string logs = "";
        try { foreach (var f in Directory.GetFiles(HachihiNetworkScanner.Core.Logger.LogDirectory)) logs += File.ReadAllText(f); } catch { }
        Console.WriteLine("---- Log [SLACK] ----");
        foreach (var line in logs.Split('\n').Where(x => x.Contains("SLACK")).Take(40)) Console.WriteLine(line.TrimEnd());
        Ck(!logs.Contains("xoxb-"), "log không chứa Bot Token");
        Console.WriteLine("Kết quả: " + pass + " đạt, " + fail + " hỏng");
        Environment.Exit(fail == 0 ? 0 : 1);
    }
}

#endif
