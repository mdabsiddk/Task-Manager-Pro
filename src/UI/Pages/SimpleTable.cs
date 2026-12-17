using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace TaskManagerPro
{
    internal sealed class TableColumn
    {
        public string Title;
        public int Width;          // in 96-dpi pixels; 0 = takes the rest of the width
        public bool RightAlign;
        public bool Numeric;       // sorts by the number at the start of the cell (or TableRow.SortValues)
    }

    internal sealed class TableRow
    {
        public string Key;         // identifies the row between refreshes (selection is kept by it)
        public string[] Cells;
        public double[] SortValues; // optional: numeric sort value per cell
        public Image Icon;
        public object Tag;
        public bool Dimmed;        // greyed text (for example a disabled item)
        public bool Checked;       // used when the table shows check boxes
    }

    /// <summary>
    /// A light, themed table in the look of the Windows 11 Task Manager lists (Startup apps, Services,
    /// Details, Users). Only the visible rows are painted; rows are replaced as a whole at every refresh.
    /// </summary>
    internal sealed class SimpleTable : Control
    {
        public event EventHandler SelectionChanged;
        public event EventHandler<TableRowEventArgs> ContextRequested;
        public event EventHandler<TableRowEventArgs> RowActivated;
        public event EventHandler<TableRowEventArgs> RowChecked;

        /// <summary>A check box in front of the first column of every row.</summary>
        public bool ShowCheckBoxes;

        public readonly List<TableColumn> Columns = new List<TableColumn>();
        public string EmptyText = "Nothing to show.";

        private readonly float scale;
        private readonly VScrollBar scrollBar;
        private List<TableRow> rows = new List<TableRow>();
        private string selectedKey;
        private int topIndex, hoverRow = -1, hoverHeader = -1;
        private int sortColumn = -1;
        private bool sortAscending = true;
        private Font glyphFont;

        public SimpleTable()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                     | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
            scrollBar = new VScrollBar { Dock = DockStyle.Right, Visible = false, SmallChange = 1 };
            scrollBar.ValueChanged += delegate { topIndex = scrollBar.Value; Invalidate(); };
            Controls.Add(scrollBar);
            Theme.Changed += OnThemeChanged;
        }

        private int S(int px)
        {
            return (int)Math.Round(px * scale);
        }

        private int RowHeight
        {
            get { return Math.Max(S(32), Font.Height + S(12)); }
        }

        private int HeaderHeight
        {
            get { return S(36); }
        }

        public IList<TableRow> Rows
        {
            get { return rows; }
        }

        public TableRow SelectedRow
        {
            get { return rows.Find(r => r.Key == selectedKey); }
        }

        /// <summary>Replaces all rows, keeping the selection (by key) and the scroll position, and the sort.</summary>
        public void SetRows(List<TableRow> newRows)
        {
            rows = newRows ?? new List<TableRow>();
            if (sortColumn >= 0) rows.Sort(CompareRows);
            if (selectedKey != null && rows.FindIndex(r => r.Key == selectedKey) < 0) SelectKey(null);
            UpdateScrollBar();
            Invalidate();
        }

        public void SortBy(int column, bool ascending)
        {
            sortColumn = column;
            sortAscending = ascending;
            rows.Sort(CompareRows);
            Invalidate();
        }

        private int CompareRows(TableRow a, TableRow b)
        {
            int result;
            TableColumn c = Columns[sortColumn];
            if (c.Numeric)
            {
                result = Value(a, sortColumn).CompareTo(Value(b, sortColumn));
            }
            else
            {
                result = string.Compare(Cell(a, sortColumn), Cell(b, sortColumn), StringComparison.CurrentCultureIgnoreCase);
            }
            if (result == 0) result = string.Compare(a.Key, b.Key, StringComparison.Ordinal);
            return sortAscending ? result : -result;
        }

        private static string Cell(TableRow r, int i)
        {
            return r.Cells != null && i < r.Cells.Length ? r.Cells[i] ?? "" : "";
        }

        private static double Value(TableRow r, int i)
        {
            if (r.SortValues != null && i < r.SortValues.Length) return r.SortValues[i];
            double v;
            string s = Cell(r, i);
            int end = 0;
            while (end < s.Length && (char.IsDigit(s[end]) || s[end] == '.' || s[end] == ',')) end++;
            return double.TryParse(s.Substring(0, end).Replace(",", ""), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : 0;
        }

        /// <summary>Selects the row with this key and scrolls it into view.</summary>
        public void Select(string key)
        {
            SelectKey(key);
            int index = rows.FindIndex(r => r.Key == key);
            if (index < 0) return;
            if (index < topIndex || index >= topIndex + VisibleRowCount)
            {
                topIndex = Math.Max(0, index - VisibleRowCount / 2);
                if (scrollBar.Visible) scrollBar.Value = Math.Max(scrollBar.Minimum, Math.Min(scrollBar.Maximum, topIndex));
            }
            Invalidate();
        }

        private void SelectKey(string key)
        {
            if (selectedKey == key) return;
            selectedKey = key;
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
            Invalidate();
        }

        // ---------------- Layout ----------------

        private int VisibleRowCount
        {
            get { return Math.Max(1, (ClientSize.Height - HeaderHeight) / RowHeight); }
        }

        private int ContentWidth
        {
            get { return ClientSize.Width - (scrollBar.Visible ? scrollBar.Width : 0); }
        }

        private void UpdateScrollBar()
        {
            int visible = VisibleRowCount;
            bool needed = rows.Count > visible;
            if (scrollBar.Visible != needed) scrollBar.Visible = needed;
            if (needed)
            {
                scrollBar.Minimum = 0;
                scrollBar.Maximum = Math.Max(0, rows.Count - 1);
                scrollBar.LargeChange = visible;
                topIndex = Math.Max(0, Math.Min(topIndex, rows.Count - visible));
                if (scrollBar.Value != topIndex) scrollBar.Value = Math.Min(topIndex, scrollBar.Maximum);
            }
            else
            {
                topIndex = 0;
            }
            Theme.ApplyControl(scrollBar);
        }

        private int[] ColumnLefts(out int[] widths)
        {
            widths = new int[Columns.Count];
            var lefts = new int[Columns.Count];
            int fixedSum = 0, fill = -1;
            for (int i = 0; i < Columns.Count; i++)
            {
                if (Columns[i].Width <= 0) { fill = i; continue; }
                widths[i] = S(Columns[i].Width);
                fixedSum += widths[i];
            }
            if (fill >= 0) widths[fill] = Math.Max(S(120), ContentWidth - fixedSum);
            int x = 0;
            for (int i = 0; i < Columns.Count; i++)
            {
                lefts[i] = x;
                x += widths[i];
            }
            return lefts;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateScrollBar();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyControl(scrollBar);
        }

        private void OnThemeChanged(object sender, EventArgs e)
        {
            Theme.ApplyControl(scrollBar);
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Theme.Changed -= OnThemeChanged;
                if (glyphFont != null) glyphFont.Dispose();
            }
            base.Dispose(disposing);
        }

        // ---------------- Painting ----------------

        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = Theme.Current;
            Graphics g = e.Graphics;
            g.Clear(p.Surface);
            if (glyphFont == null) glyphFont = Theme.IconFont(6.5f);

            int[] widths;
            int[] lefts = ColumnLefts(out widths);
            PaintHeader(g, p, lefts, widths);

            var content = new Rectangle(0, HeaderHeight, ContentWidth, Math.Max(0, ClientSize.Height - HeaderHeight));
            g.SetClip(content);
            int last = Math.Min(rows.Count, topIndex + VisibleRowCount + 1);
            for (int i = topIndex; i < last; i++) PaintRow(g, p, rows[i], i, lefts, widths);
            g.ResetClip();

            if (rows.Count == 0)
                TextRenderer.DrawText(g, EmptyText, Font, content, p.SubText, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.NoPrefix);
        }

        private void PaintHeader(Graphics g, Palette p, int[] lefts, int[] widths)
        {
            int h = HeaderHeight;
            for (int i = 0; i < Columns.Count; i++)
            {
                var cell = new Rectangle(lefts[i], 0, widths[i], h);
                if (i == hoverHeader)
                {
                    using (var b = new SolidBrush(p.Hover)) g.FillRectangle(b, cell);
                }
                var flags = TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter
                            | (Columns[i].RightAlign ? TextFormatFlags.Right : TextFormatFlags.Left);
                TextRenderer.DrawText(g, Columns[i].Title, Font, new Rectangle(cell.X + S(10), 0, cell.Width - S(20), h), p.SubText, flags);
                if (i == sortColumn)
                {
                    TextRenderer.DrawText(g, sortAscending ? "" : "", glyphFont, new Rectangle(cell.X, 0, cell.Width, S(10)), p.SubText,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
                if (i > 0)
                {
                    using (var pen = new Pen(p.Separator)) g.DrawLine(pen, cell.X, S(6), cell.X, h - S(6));
                }
            }
            using (var pen = new Pen(p.Separator)) g.DrawLine(pen, 0, h - 1, ClientSize.Width, h - 1);
        }

        private void PaintRow(Graphics g, Palette p, TableRow row, int index, int[] lefts, int[] widths)
        {
            int y = HeaderHeight + (index - topIndex) * RowHeight;
            var rect = new Rectangle(0, y, ContentWidth, RowHeight);
            bool selected = row.Key == selectedKey;
            Color back = selected ? p.Selected : index == hoverRow ? p.Hover : p.Surface;
            using (var b = new SolidBrush(back)) g.FillRectangle(b, rect);

            Color fore = row.Dimmed ? p.SubText : p.Text;
            for (int c = 0; c < Columns.Count; c++)
            {
                int x = lefts[c] + S(10);
                int w = widths[c] - S(20);
                if (c == 0 && ShowCheckBoxes)
                {
                    PaintCheckBox(g, p, new Rectangle(x, y + (RowHeight - S(18)) / 2, S(18), S(18)), row.Checked);
                    x += S(18) + S(12);
                    w -= S(18) + S(12);
                }
                if (c == 0 && row.Icon != null)
                {
                    int icon = S(16);
                    g.DrawImage(row.Icon, new Rectangle(x, y + (RowHeight - icon) / 2, icon, icon));
                    x += icon + S(10);
                    w -= icon + S(10);
                }
                var flags = TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter
                            | (Columns[c].RightAlign ? TextFormatFlags.Right : TextFormatFlags.Left);
                TextRenderer.DrawText(g, Cell(row, c), Font, new Rectangle(x, y, Math.Max(0, w), RowHeight), fore, flags);
            }
            using (var pen = new Pen(p.Separator)) g.DrawLine(pen, 0, y + RowHeight - 1, rect.Right, y + RowHeight - 1);
        }

        private void PaintCheckBox(Graphics g, Palette p, Rectangle r, bool isChecked)
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var path = ToolbarButton.Round(r, S(3)))
            {
                if (isChecked)
                {
                    using (var b = new SolidBrush(p.Accent)) g.FillPath(b, path);
                }
                else
                {
                    using (var pen = new Pen(p.SubText, 1.2f)) g.DrawPath(pen, path);
                }
            }
            if (isChecked)
            {
                using (Font f = Theme.IconFont(8f))
                    TextRenderer.DrawText(g, "\uE73E", f, r, p.IsDark ? Color.Black : Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }

        private void ToggleChecked(TableRow row)
        {
            row.Checked = !row.Checked;
            Invalidate();
            if (RowChecked != null) RowChecked(this, new TableRowEventArgs(row, Point.Empty));
        }

        // ---------------- Mouse and keyboard ----------------

        private int RowAt(Point pt)
        {
            if (pt.Y < HeaderHeight || pt.X >= ContentWidth) return -1;
            int i = topIndex + (pt.Y - HeaderHeight) / RowHeight;
            return i < rows.Count ? i : -1;
        }

        private int HeaderAt(Point pt)
        {
            if (pt.Y >= HeaderHeight) return -1;
            int[] widths;
            int[] lefts = ColumnLefts(out widths);
            for (int i = 0; i < Columns.Count; i++)
            {
                if (pt.X >= lefts[i] && pt.X < lefts[i] + widths[i]) return i;
            }
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int row = RowAt(e.Location), header = HeaderAt(e.Location);
            if (row != hoverRow || header != hoverHeader)
            {
                hoverRow = row;
                hoverHeader = header;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hoverRow = hoverHeader = -1;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            int header = HeaderAt(e.Location);
            if (header >= 0 && e.Button == MouseButtons.Left)
            {
                SortBy(header, sortColumn == header ? !sortAscending : !Columns[header].Numeric);
                return;
            }
            int row = RowAt(e.Location);
            if (row >= 0)
            {
                SelectKey(rows[row].Key);
                if (ShowCheckBoxes && e.Button == MouseButtons.Left && e.X < S(10) + S(18) + S(6)) ToggleChecked(rows[row]);
                if (e.Button == MouseButtons.Right && ContextRequested != null)
                    ContextRequested(this, new TableRowEventArgs(rows[row], PointToScreen(e.Location)));
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            int row = RowAt(e.Location);
            if (row >= 0 && e.Button == MouseButtons.Left && RowActivated != null) RowActivated(this, new TableRowEventArgs(rows[row], PointToScreen(e.Location)));
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (!scrollBar.Visible) return;
            int step = Math.Max(1, SystemInformation.MouseWheelScrollLines);
            int value = scrollBar.Value - Math.Sign(e.Delta) * step;
            scrollBar.Value = Math.Max(scrollBar.Minimum, Math.Min(scrollBar.Maximum - scrollBar.LargeChange + 1, value));
        }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Up: case Keys.Down: case Keys.PageUp: case Keys.PageDown: case Keys.Home: case Keys.End: case Keys.Space: return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (rows.Count == 0) return;
            int current = rows.FindIndex(r => r.Key == selectedKey);
            int next = current;
            switch (e.KeyCode)
            {
                case Keys.Up: next = Math.Max(0, current < 0 ? 0 : current - 1); break;
                case Keys.Down: next = Math.Min(rows.Count - 1, current + 1); break;
                case Keys.PageUp: next = Math.Max(0, current - VisibleRowCount); break;
                case Keys.PageDown: next = Math.Min(rows.Count - 1, current + VisibleRowCount); break;
                case Keys.Space:
                    if (ShowCheckBoxes && current >= 0) ToggleChecked(rows[current]);
                    e.Handled = true;
                    return;
                case Keys.Home: next = 0; break;
                case Keys.End: next = rows.Count - 1; break;
                case Keys.Apps:
                    if (current >= 0 && ContextRequested != null)
                        ContextRequested(this, new TableRowEventArgs(rows[current], PointToScreen(new Point(S(40), HeaderHeight + (current - topIndex) * RowHeight))));
                    return;
                default: return;
            }
            e.Handled = true;
            if (next == current) return;
            SelectKey(rows[next].Key);
            if (next < topIndex) topIndex = next;
            else if (next >= topIndex + VisibleRowCount) topIndex = next - VisibleRowCount + 1;
            if (scrollBar.Visible) scrollBar.Value = Math.Max(scrollBar.Minimum, Math.Min(scrollBar.Maximum, topIndex));
            Invalidate();
        }
    }

    internal sealed class TableRowEventArgs : EventArgs
    {
        public readonly TableRow Row;
        public readonly Point ScreenLocation;

        public TableRowEventArgs(TableRow row, Point screenLocation)
        {
            Row = row;
            ScreenLocation = screenLocation;
        }
    }
}
