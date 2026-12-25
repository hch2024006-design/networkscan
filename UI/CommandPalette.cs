// CommandPalette - Hop tim nhanh kieu Ctrl+K: go ten tab / hanh dong -> Enter.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace HachihiNetworkScanner.UI
{
    class PaletteItem
    {
        public string Title, Hint, Icon;
        public Action Run;
        public string Norm;
    }

    class CommandPalette : Form
    {
        readonly List<PaletteItem> all;
        List<PaletteItem> shown;
        readonly TextBox box;
        readonly ListBox list;
        readonly Font fTitle = new Font("Segoe UI", 10.5f);
        readonly Font fHint = new Font("Segoe UI", 8.5f);
        const int RowH = 42;

        public static string Strip(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string d = s.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (char c in d)
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
            return sb.ToString().Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormC).ToLowerInvariant();
        }

        public static void ShowFor(Form owner, List<PaletteItem> items)
        {
            foreach (var it in items) it.Norm = Strip(it.Title + " " + it.Hint);
            var p = new CommandPalette(items);
            int w = 580;
            p.StartPosition = FormStartPosition.Manual;
            p.Size = new Size(w, 68 + RowH * Math.Min(9, items.Count) + 12);
            p.Location = new Point(owner.Left + (owner.Width - w) / 2, owner.Top + Math.Max(60, owner.Height / 6));
            p.Show(owner);
        }

        CommandPalette(List<PaletteItem> items)
        {
            all = items; shown = items;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            BackColor = AppTheme.Panel;
            KeyPreview = true;
            Padding = new Padding(1);

            box = new TextBox
            {
                Left = 48, Top = 18, Width = 580 - 48 - 20, BorderStyle = BorderStyle.None,
                BackColor = AppTheme.Panel, ForeColor = AppTheme.Text, Font = new Font("Segoe UI", 13f)
            };
            list = new ListBox
            {
                Left = 8, Top = 62, Width = 580 - 16, Height = RowH * Math.Min(9, items.Count),
                BorderStyle = BorderStyle.None, BackColor = AppTheme.Panel, DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = RowH, IntegralHeight = false
            };
            list.DrawItem += OnDrawItem;
            list.MouseClick += (s, e) => { int i = list.IndexFromPoint(e.Location); if (i >= 0) Execute(i); };
            box.TextChanged += (s, e) => Filter();
            box.KeyDown += OnKey;
            Controls.Add(box);
            Controls.Add(list);
            Fill();
            Deactivate += delegate { Close(); };
            Shown += delegate { box.Focus(); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (var p = new Pen(AppTheme.Border)) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            Icons.Draw(e.Graphics, "search", new RectangleF(16, 20, 22, 22), AppTheme.Muted, 1.8f);
            using (var p = new Pen(AppTheme.Border)) e.Graphics.DrawLine(p, 8, 58, Width - 8, 58);
            if (box.Text.Length == 0)
                I18n.DrawText(e.Graphics, "Gõ để tìm tab hoặc lệnh...  (Esc để đóng)", new Font("Segoe UI", 13f), new Point(48, 17), AppTheme.Dim);
        }

        void Filter()
        {
            string q = Strip(box.Text.Trim());
            shown = q.Length == 0 ? all : all.Where(i => q.Split(' ').All(w => i.Norm.Contains(w))).ToList();
            Fill();
            Invalidate(new Rectangle(0, 0, Width, 58));
        }

        void Fill()
        {
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var i in shown) list.Items.Add(i);
            if (list.Items.Count > 0) list.SelectedIndex = 0;
            list.EndUpdate();
        }

        void OnKey(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { Close(); e.Handled = true; }
            else if (e.KeyCode == Keys.Down) { if (list.SelectedIndex < list.Items.Count - 1) list.SelectedIndex++; e.Handled = true; e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Up) { if (list.SelectedIndex > 0) list.SelectedIndex--; e.Handled = true; e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Enter) { if (list.SelectedIndex >= 0) Execute(list.SelectedIndex); e.Handled = true; e.SuppressKeyPress = true; }
        }

        void Execute(int idx)
        {
            if (idx < 0 || idx >= shown.Count) return;
            var run = shown[idx].Run;
            Close();
            if (run != null) run();
        }

        void OnDrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= shown.Count) return;
            var it = shown[e.Index];
            bool sel = (e.State & DrawItemState.Selected) != 0;
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(AppTheme.Panel);
            var r = new Rectangle(e.Bounds.Left + 2, e.Bounds.Top + 2, e.Bounds.Width - 4, e.Bounds.Height - 4);
            if (sel)
                using (var path = AppTheme.RoundRect(r, 8))
                using (var b = new SolidBrush(Color.FromArgb(48, 64, 92))) g.FillPath(b, path);
            Icons.Draw(g, it.Icon, new RectangleF(r.Left + 12, r.Top + (r.Height - 20) / 2f, 20, 20), sel ? AppTheme.Accent : AppTheme.Muted, 1.8f);
            I18n.DrawText(g, it.Title, fTitle, new Rectangle(r.Left + 46, r.Top, r.Width - 220, r.Height), AppTheme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            I18n.DrawText(g, it.Hint ?? "", fHint, new Rectangle(r.Right - 200, r.Top, 190, r.Height), AppTheme.Dim,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }
}
