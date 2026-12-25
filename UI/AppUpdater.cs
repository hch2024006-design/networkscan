// AppUpdater - Kiem tra ban moi tren GitHub Releases, tai file exe moi, xac minh, thay the ban dang chay.
// Quy uoc release: tag "vX.Y.Z", dinh kem 1 file .exe (ten bat ky, uu tien ten co "HachihiNetworkScanner"),
// tuy chon: file "<ten exe>.sha256" hoac "SHA256SUMS.txt" de xac minh toan ven.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using HachihiNetworkScanner.Core;

namespace HachihiNetworkScanner.UI
{
    class UpdateInfo
    {
        public Version Latest;
        public string Tag, Notes, PageUrl, ExeUrl, ExeName, Sha256;
        public long Size;
        public bool IsNewer;
    }

    static class AppUpdater
    {
        public const string ApplyArg = "--apply-update";

        // Repo "chu-so-huu/ten-repo". Co the ghi de bang khoa cai dat update.repo (file settings.ini).
        public static string Repo { get { return AppSettings.Get("update.repo", AppInfo.UpdateRepo).Trim(); } }

        static void Tls()
        {
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072 | (SecurityProtocolType)768; } catch { }
        }

        public static Version Current
        {
            get { Version v; return Version.TryParse(AppInfo.Version, out v) ? v : new Version(0, 0, 0); }
        }

        static bool TryParseTag(string tag, out Version v)
        {
            v = null;
            if (string.IsNullOrEmpty(tag)) return false;
            var m = Regex.Match(tag, @"(\d+(?:\.\d+){1,3})");
            return m.Success && Version.TryParse(m.Groups[1].Value, out v);
        }

        // Chi chap nhan HTTPS toi github.com / *.github.com / *.githubusercontent.com
        public static bool IsAllowedUrl(string url)
        {
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != Uri.UriSchemeHttps) return false;
            string h = u.Host.ToLowerInvariant();
            return h == "github.com" || h.EndsWith(".github.com") || h == "githubusercontent.com" || h.EndsWith(".githubusercontent.com");
        }

        static HttpWebRequest NewReq(string url, string accept)
        {
            Tls();
            var rq = (HttpWebRequest)WebRequest.Create(url);
            rq.UserAgent = AppInfo.UserAgent + " (updater)";
            rq.Accept = accept;
            rq.Timeout = 20000; rq.ReadWriteTimeout = 30000;
            rq.Proxy = WebRequest.GetSystemWebProxy();
            if (rq.Proxy != null) rq.Proxy.Credentials = CredentialCache.DefaultCredentials;
            return rq;
        }

        static string GetText(string url, string accept)
        {
            var rq = NewReq(url, accept);
            using (var rs = (HttpWebResponse)rq.GetResponse())
            {
                if (!IsAllowedUrl(rs.ResponseUri.ToString())) throw new Exception("URL chuyển hướng không hợp lệ");
                using (var sr = new StreamReader(rs.GetResponseStream(), Encoding.UTF8)) return sr.ReadToEnd();
            }
        }

        /// <summary>Tra GitHub API (khong can dang nhap voi repo public). Nem Exception neu loi mang / repo sai.</summary>
        public static UpdateInfo Check()
        {
            string repo = Repo;
            if (!Regex.IsMatch(repo, @"^[A-Za-z0-9._-]+/[A-Za-z0-9._-]+$") || repo == AppInfo.UpdateRepoPlaceholder)
                throw new Exception("Chưa cấu hình kho GitHub (owner/repo). Đặt khoá update.repo trong settings.ini hoặc sửa AppInfo.UpdateRepo.");
            string json;
            try { json = GetText("https://api.github.com/repos/" + repo + "/releases/latest", "application/vnd.github+json"); }
            catch (WebException ex)
            {
                var hr = ex.Response as HttpWebResponse;
                if (hr != null && hr.StatusCode == HttpStatusCode.NotFound) throw new Exception("Không tìm thấy release nào ở " + repo + " (kho chưa có bản phát hành hoặc là kho riêng tư).");
                if (hr != null && (int)hr.StatusCode == 403) throw new Exception("GitHub tạm giới hạn truy vấn (rate limit). Thử lại sau ít phút.");
                throw new Exception("Không kết nối được GitHub: " + ex.Message);
            }
            var ser = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };
            var root = ser.DeserializeObject(json) as Dictionary<string, object>;
            if (root == null) throw new Exception("Phản hồi GitHub không hợp lệ");
            var info = new UpdateInfo();
            info.Tag = Str(root, "tag_name");
            info.Notes = Str(root, "body");
            info.PageUrl = Str(root, "html_url");
            Version latest;
            if (!TryParseTag(info.Tag, out latest)) throw new Exception("Tên tag '" + info.Tag + "' không phải số phiên bản (vd v3.1.0).");
            info.Latest = latest;
            info.IsNewer = Norm(latest) > Norm(Current);

            var assets = root.ContainsKey("assets") ? root["assets"] as object[] : null;
            var list = new List<Dictionary<string, object>>();
            if (assets != null) foreach (var a in assets) { var d = a as Dictionary<string, object>; if (d != null) list.Add(d); }
            var exes = list.Where(d => Str(d, "name").EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !Str(d, "name").ToLowerInvariant().Contains("setup")).ToList();
            var pick = exes.FirstOrDefault(d => Str(d, "name").IndexOf("NetworkScanner", StringComparison.OrdinalIgnoreCase) >= 0) ?? exes.FirstOrDefault();
            if (pick != null)
            {
                info.ExeName = Str(pick, "name");
                info.ExeUrl = Str(pick, "browser_download_url");
                try { info.Size = Convert.ToInt64(pick["size"]); } catch { }
                string dg = Str(pick, "digest");                  // "sha256:abcd..." (GitHub bổ sung từ 2025)
                if (dg.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)) info.Sha256 = dg.Substring(7).Trim().ToLowerInvariant();
                if (string.IsNullOrEmpty(info.Sha256))
                {
                    var side = list.FirstOrDefault(d => Str(d, "name").Equals(info.ExeName + ".sha256", StringComparison.OrdinalIgnoreCase))
                            ?? list.FirstOrDefault(d => Str(d, "name").Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase));
                    if (side != null && IsAllowedUrl(Str(side, "browser_download_url")))
                    {
                        try
                        {
                            string txt = GetText(Str(side, "browser_download_url"), "text/plain");
                            foreach (string line in txt.Split('\n'))
                            {
                                var m = Regex.Match(line.Trim(), @"^([0-9a-fA-F]{64})(?:\s+\*?(.+))?$");
                                if (!m.Success) continue;
                                string fn = m.Groups[2].Success ? m.Groups[2].Value.Trim() : null;
                                if (fn == null || fn.Equals(info.ExeName, StringComparison.OrdinalIgnoreCase)) { info.Sha256 = m.Groups[1].Value.ToLowerInvariant(); break; }
                            }
                        }
                        catch { }
                    }
                }
            }
            AppSettings.Set("update.lastCheck", DateTime.UtcNow.ToString("o"));
            return info;
        }

        static Version Norm(Version v) { return new Version(v.Major, v.Minor, Math.Max(0, v.Build), 0); }
        static string Str(Dictionary<string, object> d, string k) { object o; return d.TryGetValue(k, out o) && o != null ? o.ToString() : ""; }

        /// <summary>Tai file ve thu muc tam, kiem tra SHA256 (neu co) + phien ban cua file exe. Tra ve duong dan file da xac minh.</summary>
        public static string Download(UpdateInfo info, Action<long, long> progress, CancellationToken ct)
        {
            if (info == null || string.IsNullOrEmpty(info.ExeUrl)) throw new Exception("Bản phát hành không đính kèm file .exe");
            if (!IsAllowedUrl(info.ExeUrl)) throw new Exception("Địa chỉ tải không hợp lệ");
            string dir = Path.Combine(Path.GetTempPath(), "HachihiUpdate");
            Directory.CreateDirectory(dir);
            string tmp = Path.Combine(dir, "HachihiNetworkScanner_" + info.Latest + ".exe");
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }

            var rq = NewReq(info.ExeUrl, "application/octet-stream");
            rq.Timeout = 30000;
            using (var rs = (HttpWebResponse)rq.GetResponse())
            {
                if (!IsAllowedUrl(rs.ResponseUri.ToString())) throw new Exception("URL chuyển hướng không hợp lệ");
                long total = rs.ContentLength > 0 ? rs.ContentLength : info.Size;
                using (var inp = rs.GetResponseStream())
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    var buf = new byte[81920]; long done = 0; int n;
                    while ((n = inp.Read(buf, 0, buf.Length)) > 0)
                    {
                        ct.ThrowIfCancellationRequested();
                        fs.Write(buf, 0, n); done += n;
                        if (progress != null) progress(done, total);
                    }
                }
            }
            try
            {
                var fi = new FileInfo(tmp);
                if (fi.Length < 100 * 1024) throw new Exception("File tải về quá nhỏ, có thể bị lỗi.");
                using (var f = File.OpenRead(tmp))
                {
                    int b1 = f.ReadByte(), b2 = f.ReadByte();
                    if (b1 != 'M' || b2 != 'Z') throw new Exception("File tải về không phải chương trình Windows (.exe).");
                }
                if (!string.IsNullOrEmpty(info.Sha256))
                {
                    string got = Sha256Of(tmp);
                    if (!got.Equals(info.Sha256, StringComparison.OrdinalIgnoreCase)) throw new Exception("Sai mã SHA256 — file có thể bị lỗi hoặc bị can thiệp. Đã huỷ cập nhật.");
                }
                Version fv;
                var vi = FileVersionInfo.GetVersionInfo(tmp);
                if (Version.TryParse(vi.FileVersion ?? "", out fv) && Norm(fv) != Norm(info.Latest))
                    throw new Exception("Phiên bản trong file (" + vi.FileVersion + ") không khớp tag " + info.Tag + ". Đã huỷ cập nhật.");
            }
            catch { try { File.Delete(tmp); } catch { } throw; }
            return tmp;
        }

        public static string Sha256Of(string path)
        {
            using (var sha = SHA256.Create())
            using (var f = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
        }

        static bool DirWritable(string dir)
        {
            try
            {
                string p = Path.Combine(dir, ".hachihi_w_" + Guid.NewGuid().ToString("N"));
                File.WriteAllText(p, "x"); File.Delete(p); return true;
            }
            catch { return false; }
        }

        /// <summary>Chay file moi o che do "ap dung cap nhat" (xin quyen Admin neu thu muc cai dat can), roi ung dung hien tai phai thoat.</summary>
        public static void LaunchApply(string newExe)
        {
            string target = Application.ExecutablePath;
            var psi = new ProcessStartInfo(newExe,
                ApplyArg + " \"" + target + "\" " + Process.GetCurrentProcess().Id)
            { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(newExe) };
            if (!DirWritable(Path.GetDirectoryName(target))) psi.Verb = "runas";
            Process.Start(psi);   // Win32Exception neu nguoi dung tu choi UAC -> noi goi bat va bao
        }

        /// <summary>Goi dau Main(). Neu chay voi --apply-update: doi ban cu thoat, ghi de, mo lai ban moi, tra ve true (Main phai thoat).</summary>
        public static bool TryHandleApply(string[] args)
        {
            if (args == null || args.Length < 3 || args[1] != ApplyArg) return false;
            string target = args[2]; int pid;
            int.TryParse(args.Length > 3 ? args[3] : "0", out pid);
            string self = Application.ExecutablePath;
            string bak = target + ".bak";
            try
            {
                Logger.LogInfo("Update", "Áp dụng cập nhật -> " + target);
                if (pid > 0) { try { var p = Process.GetProcessById(pid); p.WaitForExit(30000); } catch { } }
                if (!Path.GetFileName(target).EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return true;
                bool ok = false; Exception last = null;
                for (int i = 0; i < 25 && !ok; i++)
                {
                    try
                    {
                        if (File.Exists(target)) File.Copy(target, bak, true);
                        File.Copy(self, target, true);
                        ok = true;
                    }
                    catch (Exception ex) { last = ex; Thread.Sleep(400); }
                }
                if (!ok)
                {
                    try { if (File.Exists(bak)) File.Copy(bak, target, true); } catch { }
                    Logger.LogError("Update", last);
                    I18n.Box("Không ghi đè được chương trình:\n" + (last == null ? "" : last.Message) + "\n\nBản cũ vẫn được giữ nguyên.",
                        "Cập nhật thất bại", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return true;
                }
                try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(target) }); } catch { }
            }
            catch (Exception ex) { Logger.LogError("Update", ex); }
            return true;
        }

        /// <summary>Don file tam cua lan cap nhat truoc (goi luc khoi dong, khong bao loi).</summary>
        public static void Cleanup()
        {
            try
            {
                string dir = Path.Combine(Path.GetTempPath(), "HachihiUpdate");
                if (Directory.Exists(dir)) foreach (var f in Directory.GetFiles(dir)) { try { File.Delete(f); } catch { } }
            }
            catch { }
        }

        // ---------------- Giao dien ----------------

        public static bool AutoDue()
        {
            if (!AppSettings.GetBool("update.auto", true)) return false;
            DateTime last;
            if (DateTime.TryParse(AppSettings.Get("update.lastCheck", ""), null, System.Globalization.DateTimeStyles.RoundtripKind, out last))
                return (DateTime.UtcNow - last.ToUniversalTime()).TotalHours >= 12;
            return true;
        }

        /// <summary>Kiem tra nen luc khoi dong: chi bao bang thong bao noi, KHONG tu cai.</summary>
        public static void AutoCheckAsync(Control ui)
        {
            if (!AutoDue()) return;
            Task.Run(() =>
            {
                try
                {
                    Thread.Sleep(6000);
                    var info = Check();
                    if (info.IsNewer && info.ExeUrl != null && !ui.IsDisposed)
                        ui.BeginInvoke((Action)(() => ToastForm.Show(AlertLevel.Info, "Có bản mới " + info.Tag,
                            "Vào Cài đặt > \"Kiểm tra cập nhật\" để cập nhật (bạn đang dùng " + AppInfo.FullLabel + ").")));
                }
                catch (Exception ex) { Logger.LogInfo("Update", "Auto-check: " + ex.Message); }
            });
        }

        /// <summary>Luong day du khi nguoi dung bam nut: tim ban moi -> xac nhan -> tai -> thay the -> khoi dong lai.</summary>
        public static void RunInteractive(IWin32Window owner, Action<string> status)
        {
            Action<string> st = status ?? delegate { };
            st("Đang kiểm tra bản mới...");
            Task.Run(() => { try { return Tuple.Create(Check(), (string)null); } catch (Exception ex) { return Tuple.Create((UpdateInfo)null, ex.Message); } })
            .ContinueWith(t =>
            {
                var ctl = owner as Control;
                Action act = delegate { Continue(owner, t.Result.Item1, t.Result.Item2, st); };
                if (ctl != null && !ctl.IsDisposed) ctl.BeginInvoke(act); else act();
            });
        }

        static void Continue(IWin32Window owner, UpdateInfo info, string err, Action<string> st)
        {
            if (err != null) { st("Lỗi: " + err); I18n.Box(owner, err, "Kiểm tra cập nhật", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (!info.IsNewer)
            {
                st("Bạn đang dùng bản mới nhất (" + AppInfo.FullLabel + ").");
                I18n.Box(owner, "Bạn đang dùng bản mới nhất: " + AppInfo.FullLabel + ".", "Kiểm tra cập nhật", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            st("Có bản mới: " + info.Tag);
            if (string.IsNullOrEmpty(info.ExeUrl))
            {
                if (I18n.Box(owner, "Có bản mới " + info.Tag + " nhưng chưa có file .exe đính kèm để tự cập nhật.\nMở trang tải về?", "Cập nhật", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes && IsAllowedUrl(info.PageUrl))
                    try { Process.Start(info.PageUrl); } catch { }
                return;
            }
            string notes = (info.Notes ?? "").Trim();
            if (notes.Length > 700) notes = notes.Substring(0, 700) + "…";
            string msg = "Có bản mới: " + info.Tag + "  (đang dùng " + AppInfo.FullLabel + ")\n" +
                         "Tệp: " + info.ExeName + (info.Size > 0 ? "  (" + (info.Size / 1048576.0).ToString("0.0") + " MB)" : "") + "\n" +
                         (string.IsNullOrEmpty(info.Sha256) ? "⚠ Bản phát hành không có mã SHA256 để xác minh.\n" : "Sẽ xác minh SHA256 sau khi tải.\n") +
                         (notes.Length > 0 ? "\nNội dung bản mới:\n" + notes + "\n" : "") +
                         "\nTải về và cập nhật ngay? Chương trình sẽ tự đóng và mở lại (bản cũ được giữ ở file .bak).";
            if (I18n.Box(owner, msg, "Cập nhật Hachihi Network Scanner", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            DownloadAndApply(owner, info, st);
        }

        static void DownloadAndApply(IWin32Window owner, UpdateInfo info, Action<string> st)
        {
            var cts = new CancellationTokenSource();
            var dlg = new Form
            {
                Text = "Đang tải bản cập nhật", Width = 440, Height = 150, FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
                BackColor = AppTheme.Bg, ForeColor = AppTheme.Text, Font = new Font("Segoe UI", 9.5f)
            };
            var lbl = new Label { Left = 16, Top = 14, Width = 400, Height = 22, Text = "Đang tải " + info.Tag + "..." };
            var pb = new ProgressBar { Left = 16, Top = 42, Width = 400, Height = 20, Maximum = 1000 };
            var cancel = new Button { Text = "Huỷ", Left = 326, Top = 76, Width = 90, Height = 28, FlatStyle = FlatStyle.System };
            cancel.Click += delegate { cts.Cancel(); };
            dlg.Controls.AddRange(new Control[] { lbl, pb, cancel });
            string file = null; string error = null;
            dlg.Shown += delegate
            {
                Task.Run(() =>
                {
                    try
                    {
                        file = Download(info, (d, tot) =>
                        {
                            if (dlg.IsDisposed) return;
                            dlg.BeginInvoke((Action)(() =>
                            {
                                if (tot > 0) pb.Value = (int)Math.Min(1000, d * 1000 / tot);
                                lbl.Text = "Đang tải " + info.Tag + ": " + (d / 1048576.0).ToString("0.0") + (tot > 0 ? " / " + (tot / 1048576.0).ToString("0.0") : "") + " MB";
                            }));
                        }, cts.Token);
                    }
                    catch (OperationCanceledException) { error = "cancel"; }
                    catch (Exception ex) { error = ex.Message; }
                    try { dlg.BeginInvoke((Action)(() => dlg.Close())); } catch { }
                });
            };
            dlg.ShowDialog(owner as IWin32Window);
            dlg.Dispose();
            if (error == "cancel") { st("Đã huỷ cập nhật."); return; }
            if (error != null) { st("Lỗi: " + error); I18n.Box(owner, error, "Cập nhật thất bại", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            try
            {
                LaunchApply(file);
                Logger.LogInfo("Update", "Khởi chạy trình cập nhật " + info.Tag);
                Application.Exit();
            }
            catch (Exception ex)
            {
                st("Không chạy được trình cập nhật: " + ex.Message);
                I18n.Box(owner, "Không thể bắt đầu cập nhật (có thể bạn đã từ chối quyền Quản trị):\n" + ex.Message, "Cập nhật", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
