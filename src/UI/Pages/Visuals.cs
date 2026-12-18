using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TaskManagerPro
{
    /// <summary>Shared drawing for the "premium" look: cards with a soft drop shadow, rounded controls.</summary>
    internal static class Visuals
    {
        /// <summary>Card colour: white on the light theme; a little lighter than the window on the dark theme (where both were the same grey).</summary>
        public static Color Card(Palette p)
        {
            return p.IsDark ? Palette.Blend(p.Window, Color.White, 0.055) : p.Surface;
        }

        /// <summary>Colour of text on the accent colour: dark on the dark theme's light blue, white on the light theme's dark blue.</summary>
        public static Color OnAccent(Palette p)
        {
            return p.IsDark ? Color.FromArgb(20, 20, 20) : Color.White;
        }

        /// <summary>A soft shadow under a rounded rectangle: a few stacked, growing, almost transparent layers.</summary>
        public static void Shadow(Graphics g, Rectangle body, int radius, float scale, bool dark, int strength)
        {
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int layers = Math.Max(3, (int)Math.Round(5 * scale));
            int alpha = (dark ? 22 : 13) * strength / 2;
            for (int i = layers; i >= 1; i--)
            {
                var r = new Rectangle(body.X - i, body.Y - i + (int)Math.Round(2 * scale), body.Width + 2 * i, body.Height + 2 * i);
                using (GraphicsPath path = ToolbarButton.Round(r, Math.Max(2, radius + i)))
                using (var b = new SolidBrush(Color.FromArgb(Math.Max(2, alpha / 2), 0, 0, 0)))
                    g.FillPath(b, path);
            }
            g.SmoothingMode = old;
        }

        /// <summary>A panel for a list or table: like a card but filled with the window's list colour.</summary>
        public static void DrawPanel(Graphics g, Rectangle body, int radius, float scale, Palette p)
        {
            Shadow(g, body, radius, scale, p.IsDark, 2);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = ToolbarButton.Round(body, radius))
            {
                using (var b = new SolidBrush(p.Surface)) g.FillPath(b, path);
                using (var pen = new Pen(p.IsDark ? Color.FromArgb(60, 255, 255, 255) : Color.FromArgb(22, 0, 0, 0))) g.DrawPath(pen, path);
            }
        }

        /// <summary>A card: shadow, rounded body, hairline border.</summary>
        public static void DrawCard(Graphics g, Rectangle body, int radius, float scale, Palette p)
        {
            Shadow(g, body, radius, scale, p.IsDark, 2);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = ToolbarButton.Round(body, radius))
            {
                using (var b = new SolidBrush(Card(p))) g.FillPath(b, path);
                using (var pen = new Pen(p.IsDark ? Color.FromArgb(60, 255, 255, 255) : Color.FromArgb(22, 0, 0, 0))) g.DrawPath(pen, path);
            }
        }
    }

    /// <summary>Holds a table or list on a rounded panel with a soft shadow, inset from the page edges.</summary>
    internal sealed class TableCard : Panel
    {
        private readonly float scale;

        public TableCard(Control content)
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            Dock = DockStyle.Fill;
            Padding = new Padding(S(19), S(5), S(19), S(13));
            content.Dock = DockStyle.Fill;
            Controls.Add(content);
        }

        private int S(int px) { return (int)Math.Round(px * scale); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = Theme.Current;
            e.Graphics.Clear(p.Window);
            Visuals.DrawPanel(e.Graphics, new Rectangle(S(16), S(2), Width - S(32) - 1, Height - S(10)), S(8), scale, p);
        }
    }

    /// <summary>An on/off switch like the ones in Windows 11 Settings, with "On"/"Off" beside it.</summary>
    internal sealed class ToggleSwitch : Control
    {
        private readonly float scale;
        private bool hover, on;

        public event EventHandler CheckedChanged;

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                     | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
            Cursor = Cursors.Hand;
            TabStop = true;
            Theme.Changed += delegate { Invalidate(); };
        }

        public bool Checked
        {
            get { return on; }
            set
            {
                if (on == value) return;
                on = value;
                Invalidate();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }

        /// <summary>Set the state without raising the event (when showing what Windows reports).</summary>
        public void SetSilently(bool value)
        {
            on = value;
            Invalidate();
        }

        private int S(int px) { return (int)Math.Round(px * scale); }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e) { Focus(); if (Enabled) Checked = !on; base.OnClick(e); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override bool IsInputKey(Keys k) { return (k & Keys.KeyCode) == Keys.Space || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space && Enabled) { Checked = !on; e.Handled = true; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = Theme.Current;
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : p.Window);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int trackW = S(42), trackH = S(22);
            var track = new Rectangle(Width - trackW - S(1), (Height - trackH) / 2, trackW, trackH);
            Color fore = Enabled ? p.Text : p.Disabled;
            TextRenderer.DrawText(g, on ? "On" : "Off", Font, new Rectangle(0, 0, track.Left - S(8), Height), fore,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPadding);
            using (GraphicsPath path = ToolbarButton.Round(track, trackH / 2))
            {
                if (on)
                {
                    Color fill = Enabled ? (hover ? Palette.Blend(p.Accent, Color.White, 0.12) : p.Accent) : p.Disabled;
                    using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                }
                else
                {
                    using (var b = new SolidBrush(hover ? p.InputHover == p.Accent ? p.Hover : p.Hover : Color.Transparent)) g.FillPath(b, path);
                    using (var pen = new Pen(Enabled ? p.SubText : p.Disabled, 1.4f)) g.DrawPath(pen, path);
                }
            }
            int knob = on ? S(14) : S(12);
            int kx = on ? track.Right - knob - S(4) : track.Left + S(5);
            var k = new Rectangle(kx, track.Top + (trackH - knob) / 2, knob, knob);
            Color knobColor = on ? Visuals.OnAccent(p) : (Enabled ? p.SubText : p.Disabled);
            using (var b = new SolidBrush(knobColor)) g.FillEllipse(b, k);
            if (Focused)
            {
                Rectangle ring = track;
                ring.Inflate(S(3), S(3));
                using (GraphicsPath rp = ToolbarButton.Round(ring, ring.Height / 2))
                using (var pen = new Pen(p.Accent, 1.4f)) g.DrawPath(pen, rp);
            }
        }
    }

    /// <summary>A few mutually exclusive choices side by side, the chosen one filled (Windows 11 segmented control).</summary>
    internal sealed class Segmented : Control
    {
        private readonly float scale;
        private string[] items = new string[0];
        private int selected = -1, hot = -1;

        public event EventHandler SelectedIndexChanged;

        public Segmented()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                     | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
            Cursor = Cursors.Hand;
            TabStop = true;
            Theme.Changed += delegate { Invalidate(); };
        }

        private int S(int px) { return (int)Math.Round(px * scale); }

        public void SetItems(string[] values)
        {
            items = values ?? new string[0];
            if (selected >= items.Length) selected = -1;
            Invalidate();
        }

        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                if (selected == value) return;
                selected = value;
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        public void SetSelectedSilently(int value)
        {
            selected = value;
            Invalidate();
        }

        public int PreferredWidth
        {
            get
            {
                int w = 0;
                foreach (string s in items) w += Math.Max(S(64), TextRenderer.MeasureText(s, Font).Width + S(28));
                return w + S(6);
            }
        }

        // Each segment is as wide as its text needs; the spare room is shared out evenly.
        private Rectangle Segment(int i)
        {
            int inner = Width - S(6);
            if (items.Length == 0) return Rectangle.Empty;
            int[] need = new int[items.Length];
            int total = 0;
            for (int k = 0; k < items.Length; k++) { need[k] = Math.Max(S(56), TextRenderer.MeasureText(items[k], Font).Width + S(28)); total += need[k]; }
            int spare = Math.Max(0, inner - total) / items.Length;
            int x = S(3);
            for (int k = 0; k < i; k++) x += need[k] + spare;
            int w = i == items.Length - 1 ? S(3) + inner - x : need[i] + spare;
            return new Rectangle(x, S(3), w, Height - S(6));
        }

        private int HitTest(Point pt)
        {
            for (int i = 0; i < items.Length; i++)
            {
                if (Segment(i).Contains(pt)) return i;
            }
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e) { int h = HitTest(e.Location); if (h != hot) { hot = h; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e) { Focus(); int h = HitTest(e.Location); if (h >= 0 && Enabled) SelectedIndex = h; base.OnMouseClick(e); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override bool IsInputKey(Keys k) { Keys c = k & Keys.KeyCode; return c == Keys.Left || c == Keys.Right || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (items.Length == 0 || !Enabled) return;
            if (e.KeyCode == Keys.Left) { SelectedIndex = Math.Max(0, (selected < 0 ? 0 : selected) - 1); e.Handled = true; }
            else if (e.KeyCode == Keys.Right) { SelectedIndex = Math.Min(items.Length - 1, selected + 1); e.Handled = true; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = Theme.Current;
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : p.Window);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var frame = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = ToolbarButton.Round(frame, S(7)))
            {
                using (var b = new SolidBrush(p.IsDark ? Palette.Blend(p.Window, Color.Black, 0.25) : Palette.Blend(p.Window, Color.Black, 0.04))) g.FillPath(b, path);
                using (var pen = new Pen(Focused ? p.Accent : p.InputBorder, Focused ? 1.6f : 1f)) g.DrawPath(pen, path);
            }
            for (int i = 0; i < items.Length; i++)
            {
                Rectangle seg = Segment(i);
                bool on = i == selected;
                if (on)
                {
                    Visuals.Shadow(g, seg, S(5), scale, p.IsDark, 1);
                    using (GraphicsPath sp = ToolbarButton.Round(seg, S(5)))
                    using (var b = new SolidBrush(Enabled ? p.Accent : p.Disabled)) g.FillPath(b, sp);
                }
                else if (i == hot && Enabled)
                {
                    using (GraphicsPath sp = ToolbarButton.Round(seg, S(5)))
                    using (var b = new SolidBrush(p.Hover)) g.FillPath(b, sp);
                }
                Color fore = !Enabled ? p.Disabled : on ? Visuals.OnAccent(p) : p.Text;
                using (var f = on ? new Font(Font, FontStyle.Bold) : new Font(Font, FontStyle.Regular))
                    TextRenderer.DrawText(g, items[i], f, seg, fore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }
        }
    }
}
