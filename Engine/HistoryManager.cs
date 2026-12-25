using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml.Serialization;
using HachihiNetworkScanner.Core;
using HachihiNetworkScanner.Models;

namespace HachihiNetworkScanner.Engine
{
    public static class HistoryManager
    {
        private static readonly XmlSerializer SnapshotsSerializer = new XmlSerializer(typeof(List<ScanSnapshot>));

        /// <summary>Thông báo dễ hiểu khi lần đọc lịch sử gần nhất thất bại (null = đọc bình thường). Dùng cho màn "So sánh các lần quét".</summary>
        public static string LastLoadError { get; private set; }

        public static List<ScanSnapshot> LoadHistory()
        {
            LastLoadError = null;
            string path = null;
            try
            {
                path = Path.Combine(NetworkUtils.GetDataDirectory(), "history_snapshots.xml");
                if (File.Exists(path))
                {
                    using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read))
                    {
                        return (List<ScanSnapshot>)SnapshotsSerializer.Deserialize(fs) ?? new List<ScanSnapshot>();
                    }
                }
            }
            catch (Exception ex)
            {
                LastLoadError = "Không đọc được file lịch sử quét. Ứng dụng vẫn hoạt động bình thường; file lỗi được sao lưu lại để bạn không bị mất dữ liệu.";
                Logger.LogWarning("HistoryManager.LoadHistory", "Không đọc được lịch sử: " + ex.GetType().Name);
                try
                {
                    // Lần lưu kế tiếp sẽ ghi đè file này, nên sao lưu bản lỗi trước (không xoá/sửa file gốc)
                    if (path != null && File.Exists(path))
                        File.Copy(path, path + ".loi_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".bak", false);
                }
                catch { }
            }
            return new List<ScanSnapshot>();
        }

        public static void SaveHistory(List<ScanSnapshot> history)
        {
            try
            {
                string path = Path.Combine(NetworkUtils.GetDataDirectory(), "history_snapshots.xml");
                using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write))
                {
                    SnapshotsSerializer.Serialize(fs, history);
                }
            }
            catch
            {
            }
        }

        public static Dictionary<string, string> LoadDeviceNotes()
        {
            Dictionary<string, string> notes = new Dictionary<string, string>();
            try
            {
                string path = Path.Combine(NetworkUtils.GetDataDirectory(), "device_notes.txt");
                if (File.Exists(path))
                {
                    string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                    foreach (string line in lines)
                    {
                        if (string.IsNullOrWhiteSpace(line)) continue;
                        int idx = line.IndexOf('\t');
                        if (idx > 0)
                        {
                            string key = line.Substring(0, idx).Trim();
                            string val = line.Substring(idx + 1).Trim();
                            notes[key] = val;
                        }
                    }
                }
            }
            catch
            {
            }
            return notes;
        }

        public static void SaveDeviceNotes(Dictionary<string, string> notes)
        {
            try
            {
                string path = Path.Combine(NetworkUtils.GetDataDirectory(), "device_notes.txt");
                StringBuilder sb = new StringBuilder();
                foreach (var kvp in notes)
                {
                    sb.AppendLine(kvp.Key + "\t" + kvp.Value);
                }
                File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            }
            catch
            {
            }
        }

        public static NetworkDiffResult CompareSnapshots(ScanSnapshot prevSnap, ScanSnapshot currSnap)
        {
            NetworkDiffResult diff = new NetworkDiffResult();
            if (prevSnap == null || currSnap == null) return diff;

            Dictionary<string, DeviceInfo> prevMap = new Dictionary<string, DeviceInfo>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, DeviceInfo> currMap = new Dictionary<string, DeviceInfo>(StringComparer.OrdinalIgnoreCase);

            if (prevSnap.Devices != null)
            {
                foreach (var d in prevSnap.Devices)
                {
                    string k = d.GetDeviceKey();
                    if (!prevMap.ContainsKey(k)) prevMap[k] = d;
                }
            }

            if (currSnap.Devices != null)
            {
                foreach (var d in currSnap.Devices)
                {
                    string k = d.GetDeviceKey();
                    if (!currMap.ContainsKey(k)) currMap[k] = d;
                }
            }

            // New devices
            foreach (var kvp in currMap)
            {
                if (!prevMap.ContainsKey(kvp.Key))
                {
                    diff.NewDevices.Add(kvp.Value);
                }
                else
                {
                    DeviceInfo p = prevMap[kvp.Key];
                    DeviceInfo c = kvp.Value;
                    if (p.IpAddress != c.IpAddress)
                    {
                        diff.IpChangedDevices.Add(c);
                    }
                }
            }

            // Removed devices
            foreach (var kvp in prevMap)
            {
                if (!currMap.ContainsKey(kvp.Key))
                {
                    diff.RemovedDevices.Add(kvp.Value);
                }
            }

            return diff;
        }
    }
}
