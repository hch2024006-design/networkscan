// SlackBot - Gửi file đính kèm lên Slack bằng Bot Token theo quy trình "External Upload" (KHÔNG dùng files.upload cũ):
//   1) files.getUploadURLExternal  2) POST nội dung lên upload_url  3) files.completeUploadExternal (chia sẻ vào channel).
// Cấu hình tuỳ chọn, độc lập với Webhook và Telegram. Bot Token lưu mã hoá bằng Windows DPAPI (CurrentUser), không ghi log.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using HachihiNetworkScanner.Core;

namespace HachihiNetworkScanner.UI
{
    /// <summary>Lỗi Slack có mã (invalid_auth, missing_scope, ...) kèm câu giải thích tiếng Việt.</summary>
    class SlackException : Exception
    {
        public readonly string Code;
        public readonly bool Fatal;   // lỗi chung (token/quyền/channel): các file còn lại chắc chắn cũng lỗi, không cần thử tiếp
        public SlackException(string code, string message, bool fatal) : base(message) { Code = code; Fatal = fatal; }
    }

    class SlackFileResult
    {
        public string FileName;
        public bool Ok;
        public string Code;      // mã lỗi Slack / kỹ thuật (ghi log)
        public string Message;   // giải thích tiếng Việt
        public bool Fatal;       // lỗi chung (token/quyền/channel) - không cần thử các file còn lại
    }

    static class SlackBot
    {
        // internal để bộ kiểm thử trỏ vào máy chủ giả lập; bản chạy thật luôn dùng https://slack.com/api/
        internal static string Api = "https://slack.com/api/";
        const string KeyToken = "alert.slack.token.enc";
        const string KeyChannel = "alert.slack.channel";
        // Mã hoá DPAPI qua SecretStore (crypt32.dll, không cần System.Security.dll). Hai "seam" này để test trên máy không có DPAPI.
        internal static Func<string, string> Protector = SecretStore.Protect;
        internal static Func<string, string> Unprotector = SecretStore.Unprotect;
        static readonly Regex TokenRe = new Regex(@"^xoxb-[A-Za-z0-9\-]{10,}$", RegexOptions.Compiled);
        static readonly Regex ChannelRe = new Regex(@"^[CGD][A-Z0-9]{8,}$", RegexOptions.Compiled);

        // ---------------- Lưu cấu hình ----------------
        public static bool IsValidTokenFormat(string t) { return !string.IsNullOrEmpty(t) && TokenRe.IsMatch(t.Trim()); }
        public static bool IsValidChannelFormat(string c) { return !string.IsNullOrEmpty(c) && ChannelRe.IsMatch(c.Trim()); }

        public static string Channel { get { return AppSettings.Get(KeyChannel, "").Trim(); } }

        /// <summary>Giải mã token đã lưu; rỗng nếu chưa có hoặc không giải mã được (ví dụ chép sang tài khoản/máy khác).</summary>
        public static string GetToken()
        {
            string enc = AppSettings.Get(KeyToken, "").Trim();
            if (enc.Length == 0) return "";
            try
            {
                string plain = Unprotector(enc);
                if (string.IsNullOrEmpty(plain)) throw new InvalidOperationException("unprotect");
                return plain;
            }
            catch (Exception ex)
            {
                Logger.LogWarning("SLACK", "Không giải mã được Bot Token đã lưu (" + ex.GetType().Name + "). Cần nhập lại token.");
                return "";
            }
        }

        public static bool IsConfigured
        {
            get { return GetToken().Length > 0 && Channel.Length > 0; }
        }

        /// <summary>Lưu cấu hình. Token rỗng = xoá token. Trả về false (kèm lý do) nếu không mã hoá được: tuyệt đối không lưu token dạng văn bản thuần.</summary>
        public static bool Save(string token, string channel, out string error)
        {
            error = null;
            token = (token ?? "").Trim(); channel = (channel ?? "").Trim();
            if (token.Length > 0)
            {
                try
                {
                    string enc = Protector(token);
                    if (string.IsNullOrEmpty(enc)) throw new InvalidOperationException("protect");
                    AppSettings.Set(KeyToken, enc);
                }
                catch (Exception ex)
                {
                    Logger.LogWarning("SLACK", "Không mã hoá được Bot Token (" + ex.GetType().Name + ").");
                    error = "Không mã hoá được Bot Token bằng Windows DPAPI nên không lưu (ứng dụng không lưu token dạng văn bản thuần).";
                    return false;
                }
            }
            else AppSettings.Set(KeyToken, "");
            AppSettings.Set(KeyChannel, channel);
            return true;
        }

        /// <summary>Xoá hẳn Bot Token và Channel ID đã lưu.</summary>
        public static void Clear()
        {
            AppSettings.Set(KeyToken, "");
            AppSettings.Set(KeyChannel, "");
        }

        // ---------------- Kiểm tra cấu hình ----------------
        public class TestResult { public bool Ok; public string Message; }

        /// <summary>Kiểm tra token (auth.test), quyền files:write (header x-oauth-scopes) và channel (conversations.info nếu bot có quyền đọc).</summary>
        public static TestResult TestConfig(string token, string channel)
        {
            token = (token ?? "").Trim(); channel = (channel ?? "").Trim();
            try
            {
                if (token.Length == 0) return Fail("Chưa nhập Slack Bot Token.");
                if (!IsValidTokenFormat(token)) return Fail("Bot Token không đúng dạng (phải bắt đầu bằng xoxb-...).");
                if (channel.Length == 0) return Fail("Chưa nhập Slack Channel ID (ví dụ C0123456789).");
                if (!IsValidChannelFormat(channel)) return Fail("Channel ID không đúng dạng (ví dụ C0123456789; không phải tên #channel).");

                string scopes;
                Dictionary<string, object> auth = Call(token, "auth.test", "", out scopes);
                string team = Str(auth, "team"), bot = Str(auth, "user");
                var sb = new StringBuilder();
                sb.Append("Token hợp lệ" + (bot.Length > 0 ? " (bot " + bot + (team.Length > 0 ? ", workspace " + team : "") + ")" : "") + ". ");

                if (scopes != null)
                {
                    bool hasFiles = scopes.Split(',').Select(x => x.Trim()).Contains("files:write");
                    if (!hasFiles) return Fail(sb + "Nhưng token THIẾU quyền files:write - hãy thêm scope này rồi cài lại app (Reinstall to Workspace).");
                    sb.Append("Có quyền files:write. ");
                }
                else sb.Append("Không đọc được danh sách quyền, sẽ xác nhận khi gửi file. ");

                try
                {
                    Dictionary<string, object> ci = Call(token, "conversations.info", "channel=" + Uri.EscapeDataString(channel), out scopes);
                    var ch = ci.ContainsKey("channel") ? ci["channel"] as Dictionary<string, object> : null;
                    bool isMember = ch != null && ch.ContainsKey("is_member") && ch["is_member"] is bool && (bool)ch["is_member"];
                    bool isIm = ch != null && ch.ContainsKey("is_im") && ch["is_im"] is bool && (bool)ch["is_im"];
                    if (ch != null && !isMember && !isIm)
                        return Fail(sb + "Bot CHƯA được mời vào channel này - vào channel Slack gõ /invite @tên-bot.");
                    sb.Append("Bot đã ở trong channel.");
                }
                catch (SlackException cex)
                {
                    if (cex.Code == "missing_scope")
                        sb.Append("Chưa kiểm tra được channel (token không có quyền đọc channel) - sẽ xác nhận khi gửi file; nhớ mời bot vào channel.");
                    else
                        return Fail(sb + cex.Message);
                }
                return new TestResult { Ok = true, Message = sb.ToString().Trim() };
            }
            catch (SlackException ex) { Logger.LogWarning("SLACK", "Kiểm tra cấu hình thất bại - " + ex.Code); return Fail(ex.Message); }
            catch (Exception ex)
            {
                Logger.LogWarning("SLACK", "Kiểm tra cấu hình lỗi - " + Redact(ex.Message, token));
                return Fail("Không kết nối được Slack: " + Redact(ex.Message, token));
            }
        }

        static TestResult Fail(string m) { return new TestResult { Ok = false, Message = m }; }

        // ---------------- Upload ----------------
        /// <summary>Gửi một file CSV. Chỉ trả về thành công khi Slack xác nhận completeUploadExternal ok=true.</summary>
        public static SlackFileResult UploadFile(string token, string channel, CsvAttachment file, string comment)
        {
            var r = new SlackFileResult { FileName = file.Name };
            try
            {
                string scopes;
                // 1) Xin URL upload
                Dictionary<string, object> step1 = Call(token, "files.getUploadURLExternal",
                    "filename=" + Uri.EscapeDataString(file.Name) + "&length=" + file.Content.Length, out scopes);
                string uploadUrl = Str(step1, "upload_url"), fileId = Str(step1, "file_id");
                if (uploadUrl.Length == 0 || fileId.Length == 0)
                    throw new SlackException("bad_response", "Slack không trả về URL upload.", false);
                Uri u;
                if (!Uri.TryCreate(uploadUrl, UriKind.Absolute, out u) || !IsAllowedUploadUrl(u))
                    throw new SlackException("bad_upload_url", "Slack trả về URL upload không hợp lệ.", false);

                // 2) Đẩy nội dung (không gửi kèm token)
                UploadBytes(uploadUrl, file.Content);

                // 3) Hoàn tất + chia sẻ vào channel
                string json = "{\"files\":[{\"id\":\"" + MiniJson.Escape(fileId) + "\",\"title\":\"" + MiniJson.Escape(file.Name) + "\"}]," +
                              "\"channel_id\":\"" + MiniJson.Escape(channel) + "\"" +
                              (string.IsNullOrEmpty(comment) ? "" : ",\"initial_comment\":\"" + MiniJson.Escape(comment) + "\"") + "}";
                CallJson(token, "files.completeUploadExternal", json);
                r.Ok = true; r.Message = "đã gửi";
            }
            catch (SlackException ex) { r.Ok = false; r.Code = ex.Code; r.Message = ex.Message; r.Fatal = ex.Fatal; }
            catch (Exception ex)
            {
                r.Ok = false; r.Code = "network_error";
                r.Message = "lỗi kết nối: " + Redact(ex.Message, token);
            }
            return r;
        }

        /// <summary>upload_url chỉ được là https tới slack.com / *.slack.com (tránh bị dẫn tới máy chủ lạ). Chỉ khi Api là http:// (test) mới bỏ qua.</summary>
        static bool IsAllowedUploadUrl(Uri u)
        {
            if (Api.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) return true;
            string h = u.Host.ToLowerInvariant();
            return u.Scheme == Uri.UriSchemeHttps && (h == "slack.com" || h.EndsWith(".slack.com"));
        }

        static void UploadBytes(string url, byte[] bytes)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "POST";
            req.ContentType = "application/octet-stream";
            req.Timeout = 60000; req.ReadWriteTimeout = 60000;
            req.UserAgent = AppInfo.UserAgent;
            req.ContentLength = bytes.Length;
            try
            {
                using (var s = req.GetRequestStream()) s.Write(bytes, 0, bytes.Length);
                using (var resp = (HttpWebResponse)req.GetResponse())
                {
                    int code = (int)resp.StatusCode;
                    if (code < 200 || code >= 300) throw new SlackException("upload_http_" + code, "Tải nội dung file lên Slack thất bại (HTTP " + code + ").", false);
                }
            }
            catch (WebException we)
            {
                var hr = we.Response as HttpWebResponse;
                if (hr != null) { int c = (int)hr.StatusCode; hr.Close(); throw new SlackException("upload_http_" + c, "Tải nội dung file lên Slack thất bại (HTTP " + c + ").", false); }
                throw new SlackException("upload_network", "Tải nội dung file lên Slack thất bại: " + we.Status, false);
            }
        }

        // ---------------- HTTP / JSON ----------------
        static Dictionary<string, object> Call(string token, string method, string formBody, out string scopes)
        {
            return Send(token, method, formBody, "application/x-www-form-urlencoded", out scopes);
        }

        static Dictionary<string, object> CallJson(string token, string method, string json)
        {
            string scopes;
            return Send(token, method, json, "application/json; charset=utf-8", out scopes);
        }

        static Dictionary<string, object> Send(string token, string method, string body, string contentType, out string scopes)
        {
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072 | (SecurityProtocolType)768; } catch { }
            scopes = null;
            for (int attempt = 0; ; attempt++)
            {
                var req = (HttpWebRequest)WebRequest.Create(Api + method);
                req.Method = "POST";
                req.ContentType = contentType;
                req.Headers["Authorization"] = "Bearer " + token;
                req.Timeout = 20000; req.ReadWriteTimeout = 20000;
                req.UserAgent = AppInfo.UserAgent;
                byte[] bytes = Encoding.UTF8.GetBytes(body ?? "");
                req.ContentLength = bytes.Length;
                string text; int status; string retryAfter = null;
                try
                {
                    using (var s = req.GetRequestStream()) s.Write(bytes, 0, bytes.Length);
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    {
                        status = (int)resp.StatusCode;
                        scopes = resp.Headers["x-oauth-scopes"];
                        using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) text = sr.ReadToEnd();
                    }
                }
                catch (WebException we)
                {
                    var hr = we.Response as HttpWebResponse;
                    if (hr == null) throw new SlackException("network_error", "Không kết nối được tới Slack (" + we.Status + ").", false);
                    status = (int)hr.StatusCode; retryAfter = hr.Headers["Retry-After"];
                    using (hr) using (var sr = new StreamReader(hr.GetResponseStream(), Encoding.UTF8)) text = sr.ReadToEnd();
                }

                if (status == 429)
                {
                    int wait; if (!int.TryParse(retryAfter, out wait)) wait = 3;
                    if (attempt == 0 && wait <= 15) { System.Threading.Thread.Sleep(wait * 1000); continue; }
                    throw new SlackException("ratelimited", "Slack đang giới hạn tần suất gửi, hãy thử lại sau ít phút.", true);
                }

                Dictionary<string, object> json;
                try { json = MiniJson.Parse(text) as Dictionary<string, object>; }
                catch { json = null; }
                if (json == null) throw new SlackException("bad_response", "Slack trả về dữ liệu không đọc được (HTTP " + status + ").", false);
                if (json.ContainsKey("ok") && json["ok"] is bool && (bool)json["ok"]) return json;
                string err = Str(json, "error"); if (err.Length == 0) err = "unknown_error";
                throw Describe(err, Str(json, "needed"));
            }
        }

        static string Str(Dictionary<string, object> d, string k)
        {
            object v; return d != null && d.TryGetValue(k, out v) && v != null ? v.ToString() : "";
        }

        /// <summary>Mã lỗi Slack → giải thích dễ hiểu và cách xử lý.</summary>
        static SlackException Describe(string code, string needed)
        {
            switch (code)
            {
                case "invalid_auth": case "not_authed": case "token_expired":
                    return new SlackException(code, "Bot Token không hợp lệ (sai token hoặc đã bị thu hồi).", true);
                case "token_revoked": case "account_inactive":
                    return new SlackException(code, "Bot Token đã bị thu hồi hoặc tài khoản bot không còn hoạt động.", true);
                case "missing_scope": case "no_permission": case "not_allowed_token_type": case "access_denied":
                    return new SlackException(code, "Token thiếu quyền" + (needed.Length > 0 ? " " + needed : " files:write") + " - thêm scope files:write cho Slack App và cài lại vào workspace.", true);
                case "channel_not_found":
                    return new SlackException(code, "Không tìm thấy channel: Channel ID sai, hoặc bot chưa được mời vào channel (private).", true);
                case "not_in_channel":
                    return new SlackException(code, "Bot chưa được mời vào channel - vào channel Slack gõ /invite @tên-bot.", true);
                case "is_archived":
                    return new SlackException(code, "Channel đã được lưu trữ (archived).", true);
                case "file_uploads_disabled": case "restricted_action":
                    return new SlackException(code, "Workspace không cho phép bot tải file lên.", true);
                case "ratelimited": case "rate_limited":
                    return new SlackException(code, "Slack đang giới hạn tần suất gửi, hãy thử lại sau ít phút.", true);
                case "invalid_arguments": case "invalid_channel":
                    return new SlackException(code, "Channel ID không hợp lệ.", true);
                default:
                    return new SlackException(code, "Slack từ chối: " + code + ".", false);
            }
        }

        static string Redact(string s, string token)
        {
            if (string.IsNullOrEmpty(s)) return s;
            if (!string.IsNullOrEmpty(token) && token.Length >= 6) s = s.Replace(token, "***");
            return Regex.Replace(s, @"xox[a-z]-[A-Za-z0-9\-]+", "***");
        }
    }

    /// <summary>Bộ đọc JSON tối giản (object/array/string/number/bool/null) - tránh phụ thuộc thêm thư viện .NET khi biên dịch bằng csc.</summary>
    static class MiniJson
    {
        public static object Parse(string text)
        {
            int i = 0;
            object v = Value(text, ref i);
            Ws(text, ref i);
            if (i != text.Length) throw new FormatException("JSON thừa dữ liệu");
            return v;
        }

        public static string Escape(string s)
        {
            var sb = new StringBuilder((s ?? "").Length + 8);
            foreach (char c in s ?? "")
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }

        static void Ws(string t, ref int i) { while (i < t.Length && char.IsWhiteSpace(t[i])) i++; }

        static object Value(string t, ref int i)
        {
            Ws(t, ref i);
            if (i >= t.Length) throw new FormatException("JSON kết thúc sớm");
            char c = t[i];
            if (c == '{')
            {
                i++;
                var d = new Dictionary<string, object>();
                Ws(t, ref i);
                if (i < t.Length && t[i] == '}') { i++; return d; }
                while (true)
                {
                    Ws(t, ref i);
                    string k = Str(t, ref i);
                    Ws(t, ref i);
                    if (i >= t.Length || t[i] != ':') throw new FormatException("JSON thiếu ':'");
                    i++;
                    d[k] = Value(t, ref i);
                    Ws(t, ref i);
                    if (i < t.Length && t[i] == ',') { i++; continue; }
                    if (i < t.Length && t[i] == '}') { i++; return d; }
                    throw new FormatException("JSON object sai cú pháp");
                }
            }
            if (c == '[')
            {
                i++;
                var l = new List<object>();
                Ws(t, ref i);
                if (i < t.Length && t[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Value(t, ref i));
                    Ws(t, ref i);
                    if (i < t.Length && t[i] == ',') { i++; continue; }
                    if (i < t.Length && t[i] == ']') { i++; return l; }
                    throw new FormatException("JSON array sai cú pháp");
                }
            }
            if (c == '"') return Str(t, ref i);
            if (string.CompareOrdinal(t, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (string.CompareOrdinal(t, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (string.CompareOrdinal(t, i, "null", 0, 4) == 0) { i += 4; return null; }
            int st = i;
            while (i < t.Length && "+-0123456789.eE".IndexOf(t[i]) >= 0) i++;
            if (st == i) throw new FormatException("JSON ký tự lạ");
            return t.Substring(st, i - st);   // số: giữ dạng chuỗi, nơi dùng tự chuyển đổi
        }

        static string Str(string t, ref int i)
        {
            if (i >= t.Length || t[i] != '"') throw new FormatException("JSON thiếu '\"'");
            i++;
            var sb = new StringBuilder();
            while (i < t.Length)
            {
                char c = t[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= t.Length) break;
                char e = t[i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        if (i + 4 > t.Length) throw new FormatException("JSON \\u lỗi");
                        sb.Append((char)Convert.ToInt32(t.Substring(i, 4), 16)); i += 4; break;
                    default: sb.Append(e); break;   // \\ \" \/
                }
            }
            throw new FormatException("JSON chuỗi không đóng");
        }
    }
}
