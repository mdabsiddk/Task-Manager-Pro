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
            var row = new Row { Section = true };
            row.Title.Text = title;
            row.Title.Font = new Font("Segoe UI Semibold", 12f);
            row.Controls.Add(row.Title);
            AddToBody(row);
        }

        public void Toggle(string title, string info, Func<bool> get, Action<bool> set)
        {
            var box = new CheckBox { Appearance = Appearance.Button, FlatStyle = FlatStyle.Flat, TextAlign = ContentAlignment.MiddleCenter, Cursor = Cursors.Hand };
            Row row = NewRow(title, info, box);
            row.Reload = delegate
            {
                bool on = get();
                box.Checked = on;
                box.Text = on ? "On" : "Off";
                box.ForeColor = on ? OnText() : Theme.Current.Text;
            };
            box.CheckedChanged += delegate
            {
                if (refreshing) return;
                try { set(box.Checked); }
                catch (Exception ex) { Log.Error("Setting " + title, ex); }
                RefreshAll(); // show what really happened
            };
            AddToBody(row);
        }

        public void Choice(string title, string info, string[] options, Func<int> get, Action<int> set)
        {
            var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat };
            Row row = NewRow(title, info, combo);
            row.Reload = delegate
            {
                combo.Items.Clear();
                combo.Items.AddRange(options);
                combo.SelectedIndex = Math.Max(0, Math.Min(options.Length - 1, get()));
            };
            combo.SelectedIndexChanged += delegate
            {
                if (refreshing || combo.SelectedIndex < 0) return;
                try { set(combo.SelectedIndex); }
                catch (Exception ex) { Log.Error("Setting " + title, ex); }
                RefreshAll();
            };
            AddToBody(row);
        }

        /// <summary>A choice whose options are read when the page opens (the power plans of this PC).</summary>
        public void DynamicChoice(string title, string info, Func<List<KeyValuePair<string, string>>> options, Func<string> current, Action<string> set)
        {
            var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat };
            Row row = NewRow(title, info, combo);
            var keys = new List<string>();
            row.Reload = delegate
            {
                keys.Clear();
                combo.Items.Clear();
                foreach (KeyValuePair<string, string> o in options())
                {
                    keys.Add(o.Key);
                    combo.Items.Add(o.Value);
                }
                combo.SelectedIndex = keys.IndexOf(current());
                combo.Enabled = keys.Count > 0;
            };
            combo.SelectedIndexChanged += delegate
            {
                if (refreshing || combo.SelectedIndex < 0 || combo.SelectedIndex >= keys.Count) return;
                try { set(keys[combo.SelectedIndex]); }
                catch (Exception ex) { Log.Error("Setting " + title, ex); }
                RefreshAll();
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
                RefreshAll();
            };
            AddToBody(row);
        }

        private Row NewRow(string title, string info, Control input)
        {
            var row = new Row { Input = input };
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
            int x = S(20), y = S(8);
            body.SuspendLayout();
            foreach (Row r in rows)
            {
                if (r.Section)
                {
                    y += S(10);
                    r.SetBounds(x, y, width, S(32));
                    r.Title.SetBounds(0, 0, width, S(32));
                    y += S(34);
                    continue;
                }
                int inputWidth = r.Input is ComboBox ? S(230) : r.Input is PrimaryButton ? ((PrimaryButton)r.Input).PreferredWidth + S(16) : S(76);
                int textWidth = Math.Max(S(120), width - inputWidth - S(48));
                int infoHeight = TextRenderer.MeasureText(r.Info.Text, r.Info.Font, new Size(textWidth, 0), TextFormatFlags.WordBreak).Height;
                int height = Math.Max(S(64), S(18) + S(22) + infoHeight + S(8));
                r.SetBounds(x, y, width, height);
                r.Title.SetBounds(S(16), S(12), textWidth, S(22));
                r.Info.SetBounds(S(16), S(34), textWidth, infoHeight + S(2));
                int ih = r.Input is PrimaryButton ? S(36) : r.Input is ComboBox ? r.Input.Height : S(32);
                r.Input.SetBounds(width - inputWidth - S(16), (height - ih) / 2, inputWidth, ih);
                y += height + S(6);
            }
            body.ResumeLayout();
        }

        // text on the accent colour: dark on the light accent of the dark theme, white on the dark accent of the light theme
        private static Color OnText()
        {
            return Theme.Current.IsDark ? Color.FromArgb(20, 20, 20) : Color.White;
        }

        private void ApplyRowTheme(Row r)
        {
            Palette p = Theme.Current;
            r.BackColor = r.Section ? p.Window : p.Surface;
            r.Title.BackColor = r.BackColor;
            r.Title.ForeColor = p.Text;
            r.Info.BackColor = r.BackColor;
            r.Info.ForeColor = p.SubText;
            var box = r.Input as CheckBox;
            var combo = r.Input as ComboBox;
            if (box != null)
            {
                box.BackColor = p.InputBack;
                box.ForeColor = p.Text;
                box.FlatAppearance.BorderColor = p.InputBorder;
                box.FlatAppearance.CheckedBackColor = p.Accent;
            }
            if (combo != null)
            {
                combo.BackColor = p.InputBack;
                combo.ForeColor = p.Text;
            }
        }

        public override void ApplyTheme()
        {
            base.ApplyTheme();
            if (body == null) return;
            body.BackColor = Theme.Current.Window;
            foreach (Row r in rows) ApplyRowTheme(r);
            // The switch shows white text on the accent colour when it is on.
            foreach (Row r in rows)
            {
                var box = r.Input as CheckBox;
                if (box != null) box.ForeColor = box.Checked ? OnText() : Theme.Current.Text;
            }
            body.Invalidate(true);
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            if (rows == null) return;
            foreach (Row r in rows)
            {
                r.Info.Font = Font;
                if (r.Input is PrimaryButton || r.Input is ComboBox || r.Input is CheckBox) r.Input.Font = Font;
            }
            LayoutRows();
        }
    }
}
