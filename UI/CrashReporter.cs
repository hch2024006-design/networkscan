using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using HachihiNetworkScanner.Core;

namespace HachihiNetworkScanner.UI
{
    /// <summary>
    /// Bắt lỗi toàn cục (UI thread, luồng nền, Task chưa quan sát), ghi log và cho khách bấm "Gửi log".
    /// "Gửi log" = đóng gói log + thông tin hệ thống thành .zip (KHÔNG kèm settings.ini vì có token Telegram/mật khẩu),
    /// tuỳ chọn POST lên AppInfo.LogUploadUrl, hoặc mở thư mục + email soạn sẵn tới AppInfo.SupportEmail.
    /// </summary>
    public static class CrashReporter
    {
        private static int _dialogOpen;

        public static void Install()
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
            {
                Logger.LogError("UnhandledException/UI", e.Exception);
                ShowCrashDialog(e.Exception, true);
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                Exception ex = e.ExceptionObject as Exception;
                Logger.LogError("UnhandledException/AppDomain(terminating=" + e.IsTerminating + ")", ex);
                ShowCrashDialog(ex, false);
            };
            TaskScheduler.UnobservedTaskException += delegate(object s, UnobservedTaskExceptionEventArgs e)
            {
                Logger.LogError("UnobservedTaskException", e.Exception);
                e.SetObserved();   // chỉ ghi log, không làm phiền người dùng
            };
        }

        /// <summary>Hiện hộp thoại lỗi. canContinue=false: tiến trình sắp bị hệ thống đóng.</summary>
        public static void ShowCrashDialog(Exception ex, bool canContinue)
        {
            if (Interlocked.Exchange(ref _dialogOpen, 1) == 1) return;   // tránh bật nhiều hộp thoại cùng lúc
            try
            {
                using (CrashDialog dlg = new CrashDialog(ex, canContinue))
                {
                    DialogResult r = dlg.ShowDialog();
                    if (r == DialogResult.Abort) Environment.Exit(1);
                }
            }
            catch (Exception inner)
            {
                Logger.LogError("CrashReporter.ShowCrashDialog", inner);
            }
            finally
            {
                Interlocked.Exchange(ref _dialogOpen, 0);
            }
        }

        /// <summary>Tạo file zip chứa log + thông tin hệ thống trên Desktop. Trả về đường dẫn zip, hoặc null nếu lỗi.</summary>
        public static string BuildLogPackage(Exception ex)
        {
            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if (string.IsNullOrEmpty(desktop) || !Directory.Exists(desktop)) desktop = Path.GetTempPath();
                string zipPath = Path.Combine(desktop, "Hachihi_log_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".zip");

                using (FileStream fs = new FileStream(zipPath, FileMode.Create))
                using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Create))
                {
                    StringBuilder info = new StringBuilder(Logger.BuildSystemInfo());
                    if (ex != null)
                    {
                        info.AppendLine();
                        info.AppendLine("Lỗi gần nhất:");
                        info.AppendLine(ex.ToString());
                    }
                    AddText(zip, "system_info.txt", info.ToString());

                    string dir = Logger.LogDirectory;
                    if (Directory.Exists(dir))
                    {
                        foreach (string f in Directory.GetFiles(dir, "*.log"))
                        {
                            try { AddFile(zip, Path.GetFileName(f), f); } catch { }
                        }
                    }
                }
                return zipPath;
            }
            catch (Exception e2)
            {
                Logger.LogError("CrashReporter.BuildLogPackage", e2);
                return null;
            }
        }

        private static void AddText(ZipArchive zip, string name, string text)
        {
            ZipArchiveEntry entry = zip.CreateEntry(name);
            using (StreamWriter w = new StreamWriter(entry.Open(), new UTF8Encoding(true))) w.Write(text);
        }

        private static void AddFile(ZipArchive zip, string name, string path)
        {
            ZipArchiveEntry entry = zip.CreateEntry(name);
            using (Stream dst = entry.Open())
            using (FileStream src = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                src.CopyTo(dst);
            }
        }

        /// <summary>Quy trình "Gửi log" cho nút bấm (có hỏi xác nhận vì log có thể chứa địa chỉ IP/MAC trong mạng).</summary>
        public static void SendLog(IWin32Window owner, Exception ex)
        {
            DialogResult ok = I18n.Box(owner,
                "Chương trình sẽ đóng gói file log lỗi và thông tin hệ thống (phiên bản, Windows, .NET) thành một file .zip.\n\n" +
                "File log có thể chứa địa chỉ IP/MAC của các thiết bị trong mạng. Cấu hình cá nhân (token Telegram, mật khẩu...) KHÔNG được đưa vào.\n\n" +
                "Tiếp tục?",
                "Gửi log", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (ok != DialogResult.Yes) return;

            string zip;
            using (new WaitCursor())
            {
                zip = BuildLogPackage(ex);
            }
            if (zip == null)
            {
                I18n.Box(owner, "Không tạo được file log. Bạn có thể mở thư mục log và gửi tay:\n" + Logger.LogDirectory,
                    "Gửi log", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!string.IsNullOrEmpty(AppInfo.LogUploadUrl))
            {
                // BUG-09: upload chạy nền (có timeout), giao diện vẫn xử lý sự kiện trong lúc chờ nên không bị treo.
                bool uploaded = false;
                try
                {
                    Task<bool> upload = Task.Run(() => TryUpload(zip));
                    using (new WaitCursor())
                    {
                        DateTime deadline = DateTime.UtcNow.AddSeconds(25);
                        while (!upload.Wait(50))
                        {
                            Application.DoEvents();
                            if (DateTime.UtcNow > deadline) break;
                        }
                    }
                    uploaded = upload.IsCompleted && !upload.IsFaulted && upload.Result;
                }
                catch (Exception e)
                {
                    Logger.LogError("CrashReporter.SendLog/upload", e);
                }

                if (uploaded)
                {
                    I18n.Box(owner, "Đã gửi log tới bộ phận hỗ trợ. Cảm ơn bạn!", "Gửi log", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                // Gửi thất bại / quá hạn -> rơi xuống phương án gửi thủ công bên dưới (có báo rõ cho người dùng)
                I18n.Box(owner, "Không gửi tự động được (mạng chậm hoặc máy chủ không phản hồi). Sẽ chuyển sang gửi thủ công qua email.",
                    "Gửi log", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            // Không có máy chủ nhận log (hoặc gửi thất bại): mở thư mục chứa zip + soạn sẵn email
            try { Process.Start("explorer.exe", "/select,\"" + zip + "\""); } catch { }
            try
            {
                string subject = AppInfo.ProductName + " " + AppInfo.FullLabel + " - Báo lỗi";
                string body = "Xin chào,\r\n\r\nTôi gặp lỗi khi dùng " + AppInfo.ProductName + ". File log đính kèm: " + Path.GetFileName(zip) +
                              "\r\n\r\n(Vui lòng đính kèm file zip vừa được mở sẵn trong thư mục.)";
                Process.Start("mailto:" + AppInfo.SupportEmail + "?subject=" + Uri.EscapeDataString(subject) + "&body=" + Uri.EscapeDataString(body));
            }
            catch { }
            I18n.Box(owner,
                "Đã tạo file log:\n" + zip + "\n\nHãy đính kèm file này vào email gửi tới " + AppInfo.SupportEmail + " (email đã được soạn sẵn).",
                "Gửi log", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private static bool TryUpload(string zipPath)
        {
            try
            {
                byte[] data = File.ReadAllBytes(zipPath);
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(AppInfo.LogUploadUrl);
                req.Method = "POST";
                req.ContentType = "application/zip";
                req.UserAgent = AppInfo.UserAgent;
                req.Timeout = 20000;
                req.ReadWriteTimeout = 20000;
                req.Headers["X-Hachihi-Version"] = AppInfo.Version;
                req.Headers["X-Hachihi-File"] = Path.GetFileName(zipPath);
                req.ContentLength = data.Length;
                using (Stream s = req.GetRequestStream()) s.Write(data, 0, data.Length);
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    return (int)resp.StatusCode >= 200 && (int)resp.StatusCode < 300;
                }
            }
            catch (Exception e)
            {
                Logger.LogError("CrashReporter.TryUpload", e);
                return false;
            }
        }

        private class WaitCursor : IDisposable
        {
            private readonly Cursor _old = Cursor.Current;
            public WaitCursor() { Cursor.Current = Cursors.WaitCursor; }
            public void Dispose() { Cursor.Current = _old; }
        }
    }

    internal class CrashDialog : Form
    {
        public CrashDialog(Exception ex, bool canContinue)
        {
            Text = AppInfo.ProductName + " - Đã xảy ra lỗi";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = true;
            ClientSize = new Size(560, 330);
            Font = new Font("Segoe UI", 9F);

            Label head = new Label
            {
                Left = 16, Top = 14, Width = 528, Height = 48,
                Text = canContinue
                    ? "Chương trình gặp một lỗi không mong muốn. Lỗi đã được ghi lại. Bạn có thể tiếp tục làm việc, nhưng nên lưu kết quả và gửi log cho chúng tôi."
                    : "Chương trình gặp lỗi nghiêm trọng và sẽ phải đóng. Lỗi đã được ghi lại — vui lòng gửi log để chúng tôi khắc phục."
            };
            TextBox detail = new TextBox
            {
                Left = 16, Top = 68, Width = 528, Height = 190, Multiline = true, ReadOnly = true,
                ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font("Consolas", 8.5F),
                Text = ex != null ? ex.GetType().Name + ": " + ex.Message + "\r\n\r\n" + (ex.StackTrace ?? "").Replace("\n", "\r\n") : "(không có chi tiết)"
            };
            Label path = new Label { Left = 16, Top = 264, Width = 528, Height = 18, ForeColor = Color.DimGray, Text = "Log: " + Logger.CurrentLogPath };

            Button send = new Button { Left = 16, Top = 290, Width = 130, Height = 30, Text = "Gửi log..." };
            send.Click += delegate { CrashReporter.SendLog(this, ex); };
            Button cont = new Button { Left = 340, Top = 290, Width = 100, Height = 30, Text = "Tiếp tục", DialogResult = DialogResult.OK, Enabled = canContinue };
            Button quit = new Button { Left = 446, Top = 290, Width = 98, Height = 30, Text = "Thoát", DialogResult = DialogResult.Abort };

            Controls.AddRange(new Control[] { head, detail, path, send, cont, quit });
            AcceptButton = canContinue ? cont : quit;
        }
    }
}
