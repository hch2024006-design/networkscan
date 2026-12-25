using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace HachihiNetworkScanner.UI
{
    public class SecurityScoreControl : Control
    {
        private int _score = 85;
        private string _rating = "TỐT (AN TOÀN)";
        private int _risksCount = 0;

        public int Score
        {
            get { return _score; }
            set { _score = Math.Max(0, Math.Min(100, value)); Invalidate(); }
        }

        public string Rating
        {
            get { return _rating; }
            set { _rating = value; Invalidate(); }
        }

        public int RisksCount
        {
            get { return _risksCount; }
            set { _risksCount = value; Invalidate(); }
        }

        public SecurityScoreControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.DoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(220, 85);
            BackColor = Color.FromArgb(30, 41, 59);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);

            // Background
            using (GraphicsPath path = CreateRoundedRectangle(rect, 8))
            {
                using (SolidBrush bgBrush = new SolidBrush(BackColor))
                {
                    g.FillPath(bgBrush, path);
                }
                using (Pen borderPen = new Pen(Color.FromArgb(51, 65, 85), 1))
                {
                    g.DrawPath(borderPen, path);
                }
            }

            // Score Color determination
            Color scoreColor = Color.FromArgb(16, 185, 129); // Green
            if (_score < 60) scoreColor = Color.FromArgb(239, 68, 68); // Red
            else if (_score < 80) scoreColor = Color.FromArgb(245, 158, 11); // Orange

            // Title
            using (Font titleFont = new Font("Segoe UI", 7.5f, FontStyle.Bold))
            using (SolidBrush titleBrush = new SolidBrush(Color.FromArgb(148, 163, 184)))
            {
                g.DrawStringT("ĐÁNH GIÁ AN NINH MẠNG", titleFont, titleBrush, new PointF(12, 10));
            }

            // Draw Score Ring / Arc on Left
            Rectangle arcRect = new Rectangle(12, 28, 48, 48);
            using (Pen trackPen = new Pen(Color.FromArgb(51, 65, 85), 5))
            {
                g.DrawArc(trackPen, arcRect, 135, 270);
            }

            float sweep = (_score / 100f) * 270f;
            using (Pen scorePen = new Pen(scoreColor, 5))
            {
                scorePen.StartCap = LineCap.Round;
                scorePen.EndCap = LineCap.Round;
                g.DrawArc(scorePen, arcRect, 135, sweep);
            }

            // Score Number inside arc
            using (Font scoreFont = new Font("Segoe UI", 11f, FontStyle.Bold))
            using (SolidBrush textBrush = new SolidBrush(Color.White))
            {
                StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawStringT(_score.ToString(), scoreFont, textBrush, arcRect, sf);
            }

            // Rating & Risks on Right
            using (Font rateFont = new Font("Segoe UI", 10f, FontStyle.Bold))
            using (SolidBrush rateBrush = new SolidBrush(scoreColor))
            {
                g.DrawStringT(_score >= 80 ? "🛡️ AN TOÀN" : (_score >= 60 ? "⚠️ CẢNH BÁO" : "🚨 NGUY HIỂM"), rateFont, rateBrush, new PointF(70, 30));
            }

            using (Font subFont = new Font("Segoe UI", 7.5f, FontStyle.Regular))
            using (SolidBrush subBrush = new SolidBrush(Color.FromArgb(148, 163, 184)))
            {
                string riskText = _risksCount > 0 ? (_risksCount + " cảnh báo bảo mật") : "Hạ tầng an toàn";
                g.DrawStringT(riskText, subFont, subBrush, new PointF(70, 52));
            }
        }

        private GraphicsPath CreateRoundedRectangle(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
