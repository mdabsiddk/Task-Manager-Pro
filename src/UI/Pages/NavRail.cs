using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TaskManagerPro
{
    /// <summary>
    /// The navigation pane on the left, as in the Windows 11 Task Manager: a menu button on top that
    /// collapses it to icons, then one entry per page with an accent bar at the selected one.
    /// </summary>
    internal sealed class NavRail : Control
    {
        public event EventHandler SelectionChanged;
        public event EventHandler CollapsedChanged;

        private sealed class Item
        {
            public string Glyph, Title;
        }

        private readonly List<Item> items = new List<Item>();
        private readonly float scale;
        private readonly ToolTip tip = new ToolTip();
        private int selected, hover = -1;
        private bool collapsed;
        private Font glyphFont;

        public NavRail()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                     | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
            Dock = DockStyle.Left;
            Width = ExpandedWidth;
            Theme.Changed += OnThemeChanged;
        }

        private int S(int px)
        {
            return (int)Math.Round(px * scale);
        }

        private int ExpandedWidth
        {
            get { return S(220); }
        }

        private int CollapsedWidth
        {
            get { return S(52); }
        }

        private int ItemHeight
        {
            get { return S(40); }
        }

        public void Add(string glyph, string title)
        {
            items.Add(new Item { Glyph = glyph, Title = title });
            Invalidate();
        }

        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                if (value < 0 || value >= items.Count || value == selected) return;
                selected = value;
                Invalidate();
                if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
            }
        }

        public bool Collapsed
        {
            get { return collapsed; }
            set
            {
                if (collapsed == value) return;
                collapsed = value;
                Width = collapsed ? CollapsedWidth : ExpandedWidth;
                Invalidate();
                if (CollapsedChanged != null) CollapsedChanged(this, EventArgs.Empty);
            }
        }

        private Rectangle ItemRect(int i)
        {
            // Item 0 of the layout is the menu button; pages follow with a small gap.
            return new Rectangle(S(4), S(8) + (i + 1) * ItemHeight + S(2) * (i + 1), Width - S(8), ItemHeight);
        }

        private Rectangle MenuRect
        {
            get { return new Rectangle(S(4), S(8), Width - S(8), ItemHeight); }
        }

        private void OnThemeChanged(object sender, EventArgs e)
        {
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Theme.Changed -= OnThemeChanged;
                if (glyphFont != null) glyphFont.Dispose();
                tip.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = Theme.Current;
            Graphics g = e.Graphics;
            g.Clear(p.Window);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (glyphFont == null) glyphFont = Theme.IconFont(11f);

            PaintEntry(g, p, MenuRect, "", null, false, hover == -2);
            for (int i = 0; i < items.Count; i++)
                PaintEntry(g, p, ItemRect(i), items[i].Glyph, collapsed ? null : items[i].Title, i == selected, i == hover);
        }

        private void PaintEntry(Graphics g, Palette p, Rectangle r, string glyph, string title, bool isSelected, bool isHover)
        {
            if (isSelected || isHover)
            {
                using (GraphicsPath path = ToolbarButton.Round(new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), S(4)))
                using (var b = new SolidBrush(isSelected ? p.Hover : p.Expanded))
                    g.FillPath(b, path);
            }
            if (isSelected)
            {
                using (var b = new SolidBrush(p.Accent))
                using (GraphicsPath bar = ToolbarButton.Round(new Rectangle(r.X + S(1), r.Y + S(10), S(3), r.Height - S(20)), S(1)))
                    g.FillPath(b, bar);
            }
            TextRenderer.DrawText(g, glyph, glyphFont, new Rectangle(r.X + S(6), r.Y, S(32), r.Height), isSelected ? p.Accent : p.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            if (title != null)
            {
                TextRenderer.DrawText(g, title, Font, new Rectangle(r.X + S(46), r.Y, r.Width - S(50), r.Height), p.Text,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            }
        }

        private int HitTest(Point pt)
        {
            if (MenuRect.Contains(pt)) return -2;
            for (int i = 0; i < items.Count; i++)
            {
                if (ItemRect(i).Contains(pt)) return i;
            }
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = HitTest(e.Location);
            if (h == hover) return;
            hover = h;
            if (collapsed && h >= 0) tip.SetToolTip(this, items[h].Title);
            else tip.SetToolTip(this, "");
            Invalidate();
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
            if (e.Button != MouseButtons.Left) return;
            int h = HitTest(e.Location);
            if (h == -2) Collapsed = !Collapsed;
            else if (h >= 0) SelectedIndex = h;
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return (keyData & Keys.KeyCode) == Keys.Up || (keyData & Keys.KeyCode) == Keys.Down || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Down) { SelectedIndex = Math.Min(items.Count - 1, selected + 1); e.Handled = true; }
            else if (e.KeyCode == Keys.Up) { SelectedIndex = Math.Max(0, selected - 1); e.Handled = true; }
        }
    }
}
