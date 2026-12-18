using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TaskManagerPro
{
    /// <summary>
    /// The one main action of a page, as a filled accent-coloured button with an icon (as in Windows 11 dialogs),
    /// so it can't be missed. It is greyed out when there is nothing to do.
    /// </summary>
    internal sealed class PrimaryButton : Control
    {
        private readonly string glyph;
        private readonly float scale;
        private bool hover, pressed;

        /// <summary>Fill colour; empty = the theme's accent colour. The text is white on a custom colour.</summary>
        public Color FillColor;

        public PrimaryButton(string glyph, string text)
        {
            this.glyph = glyph;
            Text = text;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                     | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
            Cursor = Cursors.Hand;
            TabStop = true;
            Theme.Changed += delegate { Invalidate(); };
        }

        private int S(int px)
        {
            return (int)Math.Round(px * scale);
        }

        /// <summary>The width the button needs for its text.</summary>
        public int PreferredWidth
        {
            get { return S(64) + TextRenderer.MeasureText(Text, Font).Width; }
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Focus(); Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override bool IsInputKey(Keys keyData)
        {
            return (keyData & Keys.KeyCode) == Keys.Enter || (keyData & Keys.KeyCode) == Keys.Space || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (Enabled && (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)) { OnClick(EventArgs.Empty); e.Handled = true; }
        }

        protected override void OnClick(EventArgs e)
        {
            if (Enabled) base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = Theme.Current;
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : p.Window);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color fill, fore;
            if (!Enabled)
            {
                fill = p.IsDark ? Color.FromArgb(58, 58, 58) : Color.FromArgb(228, 228, 228);
                fore = p.Disabled;
            }
            else
            {
                Color baseColor = FillColor.IsEmpty ? p.Accent : FillColor;
                bool light = FillColor.IsEmpty ? p.IsDark : false; // dark text only on the light accent of the dark theme
                fore = light ? Color.Black : Color.White;
                fill = pressed ? Palette.Blend(baseColor, Color.Black, 0.25)
                     : hover ? Palette.Blend(baseColor, light ? Color.White : Color.White, 0.14) : baseColor;
            }
            // The button body leaves room below and at the sides for its drop shadow.
            var body = new Rectangle(S(3), S(1), Width - S(7), Height - S(8));
            if (Enabled && !pressed) Visuals.Shadow(g, body, S(6), scale, p.IsDark, 2);
            using (GraphicsPath path = ToolbarButton.Round(body, S(6)))
            using (var b = new SolidBrush(fill))
            {
                g.FillPath(b, path);
            }
            if (Focused && Enabled)
            {
                using (GraphicsPath ring = ToolbarButton.Round(new Rectangle(body.X + S(2), body.Y + S(2), body.Width - S(5), body.Height - S(5)), S(4)))
                using (var pen = new Pen(fore, 1.2f) { DashStyle = DashStyle.Dot }) g.DrawPath(pen, ring);
            }
            using (Font icon = Theme.IconFont(12f))
            {
                TextRenderer.DrawText(g, glyph, icon, new Rectangle(body.X + S(12), body.Y, S(26), body.Height), fore,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            using (var bold = new Font(Font, FontStyle.Bold))
            {
                TextRenderer.DrawText(g, Text, bold, new Rectangle(body.X + S(42), body.Y, body.Width - S(50), body.Height), fore,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            }
        }
    }
}
