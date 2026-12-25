using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace HachihiNetworkScanner.UI
{
    public class RttChartControl : Control
    {
        private List<double> _rttData = new List<double>();
        private string _chartTitle = "Biểu đồ RTT Thời gian thực (ms)";

        public RttChartControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.DoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(248, 250, 252);
        }

        public void SetTitle(string title)
        {
            _chartTitle = title;
            Invalidate();
        }

        public void UpdateData(List<double> rttList)
        {
            if (rttList != null)
            {
                _rttData = new List<double>(rttList);
            }
            else
            {
                _rttData.Clear();
            }
            Invalidate();
        }

        public void Clear()
        {
            _rttData.Clear();
            Invalidate();
        }

        public void AddRttSample(double val)
        {
            _rttData.Add(val);
            if (_rttData.Count > 60) _rttData.RemoveAt(0);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            int paddingLeft = 50;
            int paddingRight = 20;
            int paddingTop = 35;
            int paddingBottom = 35;

            int plotWidth = Width - paddingLeft - paddingRight;
            int plotHeight = Height - paddingTop - paddingBottom;
            if (plotWidth <= 10 || plotHeight <= 10) return;

            Rectangle plotRect = new Rectangle(paddingLeft, paddingTop, plotWidth, plotHeight);

            // Background of plot
            using (Brush bgBrush = new SolidBrush(Color.White))
            using (Pen borderPen = new Pen(Color.FromArgb(226, 232, 240), 1f))
            {
                g.FillRectangle(bgBrush, plotRect);
                g.DrawRectangle(borderPen, plotRect);
            }

            // Title
            using (Font titleFont = new Font("Segoe UI", 10, FontStyle.Bold))
            using (Brush titleBrush = new SolidBrush(Color.FromArgb(27, 58, 75)))
            {
                g.DrawStringT(_chartTitle, titleFont, titleBrush, paddingLeft, 8);
            }

            // Grid lines & labels
            double maxRtt = 50.0;
            foreach (double val in _rttData)
            {
                if (val > maxRtt) maxRtt = val * 1.2;
            }

            using (Font axisFont = new Font("Segoe UI", 8))
            using (Brush axisBrush = new SolidBrush(Color.FromArgb(100, 116, 139)))
            using (Pen gridPen = new Pen(Color.FromArgb(241, 245, 249), 1f) { DashStyle = DashStyle.Dash })
            {
                int gridLines = 4;
                for (int i = 0; i <= gridLines; i++)
                {
                    float y = paddingTop + plotHeight - (i * (plotHeight / (float)gridLines));
                    g.DrawLine(gridPen, paddingLeft, y, paddingLeft + plotWidth, y);

                    double labelVal = (maxRtt / gridLines) * i;
                    string labelStr = string.Format("{0:F0} ms", labelVal);
                    g.DrawStringT(labelStr, axisFont, axisBrush, 5, y - 6);
                }
            }

            // Plot data points and connecting line
            if (_rttData.Count > 1)
            {
                PointF[] points = new PointF[_rttData.Count];
                float xStep = plotWidth / (float)(Math.Max(_rttData.Count - 1, 1));

                for (int i = 0; i < _rttData.Count; i++)
                {
                    float x = paddingLeft + (i * xStep);
                    double val = _rttData[i];
                    float y = paddingTop + plotHeight - (float)((val / maxRtt) * plotHeight);
                    if (y < paddingTop) y = paddingTop;
                    if (y > paddingTop + plotHeight) y = paddingTop + plotHeight;
                    points[i] = new PointF(x, y);
                }

                using (Pen linePen = new Pen(Color.FromArgb(1, 79, 134), 2.5f) { LineJoin = LineJoin.Round })
                using (Brush pointBrush = new SolidBrush(Color.FromArgb(0, 210, 211)))
                using (Pen pointBorder = new Pen(Color.FromArgb(1, 79, 134), 1.5f))
                {
                    g.DrawLines(linePen, points);

                    for (int i = 0; i < points.Length; i++)
                    {
                        PointF pt = points[i];
                        g.FillEllipse(pointBrush, pt.X - 4, pt.Y - 4, 8, 8);
                        g.DrawEllipse(pointBorder, pt.X - 4, pt.Y - 4, 8, 8);
                    }
                }
            }
        }
    }
}
