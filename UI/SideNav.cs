// SideNav - Menu doc ben trai thay cho thanh tab ngang (tab nhieu khong bi che chu).
// Doc truc tiep danh sach TabPage cua TabControl chinh, nhom theo muc, icon vector, badge canh bao,
// nut hanh dong (Cai dat...) va nut thu gon (chi hien icon). C# 5, .NET Framework 4.5+.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace HachihiNetworkScanner.UI
{
    class NavGroup
    {
        public string Title;       // null = khong co tieu de
        public TabPage[] Pages;
    }

    class SideNav : Control
    {
        class Row
        {
            public Rectangle Rect;
            public TabPage Page;     // tab dich
            public NavAction Action; // hoac hanh dong
            public string Header;    // tieu de nhom
            public bool IsToggle, IsSeparator;
        }

        class NavAction { public string Icon, Label; public Action Run; }

        readonly TabControl tabs;
        readonly List<NavGroup> groups;
        readonly TabPage footer;
        readonly List<NavAction> actions = new List<NavAction>();
        readonly Dictionary<TabPage, string> icons = new Dictionary<TabPage, string>();
        readonly HashSet<TabPage> badges = new HashSet<TabPage>();
        readonly ToolTip tip = new ToolTip();
        readonly Font fLabel, fLabelSel, fHeader;
        List<Row> rows = new List<Row>();
        int hover = -1;
        bool collapsed;
        int expandedW, collapsedW, itemH;

        public event Action CollapsedChanged;

        public SideNav(TabControl tabs, List<NavGroup> groups, TabPage footer)
        {
            this.tabs = tabs;
            this.groups = groups;
            this.footer = footer;

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = AppTheme.BgDeep;
            Dock = DockStyle.Left;

            fLabel = new Font("Segoe UI", 10f);
            fLabelSel = new Font("Segoe UI Semibold", 10f);
            fHeader = new Font("Segoe UI", 7.5f, FontStyle.Bold);

            itemH = Math.Max(40, (int)(fLabel.Height * 2.35));
            expandedW = Math.Max(210, Math.Min(240, fLabel.Height * 11));
            collapsedW = itemH + 18;
            Width = expandedW;

            tabs.SelectedIndexChanged += delegate
            {
                if (tabs.SelectedTab != null) badges.Remove(tabs.SelectedTab);
                Invalidate();
            };
            tabs.ControlAdded += delegate { Invalidate(); };
            tabs.ControlRemoved += delegate { Invalidate(); };
        }

        // ---------- API ----------
        public void SetIcon(TabPage page, string icon) { icons[page] = icon; Invalidate(); }

        public void SetBadge(TabPage page, bool on)
        {
            if (page == null) return;
            if (on && page == tabs.SelectedTab) return;   // dang xem roi thi khong can cham do
            bool changed = on ? badges.Add(page) : badges.Remove(page);
            if (changed) Invalidate();
        }

        public void AddAction(string icon, string label, Action run)
        {
            actions.Add(new NavAction { Icon = icon, Label = label, Run = run });
            Invalidate();
        }

        public bool Collapsed
        {
            get { return collapsed; }
            set
            {
                if (collapsed == value) return;
                collapsed = value;
                Width = collapsed ? collapsedW : expandedW;
                hover = -1;
                Invalidate();
                var h = CollapsedChanged; if (h != null) h();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { tip.Dispose(); fLabel.Dispose(); fLabelSel.Dispose(); fHeader.Dispose(); }
            base.Dispose(disposing);
        }

        // ---------- bo cuc ----------
        void BuildRows()
        {
            var list = new List<Row>();

            var all = new List<NavGroup>(groups);
            // tab nao chua duoc xep nhom -> nhom "KHAC" (de khong bao gio mat tab)
            var rest = tabs.TabPages.Cast<TabPage>()
                .Where(p => p != footer && !groups.Any(g => g.Pages.Contains(p))).ToArray();
            if (rest.Length > 0) all.Add(new NavGroup { Title = "KHÁC", Pages = rest });

            // dem so dong de co the thu nho chieu cao khi cua so thap
            int nMain = 0, nHeaders = 0;
            foreach (var g in all)
            {
                int c = g.Pages.Count(p => p != null && tabs.TabPages.Contains(p));
                if (c == 0) continue;
                nMain += c;
                nHeaders++;
            }
            int nFoot = 1 + actions.Count + (footer != null && tabs.TabPages.Contains(footer) ? 1 : 0);
            int headerH = collapsed ? 14 : fHeader.Height + 16;
            int ih = itemH;
            int need = 10 + nHeaders * headerH + (nMain + nFoot) * ih + 24;
            if (need > Height && Height > 100)
                ih = Math.Max(30, (Height - 10 - nHeaders * headerH - 24) / (nMain + nFoot));

            int y = 10;
            bool first = true;
            foreach (var g in all)
            {
                var pages = g.Pages.Where(p => p != null && tabs.TabPages.Contains(p)).ToArray();
                if (pages.Length == 0) continue;
                if (g.Title != null)
                {
                    if (collapsed)
                    {
                        if (!first) list.Add(new Row { Rect = new Rectangle(14, y + 6, Width - 28, 1), IsSeparator = true });
                        y += headerH;
                    }
                    else
                    {
                        list.Add(new Row { Rect = new Rectangle(0, y, Width, headerH), Header = g.Title });
                        y += headerH;
                    }
                }
                first = false;
                foreach (var p in pages)
                {
                    list.Add(new Row { Rect = new Rectangle(8, y, Width - 16, ih - 4), Page = p });
                    y += ih;
                }
            }

            // phan chan (ghim duoi cung): [Ve HACHIHI] [actions...] [Thu gon]
            int by = Height - 10 - ih;
            list.Add(new Row { Rect = new Rectangle(8, by, Width - 16, ih - 4), IsToggle = true });
            for (int i = actions.Count - 1; i >= 0; i--)
            {
                by -= ih;
                list.Add(new Row { Rect = new Rectangle(8, by, Width - 16, ih - 4), Action = actions[i] });
            }
            if (footer != null && tabs.TabPages.Contains(footer))
            {
                by -= ih;
                list.Add(new Row { Rect = new Rectangle(8, by, Width - 16, ih - 4), Page = footer });
            }
            if (nFoot > 0)
                list.Add(new Row { Rect = new Rectangle(14, by - 7, Width - 28, 1), IsSeparator = true });
            rows = list;
        }

        static void SplitText(string text, out string icon, out string label)
        {
            icon = ""; label = text ?? "";
            int sp = label.IndexOf(' ');
            if (sp > 0 && label[0] > 0x7F)
            {
                icon = label.Substring(0, sp);
                label = label.Substring(sp + 1).Trim();
            }
        }

        string LabelOf(Row r)
        {
            if (r.IsToggle) return collapsed ? "Mở rộng menu" : "Thu gọn menu";
            if (r.Action != null) return r.Action.Label;
            string ic, lb; SplitText(r.Page.Text, out ic, out lb);
            return lb;
        }

        string IconOf(Row r)
        {
            if (r.IsToggle) return collapsed ? "expand" : "collapse";
            if (r.Action != null) return r.Action.Icon;
            string name;
            return icons.TryGetValue(r.Page, out name) ? name : null;
        }

        // ---------- ve ----------
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            BuildRows();

            using (var pen = new Pen(AppTheme.Border)) g.DrawLine(pen, Width - 1, 0, Width - 1, Height);

            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                if (r.IsSeparator)
                {
                    using (var pen = new Pen(AppTheme.Border)) g.DrawLine(pen, r.Rect.Left, r.Rect.Top, r.Rect.Right, r.Rect.Top);
                    continue;
                }
                if (r.Header != null)
                {
                    I18n.DrawText(g, r.Header, fHeader,
                        new Rectangle(20, r.Rect.Top, Width - 28, r.Rect.Height - 2), AppTheme.Dim,
                        TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                    continue;
                }

                bool sel = r.Page != null && r.Page == tabs.SelectedTab;
                bool hot = i == hover;
                if (sel || hot)
                    using (var path = AppTheme.RoundRect(r.Rect, 8))
                    using (var b = new SolidBrush(sel ? AppTheme.Panel : AppTheme.PanelHover))
                        g.FillPath(b, path);
                if (sel)
                    using (var b = new SolidBrush(AppTheme.Accent))
                        g.FillRectangle(b, r.Rect.Left, r.Rect.Top + r.Rect.Height / 2 - 11, 3, 22);

                string icon = IconOf(r), label = LabelOf(r);
                Color ic = sel ? AppTheme.Accent : (hot ? AppTheme.Text : AppTheme.Muted);
                Color tc = sel ? Color.White : (hot ? AppTheme.Text : AppTheme.Muted);
                float isz = 20f;

                if (collapsed)
                {
                    Icons.Draw(g, icon, new RectangleF(r.Rect.Left + (r.Rect.Width - isz) / 2f, r.Rect.Top + (r.Rect.Height - isz) / 2f, isz, isz), ic, 1.8f);
                }
                else
                {
                    Icons.Draw(g, icon, new RectangleF(r.Rect.Left + 14, r.Rect.Top + (r.Rect.Height - isz) / 2f, isz, isz), ic, 1.8f);
                    var textRect = new Rectangle(r.Rect.Left + 14 + (int)isz + 12, r.Rect.Top, r.Rect.Right - (r.Rect.Left + 14 + (int)isz + 12) - 22, r.Rect.Height);
                    I18n.DrawText(g, label, sel ? fLabelSel : fLabel, textRect, tc,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                }

                // cham do bao co canh bao moi
                if (r.Page != null && badges.Contains(r.Page))
                {
                    int bx = collapsed ? r.Rect.Right - 14 : r.Rect.Right - 16;
                    int by = collapsed ? r.Rect.Top + 6 : r.Rect.Top + r.Rect.Height / 2 - 4;
                    using (var b = new SolidBrush(AppTheme.Bad)) g.FillEllipse(b, bx, by, 9, 9);
                    using (var p = new Pen(AppTheme.BgDeep, 1.5f)) g.DrawEllipse(p, bx, by, 9, 9);
                }
            }
        }

        // ---------- chuot ----------
        int HitTest(Point pt)
        {
            for (int i = 0; i < rows.Count; i++)
                if ((rows[i].Page != null || rows[i].Action != null || rows[i].IsToggle) && rows[i].Rect.Contains(pt)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = HitTest(e.Location);
            if (h == hover) return;
            hover = h;
            Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
            tip.SetToolTipT(this, h >= 0 && collapsed ? LabelOf(rows[h]) : "");
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hover != -1) { hover = -1; Invalidate(); }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            int h = HitTest(e.Location);
            if (h < 0) return;
            var r = rows[h];
            if (r.IsToggle) Collapsed = !collapsed;
            else if (r.Action != null) { try { r.Action.Run(); } catch { } }
            else tabs.SelectedTab = r.Page;
        }
    }
}
