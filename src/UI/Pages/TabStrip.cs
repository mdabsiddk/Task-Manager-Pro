using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TaskManagerPro
{
    /// <summary>
    /// A row of tabs under a page header (like the tabs of Windows Settings): the selected one has an accent bar
    /// underneath. Left and Right arrow keys move between the tabs.
    /// </summary>
    internal sealed class TabStrip : Control
    {
        public event EventHandler SelectionChanged;

        private readonly List<string> titles = new List<string>();
        private readonly List<string> glyphs = new List<string>();
        private readonly float scale;
        private int selected, hover = -1;

        public TabStrip()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                     | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
            Dock = DockStyle.Top;
            Height = S(44);
            TabStop = true;
            Theme.Changed += delegate { Invalidate(); };
        }

        private int S(int px)
        {
            return (int)Math.Round(px * scale);
        }

        public void Add(string title)
        {
            Add(null, title);
        }

        public void Add(string glyph, string title)
        {
            titles.Add(title);
            glyphs.Add(glyph);
            Invalidate();
        }

        private int IconWidth(int i)
        {
            return glyphs[i] == null ? 0 : S(24);
        }

        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                if (value < 0 || value >= titles.Count || value == selected) return;
                selected = value;
                Invalidate();
                if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
            }
        }

        private Rectangle TabRect(int i)
        {
            int x = S(12);
            for (int k = 0; k < i; k++) x += TextRenderer.MeasureText(titles[k], Font).Width + IconWidth(k) + S(32);
            return new Rectangle(x, S(4), TextRenderer.MeasureText(titles[i], Font).Width + IconWidth(i) + S(24), Height - S(8));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = Theme.Current;
            Graphics g = e.Graphics;
            g.Clear(p.Window);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            for (int i = 0; i < titles.Count; i++)
            {
                Rectangle r = TabRect(i);
                bool sel = i == selected;
                if (i == hover && !sel)
                {
                    using (GraphicsPath path = ToolbarButton.Round(new Rectangle(r.X, r.Y, r.Width - 1, r.Height - S(4)), S(4)))
                    using (var b = new SolidBrush(p.Hover)) g.FillPath(b, path);
                }
                int iconWidth = IconWidth(i);
                if (glyphs[i] != null)
                {
                    using (Font icon = Theme.IconFont(11f))
                        TextRenderer.DrawText(g, glyphs[i], icon, new Rectangle(r.X + S(10), r.Y, S(22), r.Height - S(2)), sel ? p.Accent : p.SubText,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
                TextRenderer.DrawText(g, titles[i], Font, new Rectangle(r.X + iconWidth, r.Y, r.Width - iconWidth, r.Height - S(2)), sel ? p.Text : p.SubText,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                if (sel)
                {
                    using (var b = new SolidBrush(p.Accent))
                    using (GraphicsPath bar = ToolbarButton.Round(new Rectangle(r.X + S(8), Height - S(7), r.Width - S(16), S(3)), S(1)))
                        g.FillPath(b, bar);
                }
            }
            using (var pen = new Pen(p.Separator)) g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
        }

        private int HitTest(Point pt)
        {
            for (int i = 0; i < titles.Count; i++)
            {
                if (TabRect(i).Contains(pt)) return i;
            }
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = HitTest(e.Location);
            if (h != hover) { hover = h; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hover = -1;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            Focus();
            int h = HitTest(e.Location);
            if (h >= 0 && e.Button == MouseButtons.Left) SelectedIndex = h;
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            return k == Keys.Left || k == Keys.Right || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Right) { SelectedIndex = Math.Min(titles.Count - 1, selected + 1); e.Handled = true; }
            else if (e.KeyCode == Keys.Left) { SelectedIndex = Math.Max(0, selected - 1); e.Handled = true; }
        }
    }
}
