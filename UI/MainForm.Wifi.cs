using System;
using System.Windows.Forms;

namespace HachihiNetworkScanner.UI
{
    // Tab "WIFI METER": nhung WifiPro.WifiProPanel (UI\WifiProPanel.cs) vao TabControl chinh.
    public partial class MainForm
    {
        private TabPage tabWifi;
        private WifiPro.WifiProPanel wifiPanel;

        private void InitializeWifiTab()
        {
            wifiPanel = new WifiPro.WifiProPanel { Dock = DockStyle.Fill };

            tabWifi = new TabPage("\U0001F4F6 WIFI METER");
            tabWifi.Padding = new Padding(0);
            tabWifi.UseVisualStyleBackColor = false;
            tabWifi.BackColor = System.Drawing.Color.FromArgb(15, 23, 42); // cung nen voi cac tab khac
            tabWifi.Controls.Add(wifiPanel);

            // QUAN TRONG: TabPages.Insert() khi TabControl chua co handle se KHONG hien tab (loi cua WinForms).
            // Add() thi luon hoat dong (giong code cua Designer), nen Add truoc, doi cho sau khi form Load.
            tabControlMain.TabPages.Add(tabWifi);
            this.Load += delegate { MoveWifiTabBeforeAbout(); };

            // dau hieu nhan biet: tieu de cua so co them "+ WiFi Meter" (neu khong thay => dang chay exe cu)
            this.Text += "  +  WiFi Meter";
        }

        // Dua tab WiFi len truoc tab "Ve HACHIHI" (luc nay handle da duoc tao nen Insert hoat dong)
        private void MoveWifiTabBeforeAbout()
        {
            try
            {
                int ia = tabControlMain.TabPages.IndexOf(tabAbout);
                int iw = tabControlMain.TabPages.IndexOf(tabWifi);
                if (ia < 0 || iw < 0 || iw == ia - 1) return;

                TabPage keep = tabControlMain.SelectedTab;
                tabControlMain.TabPages.Remove(tabWifi);
                ia = tabControlMain.TabPages.IndexOf(tabAbout);
                tabControlMain.TabPages.Insert(ia, tabWifi);
                if (keep != null) tabControlMain.SelectedTab = keep;
            }
            catch { }
        }
    }
}
