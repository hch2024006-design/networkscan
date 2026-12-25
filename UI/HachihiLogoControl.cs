using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace HachihiNetworkScanner.UI
{
    public class HachihiLogoControl : Control
    {
        public HachihiLogoControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.DoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = new Size(320, 320);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            float w = Width;
            float h = Height;

            // Palette
            Color darkBg = Color.FromArgb(10, 25, 47);
            Color darkBlueRack = Color.FromArgb(15, 23, 42);
            Color midBlueRack = Color.FromArgb(30, 58, 138);
            Color brandBlue = Color.FromArgb(59, 130, 246);
            Color cyanPillar = Color.FromArgb(6, 182, 212);
            Color brightCyan = Color.FromArgb(56, 189, 248);
            Color cableCyan = Color.FromArgb(14, 165, 233);
            Color devWhite = Color.FromArgb(248, 250, 252);
            Color devGray = Color.FromArgb(203, 213, 225);

            // 1. Dark container background
            using (GraphicsPath bgPath = new GraphicsPath())
            {
                RectangleF bgRect = new RectangleF(4, 4, w - 8, h - 8);
                float r = 24f;
                float d = r * 2f;
                bgPath.AddArc(bgRect.X, bgRect.Y, d, d, 180, 90);
                bgPath.AddArc(bgRect.Right - d, bgRect.Y, d, d, 270, 90);
                bgPath.AddArc(bgRect.Right - d, bgRect.Bottom - d, d, d, 0, 90);
                bgPath.AddArc(bgRect.X, bgRect.Bottom - d, d, d, 90, 90);
                bgPath.CloseFigure();

                using (LinearGradientBrush bgBrush = new LinearGradientBrush(bgRect, Color.FromArgb(13, 35, 58), darkBg, LinearGradientMode.Vertical))
                {
                    g.FillPath(bgBrush, bgPath);
                }
                using (Pen borderPen = new Pen(Color.FromArgb(50, 56, 189, 248), 1.5f))
                {
                    g.DrawPath(borderPen, bgPath);
                }
            }

            // Scale drawing inside 400x420 coordinates
            float scale = Math.Min(w / 400f, h / 420f);
            float offX = (w - (400f * scale)) / 2f;
            float offY = (h - (420f * scale)) / 2f;

            GraphicsState state = g.Save();
            g.TranslateTransform(offX, offY);
            g.ScaleTransform(scale, scale);

            // --- 2. OFFICIAL HACHIHI LOGO (3 PILLARS + DOT) ---
            // Central Top Dot
            using (Brush dotBrush = new SolidBrush(cyanPillar))
            {
                g.FillEllipse(dotBrush, 192f, 20f, 16f, 16f);
            }
            // Left Pillar (Blue)
            using (Brush bPillar = new SolidBrush(brandBlue))
            using (GraphicsPath p = GetRoundedRect(new RectangleF(155f, 48f, 12f, 56f), 6f))
            {
                g.FillPath(bPillar, p);
            }
            // Central Pillar (Cyan, Tallest)
            using (Brush cPillar = new SolidBrush(cyanPillar))
            using (GraphicsPath p = GetRoundedRect(new RectangleF(194f, 38f, 12f, 78f), 6f))
            {
                g.FillPath(cPillar, p);
            }
            // Right Pillar (Blue)
            using (Brush bPillar = new SolidBrush(brandBlue))
            using (GraphicsPath p = GetRoundedRect(new RectangleF(233f, 54f, 12f, 52f), 6f))
            {
                g.FillPath(bPillar, p);
            }

            // Brand Typography "HACHiHi"
            using (Font brandFont = new Font("Segoe UI", 17f, FontStyle.Bold))
            using (Brush brandBrush = new SolidBrush(brandBlue))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center })
            {
                g.DrawStringT("HACHiHi", brandFont, brandBrush, new RectangleF(0, 118f, 400f, 30f), sf);
            }
            using (Font subFont = new Font("Segoe UI", 8.5f, FontStyle.Bold))
            using (Brush subBrush = new SolidBrush(Color.FromArgb(148, 163, 184)))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center })
            {
                g.DrawStringT("Network Infrastructure & Cloud Solutions", subFont, subBrush, new RectangleF(0, 150f, 400f, 18f), sf);
            }

            // --- 3. WI-FI WAVES OVER SERVERS ---
            using (Pen wifiPen = new Pen(brightCyan, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawArc(wifiPen, 178f, 172f, 44f, 26f, 210, 120);
                g.DrawArc(wifiPen, 184f, 179f, 32f, 20f, 210, 120);
                g.DrawArc(wifiPen, 191f, 186f, 18f, 14f, 210, 120);
                using (Brush dBrush = new SolidBrush(brightCyan))
                {
                    g.FillEllipse(dBrush, 197f, 194f, 6f, 6f);
                }
            }

            // --- 4. NETWORK CABLES ---
            using (Pen cablePen = new Pen(cableCyan, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                // Left Outer Ring
                g.DrawBezier(cablePen, 140f, 275f, 60f, 280f, 50f, 350f, 170f, 370f);
                // Right Outer Ring
                g.DrawBezier(cablePen, 260f, 275f, 340f, 280f, 350f, 350f, 230f, 370f);
                // Vertical Center Link
                g.DrawLine(cablePen, 200f, 340f, 200f, 305f);
                // Camera Cable
                g.DrawBezier(cablePen, 170f, 360f, 135f, 360f, 115f, 350f, 95f, 335f);
                // Wi-Fi Router Cable
                g.DrawBezier(cablePen, 230f, 360f, 265f, 360f, 285f, 350f, 305f, 335f);
                // PoE Smart Node Cable
                g.DrawBezier(cablePen, 230f, 265f, 275f, 280f, 295f, 250f, 285f, 235f);
            }

            // RJ45 Connectors
            using (Brush rjBrush = new SolidBrush(Color.FromArgb(2, 132, 199)))
            using (Pen rjPen = new Pen(Color.FromArgb(226, 232, 240), 1f))
            {
                g.FillRectangle(rjBrush, 196f, 302f, 8f, 6f);
                g.DrawRectangle(rjPen, 196f, 302f, 8f, 6f);

                g.FillRectangle(rjBrush, 90f, 332f, 7f, 6f);
                g.DrawRectangle(rjPen, 90f, 332f, 7f, 6f);

                g.FillRectangle(rjBrush, 303f, 332f, 7f, 6f);
                g.DrawRectangle(rjPen, 303f, 332f, 7f, 6f);

                g.FillRectangle(rjBrush, 280f, 232f, 7f, 6f);
                g.DrawRectangle(rjPen, 280f, 232f, 7f, 6f);
            }

            // --- 5. THREE SERVER RACKS ---
            // Left Rack
            DrawRack(g, new RectangleF(138f, 190f, 30f, 82f), darkBlueRack, midBlueRack, brightCyan);
            // Right Rack
            DrawRack(g, new RectangleF(232f, 190f, 30f, 82f), darkBlueRack, midBlueRack, brightCyan);

            // Center Server Rack (Tallest with LED Matrix)
            RectangleF centerRect = new RectangleF(178f, 205f, 44f, 96f);
            using (LinearGradientBrush lgb = new LinearGradientBrush(centerRect, Color.FromArgb(2, 132, 199), Color.FromArgb(12, 74, 110), LinearGradientMode.Vertical))
            using (GraphicsPath p = GetRoundedRect(centerRect, 10f))
            {
                g.FillPath(lgb, p);
                using (Pen border = new Pen(brightCyan, 2f)) g.DrawPath(border, p);
            }
            // Screen area
            RectangleF screenRect = new RectangleF(184f, 213f, 32f, 78f);
            using (Brush screenBrush = new SolidBrush(Color.FromArgb(8, 47, 73)))
            {
                g.FillRectangle(screenBrush, screenRect);
            }
            // LED Matrix
            using (Brush ledBright = new SolidBrush(Color.FromArgb(125, 211, 252)))
            using (Brush ledDim = new SolidBrush(Color.FromArgb(2, 132, 199)))
            {
                for (int row = 0; row < 8; row++)
                {
                    for (int col = 0; col < 5; col++)
                    {
                        float dx = 188f + (col * 6f);
                        float dy = 219f + (row * 9.5f);
                        g.FillEllipse((row + col) % 3 == 0 ? ledBright : ledDim, dx, dy, 2.5f, 2.5f);
                    }
                }
            }

            // --- 6. ISOMETRIC SWITCH BOX (Bottom Center) ---
            PointF[] topFace = { new PointF(173f, 350f), new PointF(200f, 334f), new PointF(227f, 350f), new PointF(200f, 362f) };
            PointF[] leftFace = { new PointF(173f, 350f), new PointF(200f, 362f), new PointF(200f, 380f), new PointF(173f, 368f) };
            PointF[] rightFace = { new PointF(200f, 362f), new PointF(227f, 350f), new PointF(227f, 368f), new PointF(200f, 380f) };

            using (Brush bTop = new SolidBrush(devWhite)) g.FillPolygon(bTop, topFace);
            using (Brush bLeft = new SolidBrush(devGray)) g.FillPolygon(bLeft, leftFace);
            using (Brush bRight = new SolidBrush(Color.FromArgb(148, 163, 184))) g.FillPolygon(bRight, rightFace);
            using (Pen pEdge = new Pen(Color.FromArgb(100, 116, 139), 1f))
            {
                g.DrawPolygon(pEdge, topFace);
                g.DrawPolygon(pEdge, leftFace);
                g.DrawPolygon(pEdge, rightFace);
            }
            // 4 RJ45 Ports on Switch Front Face
            using (Brush portBrush = new SolidBrush(Color.FromArgb(15, 23, 42)))
            {
                g.FillRectangle(portBrush, 177f, 355f, 4f, 5f);
                g.FillRectangle(portBrush, 183f, 358f, 4f, 5f);
                g.FillRectangle(portBrush, 189f, 361f, 4f, 5f);
                g.FillRectangle(portBrush, 195f, 364f, 4f, 5f);
            }

            // --- 7. PTZ DOME CAMERA (Left) ---
            using (Brush camBase = new SolidBrush(devWhite))
            using (Pen camPen = new Pen(Color.FromArgb(148, 163, 184), 1f))
            {
                g.FillEllipse(camBase, 60f, 300f, 32f, 16f);
                g.DrawEllipse(camPen, 60f, 300f, 32f, 16f);
            }
            using (Brush lensBrush = new SolidBrush(Color.FromArgb(15, 23, 42)))
            {
                g.FillEllipse(lensBrush, 62f, 312f, 28f, 28f);
            }
            using (Brush lensGlass = new SolidBrush(Color.FromArgb(2, 132, 199)))
            {
                g.FillEllipse(lensGlass, 68f, 318f, 16f, 16f);
            }
            using (Brush irLed = new SolidBrush(Color.FromArgb(239, 68, 68)))
            {
                g.FillEllipse(irLed, 66f, 310f, 3.5f, 3.5f); // Red IR Night Vision Indicator
            }

            // --- 8. WI-FI 6 ROUTER WITH DUAL ANTENNAS (Right) ---
            using (Pen antPen = new Pen(Color.FromArgb(148, 163, 184), 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(antPen, 323f, 285f, 323f, 315f);
                g.DrawLine(antPen, 337f, 290f, 337f, 318f);
            }
            PointF[] rTop = { new PointF(300f, 318f), new PointF(330f, 308f), new PointF(345f, 320f), new PointF(315f, 330f) };
            PointF[] rLeft = { new PointF(300f, 318f), new PointF(315f, 330f), new PointF(315f, 340f), new PointF(300f, 328f) };
            PointF[] rRight = { new PointF(315f, 330f), new PointF(345f, 320f), new PointF(345f, 330f), new PointF(315f, 340f) };
            using (Brush bTop = new SolidBrush(devWhite)) g.FillPolygon(bTop, rTop);
            using (Brush bLeft = new SolidBrush(devGray)) g.FillPolygon(bLeft, rLeft);
            using (Brush bRight = new SolidBrush(Color.FromArgb(148, 163, 184))) g.FillPolygon(bRight, rRight);
            using (Pen pEdge = new Pen(Color.FromArgb(100, 116, 139), 1f))
            {
                g.DrawPolygon(pEdge, rTop);
                g.DrawPolygon(pEdge, rLeft);
                g.DrawPolygon(pEdge, rRight);
            }
            // Green Power & Blue Wi-Fi LED
            using (Brush pwrLed = new SolidBrush(Color.FromArgb(34, 197, 94)))
            using (Brush wifiLed = new SolidBrush(brightCyan))
            {
                g.FillEllipse(pwrLed, 307f, 326f, 3f, 3f);
                g.FillEllipse(wifiLed, 311f, 328f, 3f, 3f);
            }

            // --- 9. POE ADAPTER / SMART GATEWAY (Upper Right) ---
            PointF[] pTop = { new PointF(280f, 225f), new PointF(300f, 213f), new PointF(316f, 223f), new PointF(296f, 235f) };
            PointF[] pLeft = { new PointF(280f, 225f), new PointF(296f, 235f), new PointF(296f, 247f), new PointF(280f, 237f) };
            PointF[] pRight = { new PointF(296f, 235f), new PointF(316f, 223f), new PointF(316f, 235f), new PointF(296f, 247f) };
            using (Brush bTop = new SolidBrush(devWhite)) g.FillPolygon(bTop, pTop);
            using (Brush bLeft = new SolidBrush(devGray)) g.FillPolygon(bLeft, pLeft);
            using (Brush bRight = new SolidBrush(Color.FromArgb(148, 163, 184))) g.FillPolygon(bRight, pRight);
            using (Pen pEdge = new Pen(Color.FromArgb(100, 116, 139), 1f))
            {
                g.DrawPolygon(pEdge, pTop);
                g.DrawPolygon(pEdge, pLeft);
                g.DrawPolygon(pEdge, pRight);
            }
            using (Brush ledG = new SolidBrush(Color.FromArgb(34, 197, 94)))
            {
                g.FillEllipse(ledG, 288f, 235f, 3f, 3f);
                g.FillEllipse(ledG, 304f, 231f, 3f, 3f);
            }

            g.Restore(state);
        }

        private void DrawRack(Graphics g, RectangleF rect, Color bgDark, Color bgMid, Color neonColor)
        {
            using (LinearGradientBrush lgb = new LinearGradientBrush(rect, bgMid, bgDark, LinearGradientMode.Vertical))
            using (GraphicsPath p = GetRoundedRect(rect, 10f))
            {
                g.FillPath(lgb, p);
                using (Pen border = new Pen(bgMid, 1.5f)) g.DrawPath(border, p);
            }
            using (Pen slotPen = new Pen(Color.FromArgb(120, neonColor), 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                for (float y = rect.Y + 16f; y <= rect.Bottom - 8f; y += 7f)
                {
                    g.DrawLine(slotPen, rect.X + 5f, y, rect.Right - 5f, y);
                }
            }
        }

        private GraphicsPath GetRoundedRect(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = radius * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
