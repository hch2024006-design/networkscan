using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using HachihiNetworkScanner.Core;
using HachihiNetworkScanner.Models;

namespace HachihiNetworkScanner.UI
{
    // Danh sách thiết bị chuẩn + cảnh báo thiết bị lạ (rogue device)
    public partial class MainForm
    {
        private List<BaselineEntry> _baseline = new List<BaselineEntry>();
        private readonly Dictionary<string, RogueFinding> _rogueByIp = new Dictionary<string, RogueFinding>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _baselineHinted = new HashSet<string>();
        private string _scanSubnetText = "";
        private string _lastNetKey = "";
        private bool _rogueEvaluated;   // true = đã có danh sách chuẩn và đã đối chiếu (báo cáo quản trị cần phân biệt với "chưa có danh sách chuẩn")

        private void InitBaseline()
        {
            _baseline = DeviceBaseline.Load();
            gridLan.CellFormatting += GridLan_RogueFormatting;
            gridLan.CellToolTipTextNeeded += GridLan_RogueToolTip;
        }

        private string CurrentNetKey()
        {
            return DeviceBaseline.NetworkKey(NetworkUtils.GetDefaultGateway(), NetworkUtils.LoadArpCache(), _scanSubnetText);
        }

        // gọi khi quét xong
        private void CheckRogueDevices()
        {
            try
            {
                _rogueByIp.Clear();
                _rogueEvaluated = false;
                string gw = NetworkUtils.GetDefaultGateway();
                string netKey = DeviceBaseline.NetworkKey(gw, NetworkUtils.LoadArpCache(), _scanSubnetText);
                _lastNetKey = netKey;

                List<BaselineEntry> baseline = DeviceBaseline.ForNetwork(_baseline, netKey);
                if (baseline.Count == 0)
                {
                    if (_allDevices.Count > 0 && _baselineHinted.Add(netKey))
                        AlertService.Raise(AlertLevel.Info, "Chưa có danh sách thiết bị chuẩn cho mạng này",
                            "Nếu mạng đang sạch, bấm Ctrl+K → \"Đặt kết quả quét làm danh sách chuẩn\". Lần quét sau app sẽ báo thiết bị lạ.", "baseline");
                    gridLan.Invalidate();
                    return;
                }

                List<RogueFinding> findings = DeviceBaseline.Evaluate(baseline, _allDevices, gw);
                foreach (RogueFinding f in findings) _rogueByIp[f.Device.IpAddress] = f;
                _rogueEvaluated = true;
                gridLan.Invalidate();

                int crit = findings.Count(f => f.Severity == "CRITICAL");
                int warn = findings.Count(f => f.Severity == "WARNING");
                int info = findings.Count(f => f.Severity == "INFO");
                if (findings.Count == 0)
                {
                    lblStatus.Text += "  ✔ Không có thiết bị lạ (" + baseline.Count + " thiết bị chuẩn).";
                    return;
                }

                string detail = string.Join("; ", findings.Where(f => f.Severity != "INFO").Take(5)
                    .Select(f => f.Device.IpAddress + " (" + f.Device.Brand + ")").ToArray());
                if (detail.Length == 0) detail = info + " thiết bị MAC ngẫu nhiên chưa duyệt";
                AlertService.Raise(crit > 0 ? AlertLevel.Critical : warn > 0 ? AlertLevel.Warning : AlertLevel.Info,
                    "Phát hiện thiết bị lạ: " + (crit + warn) + (info > 0 ? " (+" + info + " MAC ngẫu nhiên)" : ""),
                    (crit > 0 ? findings.First(f => f.Severity == "CRITICAL").Message : detail), "baseline");
                lblStatus.Text += "  ⚠ " + (crit + warn) + " thiết bị lạ.";
            }
            catch (Exception ex)
            {
                Logger.LogError("MainForm.CheckRogueDevices", ex);
            }
        }

        private void GridLan_RogueFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || _rogueByIp.Count == 0) return;
            object v = gridLan.Rows[e.RowIndex].Cells[2].Value;
            if (v == null) return;
            RogueFinding f;
            if (!_rogueByIp.TryGetValue(v.ToString(), out f)) return;

            e.CellStyle.BackColor = f.Severity == "CRITICAL" ? Color.FromArgb(90, 28, 28)
                                  : f.Severity == "WARNING" ? Color.FromArgb(84, 56, 20)
                                  : Color.FromArgb(40, 52, 76);
        }

        private void GridLan_RogueToolTip(object sender, DataGridViewCellToolTipTextNeededEventArgs e)
        {
            if (e.RowIndex < 0 || _rogueByIp.Count == 0) return;
            object v = gridLan.Rows[e.RowIndex].Cells[2].Value;
            RogueFinding f;
            if (v != null && _rogueByIp.TryGetValue(v.ToString(), out f)) e.ToolTipText = f.Message;
        }

        // ---------- thao tác ----------
        private void ApproveAllScanned()
        {
            if (_allDevices.Count == 0)
            {
                I18n.Box("Chưa có kết quả quét. Hãy quét mạng LAN trước.", "Danh sách chuẩn", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string netKey = CurrentNetKey();
            var online = _allDevices.Where(d => !(d.Status ?? "").Contains("Offline") && !(d.Status ?? "").Contains("Mất mạng")).ToList();
            if (I18n.Box("Đặt " + online.Count + " thiết bị đang online làm danh sách CHUẨN cho mạng này?\n\n" +
                    "Chỉ nên làm khi bạn chắc mạng đang sạch. Lần quét sau, thiết bị nào không có trong danh sách sẽ bị cảnh báo là lạ.",
                    "Danh sách chuẩn", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            DeviceBaseline.Approve(_baseline, netKey, online, NetworkUtils.GetDefaultGateway());
            DeviceBaseline.Save(_baseline);
            _lastNetKey = netKey;
            CheckRogueDevices();
            AlertService.Raise(AlertLevel.Success, "Đã lưu danh sách chuẩn", online.Count + " thiết bị.", "baseline");
        }

        private void ApproveOne(string ip)
        {
            DeviceInfo dev = _allDevices.Find(d => d.IpAddress == ip);
            if (dev == null) return;
            DeviceBaseline.Approve(_baseline, CurrentNetKey(), new DeviceInfo[] { dev }, NetworkUtils.GetDefaultGateway());
            DeviceBaseline.Save(_baseline);
            CheckRogueDevices();
        }

        private void ClearBaseline()
        {
            string netKey = CurrentNetKey();
            if (I18n.Box("Xoá danh sách thiết bị chuẩn của mạng hiện tại?", "Danh sách chuẩn",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            DeviceBaseline.Clear(_baseline, netKey);
            DeviceBaseline.Save(_baseline);
            _rogueByIp.Clear();
            _rogueEvaluated = false;
            gridLan.Invalidate();
        }

        private ToolStripMenuItem BuildApproveMenuItem(string ip)
        {
            ToolStripMenuItem mi = new ToolStripMenuItem("✅ Duyệt thiết bị này (thêm vào danh sách chuẩn)");
            mi.Click += delegate { ApproveOne(ip); };
            return mi;
        }
    }
}
