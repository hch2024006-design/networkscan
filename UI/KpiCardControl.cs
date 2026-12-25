using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace HachihiNetworkScanner.UI
{
    public class KpiCardControl : Control
    {
        private string _title = "TỔNG THIẾT BỊ";
        private string _value = "0";
        private string _subtext = "Đang quét mạng";
        private Color _accentColor = Color.FromArgb(59, 130, 246);
        private Color _cardBgColor = Color.FromArgb(30, 41, 59);
        private string _icon = "📊";

        public string CardTitle
        {
            get { return _title; }
            set { _title = value; Invalidate(); }
        }

        public string CardValue
        {
            get { return _value; }
            set { _value = value; Invalidate(); }
        }

        public string CardSubtext
        {
            get { return _subtext; }
            set { _subtext = value; Invalidate(); }
        }

        public Color AccentColor
        {
            get { return _accentColor; }
            set { _accentColor = value; Invalidate(); }
        }

        public Color CardBgColor
        {
            get { return _cardBgColor; }
            set { _cardBgColor = value; Invalidate(); }
        }

        public string CardIcon
        {
            get { return _icon; }
            set { _icon = value; Invalidate(); }
        }

        public KpiCardControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.DoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(180, 85);
            Cursor = Cursors.Hand;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);

            // Draw Rounded Background
            using (GraphicsPath path = CreateRoundedRectangle(rect, 8))
            {
                using (SolidBrush bgBrush = new SolidBrush(_cardBgColor))
                {
                    g.FillPath(bgBrush, path);
                }

                // Top Accent Stripe
                using (Pen borderPen = new Pen(Color.FromArgb(40, _accentColor), 1))
                {
                    g.DrawPath(borderPen, path);
                }
            }

            // Left Accent Pill
            using (SolidBrush pillBrush = new SolidBrush(_accentColor))
            {
                g.FillRectangle(pillBrush, new Rectangle(0, 8, 4, Height - 16));
            }

            // Draw Title
            using (Font titleFont = new Font("Segoe UI", 7.5f, FontStyle.Bold))
            using (SolidBrush titleBrush = new SolidBrush(Color.FromArgb(148, 163, 184)))
            {
                g.DrawStringT(_title.ToUpperInvariant(), titleFont, titleBrush, new PointF(14, 10));
            }

            // Draw Value
            using (Font valFont = new Font("Segoe UI", 16f, FontStyle.Bold))
            using (SolidBrush valBrush = new SolidBrush(Color.FromArgb(248, 250, 252)))
            {
                g.DrawStringT(_value, valFont, valBrush, new PointF(12, 28));
            }

            // Draw Subtext
            using (Font subFont = new Font("Segoe UI", 7.5f, FontStyle.Regular))
            using (SolidBrush subBrush = new SolidBrush(Color.FromArgb(100, 116, 139)))
            {
                g.DrawStringT(_subtext, subFont, subBrush, new PointF(14, 60));
            }

            // Draw Icon on Right
            using (Font iconFont = new Font("Segoe UI Emoji", 14f, FontStyle.Regular))
            using (SolidBrush iconBrush = new SolidBrush(_accentColor))
            {
                StringFormat sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
                g.DrawStringT(_icon, iconFont, iconBrush, new RectangleF(Width - 45, 15, 36, 40), sf);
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
