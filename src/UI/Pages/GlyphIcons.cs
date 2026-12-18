using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TaskManagerPro
{
    /// <summary>
    /// Small icons drawn from the Windows icon font (Segoe Fluent Icons / Segoe MDL2 Assets), so that every menu,
    /// tab and list row has a fitting icon without shipping image files. A tile is a rounded colour square with a
    /// white glyph (as in Windows Settings); a plain icon is just the glyph in the text colour, for menus.
    /// </summary>
    internal static class GlyphIcons
    {
        private static readonly Dictionary<string, Image> cache = new Dictionary<string, Image>();

        private static int Dpi
        {
            get
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return (int)Math.Round(16 * g.DpiX / 96f);
            }
        }

        /// <summary>A rounded colour tile with a white glyph, sized for a 16 px list icon at this DPI.</summary>
        public static Image Tile(string glyph, Color background)
        {
            int size = Dpi;
            string key = "t" + glyph + background.ToArgb() + size;
            Image image;
            lock (cache)
            {
                if (cache.TryGetValue(key, out image)) return image;
            }
            var bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            using (var brush = new SolidBrush(background))
            using (GraphicsPath path = ToolbarButton.Round(new Rectangle(0, 0, size - 1, size - 1), Math.Max(2, size / 5)))
            using (Font font = new Font(Theme.IconFontName, size * 0.56f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.FillPath(brush, path);
                g.DrawString(glyph, font, Brushes.White, new RectangleF(0, size * 0.02f, size, size), format);
            }
            lock (cache) { cache[key] = bmp; }
            return bmp;
        }

        /// <summary>The glyph alone in the current text colour (menus). Not cached: the colour follows the theme.</summary>
        public static Image Plain(string glyph)
        {
            int size = Dpi;
            var bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            using (var brush = new SolidBrush(Theme.Current.Text))
            using (Font font = new Font(Theme.IconFontName, size * 0.75f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.DrawString(glyph, font, brush, new RectangleF(0, 0, size, size), format);
            }
            return bmp;
        }

        /// <summary>The program's own icon (for example Chrome's) from its "App Paths" registration, or null.</summary>
        public static Image ProgramIcon(string exeName)
        {
            try
            {
                foreach (RegistryHive hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
                {
                    using (RegistryKey root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                    using (RegistryKey key = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + exeName))
                    {
                        string path = key == null ? null : key.GetValue(null) as string;
                        if (string.IsNullOrEmpty(path)) continue;
                        path = Environment.ExpandEnvironmentVariables(path.Trim('"'));
                        if (System.IO.File.Exists(path)) return ProcessMetadata.FileIcon(path);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("Program icon " + exeName, ex);
            }
            return null;
        }

        /// <summary>Empties a context menu and releases the icons its items carried.</summary>
        public static void Clear(ContextMenuStrip menu)
        {
            var old = new List<ToolStripItem>();
            foreach (ToolStripItem i in menu.Items) old.Add(i);
            menu.Items.Clear();
            foreach (ToolStripItem i in old)
            {
                var item = i as ToolStripMenuItem;
                if (item != null)
                {
                    foreach (ToolStripItem sub in item.DropDownItems)
                    {
                        if (sub.Image != null) sub.Image.Dispose();
                    }
                }
                if (i.Image != null) i.Image.Dispose();
                i.Dispose();
            }
        }

        /// <summary>A menu item with an icon, for the context menus of the pages.</summary>
        public static ToolStripMenuItem Item(string text, string glyph, EventHandler click)
        {
            var item = new ToolStripMenuItem(text, glyph == null ? null : Plain(glyph));
            if (click != null) item.Click += click;
            return item;
        }
    }
}
