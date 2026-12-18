using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace TaskManagerPro
{
    /// <summary>
    /// The "Settings" page: the settings of the app (the same ones as in the three-dot menu) and, below them,
    /// a few switches that make Windows itself lighter (see <see cref="WindowsTuning"/>). Each row shows the state
    /// it finds and can be turned back at any time.
    /// </summary>
    internal sealed class SettingsPage : Page
    {
        private sealed class Row : Panel
        {
            public float Factor = 1f;
            public Rectangle CardRect
            {
                get { int sx = (int)Math.Round(2 * Factor), top = (int)Math.Round(2 * Factor), bottom = (int)Math.Round(8 * Factor); return new Rectangle(sx, top, Width - 2 * sx - 1, Height - top - bottom); }
            }

            public Row()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Palette p = Theme.Current;
                e.Graphics.Clear(p.Window);
                if (!Section) Visuals.DrawCard(e.Graphics, CardRect, (int)Math.Round(8 * Factor), Factor, p);
            }

            public readonly Label Title = new Label { AutoSize = false, Font = new Font("Segoe UI Semibold", 10f) };
            public readonly Label Info = new Label { AutoSize = false };
            public Control Input;
            public Action Reload;
            public bool Section;
        }

        private readonly Panel body;
        private readonly List<Row> rows = new List<Row>();
        private bool refreshing;

        public SettingsPage() : base("Settings")
        {
            body = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            Controls.Add(body);
            body.BringToFront();
            body.Resize += delegate { LayoutRows(); };
        }

        // ---------------- building ----------------

        public void Section(string title)
        {
            var row = new Row { Section = true, Factor = Dpi };
            row.Title.Text = title;
            row.Title.Font = new Font("Segoe UI Semibold", 12f);
            row.Title.BackColor = Color.Transparent;
            row.Controls.Add(row.Title);
            AddToBody(row);
        }

        public void Toggle(string title, string info, Func<bool> get, Action<bool> set)
        {
            Toggle(title, info, get, set, false);
        }

        /// <param name="slow">The new state shows up a moment later (for example the engine answers asynchronously), so it is re-read after a pause.</param>
        public void Toggle(string title, string info, Func<bool> get, Action<bool> set, bool slow)
        {
            var sw = new ToggleSwitch();
            Row row = NewRow(title, info, sw);
            row.Reload = delegate { sw.SetSilently(get()); };
            sw.CheckedChanged += delegate
            {
                if (refreshing) return;
                try { set(sw.Checked); }
                catch (Exception ex) { Log.Error("Setting " + title, ex); }
                Reread(slow);
            };
            AddToBody(row);
        }

        public void Choice(string title, string info, string[] options, Func<int> get, Action<int> set)
        {
            var seg = new Segmented();
            seg.SetItems(options);
            Row row = NewRow(title, info, seg);
            row.Reload = delegate { seg.SetSelectedSilently(Math.Max(0, Math.Min(options.Length - 1, get()))); };
            seg.SelectedIndexChanged += delegate
            {
                if (refreshing || seg.SelectedIndex < 0) return;
                try { set(seg.SelectedIndex); }
                catch (Exception ex) { Log.Error("Setting " + title, ex); }
                Reread(false);
            };
            AddToBody(row);
        }

        /// <summary>A choice whose options are read when the page opens (the power plans of this PC).</summary>
        public void DynamicChoice(string title, string info, Func<List<KeyValuePair<string, string>>> options, Func<string> current, Action<string> set)
        {
            var seg = new Segmented();
            Row row = NewRow(title, info, seg);
            var keys = new List<string>();
            row.Reload = delegate
            {
                keys.Clear();
                var names = new List<string>();
                foreach (KeyValuePair<string, string> o in options())
                {
                    keys.Add(o.Key);
                    names.Add(o.Value);
                }
                seg.SetItems(names.ToArray());
                seg.SetSelectedSilently(keys.IndexOf(current()));
                seg.Enabled = keys.Count > 0;
                LayoutRows();
            };
            seg.SelectedIndexChanged += delegate
            {
                if (refreshing || seg.SelectedIndex < 0 || seg.SelectedIndex >= keys.Count) return;
                try { set(keys[seg.SelectedIndex]); }
                catch (Exception ex) { Log.Error("Setting " + title, ex); }
                Reread(false);
            };
            AddToBody(row);
        }

        /// <summary>A button that does something once (open a folder, check for updates, ...).</summary>
        public void Command(string title, string info, string glyph, string button, Action run)
        {
            var b = new PrimaryButton(glyph, button) { Font = Font };
            Row row = NewRow(title, info, b);
            b.Click += delegate
            {
                try { run(); }
                catch (Exception ex) { Log.Error("Setting " + title, ex); }
                Reread(false);
            };
            AddToBody(row);
        }

        /// <summary>Shows what is really set now. Never inside the control's own event (it would be changing under itself), and after a pause when the change lands later.</summary>
        private void Reread(bool slow)
        {
            if (!IsHandleCreated) return;
            if (!slow) { BeginInvoke((Action)RefreshAll); return; }
            var t = new System.Windows.Forms.Timer { Interval = 1500 };
            t.Tick += delegate { t.Stop(); t.Dispose(); RefreshAll(); };
            t.Start();
        }

        private Row NewRow(string title, string info, Control input)
        {
            var row = new Row { Input = input, Factor = Dpi };
            row.Title.Text = title;
            row.Info.Text = info;
            row.Controls.Add(row.Title);
            row.Controls.Add(row.Info);
            row.Controls.Add(input);
            return row;
        }

        private void AddToBody(Row row)
        {
            rows.Add(row);
            body.Controls.Add(row);
            ApplyRowTheme(row);
            if (row.Reload != null) RunRefresh(row);
            LayoutRows();
        }

        private void RunRefresh(Row row)
        {
            bool was = refreshing;
            refreshing = true;
            try { row.Reload(); }
            catch (Exception ex) { Log.Error("Read setting " + row.Title.Text, ex); }
            finally { refreshing = was; }
        }

        private void RefreshAll()
        {
            foreach (Row r in rows)
            {
                if (r.Reload != null) RunRefresh(r);
            }
        }

        public override void OnActivated()
        {
            RefreshAll(); // a setting may have been changed elsewhere (Windows Settings, the three-dot menu)
        }

        // ---------------- layout and theme ----------------

        private void LayoutRows()
        {
            if (body == null) return;
            int width = Math.Max(S(300), body.ClientSize.Width - S(40));
            int x = S(20), y = S(4);
            body.SuspendLayout();
            foreach (Row r in rows)
            {
                if (r.Section)
                {
                    y += S(12);
                    r.SetBounds(x, y, width, S(30));
                    r.Title.SetBounds(S(2), 0, width, S(30));
                    y += S(30);
                    continue;
                }
                int inputWidth = r.Input is Segmented ? ((Segmented)r.Input).PreferredWidth
                    : r.Input is PrimaryButton ? ((PrimaryButton)r.Input).PreferredWidth + S(20) : S(92);
                inputWidth = Math.Min(inputWidth, width / 2);
                int pad = S(18);
                int textWidth = Math.Max(S(120), width - inputWidth - pad * 3 - S(8));
                int infoHeight = TextRenderer.MeasureText(r.Info.Text, r.Info.Font, new Size(textWidth, 0), TextFormatFlags.WordBreak).Height;
                int card = Math.Max(S(70), S(14) + S(22) + S(2) + infoHeight + S(14));
                int height = card + S(10);                       // the card, plus room for its shadow
                r.SetBounds(x, y, width, height);
                Rectangle cr = r.CardRect;
                r.Title.SetBounds(cr.Left + pad, cr.Top + S(14), textWidth, S(22));
                r.Info.SetBounds(cr.Left + pad, cr.Top + S(36), textWidth, infoHeight + S(2));
                int ih = r.Input is PrimaryButton ? S(42) : r.Input is Segmented ? S(36) : S(32);
                r.Input.SetBounds(cr.Right - inputWidth - pad, cr.Top + (cr.Height - ih) / 2, inputWidth, ih);
                y += height + S(2);
            }
            body.ResumeLayout();
            body.Invalidate(true);
        }

        private void ApplyRowTheme(Row r)
        {
            Palette p = Theme.Current;
            r.BackColor = r.Section ? p.Window : Visuals.Card(p); // children clear to this colour, so it must be the card's
            r.Title.BackColor = Color.Transparent;
            r.Title.ForeColor = p.Text;
            r.Info.BackColor = Color.Transparent;
            r.Info.ForeColor = p.SubText;
            if (r.Input != null) r.Input.BackColor = Visuals.Card(p);
            r.Invalidate();
        }

        public override void ApplyTheme()
        {
            base.ApplyTheme();
            if (body == null) return;
            body.BackColor = Theme.Current.Window;
            foreach (Row r in rows) ApplyRowTheme(r);
            body.Invalidate(true);
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            if (rows == null) return;
            foreach (Row r in rows)
            {
                r.Info.Font = Font;
                if (r.Input != null) r.Input.Font = Font;
            }
            LayoutRows();
        }
    }
}
