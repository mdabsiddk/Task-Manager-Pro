using System;
using System.Drawing;
using System.Windows.Forms;

namespace TaskManagerPro
{
    /// <summary>
    /// A page of the window (Performance, Startup apps, Services, ...). It has the same header as the
    /// Windows 11 Task Manager pages: the page title on the left and its commands on the right. A page
    /// does nothing while it is hidden: no timer, no sampling.
    /// </summary>
    internal abstract class Page : Panel
    {
        protected readonly float Dpi;
        protected readonly Label TitleLabel;
        protected readonly Panel Header;
        protected readonly ToolTip Tips = new ToolTip();
        private readonly System.Collections.Generic.List<ToolbarButton> buttons = new System.Collections.Generic.List<ToolbarButton>();

        protected Page(string title)
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Dpi = g.DpiX / 96f;
            Dock = DockStyle.Fill;
            Visible = false;
            Header = new Panel { Dock = DockStyle.Top, Height = S(60) };
            TitleLabel = new Label { Text = title, AutoSize = true, Font = new Font("Segoe UI Semibold", 14f) };
            Header.Controls.Add(TitleLabel);
            Header.Resize += delegate { LayoutHeader(); };
            Controls.Add(Header);
            Theme.Changed += OnThemeChanged;
        }

        public string Title
        {
            get { return TitleLabel.Text; }
        }

        protected int S(int px)
        {
            return (int)Math.Round(px * Dpi);
        }

        /// <summary>The page was opened: start whatever refreshes it.</summary>
        public virtual void OnActivated() { }

        /// <summary>The page was left: stop everything that refreshes it.</summary>
        public virtual void OnDeactivated() { }

        protected ToolbarButton AddButton(string glyph, string text, string tip, EventHandler click)
        {
            var b = new ToolbarButton(glyph, text) { Font = Font };
            b.Click += click;
            if (!string.IsNullOrEmpty(tip)) Tips.SetToolTip(b, tip);
            buttons.Add(b);
            Header.Controls.Add(b);
            LayoutHeader();
            return b;
        }

        protected void LayoutHeader()
        {
            int h = Header.Height;
            TitleLabel.Location = new Point(S(20), (h - TitleLabel.Height) / 2);
            int x = Header.Width - S(12);
            for (int i = buttons.Count - 1; i >= 0; i--)
            {
                Size size = buttons[i].Measure();
                x -= size.Width;
                buttons[i].Bounds = new Rectangle(x, (h - size.Height) / 2, size.Width, size.Height);
                x -= S(4);
            }
        }

        public virtual void ApplyTheme()
        {
            Palette p = Theme.Current;
            BackColor = p.Window;
            Header.BackColor = p.Window;
            TitleLabel.ForeColor = p.Text;
            foreach (Control c in Header.Controls) c.Invalidate();
            Invalidate(true);
        }

        private void OnThemeChanged(object sender, EventArgs e)
        {
            ApplyTheme();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            foreach (ToolbarButton b in buttons) b.Font = Font;
            LayoutHeader();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Theme.Changed -= OnThemeChanged;
                Tips.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
