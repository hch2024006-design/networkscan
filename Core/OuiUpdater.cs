using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using HachihiNetworkScanner.UI;

namespace HachihiNetworkScanner.Core
{
    /// <summary>
    /// Tải bảng OUI mới nhất từ IEEE (MA-L, MA-M, MA-S) về %AppData%\HachihiNetworkScanner và nạp lại ngay,
    /// không cần build lại ứng dụng mỗi khi IEEE cấp thêm hãng.
    /// File được kiểm tra (đúng định dạng, đủ số dòng) trước khi thay thế bản cũ; lỗi giữa chừng không làm hỏng dữ liệu đang dùng.
    /// </summary>
    public static class OuiUpdater
    {
        private class Source
        {
            public string File, Url;
            public int MinRows;   // ngưỡng tối thiểu để coi là hợp lệ (chống tải nhầm trang lỗi/HTML)
            public Source(string f, string u, int min) { File = f; Url = u; MinRows = min; }
        }

        private static readonly Source[] Sources = new Source[]
        {
            new Source("oui.csv",   "https://standards-oui.ieee.org/oui/oui.csv",     20000),   // MA-L (24-bit)
            new Source("mam.csv",   "https://standards-oui.ieee.org/oui28/mam.csv",   2000),    // MA-M (28-bit)
            new Source("oui36.csv", "https://standards-oui.ieee.org/oui36/oui36.csv", 2000)     // MA-S (36-bit)
        };

        public const string GitHubFile = "oui_custom.csv";
        private const string KeyLast = "oui.lastUpdate";
        private const string KeyCount = "oui.lastCount";

        public class Result
        {
            public bool Success;
            public string Message;
            public int Entries;
        }

        /// <summary>Chạy trên luồng nền (có I/O mạng). Gọi trong Task.Run.</summary>
        /// <summary>Nút "Cập nhật OUI": (1) tải bảng chính thức từ IEEE, (2) tải oui.csv bổ sung từ GitHub (ghi đè, ưu tiên cao nhất).
        /// Một nguồn lỗi không làm mất nguồn kia; thành công nếu ít nhất một nguồn thành công.</summary>
        public static Result Update()
        {
            Result ie = UpdateFromIeee();
            Result gh = UpdateFromGitHub();
            int total = DeviceClassifier.OuiEntryCount();
            return new Result
            {
                Success = ie.Success || gh.Success,
                Entries = total,
                Message = "IEEE: " + ie.Message + "\nGitHub: " + gh.Message
            };
        }

        /// <summary>Tải trực tiếp 3 file từ IEEE (MA-L / MA-M / MA-S).</summary>
        public static Result UpdateFromIeee()
        {
            string dir = NetworkUtils.GetDataDirectory();
            List<string> staged = new List<string>();
            try
            {
                try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch { }
                Directory.CreateDirectory(dir);

                // 1) tải tất cả về file tạm + kiểm tra
                foreach (Source s in Sources)
                {
                    string tmp = Path.Combine(dir, s.File + ".download");
                    Download(s.Url, tmp);
                    int rows = CountRows(tmp);
                    if (rows < s.MinRows)
                        throw new InvalidDataException(s.File + ": chỉ có " + rows + " dòng hợp lệ (cần ≥ " + s.MinRows + ") - dữ liệu tải về không đúng định dạng.");
                    staged.Add(tmp);
                }

                // 2) chỉ khi cả 3 file đều tốt mới thay thế bản cũ
                for (int i = 0; i < Sources.Length; i++)
                {
                    string dest = Path.Combine(dir, Sources[i].File);
                    if (File.Exists(dest)) File.Delete(dest);
                    File.Move(staged[i], dest);
                }
                staged.Clear();

                int total = DeviceClassifier.ReloadOuiDatabase();
                AppSettings.Set(KeyLast, DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
                AppSettings.SetInt(KeyCount, total);
                Logger.LogInfo("OuiUpdater", "Đã cập nhật OUI từ IEEE: " + total + " mục.");
                return new Result { Success = true, Entries = total, Message = "Đã cập nhật " + total.ToString("N0") + " mục từ IEEE." };
            }
            catch (Exception ex)
            {
                Logger.LogError("OuiUpdater.Update", ex);
                return new Result { Success = false, Message = "Cập nhật thất bại: " + ex.Message };
            }
            finally
            {
                foreach (string t in staged) { try { File.Delete(t); } catch { } }
            }
        }

        /// <summary>Tải oui.csv (danh sách hãng bổ sung) từ GitHub, lưu vào %AppData% và nạp lại ngay. Chạy trong Task.Run.</summary>
        public static Result UpdateFromGitHub()
        {
            string dir = NetworkUtils.GetDataDirectory();
            string tmp = Path.Combine(dir, GitHubFile + ".download");
            try
            {
                try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch { }
                string url = AppSettings.Get("oui.github.url", AppInfo.OuiCsvUrl).Trim();
                Uri u;
                if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != Uri.UriSchemeHttps ||
                    !(u.Host == "raw.githubusercontent.com" || u.Host == "github.com" || u.Host.EndsWith(".githubusercontent.com")))
                    throw new InvalidDataException("Địa chỉ không hợp lệ (chỉ chấp nhận HTTPS tới GitHub).");
                Directory.CreateDirectory(dir);
                Download(url, tmp);
                int rows = CountRows(tmp);
                if (rows < 1) throw new InvalidDataException("File không đúng định dạng oui.csv (dòng đầu phải có cột Assignment, các dòng sau bắt đầu bằng MA-L/MA-M/MA-S).");
                string dest = Path.Combine(dir, GitHubFile);
                if (File.Exists(dest) && FileHash(dest) == FileHash(tmp))
                {
                    AppSettings.Set("oui.github.last", DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
                    return new Result { Success = true, Entries = DeviceClassifier.OuiEntryCount(), Message = "Danh sách hãng đã là bản mới nhất, không có gì thay đổi." };
                }
                if (File.Exists(dest)) File.Delete(dest);
                File.Move(tmp, dest);
                int total = DeviceClassifier.ReloadOuiDatabase();
                AppSettings.Set("oui.github.last", DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
                AppSettings.SetInt(KeyCount, total);
                Logger.LogInfo("OuiUpdater", "Đã tải oui.csv từ GitHub: " + rows + " dòng, tổng " + total + " mục.");
                return new Result { Success = true, Entries = total, Message = "Đã cập nhật " + rows.ToString("N0") + " dòng từ GitHub. Quét lại để cập nhật loại thiết bị." };
            }
            catch (Exception ex)
            {
                Logger.LogError("OuiUpdater.GitHub", ex);
                return new Result { Success = false, Message = "Tải từ GitHub thất bại: " + ex.Message };
            }
            finally { try { if (File.Exists(tmp)) File.Delete(tmp); } catch { } }
        }

        /// <summary>Dòng trạng thái hiển thị trong Cài đặt.</summary>
        public static string StatusText()
        {
            string ie = AppSettings.Get(KeyLast, ""), gh = AppSettings.Get("oui.github.last", "");
            int n = DeviceClassifier.OuiEntryCount();
            if (ie.Length == 0 && gh.Length == 0)
                return "Đang dùng bảng OUI đi kèm ứng dụng (" + n.ToString("N0") + " mục). Chưa cập nhật.";
            return "Hiện có " + n.ToString("N0") + " mục. Lần cập nhật cuối - IEEE: " + (ie.Length > 0 ? ie : "chưa") + "; GitHub: " + (gh.Length > 0 ? gh : "chưa") + ".";
        }

        private static string FileHash(string path)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            using (var f = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(f));
        }

        private static void Download(string url, string path)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Timeout = 30000;
            req.ReadWriteTimeout = 60000;
            req.UserAgent = "Mozilla/5.0 " + AppInfo.UserAgent;   // IEEE từ chối User-Agent rỗng/lạ
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream src = resp.GetResponseStream())
            using (FileStream dst = new FileStream(path, FileMode.Create, FileAccess.Write))
            {
                byte[] buf = new byte[81920];
                long total = 0;
                int n;
                while ((n = src.Read(buf, 0, buf.Length)) > 0)
                {
                    dst.Write(buf, 0, n);
                    total += n;
                    if (total > 64L * 1024 * 1024) throw new InvalidDataException("File tải về lớn bất thường.");
                }
            }
        }

        // đếm dòng dạng IEEE: Registry,Assignment,... ; bỏ qua dòng tiêu đề
        private static int CountRows(string path)
        {
            int rows = 0;
            using (StreamReader r = new StreamReader(path, Encoding.UTF8))
            {
                string header = r.ReadLine();
                if (header == null || header.IndexOf("Assignment", StringComparison.OrdinalIgnoreCase) < 0) return 0;
                string line;
                while ((line = r.ReadLine()) != null)
                {
                    if (line.StartsWith("MA-", StringComparison.Ordinal)) rows++;
                }
            }
            return rows;
        }
    }
}
