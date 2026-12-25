// I18n - Da ngon ngu Viet/Anh. Ma nguon giu chuoi tieng Viet (lam khoa); khi chon English thi tra ve ban dich.
//  - T(s): dich 1 chuoi (khop nguyen chuoi -> khop mau co {0} -> thay the cac cum con).
//  - Sweep (timer 250ms): dich Text cua moi control/menu/tab/cot luoi dang hien, nen khong phai sua tung dong tao UI.
//  - Box(): thay MessageBox.Show; DrawStringT/MeasureStringT/DrawText/SetToolTipT: dich luc ve/gan tooltip.
//  - TranslateDoc(): dich noi dung bao cao HTML/CSV xuat ra.
// Doi ngon ngu: Cai dat > Ngon ngu (luu khoa ui.lang = vi|en, mac dinh vi), ung dung khoi dong lai de ap dung.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace HachihiNetworkScanner.UI
{
    static partial class I18n
    {
        public const string Vi = "vi", En = "en";
        static string _lang;
        public static string Lang
        {
            get { if (_lang == null) { _lang = AppSettings.Get("ui.lang", Vi).Trim().ToLowerInvariant(); if (_lang != En) _lang = Vi; } return _lang; }
            set { _lang = value == En ? En : Vi; AppSettings.Set("ui.lang", _lang); lock (Sync) { Cache.Clear(); } }
        }
        public static bool IsEn { get { return Lang == En; } }

        /// <summary>Dat ngon ngu chi trong bo nho (dung cho kiem thu), khong ghi file cai dat.</summary>
        public static void SetForTest(string lang) { _lang = lang == En ? En : Vi; lock (Sync) { Cache.Clear(); } }

        static readonly object Sync = new object();
        static readonly Dictionary<string, string> Cache = new Dictionary<string, string>();
        static Dictionary<string, string> exact;
        static List<KeyValuePair<string, string>> byLen;
        static List<Tuple<Regex, string>> patterns;

        const string ViChars = "àáảãạăắằẳẵặâấầẩẫậèéẻẽẹêếềểễệìíỉĩịòóỏõọôốồổỗộơớờởỡợùúủũụưứừửữựỳýỷỹỵđÀÁẢÃẠĂẮẰẲẴẶÂẤẦẨẪẬÈÉẺẼẸÊẾỀỂỄỆÌÍỈĨỊÒÓỎÕỌÔỐỒỔỖỘƠỚỜỞỠỢÙÚỦŨỤƯỨỪỬỮỰỲÝỶỸỴĐ";
        static readonly HashSet<char> ViSet = new HashSet<char>(ViChars);
        public static bool HasVi(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++) { char c = s[i]; if (c >= '\u00C0' && ViSet.Contains(c)) return true; }
            return false;
        }

        static void Load()
        {
            if (exact != null) return;
            var ex = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < EnPairs.Length; i += 2) ex[EnPairs[i]] = EnPairs[i + 1];
            var pats = new List<Tuple<Regex, string>>();
            var ph = new Regex(@"\{(\d+)(?::[^}]*)?\}");
            foreach (var kv in ex)
            {
                if (!ph.IsMatch(kv.Key)) continue;
                try
                {
                    var sb = new StringBuilder("^"); int last = 0;
                    var order = new List<int>();
                    foreach (Match m in ph.Matches(kv.Key))
                    {
                        sb.Append(Regex.Escape(kv.Key.Substring(last, m.Index - last)));
                        sb.Append("(?<g" + (order.Count + 1) + ">.*?)"); order.Add(int.Parse(m.Groups[1].Value)); last = m.Index + m.Length;
                    }
                    sb.Append(Regex.Escape(kv.Key.Substring(last))).Append("$");
                    // chuyen {n} trong ban Anh thanh ${g} theo thu tu xuat hien trong ban Viet
                    string en = ph.Replace(kv.Value.Replace("$", "$$"), mm =>
                    {
                        int idx = order.IndexOf(int.Parse(mm.Groups[1].Value));
                        return idx < 0 ? mm.Value : "${g" + (idx + 1) + "}";
                    });
                    string rx = sb.ToString();
                    pats.Add(Tuple.Create(new Regex(rx, RegexOptions.Singleline | RegexOptions.CultureInvariant), en));
                }
                catch { }
            }
            patterns = pats.OrderByDescending(p => p.Item1.ToString().Length).ToList();
            byLen = ex.Where(kv => kv.Key.Length >= 2 && !ph.IsMatch(kv.Key)).OrderByDescending(kv => kv.Key.Length).ToList();
            exact = ex;
        }

        /// <summary>Dich mot chuoi. Tieng Viet: tra nguyen ban. Chuoi khong co chu Viet: tra nguyen ban.</summary>
        public static string T(string s)
        {
            if (!IsEn) return s;
            return Tr(s);
        }

        // Dich bat ke ngon ngu hien tai (dung khi hoan tac: so khop chu hien tai voi ban dich cua minh)
        static string Tr(string s)
        {
            if (string.IsNullOrEmpty(s) || !HasVi(s)) return s;
            lock (Sync)
            {
                string c;
                if (Cache.TryGetValue(s, out c)) return c;
                Load();
                string r;
                if (!exact.TryGetValue(s, out r))
                {
                    r = null;
                    if (s.Length < 600)
                        foreach (var p in patterns)
                        {
                            var m = p.Item1.Match(s);
                            if (m.Success) { r = m.Result(p.Item2); break; }
                        }
                    if (r == null) r = Fallback(s);
                }
                if (Cache.Count > 6000) Cache.Clear();
                Cache[s] = r;
                return r;
            }
        }

        // Thay cac cum con da biet (dung cho chuoi ghep nhieu manh / chuoi dai)
        static string Fallback(string s)
        {
            foreach (var kv in byLen)
            {
                if (!HasVi(s)) break;
                if (s.IndexOf(kv.Key, StringComparison.Ordinal) >= 0) s = s.Replace(kv.Key, kv.Value);
            }
            return s;
        }

        /// <summary>Dich ca tai lieu (HTML/CSV/text bao cao). Tieng Viet: nguyen ban.</summary>
        public static string TranslateDoc(string doc)
        {
            if (string.IsNullOrEmpty(doc) || !IsEn) return doc;
            lock (Sync)
            {
                Load();
                var sb = new StringBuilder(doc.Length);
                // Dich theo tung dong de khop nguyen dong / mau {0} truoc khi thay cum con
                foreach (string line in doc.Split(new[] { '\n' }, StringSplitOptions.None))
                {
                    string ln = line, tail = "";
                    if (ln.EndsWith("\r")) { ln = ln.Substring(0, ln.Length - 1); tail = "\r"; }
                    if (HasVi(ln))
                    {
                        string r;
                        if (exact.TryGetValue(ln, out r)) ln = r; else ln = Fallback(ln);
                    }
                    sb.Append(ln).Append(tail).Append('\n');
                }
                if (sb.Length > 0) sb.Length--;
                string res = sb.ToString();
                res = res.Replace("lang=\"vi\"", "lang=\"en\"").Replace("lang='vi'", "lang='en'");
                return res;
            }
        }

        // ================== MessageBox ==================
        public static DialogResult Box(params object[] args)
        {
            var a = (object[])args.Clone();
            var types = new Type[a.Length];
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] is string) { a[i] = T((string)a[i]); types[i] = typeof(string); }
                else if (a[i] is IWin32Window) types[i] = typeof(IWin32Window);
                else types[i] = a[i] == null ? typeof(IWin32Window) : a[i].GetType();
            }
            var mi = typeof(MessageBox).GetMethod("Show", BindingFlags.Public | BindingFlags.Static, null, types, null);
            if (mi == null) return DialogResult.None;
            return (DialogResult)mi.Invoke(null, a);
        }

        // ================== Ve chu / tooltip ==================
        public static void DrawText(IDeviceContext dc, string text, Font font, Rectangle bounds, Color fore, TextFormatFlags flags)
        { TextRenderer.DrawText(dc, T(text), font, bounds, fore, flags); }
        public static void DrawText(IDeviceContext dc, string text, Font font, Rectangle bounds, Color fore)
        { TextRenderer.DrawText(dc, T(text), font, bounds, fore); }
        public static void DrawText(IDeviceContext dc, string text, Font font, Point pt, Color fore)
        { TextRenderer.DrawText(dc, T(text), font, pt, fore); }
        public static void DrawText(IDeviceContext dc, string text, Font font, Point pt, Color fore, TextFormatFlags flags)
        { TextRenderer.DrawText(dc, T(text), font, pt, fore, flags); }
        public static void DrawText(IDeviceContext dc, string text, Font font, Rectangle bounds, Color fore, Color back, TextFormatFlags flags)
        { TextRenderer.DrawText(dc, T(text), font, bounds, fore, back, flags); }
        public static Size MeasureText(string text, Font font) { return TextRenderer.MeasureText(T(text), font); }
        public static Size MeasureText(string text, Font font, Size proposed) { return TextRenderer.MeasureText(T(text), font, proposed); }
        public static Size MeasureText(string text, Font font, Size proposed, TextFormatFlags flags) { return TextRenderer.MeasureText(T(text), font, proposed, flags); }
        public static Size MeasureText(IDeviceContext dc, string text, Font font) { return TextRenderer.MeasureText(dc, T(text), font); }
        public static Size MeasureText(IDeviceContext dc, string text, Font font, Size proposed, TextFormatFlags flags) { return TextRenderer.MeasureText(dc, T(text), font, proposed, flags); }

        // ================== Quet control dang hien ==================
        // Moi lan dich mot Text, nho lai chuoi tieng Viet goc (OrigTab) de doi nguoc ve tieng Viet ngay, khong can khoi dong lai.
        sealed class Orig { public string S; }
        static bool restoring;
        static readonly ConditionalWeakTable<object, Orig> TextTab = new ConditionalWeakTable<object, Orig>();
        static readonly ConditionalWeakTable<object, Orig> TipTab = new ConditionalWeakTable<object, Orig>();
        static readonly ConditionalWeakTable<object, object> Hooked = new ConditionalWeakTable<object, object>();

        // ===== Khong co vong lap chay lien tuc =====
        // Dich theo SU KIEN: control moi them / chu doi sang tieng Viet / doi tab / form moi mo / doi ngon ngu.
        // Moi lan chi chay 1 luot (timer 1 phat, tu tat), toi da ~1 luot/giay, xong la dung han.
        static readonly ConditionalWeakTable<object, object> HookedCtl = new ConditionalWeakTable<object, object>();
        static Timer schedTimer;
        static bool inHook, idleAttached;

        /// <summary>Goi 1 lan luc khoi dong: neu dang English thi gan cac su kien dich (khong tao vong lap).</summary>
        public static void Start() { if (IsEn) Attach(); }

        static void Attach()
        {
            if (idleAttached) return;
            idleAttached = true;
            // Idle chi so sanh 1 con so (so form dang mo) de phat hien form moi; khong dich gi neu khong co gi moi
            Application.Idle += delegate { if (IsEn) CheckNewForms(); };
            CheckNewForms();
        }

        static int knownForms = -1;
        static void CheckNewForms()
        {
            int n = Application.OpenForms.Count;
            if (n == knownForms) return;
            knownForms = n;
            foreach (Form f in Application.OpenForms.Cast<Form>().ToArray()) HookTree(f);
            Schedule();
        }

        static void HookTree(Control c)
        {
            if (c == null || c.IsDisposed) return;
            object o;
            if (!HookedCtl.TryGetValue(c, out o))
            {
                HookedCtl.Add(c, c);
                c.ControlAdded += delegate(object s, ControlEventArgs e) { if (IsEn) { HookTree(e.Control); Schedule(); } };
                c.TextChanged += OnTextChanged;
                if (c is Form) ((Form)c).Activated += delegate { if (IsEn) Schedule(); };
                var tc = c as TabControl; if (tc != null) tc.SelectedIndexChanged += delegate { if (IsEn) Schedule(); };
                if (c is ListView || c is DataGridView) c.VisibleChanged += delegate { if (IsEn && c.Visible) Schedule(); };
            }
            foreach (Control ch in c.Controls.Cast<Control>().ToArray()) HookTree(ch);
        }

        // Chu vua doi sang tieng Viet -> dich ngay control do (dong bo), roi hen 1 luot quet cho danh sach/menu
        static void OnTextChanged(object sender, EventArgs e)
        {
            if (inHook || !IsEn) return;
            var c = sender as Control; if (c == null || c.IsDisposed) return;
            var tb = c as TextBoxBase;
            if (c is ComboBox || (tb != null && !tb.ReadOnly)) return;
            string cur = c.Text;
            if (!HasVi(cur)) return;
            inHook = true;
            try { Tx(TextTab, c, cur, delegate(string v) { c.Text = v; }); }
            finally { inHook = false; }
            Schedule();
        }

        // Dat lich 1 luot quet (gop nhieu su kien, toi da ~1 luot/giay). Timer tu tat sau khi chay.
        static void Schedule()
        {
            if (!IsEn) return;
            if (schedTimer == null)
            {
                schedTimer = new Timer();
                schedTimer.Tick += delegate
                {
                    schedTimer.Stop();                     // chay MOT lan roi dung
                    if (!IsEn) return;
                    try { tickNo++; Sweep(false); } catch { }
                };
            }
            if (schedTimer.Enabled) return;
            schedTimer.Interval = 400;
            schedTimer.Start();
        }

        /// <summary>Doi ngon ngu NGAY (khong khoi dong lai): luu cai dat, dich/hoan tac moi control dang mo, ve lai chu tu ve.</summary>
        public static void Switch(string lang)
        {
            if (lang == Lang) return;
            Lang = lang;
            if (IsEn) { Attach(); foreach (Form f in Application.OpenForms.Cast<Form>().ToArray()) HookTree(f); Sweep(true); }
            else { restoring = true; try { Sweep(true); } finally { restoring = false; } }
            foreach (Form f in Application.OpenForms.Cast<Form>().ToArray()) { try { f.Invalidate(true); } catch { } }
        }

        public static void Sweep() { Sweep(false); }

        static void Sweep(bool all)
        {
            foreach (Form f in Application.OpenForms.Cast<Form>().ToArray()) SweepControl(f, all);
        }

        // Dich (hoac khoi phuc) 1 chuoi gan voi doi tuong key
        static void Tx(ConditionalWeakTable<object, Orig> tab, object key, string cur, Action<string> set)
        {
            Orig o;
            if (restoring)
            {
                if (tab.TryGetValue(key, out o))
                {
                    if (cur == Tr(o.S)) set(o.S);   // chi hoan tac khi chu hien tai dung la ban dich cua minh
                    tab.Remove(key);
                }
                return;
            }
            if (!HasVi(cur)) return;
            string t = T(cur);
            if (t == cur) return;
            if (tab.TryGetValue(key, out o)) o.S = cur; else tab.Add(key, new Orig { S = cur });
            set(t);
        }

        static bool Need(string s) { return restoring ? s != null : HasVi(s); }

        static void SweepControl(Control c, bool all)
        {
            if (c == null || c.IsDisposed) return;
            var tb = c as TextBoxBase;
            if ((tb == null && !(c is ComboBox)) || (tb != null && tb.ReadOnly))
            { string cur = c.Text; if (Need(cur)) Tx(TextTab, c, cur, delegate(string v) { c.Text = v; }); }
            var ms = c as ToolStrip; if (ms != null) SweepItems(ms.Items);
            if (c.ContextMenuStrip != null) SweepItems(c.ContextMenuStrip.Items);
            var dg = c as DataGridView; if (dg != null) SweepGrid(dg);
            var lv = c as ListView; if (lv != null && (all || c.Visible)) SweepList(lv);
            var tc = c as TabControl;
            if (tc != null) foreach (TabPage p in tc.TabPages) { TabPage pp = p; if (Need(pp.Text)) Tx(TextTab, pp, pp.Text, delegate(string v) { pp.Text = v; }); }
            foreach (Control ch in c.Controls.Cast<Control>().ToArray())
                if (all || ch.Visible || ch is TabPage) SweepControl(ch, all);
            if (all) c.Invalidate();
        }

        static void SweepItems(ToolStripItemCollection items)
        {
            foreach (ToolStripItem it0 in items.Cast<ToolStripItem>().ToArray())
            {
                ToolStripItem it = it0;
                if (Need(it.Text)) Tx(TextTab, it, it.Text, delegate(string v) { it.Text = v; });
                if (Need(it.ToolTipText)) Tx(TipTab, it, it.ToolTipText, delegate(string v) { it.ToolTipText = v; });
                var dd = it as ToolStripDropDownItem;
                if (dd != null && dd.HasDropDownItems) SweepItems(dd.DropDownItems);
            }
        }

        static void SweepGrid(DataGridView dg)
        {
            object o;
            if (!Hooked.TryGetValue(dg, out o))
            {
                Hooked.Add(dg, dg);
                dg.CellFormatting += delegate(object s, DataGridViewCellFormattingEventArgs e)
                {
                    var str = e.Value as string;
                    if (str != null && IsEn && HasVi(str)) { e.Value = T(str); e.FormattingApplied = true; }
                };
            }
            foreach (DataGridViewColumn col0 in dg.Columns)
            {
                DataGridViewColumn col = col0;
                if (Need(col.HeaderText)) Tx(TextTab, col, col.HeaderText, delegate(string v) { col.HeaderText = v; });
                if (Need(col.ToolTipText)) Tx(TipTab, col, col.ToolTipText, delegate(string v) { col.ToolTipText = v; });
            }
            if (restoring) dg.Invalidate();
        }

        sealed class ListState { public int Count; public int LastFull; }
        static readonly ConditionalWeakTable<ListView, ListState> ListStates = new ConditionalWeakTable<ListView, ListState>();
        static long tickNo;

        static void SweepList(ListView lv)
        {
            foreach (ColumnHeader h0 in lv.Columns) { ColumnHeader h = h0; if (Need(h.Text)) Tx(TextTab, h, h.Text, delegate(string v) { h.Text = v; }); }
            foreach (ListViewGroup g0 in lv.Groups) { ListViewGroup g = g0; if (Need(g.Header)) Tx(TextTab, g, g.Header, delegate(string v) { g.Header = v; }); }
            if (lv.VirtualMode) return;
            int n = lv.Items.Count; if (n > 5000) n = 5000;
            ListState st; if (!ListStates.TryGetValue(lv, out st)) { st = new ListState(); ListStates.Add(lv, st); }
            // Danh sach lon: moi nhip chi dich cac dong MOI them; quet lai toan bo moi ~2 giay (hoac khi hoan tac)
            int from = 0;
            if (!restoring && n > 200 && n >= st.Count && unchecked(Environment.TickCount - st.LastFull) < 2000) from = st.Count;
            else st.LastFull = Environment.TickCount;
            for (int i = from; i < n; i++)
            {
                ListViewItem it = lv.Items[i];
                for (int k = 0; k < it.SubItems.Count; k++)
                {
                    var sub = it.SubItems[k];
                    if (Need(sub.Text)) Tx(TextTab, sub, sub.Text, delegate(string v) { sub.Text = v; });
                }
            }
            st.Count = n;
        }
    }

    /// <summary>Phuong thuc mo rong thay cho Graphics.DrawString / MeasureString / ToolTip.SetToolTip: dich truoc khi ve.</summary>
    static class I18nExt
    {
        public static void DrawStringT(this Graphics g, string s, Font f, Brush b, float x, float y) { g.DrawString(I18n.T(s), f, b, x, y); }
        public static void DrawStringT(this Graphics g, string s, Font f, Brush b, PointF p) { g.DrawString(I18n.T(s), f, b, p); }
        public static void DrawStringT(this Graphics g, string s, Font f, Brush b, RectangleF r) { g.DrawString(I18n.T(s), f, b, r); }
        public static void DrawStringT(this Graphics g, string s, Font f, Brush b, float x, float y, StringFormat sf) { g.DrawString(I18n.T(s), f, b, x, y, sf); }
        public static void DrawStringT(this Graphics g, string s, Font f, Brush b, PointF p, StringFormat sf) { g.DrawString(I18n.T(s), f, b, p, sf); }
        public static void DrawStringT(this Graphics g, string s, Font f, Brush b, RectangleF r, StringFormat sf) { g.DrawString(I18n.T(s), f, b, r, sf); }
        public static SizeF MeasureStringT(this Graphics g, string s, Font f) { return g.MeasureString(I18n.T(s), f); }
        public static SizeF MeasureStringT(this Graphics g, string s, Font f, int w) { return g.MeasureString(I18n.T(s), f, w); }
        public static SizeF MeasureStringT(this Graphics g, string s, Font f, SizeF sz) { return g.MeasureString(I18n.T(s), f, sz); }
        public static SizeF MeasureStringT(this Graphics g, string s, Font f, PointF p, StringFormat sf) { return g.MeasureString(I18n.T(s), f, p, sf); }
        public static SizeF MeasureStringT(this Graphics g, string s, Font f, SizeF sz, StringFormat sf) { return g.MeasureString(I18n.T(s), f, sz, sf); }
        public static SizeF MeasureStringT(this Graphics g, string s, Font f, int w, StringFormat sf) { return g.MeasureString(I18n.T(s), f, w, sf); }
        public static void SetToolTipT(this ToolTip tt, Control c, string text) { tt.SetToolTip(c, I18n.T(text)); }
    }
}
