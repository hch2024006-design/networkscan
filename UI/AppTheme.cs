// AppTheme - Bang mau / font dung chung + bo icon vector ve bang GDI+ (khong phu thuoc font emoji)
// C# 5, .NET Framework 4.5+.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace HachihiNetworkScanner.UI
{
    static class AppTheme
    {
        public static readonly Color Bg = Color.FromArgb(15, 23, 42);       // nen chinh (slate-900)
        public static readonly Color BgDeep = Color.FromArgb(11, 17, 32);   // sidebar / status bar
        public static readonly Color Panel = Color.FromArgb(30, 41, 59);    // the, thanh cong cu (slate-800)
        public static Color SidebarBg { get { return BgDeep; } }
        public static readonly Color PanelHover = Color.FromArgb(21, 31, 50);
        public static readonly Color Border = Color.FromArgb(51, 65, 85);   // duong vien (slate-700)
        public static readonly Color Text = Color.FromArgb(226, 232, 240);
        public static readonly Color Muted = Color.FromArgb(148, 163, 184);
        public static readonly Color Dim = Color.FromArgb(100, 116, 139);
        public static readonly Color Accent = Color.FromArgb(56, 189, 248); // sky
        public static readonly Color Blue = Color.FromArgb(37, 99, 235);
        public static readonly Color Purple = Color.FromArgb(167, 139, 250);
        public static readonly Color Amber = Color.FromArgb(251, 191, 36);
        public static readonly Color Orange = Color.FromArgb(249, 115, 22);
        public static readonly Color Good = Color.FromArgb(34, 197, 94);
        public static readonly Color Bad = Color.FromArgb(239, 68, 68);

        public static Color ForLevel(AlertLevel l)
        {
            switch (l)
            {
                case AlertLevel.Critical: return Bad;
                case AlertLevel.Warning: return Amber;
                case AlertLevel.Success: return Good;
                default: return Accent;
            }
        }

        public static GraphicsPath RoundRect(Rectangle r, int d)
        {
            var p = new GraphicsPath();
            if (d < 2) { p.AddRectangle(r); return p; }
            p.AddArc(r.Left, r.Top, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    // Bo icon net 24x24, ve bang duong vien -> sac net o moi do phan giai, doi mau theo trang thai.
    static class Icons
    {
        public static void Draw(Graphics g, string name, RectangleF box, Color color, float stroke)
        {
            if (string.IsNullOrEmpty(name)) return;
            GraphicsState st = g.Save();
            SmoothingMode oldSm = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(box.X, box.Y);
            g.ScaleTransform(box.Width / 24f, box.Height / 24f);
            using (var pen = new Pen(color, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var br = new SolidBrush(color))
            {
                switch (name)
                {
                    case "home":
                        g.DrawLines(pen, new[] { new PointF(3, 11), new PointF(12, 3), new PointF(21, 11) });
                        g.DrawLines(pen, new[] { new PointF(5.5f, 9.5f), new PointF(5.5f, 20), new PointF(18.5f, 20), new PointF(18.5f, 9.5f) });
                        g.DrawLines(pen, new[] { new PointF(10, 20), new PointF(10, 14), new PointF(14, 14), new PointF(14, 20) });
                        break;
                    case "devices":
                        g.DrawPath(pen, AppTheme.RoundRect(new Rectangle(3, 4, 18, 12), 3));
                        g.DrawLine(pen, 8, 20, 16, 20);
                        g.DrawLine(pen, 12, 16, 12, 20);
                        break;
                    case "topology":
                        g.DrawEllipse(pen, 9.5f, 9.5f, 5, 5);
                        g.DrawEllipse(pen, 9.5f, 2.5f, 5, 5);
                        g.DrawEllipse(pen, 2.5f, 16.5f, 5, 5);
                        g.DrawEllipse(pen, 16.5f, 16.5f, 5, 5);
                        g.DrawLine(pen, 12, 7.5f, 12, 9.5f);
                        g.DrawLine(pen, 10.3f, 14, 6.5f, 17f);
                        g.DrawLine(pen, 13.7f, 14, 17.5f, 17f);
                        break;
                    case "camera":
                        g.DrawPath(pen, AppTheme.RoundRect(new Rectangle(2, 7, 13, 10), 3));
                        g.DrawLines(pen, new[] { new PointF(15, 10.5f), new PointF(21.5f, 7), new PointF(21.5f, 17), new PointF(15, 13.5f) });
                        break;
                    case "shield":
                        using (var gp = new GraphicsPath())
                        {
                            gp.AddLine(12, 2.5f, 20, 5.5f);
                            gp.AddLine(20, 5.5f, 20, 11.5f);
                            gp.AddBezier(20, 11.5f, 20, 16.5f, 16, 19.5f, 12, 21.5f);
                            gp.AddBezier(12, 21.5f, 8, 19.5f, 4, 16.5f, 4, 11.5f);
                            gp.AddLine(4, 11.5f, 4, 5.5f);
                            gp.CloseFigure();
                            g.DrawPath(pen, gp);
                        }
                        g.DrawLines(pen, new[] { new PointF(8.5f, 12), new PointF(11, 14.5f), new PointF(15.5f, 9.5f) });
                        break;
                    case "plug":
                        g.DrawPath(pen, AppTheme.RoundRect(new Rectangle(3, 7, 18, 10), 3));
                        g.DrawLine(pen, 8, 11, 8, 14);
                        g.DrawLine(pen, 12, 11, 12, 14);
                        g.DrawLine(pen, 16, 11, 16, 14);
                        g.DrawLine(pen, 8, 17, 8, 20.5f);
                        g.DrawLine(pen, 16, 17, 16, 20.5f);
                        break;
                    case "history":
                        g.DrawEllipse(pen, 3, 3, 18, 18);
                        g.DrawLines(pen, new[] { new PointF(12, 7), new PointF(12, 12), new PointF(15.5f, 14) });
                        break;
                    case "pulse":
                        g.DrawLines(pen, new[] { new PointF(2, 12), new PointF(7, 12), new PointF(9.5f, 5), new PointF(14, 19), new PointF(16.5f, 12), new PointF(22, 12) });
                        break;
                    case "wifi":
                        g.DrawArc(pen, 0f, 7f, 24f, 24f, 227, 86);
                        g.DrawArc(pen, 4f, 11f, 16f, 16f, 225, 90);
                        g.DrawArc(pen, 8f, 15f, 8f, 8f, 225, 90);
                        g.FillEllipse(br, 10.6f, 17.6f, 2.8f, 2.8f);
                        break;
                    case "speed":
                        g.DrawArc(pen, 3f, 4f, 18f, 18f, 150, 240);
                        g.DrawLine(pen, 12, 13, 16.5f, 8.5f);
                        g.FillEllipse(br, 10.5f, 11.5f, 3f, 3f);
                        break;
                    case "box":
                        g.DrawPolygon(pen, new[] { new PointF(12, 2.5f), new PointF(20.5f, 7.2f), new PointF(20.5f, 16.8f), new PointF(12, 21.5f), new PointF(3.5f, 16.8f), new PointF(3.5f, 7.2f) });
                        g.DrawLines(pen, new[] { new PointF(3.5f, 7.2f), new PointF(12, 12), new PointF(20.5f, 7.2f) });
                        g.DrawLine(pen, 12, 12, 12, 21.5f);
                        break;
                    case "gear":
                        g.DrawEllipse(pen, 8.5f, 8.5f, 7, 7);
                        g.DrawEllipse(pen, 5, 5, 14, 14);
                        for (int i = 0; i < 8; i++)
                        {
                            double a = i * Math.PI / 4;
                            g.DrawLine(pen, 12 + (float)(7 * Math.Cos(a)), 12 + (float)(7 * Math.Sin(a)),
                                            12 + (float)(10 * Math.Cos(a)), 12 + (float)(10 * Math.Sin(a)));
                        }
                        break;
                    case "info":
                        g.DrawEllipse(pen, 3, 3, 18, 18);
                        g.DrawLine(pen, 12, 11, 12, 16.5f);
                        g.FillEllipse(br, 10.8f, 6.6f, 2.4f, 2.4f);
                        break;
                    case "collapse":
                        g.DrawLines(pen, new[] { new PointF(12.5f, 6), new PointF(6.5f, 12), new PointF(12.5f, 18) });
                        g.DrawLines(pen, new[] { new PointF(18.5f, 6), new PointF(12.5f, 12), new PointF(18.5f, 18) });
                        break;
                    case "expand":
                        g.DrawLines(pen, new[] { new PointF(5.5f, 6), new PointF(11.5f, 12), new PointF(5.5f, 18) });
                        g.DrawLines(pen, new[] { new PointF(11.5f, 6), new PointF(17.5f, 12), new PointF(11.5f, 18) });
                        break;
                    case "bell":
                        using (var gp = new GraphicsPath())
                        {
                            gp.AddArc(6, 4, 12, 12, 180, 180);
                            gp.AddLine(18, 10, 18, 16);
                            gp.AddLine(18, 16, 20.5f, 18.5f);
                            gp.AddLine(20.5f, 18.5f, 3.5f, 18.5f);
                            gp.AddLine(3.5f, 18.5f, 6, 16);
                            gp.CloseFigure();
                            g.DrawPath(pen, gp);
                        }
                        g.DrawLine(pen, 10, 21.5f, 14, 21.5f);
                        break;
                    case "report":
                        g.DrawPath(pen, AppTheme.RoundRect(new Rectangle(5, 2, 14, 20), 3));
                        g.DrawLine(pen, 8.5f, 8, 15.5f, 8);
                        g.DrawLine(pen, 8.5f, 12, 15.5f, 12);
                        g.DrawLine(pen, 8.5f, 16, 12.5f, 16);
                        break;
                    case "search":
                        g.DrawEllipse(pen, 3.5f, 3.5f, 13, 13);
                        g.DrawLine(pen, 15, 15, 21, 21);
                        break;
                    case "refresh":
                        g.DrawArc(pen, 4f, 4f, 16f, 16f, 20, 290);
                        g.DrawLines(pen, new[] { new PointF(20, 3.5f), new PointF(20, 8.5f), new PointF(15, 8.5f) });
                        break;
                    case "play":
                        g.FillPolygon(br, new[] { new PointF(7, 4.5f), new PointF(19, 12), new PointF(7, 19.5f) });
                        break;
                    case "stop":
                        g.FillPath(br, AppTheme.RoundRect(new Rectangle(6, 6, 12, 12), 3));
                        break;
                    case "key":
                        g.DrawEllipse(pen, 2.5f, 7.5f, 9, 9);
                        g.DrawLine(pen, 11.5f, 12, 21.5f, 12);
                        g.DrawLine(pen, 17.5f, 12, 17.5f, 15.5f);
                        g.DrawLine(pen, 21f, 12, 21f, 14.5f);
                        break;
                    case "globe":
                        g.DrawEllipse(pen, 3, 3, 18, 18);
                        g.DrawEllipse(pen, 8, 3, 8, 18);
                        g.DrawLine(pen, 3, 12, 21, 12);
                        break;
                    case "ethernet":
                        g.DrawPath(pen, AppTheme.RoundRect(new Rectangle(4, 4, 16, 12), 3));
                        g.DrawLine(pen, 8, 8, 8, 11);
                        g.DrawLine(pen, 12, 8, 12, 11);
                        g.DrawLine(pen, 16, 8, 16, 11);
                        g.DrawLine(pen, 12, 16, 12, 20.5f);
                        break;
                    case "bolt":
                        g.DrawPolygon(pen, new[] { new PointF(13, 2.5f), new PointF(5, 13.5f), new PointF(11, 13.5f), new PointF(10, 21.5f), new PointF(19, 10), new PointF(13, 10) });
                        break;
                    case "lan":
                        g.DrawRectangle(pen, 9.5f, 2.5f, 5, 5);
                        g.DrawRectangle(pen, 2.5f, 16.5f, 5, 5);
                        g.DrawRectangle(pen, 16.5f, 16.5f, 5, 5);
                        g.DrawLine(pen, 12, 7.5f, 12, 12);
                        g.DrawLine(pen, 5, 16.5f, 5, 12);
                        g.DrawLine(pen, 19, 16.5f, 19, 12);
                        g.DrawLine(pen, 5, 12, 19, 12);
                        break;
                }
            }
            g.SmoothingMode = oldSm;
            g.Restore(st);
        }

        // ve icon vao Bitmap (dung cho Button.Image)
        public static Bitmap ToBitmap(string name, int size, Color color)
        {
            var bmp = new Bitmap(size, size);
            using (var g = Graphics.FromImage(bmp))
                Draw(g, name, new RectangleF(0, 0, size, size), color, 1.9f);
            return bmp;
        }
    }
}
