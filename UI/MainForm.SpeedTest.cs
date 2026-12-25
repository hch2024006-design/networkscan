using System;
using System.Windows.Forms;

namespace HachihiNetworkScanner.UI
{
    // Tab "SPEED TEST": do toc do duong truyen (ping / jitter / download / upload) - UI\SpeedTestPanel.cs
    public partial class MainForm
    {
        private TabPage tabSpeed;
        private SpeedTestPanel speedPanel;

        private void InitializeSpeedTestTab()
        {
            speedPanel = new SpeedTestPanel { Dock = DockStyle.Fill };

            tabSpeed = new TabPage("\u26A1 SPEED TEST");
            tabSpeed.Padding = new Padding(0);
            tabSpeed.UseVisualStyleBackColor = false;
            tabSpeed.BackColor = System.Drawing.Color.FromArgb(15, 23, 42);
            tabSpeed.Controls.Add(speedPanel);

            // Add truoc, doi form Load roi moi Insert (xem ghi chu o MainForm.Wifi.cs)
            tabControlMain.TabPages.Add(tabSpeed);
            this.Load += delegate { MoveSpeedTabBeforeAbout(); };
        }

        private void MoveSpeedTabBeforeAbout()
        {
            try
            {
                int ia = tabControlMain.TabPages.IndexOf(tabAbout);
                int isp = tabControlMain.TabPages.IndexOf(tabSpeed);
                if (ia < 0 || isp < 0 || isp == ia - 1) return;

                TabPage keep = tabControlMain.SelectedTab;
                tabControlMain.TabPages.Remove(tabSpeed);
                ia = tabControlMain.TabPages.IndexOf(tabAbout);
                tabControlMain.TabPages.Insert(ia, tabSpeed);
                if (keep != null) tabControlMain.SelectedTab = keep;
            }
            catch { }
        }
    }
}
