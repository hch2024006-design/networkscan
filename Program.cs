using System;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;
using HachihiNetworkScanner.Core;
using HachihiNetworkScanner.UI;

namespace HachihiNetworkScanner
{
    static class Program
    {
        /// <summary>
        /// Điểm khởi nhập chính của ứng dụng Hachihi Network Scanner.
        /// </summary>
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main()
        {
            // Chế độ áp dụng cập nhật (do chính file exe mới chạy): ghi đè bản cũ rồi mở lại, không mở giao diện.
            try { if (AppUpdater.TryHandleApply(Environment.GetCommandLineArgs())) return; } catch { }
            AppUpdater.Cleanup();

            // Tuỳ chọn (Cài đặt > Hiển thị): báo cho Windows biết app tự xử lý DPI để chữ không bị mờ trên màn hình 125-200%.
            // Mặc định TẮT vì nhiều giao diện vẽ bằng pixel cố định có thể bị lệch khi bật. Phải gọi trước khi tạo cửa sổ nào.
            try { if (AppSettings.GetBool("ui.dpiAware", false)) SetProcessDPIAware(); } catch { }

            // Phải gọi trước khi tạo bất kỳ control nào
            CrashReporter.Install();

            // .NET 4.5 mặc định chỉ bật SSL3/TLS1.0 -> bật TLS 1.2/1.1 cho mọi kết nối HTTPS (speedtest, cập nhật OUI, Telegram...)
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072 | (SecurityProtocolType)768; } catch { }

            Logger.LogInfo("Startup", AppInfo.ProductName + " " + AppInfo.FullLabel + " | " + Environment.OSVersion + " | CLR " + Environment.Version);

            // Nạp bảng OUI nền để lần dùng đầu tiên (quét, tab WiFi) không bị khựng
            Task.Run(() => { try { DeviceClassifier.GetBrand("00:00:00:00:00:00"); } catch { } });

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            I18n.Start();   // Cài đặt > Ngôn ngữ: English -> dịch giao diện khi chạy (mặc định tiếng Việt, không tốn gì)

            try
            {
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                Logger.LogError("Main", ex);
                CrashReporter.ShowCrashDialog(ex, false);
            }
        }
    }
}
