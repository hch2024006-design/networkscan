// ChannelAdvisor - goi y kenh WiFi it nhieu nhat tu danh sach AP xung quanh (C# 5)

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using WifiPro;

namespace HachihiNetworkScanner.UI
{
    class ChannelAdvice
    {
        public int Rec24, Rec5;                 // kenh de xuat (0 = khong co du lieu)
        public string Detail24 = "", Detail5 = "";
        public string Current = "";             // nhan xet kenh dang dung
        public string Summary = "";
    }

    static class ChannelAdvisor
    {
        // diem nhieu cua kenh ch: tong (rssi+100) cua cac AP chong lan, trong so giam theo khoang cach kenh
        static double Score(IEnumerable<WifiAp> aps, int ch, int reach, bool skipConnected)
        {
            double sum = 0;
            foreach (var a in aps)
            {
                if (skipConnected && a.Connected) continue;
                int d = Math.Abs(a.Channel - ch);
                if (d >= reach) continue;
                double w = 1.0 - (double)d / reach;
                sum += Math.Max(0, a.Rssi + 100) * w;
            }
            return sum;
        }

        public static ChannelAdvice Analyze(List<WifiAp> aps)
        {
            var adv = new ChannelAdvice();
            if (aps == null || aps.Count == 0)
            {
                adv.Summary = "Chưa có dữ liệu mạng xung quanh để gợi ý kênh.";
                return adv;
            }

            var b24 = aps.Where(a => a.Band == "2.4").ToList();
            var b5 = aps.Where(a => a.Band == "5").ToList();
            var me = aps.FirstOrDefault(a => a.Connected);

            if (b24.Count > 0 || me == null || me.Band == "2.4")
            {
                int[] cand = { 1, 6, 11 };
                int best = cand.OrderBy(c => Score(b24, c, 5, true)).First();
                adv.Rec24 = best;
                var sb = new StringBuilder();
                foreach (int c in cand)
                    sb.Append("Kênh " + c + ": " + b24.Count(a => Math.Abs(a.Channel - c) < 5 && !a.Connected) + " AP chồng lấn   ");
                adv.Detail24 = sb.ToString().Trim();
            }
            if (b5.Count > 0 || (me != null && me.Band == "5"))
            {
                int[] cand = { 36, 40, 44, 48, 149, 153, 157, 161 };
                int best = cand.OrderBy(c => Score(b5, c, 4, true)).First();
                adv.Rec5 = best;
                adv.Detail5 = "Kênh " + best + ": " + b5.Count(a => Math.Abs(a.Channel - best) < 4 && !a.Connected) + " AP chồng lấn (ít nhất trong các kênh 20 MHz không DFS)";
            }

            if (me != null)
            {
                int reach = me.Band == "2.4" ? 5 : 4;
                var others = aps.Where(a => !a.Connected && a.Band == me.Band && Math.Abs(a.Channel - me.Channel) < reach && a.Rssi > -80).ToList();
                int rec = me.Band == "2.4" ? adv.Rec24 : adv.Rec5;
                if (others.Count == 0)
                    adv.Current = "Kênh " + me.Channel + " (" + me.Band + " GHz) đang sạch: không có AP mạnh nào chồng lấn.";
                else
                    adv.Current = "Kênh " + me.Channel + " (" + me.Band + " GHz) có " + others.Count + " AP chồng lấn"
                        + (rec != 0 && rec != me.Channel ? " → nên đổi sang kênh " + rec + " trên router." : ".");
            }

            var s = new StringBuilder();
            if (adv.Rec24 != 0) s.Append("2.4 GHz: nên dùng kênh " + adv.Rec24 + ".  ");
            if (adv.Rec5 != 0) s.Append("5 GHz: nên dùng kênh " + adv.Rec5 + ".  ");
            if (adv.Current.Length > 0) s.Append(adv.Current);
            adv.Summary = s.ToString().Trim();
            return adv;
        }
    }
}
