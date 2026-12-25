using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HachihiNetworkScanner.UI
{
    // Luu cai dat nguoi dung (key=value) vao %AppData%\HachihiNetworkScanner\settings.ini
    static class AppSettings
    {
        static readonly object Sync = new object();
        static Dictionary<string, string> data;
        static string path;

        public static string Dir
        {
            get
            {
                string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HachihiNetworkScanner");
                try { Directory.CreateDirectory(d); } catch { }
                return d;
            }
        }

        static void EnsureLoaded()
        {
            if (data != null) return;
            data = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                path = Path.Combine(Dir, "settings.ini");
                if (File.Exists(path))
                    foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                    {
                        int eq = line.IndexOf('=');
                        if (eq <= 0 || line.StartsWith("#")) continue;
                        data[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Replace("\\n", "\n");
                    }
            }
            catch { }
        }

        public static string Get(string key, string def)
        {
            lock (Sync)
            {
                EnsureLoaded();
                string v;
                return data.TryGetValue(key, out v) ? v : def;
            }
        }

        public static int GetInt(string key, int def)
        {
            int n;
            return int.TryParse(Get(key, ""), out n) ? n : def;
        }

        public static bool GetBool(string key, bool def)
        {
            string v = Get(key, null);
            if (v == null) return def;
            return v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase);
        }

        public static void Set(string key, string value)
        {
            lock (Sync)
            {
                EnsureLoaded();
                data[key] = value ?? "";
                Save();
            }
        }

        public static void SetInt(string key, int v) { Set(key, v.ToString()); }
        public static void SetBool(string key, bool v) { Set(key, v ? "1" : "0"); }

        static void Save()
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("# Hachihi Network Scanner - cai dat nguoi dung");
                foreach (var kv in data) sb.AppendLine(kv.Key + "=" + (kv.Value ?? "").Replace("\r", "").Replace("\n", "\\n"));
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }
    }
}
