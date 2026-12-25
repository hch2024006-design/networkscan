using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using HachihiNetworkScanner.Core;
using HachihiNetworkScanner.Models;

namespace HachihiNetworkScanner.UI
{
    public class TopologyNode
    {
        public string Id { get; set; }
        public string IpAddress { get; set; }
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public string IconType { get; set; }
        public int Layer { get; set; }
        public PointF Position { get; set; }
        public Color NodeColor { get; set; }
        public Color BorderColor { get; set; }
        public DeviceInfo Device { get; set; }
    }

    public class TopologyEdge
    {
        public string FromId { get; set; }
        public string ToId { get; set; }
    }

    public class TopologyPanel : Control
    {
        private readonly List<TopologyNode> _nodes = new List<TopologyNode>();
        private readonly List<TopologyEdge> _edges = new List<TopologyEdge>();

        private TopologyNode _draggedNode;
        private Point _lastMousePos;

        private float _zoomFactor = 1.0f;
        private PointF _panOffset = new PointF(0, 0);
        private bool _isPanning = false;

        // ============================================================
        // TOPOLOGY OPTIONS
        // ============================================================

        private bool _invertHierarchy = true;
        public bool InvertHierarchy
        {
            get { return _invertHierarchy; }
            set
            {
                if (_invertHierarchy == value) return;
                _invertHierarchy = value;
                LayoutNodes();
                Invalidate();
            }
        }

        private bool _routerLeft = false;
        public bool RouterLeft
        {
            get { return _routerLeft; }
            set
            {
                if (_routerLeft == value) return;
                _routerLeft = value;
                LayoutNodes();
                Invalidate();
            }
        }

        // ============================================================
        // EVENTS / CALLBACKS
        // ============================================================

        public Action<string> OnNodeDoubleClicked { get; set; }
        public Action<string, Point> OnNodeRightClicked { get; set; }

        // ============================================================
        // CONSTRUCTOR
        // ============================================================

        public TopologyPanel()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.DoubleBuffer |
                ControlStyles.ResizeRedraw,
                true
            );

            BackColor = Color.FromArgb(15, 23, 42);
            _invertHierarchy = true;
            _routerLeft = false;
            TabStop = true;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutNodes();
            Invalidate();
        }

        // ============================================================
        // CLEAR
        // ============================================================

        public void Clear()
        {
            _nodes.Clear();
            _edges.Clear();
            Invalidate();
        }

        // ============================================================
        // BUILD GRAPH
        // ============================================================

        internal IList<TopologyNode> Nodes { get { return _nodes; } }
        internal IList<TopologyEdge> Edges { get { return _edges; } }

        /// <summary>
        /// Chuoi router tu NGOAI (sat Internet) vao TRONG (default gateway cua may nay).
        /// hops = cac router noi bo lien tiep do duoc tu may nay di ra (hops[0] phai la default gateway), rong neu khong do duoc.
        /// </summary>
        internal static List<string> ResolveRouterChain(string osGw, IList<string> hops)
        {
            var chain = new List<string>();
            if (string.IsNullOrEmpty(osGw)) return chain;
            if (hops == null || hops.Count == 0 || hops[0] != osGw) { chain.Add(osGw); return chain; }
            foreach (string h in hops) if (!chain.Contains(h)) chain.Add(h);
            chain.Reverse();
            return chain;
        }

        public void BuildGraph(List<DeviceInfo> devices, string localSubnet)
        {
            BuildGraph(devices, localSubnet, NetworkUtils.GetDefaultGateway(), NetworkUtils.CachedUpstreamHops);
            // Do chuoi router phia tren o luong nen (1 lan / 90 giay); neu khac thi ve lai 1 lan
            NetworkUtils.RefreshUpstreamAsync(delegate(bool changed)
            {
                if (!changed || IsDisposed || !IsHandleCreated) return;
                try { BeginInvoke((Action)(delegate { BuildGraph(devices, localSubnet, NetworkUtils.GetDefaultGateway(), NetworkUtils.CachedUpstreamHops); })); } catch { }
            });
        }

        internal void BuildGraph(List<DeviceInfo> devices, string localSubnet, string osGw, IList<string> upstreamHops)
        {
            _nodes.Clear();
            _edges.Clear();
            _panOffset = new PointF(0, 0);
            _zoomFactor = 1.0f;

            if (devices == null || devices.Count == 0)
            {
                Invalidate();
                return;
            }

            // 1. Tìm Root Gateway (Router chính)
            // BUG-04: ưu tiên default gateway THỰC của hệ điều hành; các heuristic chỉ là phương án dự phòng.
            DeviceInfo rootDevice = null;
            // Chuoi router: may co the cam vao router CAP 2 (vd ASUS 192.168.50.1) nam sau router chinh (MikroTik 192.168.1.1).
            // Khi do default gateway KHONG phai router chinh -> do cac chang noi bo de xac dinh router sat Internet nhat.
            List<string> chain = ResolveRouterChain(osGw, upstreamHops);
            if (chain.Count > 0)
            {
                string outer = chain[0];
                rootDevice = devices.Find(d => d.IpAddress == outer);
            }

            if (rootDevice == null)
            {
                rootDevice = devices.Find(d =>
                {
                    string title = (d.WebTitle ?? "").ToLowerInvariant();
                    string host = (d.Hostname ?? "").ToLowerInvariant();
                    string devType = (d.DeviceType ?? "").ToLowerInvariant();

                    // "ont" chỉ tính khi là một từ riêng (tránh khớp nhầm "front", "monterey"...)
                    bool titleOnt = System.Text.RegularExpressions.Regex.IsMatch(title, @"\bont\b");
                    return title.Contains("gpon") || titleOnt ||
                           title.Contains("home gateway") || title.Contains("modem") ||
                           host.Contains("gpon") || host.Contains("gateway") ||
                           devType.Contains("modem quang") || devType.Contains("gpon");
                });
            }

            if (rootDevice == null)
            {
                rootDevice = devices.Find(d => d.IpAddress == "192.168.1.1" || d.IpAddress == "192.168.0.1");
            }

            if (rootDevice == null)
            {
                rootDevice = devices.Find(d => !string.IsNullOrEmpty(d.IpAddress) && d.IpAddress.EndsWith(".1"));
            }

            // Ưu tiên gateway thật kể cả khi chưa quét thấy thiết bị đó trong danh sách
            string rootIpOverride = (rootDevice == null && !string.IsNullOrEmpty(osGw)) ? osGw : null;

            string rootIp = chain.Count > 0 ? chain[0] : (rootDevice != null ? rootDevice.IpAddress : (rootIpOverride ?? (localSubnet + "1")));
            string rootSubnet = GetSubnetPrefix(rootIp);

            // 2. Node Internet WAN
            TopologyNode internetNode = new TopologyNode
            {
                Id = "INTERNET_CLOUD",
                IpAddress = "WAN / Internet",
                Title = "INTERNET (WAN)",
                Subtitle = "ISP Global Network",
                IconType = "cloud",
                Layer = 0,
                NodeColor = Color.FromArgb(59, 130, 246),
                BorderColor = Color.FromArgb(96, 165, 250)
            };
            _nodes.Add(internetNode);

            // 3. Node Router chính
            string primaryBrand = rootDevice != null && !string.IsNullOrEmpty(rootDevice.Brand) && rootDevice.Brand != "Không rõ"
                ? rootDevice.Brand
                : (rootDevice != null && !string.IsNullOrEmpty(rootDevice.WebTitle) ? rootDevice.WebTitle : "GPON / Modem");

            TopologyNode rootNode = new TopologyNode
            {
                Id = rootIp,
                IpAddress = rootIp,
                Title = "ROUTER CHÍNH",
                Subtitle = rootIp + " (" + primaryBrand + ")",
                IconType = "gateway",
                Layer = 1,
                NodeColor = Color.FromArgb(239, 68, 68),
                BorderColor = Color.FromArgb(248, 113, 113),
                Device = rootDevice
            };
            _nodes.Add(rootNode);

            _edges.Add(new TopologyEdge { FromId = "INTERNET_CLOUD", ToId = rootIp });

            // Cac router noi tiep phia trong (neu co): Internet -> router chinh -> router cap 2 -> ... -> gateway cua may nay
            Dictionary<string, string> cascadeRouters = new Dictionary<string, string>();
            Dictionary<string, int> depth = new Dictionary<string, int>();
            depth[rootIp] = 1;
            HashSet<string> chainSet = new HashSet<string>(chain);
            for (int ci = 1; ci < chain.Count; ci++)
            {
                string cip = chain[ci];
                DeviceInfo cd = devices.Find(x => x.IpAddress == cip);
                string cHost = cd != null && !string.IsNullOrEmpty(cd.Hostname) && cd.Hostname != "Không xác định" ? cd.Hostname.Split('.')[0] : null;
                string cBrand = cd != null && !string.IsNullOrEmpty(cd.Brand) && cd.Brand != "Không rõ" ? cd.Brand : "AP / Mesh";
                _nodes.Add(new TopologyNode
                {
                    Id = cip, IpAddress = cip,
                    Title = cHost != null ? "Router Phụ (" + cHost + ")" : "Router Phụ (." + GetSubnetPrefix(cip) + "x)",
                    Subtitle = cip + " (" + cBrand + ")",
                    IconType = "router", Layer = ci + 1,
                    NodeColor = Color.FromArgb(6, 182, 212), BorderColor = Color.FromArgb(34, 211, 238), Device = cd
                });
                _edges.Add(new TopologyEdge { FromId = chain[ci - 1], ToId = cip });
                depth[cip] = ci + 1;
                cascadeRouters[GetSubnetPrefix(cip)] = cip;   // thiet bi cung dai IP se noi vao router nay
            }

            // 4. Nhóm Subnet & Router phụ
            Dictionary<string, List<DeviceInfo>> subnetGroups = new Dictionary<string, List<DeviceInfo>>();
            foreach (DeviceInfo d in devices)
            {
                string prefix = GetSubnetPrefix(d.IpAddress);
                if (!subnetGroups.ContainsKey(prefix))
                    subnetGroups[prefix] = new List<DeviceInfo>();

                subnetGroups[prefix].Add(d);
            }

            foreach (KeyValuePair<string, List<DeviceInfo>> kvp in subnetGroups)
            {
                if (cascadeRouters.ContainsKey(kvp.Key)) continue;   // dai nay da co router tu chuoi do duoc
                foreach (DeviceInfo d in kvp.Value)
                {
                    if (d.IpAddress == rootIp || chainSet.Contains(d.IpAddress)) continue;

                    string deviceType = d.DeviceType ?? "";
                    string hostname = d.Hostname ?? "";

                    // BUG-05: chỉ suy ra router phụ ở dải KHÁC dải của router chính, và phải có bằng chứng
                    // (loại thiết bị là Router/Gateway, tên máy đặc trưng, hoặc IP .1 của dải đó).
                    // Thiết bị Wi-Fi thông thường (ổ cắm, đèn...) KHÔNG bị coi là router.
                    string hostLower = hostname.ToLowerInvariant();
                    bool isSubRouter = kvp.Key != rootSubnet &&
                                       (d.IpAddress.EndsWith(".1") ||
                                        deviceType.Contains("Router") ||
                                        deviceType.Contains("Gateway") ||
                                        hostLower.Contains("rt-") ||
                                        hostLower.Contains("deco") ||
                                        hostLower.Contains("archer") ||
                                        hostLower.Contains("mikrotik"));

                    if (isSubRouter)
                    {
                        string gwIp = d.IpAddress;
                        cascadeRouters[kvp.Key] = gwIp;

                        string rTitle = (!string.IsNullOrEmpty(d.Hostname) && d.Hostname != "Không xác định")
                            ? "Router Phụ (" + d.Hostname.Split('.')[0] + ")"
                            : "Router Phụ (." + kvp.Key + "x)";

                        string rBrand = !string.IsNullOrEmpty(d.Brand) && d.Brand != "Không rõ" ? d.Brand : "AP / Mesh";

                        TopologyNode rNode = new TopologyNode
                        {
                            Id = gwIp,
                            IpAddress = gwIp,
                            Title = rTitle,
                            Subtitle = gwIp + " (" + rBrand + ")",
                            IconType = "router",
                            Layer = 2,
                            NodeColor = Color.FromArgb(6, 182, 212),
                            BorderColor = Color.FromArgb(34, 211, 238),
                            Device = d
                        };
                        _nodes.Add(rNode);
                        _edges.Add(new TopologyEdge { FromId = rootIp, ToId = gwIp });
                        depth[gwIp] = 2;
                        break;
                    }
                }
            }

            // 5. Thêm các thiết bị con
            foreach (DeviceInfo d in devices)
            {
                if (d.IpAddress == rootIp || chainSet.Contains(d.IpAddress)) continue;

                string prefix = GetSubnetPrefix(d.IpAddress);
                if (cascadeRouters.ContainsKey(prefix) && cascadeRouters[prefix] == d.IpAddress) continue;

                string iconType = DetectIconType(d);
                string title = (d.Hostname != "Không xác định" && !string.IsNullOrEmpty(d.Hostname))
                    ? d.Hostname
                    : (d.DeviceType ?? "Thiết bị").Split('/')[0].Trim();

                if (title.Length > 18)
                    title = title.Substring(0, 16) + "..";

                string parentId = cascadeRouters.ContainsKey(prefix) ? cascadeRouters[prefix] : rootIp;
                int layer = (depth.ContainsKey(parentId) ? depth[parentId] : 1) + 1;

                Color nColor = Color.FromArgb(16, 185, 129);
                Color bColor = Color.FromArgb(52, 211, 153);

                if (iconType == "laptop" || iconType == "desktop")
                {
                    nColor = Color.FromArgb(59, 130, 246);
                    bColor = Color.FromArgb(96, 165, 250);
                }
                else if (iconType == "camera")
                {
                    nColor = Color.FromArgb(245, 158, 11);
                    bColor = Color.FromArgb(251, 191, 36);
                }
                else if (iconType == "server")
                {
                    nColor = Color.FromArgb(168, 85, 247);
                    bColor = Color.FromArgb(192, 132, 252);
                }
                else if (iconType == "phone")
                {
                    nColor = Color.FromArgb(236, 72, 153);
                    bColor = Color.FromArgb(244, 114, 182);
                }

                TopologyNode clientNode = new TopologyNode
                {
                    Id = d.IpAddress,
                    IpAddress = d.IpAddress,
                    Title = title,
                    Subtitle = d.IpAddress,
                    IconType = iconType,
                    Layer = layer,
                    NodeColor = nColor,
                    BorderColor = bColor,
                    Device = d
                };

                _nodes.Add(clientNode);
                _edges.Add(new TopologyEdge { FromId = parentId, ToId = d.IpAddress });
            }

            LayoutNodes();
            Invalidate();
        }

        // ============================================================
        // LAYOUT NODES (TỰ ĐỘNG CÂN BẰNG THÔNG MINH)
        // ============================================================

        public void LayoutNodes()
        {
            if (_nodes.Count == 0) return;

            Dictionary<int, List<TopologyNode>> layers = new Dictionary<int, List<TopologyNode>>();
            foreach (TopologyNode n in _nodes)
            {
                if (!layers.ContainsKey(n.Layer))
                    layers[n.Layer] = new List<TopologyNode>();
                layers[n.Layer].Add(n);
            }

            float width = Math.Max(Width, 800);
            float height = Math.Max(Height, 600);
            int layerCount = layers.Count;
            float layerSpacing = height / (layerCount + 1);

            // ========================================================
            // CHẾ ĐỘ 1: ROUTER NẰM BÊN TRÁI (LEFT RAIL ALIGNED)
            // ========================================================
            if (RouterLeft)
            {
                float leftRailX = Math.Max(90f, width * 0.12f);
                float rightAreaStart = leftRailX + 160f;
                float rightAreaWidth = width - rightAreaStart - 50f;

                foreach (var kvp in layers)
                {
                    int layerIndex = kvp.Key;
                    List<TopologyNode> group = kvp.Value;

                    float y = InvertHierarchy
                        ? (layerIndex + 1) * layerSpacing
                        : height - ((layerIndex + 1) * layerSpacing);

                    if (layerIndex == 0) // Internet WAN -> Nằm bên trái
                    {
                        if (group.Count > 0)
                            group[0].Position = new PointF(leftRailX, y);
                    }
                    else if (layerIndex == 1) // Router chính -> Nằm bên trái ngay dưới Internet
                    {
                        var gateway = group.Find(n => n.IconType == "gateway") ?? group[0];
                        gateway.Position = new PointF(leftRailX, y);

                        // Nếu có node khác trong layer 1
                        var others = group.FindAll(n => n != gateway);
                        DistributeNodesSmart(others, rightAreaStart, rightAreaWidth, y, 75f);
                    }
                    else // Các layer 2, 3 (Thiết bị con / Router phụ) -> Tỏa đều sang phải
                    {
                        DistributeNodesSmart(group, rightAreaStart, rightAreaWidth, y, 75f);
                    }
                }
                return;
            }

            // ========================================================
            // CHẾ ĐỘ 2: MẶC ĐỊNH (CĂN GIỮA ĐỐI XỨNG CÂN BẰNG)
            // ========================================================
            foreach (var kvp in layers)
            {
                int layerIndex = kvp.Key;
                List<TopologyNode> group = kvp.Value;

                float y = InvertHierarchy
                    ? (layerIndex + 1) * layerSpacing
                    : height - ((layerIndex + 1) * layerSpacing);

                if (layerIndex == 0 || layerIndex == 1)
                {
                    // Internet & Router luôn cân chính giữa
                    if (group.Count == 1)
                    {
                        group[0].Position = new PointF(width / 2f, y);
                    }
                    else
                    {
                        DistributeNodesSmart(group, 50f, width - 100f, y, 75f);
                    }
                }
                else
                {
                    // Các client phân bổ cân xứng
                    DistributeNodesSmart(group, 40f, width - 80f, y, 75f);
                }
            }
        }

        /// <summary>
        /// Phân bổ node đều nhau và tự động ngắt tầng so le khi có quá nhiều thiết bị để tránh đè chữ
        /// </summary>
        private void DistributeNodesSmart(List<TopologyNode> nodes, float startX, float totalWidth, float baseY, float subRowSpacing)
        {
            if (nodes == null || nodes.Count == 0) return;

            int count = nodes.Count;
            float minNodeSpacing = 135f; // Card rộng 120px + lề 15px

            // Nếu số node quá nhiều vượt quá bề ngang -> chia làm 2 tầng so le (Z-staggering)
            int maxNodesPerRow = Math.Max(1, (int)(totalWidth / minNodeSpacing));

            if (count > maxNodesPerRow && count > 4)
            {
                int half = (count + 1) / 2;
                float spacing1 = totalWidth / (half + 1);
                float spacing2 = totalWidth / (count - half + 1);

                for (int i = 0; i < half; i++)
                {
                    float x = startX + ((i + 1) * spacing1);
                    float y = baseY - (subRowSpacing / 2f);
                    nodes[i].Position = new PointF(x, y);
                }

                for (int i = half; i < count; i++)
                {
                    float x = startX + ((i - half + 1) * spacing2);
                    float y = baseY + (subRowSpacing / 2f);
                    nodes[i].Position = new PointF(x, y);
                }
            }
            else
            {
                // Xếp 1 hàng cân đối
                float spacing = totalWidth / (count + 1);
                for (int i = 0; i < count; i++)
                {
                    float x = startX + ((i + 1) * spacing);
                    nodes[i].Position = new PointF(x, baseY);
                }
            }
        }

        private string DetectIconType(DeviceInfo d)
        {
            if (d == null) return "desktop";
            string dt = (d.DeviceType ?? "").ToLowerInvariant();
            string os = (d.OperatingSystem ?? "").ToLowerInvariant();
            string brand = (d.Brand ?? "").ToLowerInvariant();

            if (dt.Contains("camera") || dt.Contains("nvr") || dt.Contains("dvr") || brand.Contains("hikvision") || brand.Contains("dahua") || brand.Contains("ezviz")) return "camera";
            if (dt.Contains("router") || dt.Contains("wifi") || dt.Contains("mesh") || dt.Contains("gateway") || brand.Contains("mikrotik") || brand.Contains("tp-link") || brand.Contains("cisco")) return "router";
            if (dt.Contains("nas") || dt.Contains("server") || brand.Contains("synology") || brand.Contains("qnap")) return "server";
            if (dt.Contains("máy in") || dt.Contains("printer")) return "printer";
            if (dt.Contains("điện thoại") || os.Contains("android") || os.Contains("ios") || dt.Contains("phone")) return "phone";
            if (os.Contains("mac") || dt.Contains("macbook") || dt.Contains("laptop")) return "laptop";
            if (os.Contains("windows") || dt.Contains("pc") || dt.Contains("máy tính")) return "desktop";

            return "device";
        }

        private string GetSubnetPrefix(string ip)
        {
            if (string.IsNullOrEmpty(ip)) return "";
            string[] parts = ip.Split('.');
            return parts.Length == 4 ? string.Format("{0}.{1}.{2}.", parts[0], parts[1], parts[2]) : ip;
        }

        // ============================================================
        // PAINT (VẼ ĐƯỜNG NỐI BEZIER VÀ THIẾT KẾ HIỆN ĐẠI)
        // ============================================================

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            DrawGrid(g);

            if (_nodes.Count == 0)
            {
                using (Font f = new Font("Segoe UI", 11, FontStyle.Bold))
                using (Brush b = new SolidBrush(Color.FromArgb(239, 68, 68)))
                {
                    string msg = "Chưa có dữ liệu mạng LAN để vẽ sơ đồ Topology.\nVui lòng nhấn 'Bắt đầu quét' ở tab LAN Scanner trước!";
                    SizeF sz = g.MeasureStringT(msg, f);
                    g.DrawStringT(msg, f, b, (Width - sz.Width) / 2, (Height - sz.Height) / 2);
                }
                return;
            }

            g.TranslateTransform(_panOffset.X, _panOffset.Y);
            g.ScaleTransform(_zoomFactor, _zoomFactor);

            // ========================================================
            // VẼ ĐƯỜNG NỐI (EDGES) - DÂY UỐN CONG CHUYÊN NGHIỆP
            // ========================================================
            foreach (TopologyEdge edge in _edges)
            {
                TopologyNode from = _nodes.Find(n => n.Id == edge.FromId);
                TopologyNode to = _nodes.Find(n => n.Id == edge.ToId);

                if (from != null && to != null)
                {
                    PointF p1 = from.Position;
                    PointF p2 = to.Position;

                    // Tính điểm điều khiển Bezier cong mượt mà theo chiều dọc
                    float deltaY = (p2.Y - p1.Y) * 0.5f;
                    PointF c1 = new PointF(p1.X, p1.Y + deltaY);
                    PointF c2 = new PointF(p2.X, p2.Y - deltaY);

                    // Lớp phát sáng (Glow)
                    using (Pen glowPen = new Pen(Color.FromArgb(35, 56, 189, 248), 4.5f))
                    {
                        g.DrawBezier(glowPen, p1, c1, c2, p2);
                    }

                    // Lớp dây chính + mũi tên hướng truyền dữ liệu
                    using (Pen linePen = new Pen(Color.FromArgb(148, 163, 184), 1.6f))
                    {
                        linePen.CustomEndCap = new AdjustableArrowCap(3.5f, 3.5f);
                        g.DrawBezier(linePen, p1, c1, c2, p2);
                    }
                }
            }

            // ========================================================
            // VẼ NODE CARDS
            // ========================================================
            float cardW = 120f;
            float cardH = 68f;

            using (Font titleFont = new Font("Segoe UI", 8.5f, FontStyle.Bold))
            using (Font ipFont = new Font("Segoe UI", 8f, FontStyle.Regular))
            using (StringFormat sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                foreach (TopologyNode node in _nodes)
                {
                    RectangleF cardRect = new RectangleF(
                        node.Position.X - (cardW / 2),
                        node.Position.Y - (cardH / 2),
                        cardW,
                        cardH
                    );

                    // Nền Card bo góc + viền phát sáng theo loại thiết bị
                    DrawRoundedCard(g, cardRect, 10f, Color.FromArgb(30, 41, 59), node.BorderColor);

                    // Icon Badge tròn
                    float badgeSize = 28f;
                    RectangleF badgeRect = new RectangleF(
                        node.Position.X - (badgeSize / 2),
                        cardRect.Top + 6,
                        badgeSize,
                        badgeSize
                    );

                    using (Brush badgeBrush = new SolidBrush(node.NodeColor))
                    {
                        g.FillEllipse(badgeBrush, badgeRect);
                    }

                    DrawVectorDeviceIcon(g, node.IconType, badgeRect);

                    // Title
                    RectangleF titleRect = new RectangleF(cardRect.Left + 2, cardRect.Top + 36, cardW - 4, 14);
                    using (Brush textBrush = new SolidBrush(Color.White))
                    {
                        g.DrawStringT(node.Title, titleFont, textBrush, titleRect, sfCenter);
                    }

                    // Subtitle / IP
                    RectangleF ipRect = new RectangleF(cardRect.Left + 2, cardRect.Top + 50, cardW - 4, 14);
                    using (Brush ipBrush = new SolidBrush(Color.FromArgb(147, 197, 253)))
                    {
                        g.DrawStringT(node.Subtitle, ipFont, ipBrush, ipRect, sfCenter);
                    }
                }
            }
        }

        private void DrawGrid(Graphics g)
        {
            using (Pen gridPen = new Pen(Color.FromArgb(15, 255, 255, 255), 1f))
            {
                for (int x = 0; x < Width; x += 40)
                    g.DrawLine(gridPen, x, 0, x, Height);

                for (int y = 0; y < Height; y += 40)
                    g.DrawLine(gridPen, 0, y, Width, y);
            }
        }

        private void DrawRoundedCard(Graphics g, RectangleF rect, float radius, Color bg, Color border)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                float d = radius * 2;
                path.AddArc(rect.X, rect.Y, d, d, 180, 90);
                path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
                path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
                path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
                path.CloseFigure();

                using (Brush b = new SolidBrush(bg))
                using (Pen p = new Pen(border, 1.5f))
                {
                    g.FillPath(b, path);
                    g.DrawPath(p, path);
                }
            }
        }

        private void DrawVectorDeviceIcon(Graphics g, string type, RectangleF badge)
        {
            float cx = badge.X + (badge.Width / 2);
            float cy = badge.Y + (badge.Height / 2);

            using (Pen whitePen = new Pen(Color.White, 1.5f))
            using (Brush whiteBrush = new SolidBrush(Color.White))
            {
                switch (type)
                {
                    case "cloud":
                        g.DrawArc(whitePen, cx - 8, cy - 3, 7, 7, 180, 180);
                        g.DrawArc(whitePen, cx - 4, cy - 7, 9, 9, 180, 180);
                        g.DrawArc(whitePen, cx + 2, cy - 4, 7, 7, 240, 150);
                        g.DrawLine(whitePen, cx - 8, cy + 4, cx + 8, cy + 4);
                        g.DrawArc(whitePen, cx - 10, cy - 1, 6, 6, 90, 180);
                        break;

                    case "gateway":
                    case "router":
                        g.DrawArc(whitePen, cx - 8, cy - 8, 16, 16, 220, 100);
                        g.DrawArc(whitePen, cx - 5, cy - 5, 10, 10, 220, 100);
                        g.FillEllipse(whiteBrush, cx - 2, cy - 1, 4, 4);
                        g.DrawRectangle(whitePen, cx - 7, cy + 3, 14, 5);
                        break;

                    case "laptop":
                        g.DrawRectangle(whitePen, cx - 7, cy - 6, 14, 9);
                        g.DrawLine(whitePen, cx - 9, cy + 5, cx + 9, cy + 5);
                        break;

                    case "desktop":
                        g.DrawRectangle(whitePen, cx - 7, cy - 6, 14, 9);
                        g.DrawLine(whitePen, cx, cy + 3, cx, cy + 6);
                        g.DrawLine(whitePen, cx - 4, cy + 6, cx + 4, cy + 6);
                        break;

                    case "camera":
                        g.DrawRectangle(whitePen, cx - 7, cy - 4, 11, 8);
                        PointF[] pts = new PointF[]
                        {
                            new PointF(cx + 4, cy - 2),
                            new PointF(cx + 8, cy - 5),
                            new PointF(cx + 8, cy + 5),
                            new PointF(cx + 4, cy + 2)
                        };
                        g.DrawPolygon(whitePen, pts);
                        break;

                    case "server":
                        g.DrawRectangle(whitePen, cx - 8, cy - 6, 16, 4);
                        g.DrawRectangle(whitePen, cx - 8, cy - 1, 16, 4);
                        g.DrawRectangle(whitePen, cx - 8, cy + 4, 16, 4);
                        g.FillEllipse(whiteBrush, cx + 4, cy - 5, 2, 2);
                        g.FillEllipse(whiteBrush, cx + 4, cy, 2, 2);
                        g.FillEllipse(whiteBrush, cx + 4, cy + 5, 2, 2);
                        break;

                    case "printer":
                        g.DrawRectangle(whitePen, cx - 7, cy - 3, 14, 7);
                        g.DrawRectangle(whitePen, cx - 4, cy - 6, 8, 3);
                        g.DrawLine(whitePen, cx - 4, cy + 1, cx + 4, cy + 1);
                        break;

                    case "phone":
                        g.DrawRectangle(whitePen, cx - 4, cy - 7, 8, 14);
                        g.FillEllipse(whiteBrush, cx - 1, cy + 4, 2, 2);
                        break;

                    default:
                        g.FillEllipse(whiteBrush, cx - 3, cy - 3, 6, 6);
                        g.DrawEllipse(whitePen, cx - 6, cy - 6, 12, 12);
                        break;
                }
            }
        }

        // ============================================================
        // MOUSE INTERACTIONS
        // ============================================================

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            PointF worldPoint = ScreenToWorld(e.Location);

            if (e.Button == MouseButtons.Left)
            {
                _draggedNode = FindNodeAt(worldPoint);
                if (_draggedNode == null)
                {
                    _isPanning = true;
                    _lastMousePos = e.Location;
                }
            }
            else if (e.Button == MouseButtons.Right)
            {
                TopologyNode hit = FindNodeAt(worldPoint);
                if (hit != null && OnNodeRightClicked != null)
                {
                    OnNodeRightClicked(hit.IpAddress, e.Location);
                }
                else
                {
                    _isPanning = true;
                    _lastMousePos = e.Location;
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_draggedNode != null)
            {
                _draggedNode.Position = ScreenToWorld(e.Location);
                Invalidate();
            }
            else if (_isPanning)
            {
                _panOffset.X += e.X - _lastMousePos.X;
                _panOffset.Y += e.Y - _lastMousePos.Y;
                _lastMousePos = e.Location;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _draggedNode = null;
            _isPanning = false;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (e.Delta > 0)
                _zoomFactor = Math.Min(_zoomFactor * 1.15f, 3.0f);
            else
                _zoomFactor = Math.Max(_zoomFactor * 0.85f, 0.3f);

            Invalidate();
        }

        protected override void OnDoubleClick(EventArgs e)
        {
            base.OnDoubleClick(e);
            Point mousePos = PointToClient(Cursor.Position);
            PointF worldPoint = ScreenToWorld(mousePos);
            TopologyNode hit = FindNodeAt(worldPoint);

            if (hit != null && OnNodeDoubleClicked != null)
            {
                OnNodeDoubleClicked(hit.IpAddress);
            }
        }

        private TopologyNode FindNodeAt(PointF worldPoint)
        {
            float halfW = 60f;
            float halfH = 34f;

            foreach (TopologyNode n in _nodes)
            {
                if (worldPoint.X >= n.Position.X - halfW && worldPoint.X <= n.Position.X + halfW &&
                    worldPoint.Y >= n.Position.Y - halfH && worldPoint.Y <= n.Position.Y + halfH)
                {
                    return n;
                }
            }
            return null;
        }

        private PointF ScreenToWorld(Point screenPoint)
        {
            return new PointF(
                (screenPoint.X - _panOffset.X) / _zoomFactor,
                (screenPoint.Y - _panOffset.Y) / _zoomFactor
            );
        }

        public void ExportToPng(string filePath)
        {
            using (Bitmap bmp = new Bitmap(Width, Height))
            {
                DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                bmp.Save(filePath, System.Drawing.Imaging.ImageFormat.Png);
            }
        }
    }
}