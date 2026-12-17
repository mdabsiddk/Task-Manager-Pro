using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace TaskManagerPro
{
    /// <summary>One resource on the Performance page: its history and the numbers shown for it.</summary>
    internal sealed class Metric
    {
        public const int Length = 60; // seconds of history

        public string Name, Sub, Device, Axis;
        public Color Color;
        public double Max = 100;                    // top of the graph (100 for percentages)
        public bool AutoScale;                      // throughput graphs scale to what happened
        public string MaxLabel = "100%";
        public readonly List<double> A = new List<double>(), B = new List<double>();
        public bool HasB;
        public List<KeyValuePair<string, string>> Stats = new List<KeyValuePair<string, string>>();
        public List<KeyValuePair<string, string>> Specs = new List<KeyValuePair<string, string>>();

        public void Push(double a, double b)
        {
            A.Add(a);
            if (A.Count > Length) A.RemoveAt(0);
            B.Add(b);
            if (B.Count > Length) B.RemoveAt(0);
        }
    }

    /// <summary>
    /// The "Performance" page, laid out like the Windows 11 Task Manager: a pane of resources with small graphs on the
    /// left, and the chosen resource as a large 60-second graph with its numbers on the right. It reads
    /// <see cref="SystemMetrics"/> once a second, only while the page is open.
    /// </summary>
    internal sealed class PerformancePage : Page
    {
        private readonly List<Metric> metrics = new List<Metric>();
        private readonly TilePane tiles;
        private readonly DetailPane detail;
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 1000 };
        private SystemMetrics sys;
        private Metric cpu, memory, disk, net, gpu;
        private int selected;

        public PerformancePage() : base("Performance")
        {
            tiles = new TilePane(this) { Dock = DockStyle.Left, Width = S(262) };
            detail = new DetailPane(this) { Dock = DockStyle.Fill };
            Controls.Add(detail);
            Controls.Add(tiles);
            detail.BringToFront();
            timer.Tick += delegate { Tick(); };
        }

        public override void OnActivated()
        {
            if (sys == null) sys = new SystemMetrics();
            Tick(); // first read only primes the rates; the second, a second later, shows them
            timer.Start();
        }

        public override void OnDeactivated()
        {
            timer.Stop();
            if (sys != null) { sys.Dispose(); sys = null; }
            metrics.Clear(); // history restarts when the page is opened again
            cpu = memory = disk = net = gpu = null;
        }

        private void Tick()
        {
            if (sys == null) return;
            sys.Update();
            if (metrics.Count == 0) Build();
            Fill();
            tiles.Invalidate();
            detail.Invalidate();
        }

        private void Build()
        {
            cpu = new Metric { Name = "CPU", Color = Color.FromArgb(17, 125, 187), Axis = "% Utilization", Device = sys.CpuName };
            memory = new Metric { Name = "Memory", Color = Color.FromArgb(139, 18, 174), Axis = "Memory usage" };
            disk = new Metric { Name = "Disk", Color = Color.FromArgb(77, 166, 12), Axis = "Disk transfer rate", Device = "All disks", AutoScale = true, HasB = true };
            net = new Metric { Name = "Network", Color = Color.FromArgb(167, 79, 1), Axis = "Throughput", AutoScale = true, HasB = true };
            metrics.AddRange(new[] { cpu, memory, disk, net });
            if (sys.GpuAvailable)
            {
                gpu = new Metric { Name = "GPU", Color = Color.FromArgb(0, 120, 215), Axis = "% Utilization", Device = sys.GpuName };
                metrics.Add(gpu);
            }
            if (selected >= metrics.Count) selected = 0;
        }

        public int SelectedIndex
        {
            get { return selected; }
            set { selected = value; tiles.Invalidate(); detail.Invalidate(); }
        }

        internal List<Metric> Metrics
        {
            get { return metrics; }
        }

        private static KeyValuePair<string, string> P(string a, string b)
        {
            return new KeyValuePair<string, string>(a, b);
        }

        private static string Inv(double v, string format)
        {
            return v.ToString(format, CultureInfo.InvariantCulture);
        }

        private static string Gb(long bytes)
        {
            return Inv(bytes / (1024.0 * 1024 * 1024), "0.0") + " GB";
        }

        private static string Rate(double bytesPerSec)
        {
            if (bytesPerSec >= 1024 * 1024) return Inv(bytesPerSec / (1024 * 1024), bytesPerSec >= 100 * 1024 * 1024 ? "0" : "0.0") + " MB/s";
            if (bytesPerSec >= 1024) return Inv(bytesPerSec / 1024, "0") + " KB/s";
            return Inv(bytesPerSec, "0") + " B/s";
        }

        private static string Bits(double bitsPerSec)
        {
            if (bitsPerSec >= 1e9) return Inv(bitsPerSec / 1e9, "0.0") + " Gbps";
            if (bitsPerSec >= 1e6) return Inv(bitsPerSec / 1e6, "0.0") + " Mbps";
            if (bitsPerSec >= 1e3) return Inv(bitsPerSec / 1e3, "0") + " Kbps";
            return Inv(bitsPerSec, "0") + " bps";
        }

        private static string Ghz(int mhz)
        {
            return Inv(mhz / 1000.0, "0.00") + " GHz";
        }

        private static string UpTime(TimeSpan t)
        {
            return ((int)t.TotalDays).ToString(CultureInfo.InvariantCulture) + ":" + t.Hours.ToString("00") + ":" + t.Minutes.ToString("00") + ":" + t.Seconds.ToString("00");
        }

        private static double Nice(double v)
        {
            // Smallest 1, 2, 5 x 10^n at or above v: a steady scale for throughput graphs.
            if (v <= 0) return 1;
            double p = Math.Pow(10, Math.Floor(Math.Log10(v)));
            foreach (double m in new[] { 1.0, 2.0, 5.0, 10.0 })
            {
                if (v <= m * p) return m * p;
            }
            return 10 * p;
        }

        private void Fill()
        {
            // CPU
            cpu.Push(sys.CpuPercent, 0);
            cpu.Sub = Inv(sys.CpuPercent, "0") + "%  " + Ghz(sys.CurrentMhz > 0 ? sys.CurrentMhz : sys.BaseMhz);
            cpu.Stats = new List<KeyValuePair<string, string>> { P("Utilization", Inv(sys.CpuPercent, "0") + "%"), P("Speed", Ghz(sys.CurrentMhz > 0 ? sys.CurrentMhz : sys.BaseMhz)),
                P("Processes", sys.Processes.ToString("N0", CultureInfo.InvariantCulture)), P("Threads", sys.Threads.ToString("N0", CultureInfo.InvariantCulture)),
                P("Handles", sys.Handles.ToString("N0", CultureInfo.InvariantCulture)), P("Up time", UpTime(sys.UpTime)) };
            cpu.Specs = new List<KeyValuePair<string, string>> { P("Base speed:", Ghz(sys.BaseMhz)), P("Cores:", sys.Cores.ToString(CultureInfo.InvariantCulture)),
                P("Logical processors:", sys.LogicalProcessors.ToString(CultureInfo.InvariantCulture)) };

            // Memory
            memory.Push(sys.MemoryPercent, 0);
            memory.Device = Gb(sys.TotalPhys);
            memory.MaxLabel = Gb(sys.TotalPhys);
            memory.Sub = Gb(sys.TotalPhys - sys.AvailPhys) + "/" + Gb(sys.TotalPhys) + " (" + Inv(sys.MemoryPercent, "0") + "%)";
            memory.Stats = new List<KeyValuePair<string, string>> { P("In use", Gb(sys.TotalPhys - sys.AvailPhys)), P("Available", Gb(sys.AvailPhys)),
                P("Committed", Gb(sys.CommitTotal) + "/" + Gb(sys.CommitLimit)), P("Cached", Gb(sys.Cached)),
                P("Paged pool", Gb(sys.PagedPool)), P("Non-paged pool", Gb(sys.NonPagedPool)) };
            memory.Specs = new List<KeyValuePair<string, string>> { P("Total memory:", Gb(sys.TotalPhys)) };

            // Disk
            disk.Push(sys.DiskRead, sys.DiskWrite);
            disk.Max = Nice(Math.Max(Peak(disk.A), Peak(disk.B)) * 1.1);
            disk.MaxLabel = Rate(disk.Max);
            disk.Sub = Inv(sys.DiskActive, "0") + "%";
            disk.Stats = new List<KeyValuePair<string, string>> { P("Active time", Inv(sys.DiskActive, "0") + "%"), P("Average response time", Inv(sys.DiskResponseMs, "0.0") + " ms"),
                P("Read speed", Rate(sys.DiskRead)), P("Write speed", Rate(sys.DiskWrite)) };
            disk.Specs = new List<KeyValuePair<string, string>>();

            // Network
            net.Push(sys.NetSend, sys.NetReceive);
            net.Max = Nice(Math.Max(Peak(net.A), Peak(net.B)) * 1.1 * 8) / 8; // bytes/s shown as bits
            net.MaxLabel = Bits(net.Max * 8);
            net.Name = string.IsNullOrEmpty(sys.NetType) ? "Network" : sys.NetType;
            net.Device = sys.NetName;
            net.Sub = "S: " + Bits(sys.NetSend) + "  R: " + Bits(sys.NetReceive);
            net.Stats = new List<KeyValuePair<string, string>> { P("Send", Bits(sys.NetSend)), P("Receive", Bits(sys.NetReceive)) };
            net.Specs = new List<KeyValuePair<string, string>> { P("Adapter name:", sys.NetName), P("Link speed:", sys.NetSpeed > 0 ? Bits(sys.NetSpeed) : ""),
                P("IPv4 address:", sys.NetIPv4) };

            // GPU
            if (gpu != null)
            {
                gpu.Push(sys.GpuPercent, 0);
                gpu.Sub = Inv(sys.GpuPercent, "0") + "%";
                gpu.Stats = new List<KeyValuePair<string, string>> { P("Utilization", Inv(sys.GpuPercent, "0") + "%"),
                    P("Dedicated GPU memory", Gb(sys.GpuDedicatedUsed)), P("Shared GPU memory", Gb(sys.GpuSharedUsed)) };
                gpu.Specs = new List<KeyValuePair<string, string>>();
            }
        }

        private static double Peak(List<double> list)
        {
            double m = 0;
            foreach (double v in list) m = Math.Max(m, v);
            return m;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                if (sys != null) sys.Dispose();
            }
            base.Dispose(disposing);
        }

        // =====================================================================
        // Painting
        // =====================================================================

        private static void DrawGraph(Graphics g, Rectangle r, Metric m, bool large, float scale)
        {
            Palette p = Theme.Current;
            Color line = m.Color;
            using (var back = new SolidBrush(Color.FromArgb(p.IsDark ? 38 : 20, line))) g.FillRectangle(back, r);
            using (var border = new Pen(Color.FromArgb(160, line), Math.Max(1f, scale))) g.DrawRectangle(border, r.X, r.Y, r.Width - 1, r.Height - 1);
            if (large)
            {
                using (var grid = new Pen(Color.FromArgb(p.IsDark ? 60 : 50, line)))
                {
                    for (int i = 1; i < 10; i++) g.DrawLine(grid, r.X + r.Width * i / 10, r.Y, r.X + r.Width * i / 10, r.Bottom - 1);
                    for (int i = 1; i < 4; i++) g.DrawLine(grid, r.X, r.Y + r.Height * i / 4, r.Right - 1, r.Y + r.Height * i / 4);
                }
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            DrawSeries(g, r, m.A, m.Max, line, true, large, scale);
            if (m.HasB) DrawSeries(g, r, m.B, m.Max, line, false, large, scale);
            g.SmoothingMode = SmoothingMode.Default;
        }

        private static void DrawSeries(Graphics g, Rectangle r, List<double> values, double max, Color color, bool filled, bool large, float scale)
        {
            if (values.Count < 2 || max <= 0) return;
            float step = (r.Width - 1) / (float)(Metric.Length - 1);
            var points = new PointF[values.Count];
            for (int i = 0; i < values.Count; i++)
            {
                float x = r.Right - 1 - (values.Count - 1 - i) * step;
                double v = Math.Max(0, Math.Min(max, values[i]));
                points[i] = new PointF(x, r.Bottom - 1 - (float)(v / max * (r.Height - 2)));
            }
            if (filled)
            {
                var area = new PointF[points.Length + 2];
                Array.Copy(points, area, points.Length);
                area[points.Length] = new PointF(points[points.Length - 1].X, r.Bottom - 1);
                area[points.Length + 1] = new PointF(points[0].X, r.Bottom - 1);
                using (var b = new SolidBrush(Color.FromArgb(70, color))) g.FillPolygon(b, area);
            }
            using (var pen = new Pen(filled ? color : Color.FromArgb(200, color), (large ? 1.6f : 1.2f) * scale))
            {
                if (!filled) pen.DashStyle = DashStyle.Dash;
                g.DrawLines(pen, points);
            }
        }

        /// <summary>The list of resources on the left.</summary>
        private sealed class TilePane : Control
        {
            private readonly PerformancePage page;
            private readonly float scale;
            private int hover = -1;

            public TilePane(PerformancePage page)
            {
                this.page = page;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
            }

            private int S(int px)
            {
                return (int)Math.Round(px * scale);
            }

            private Rectangle TileRect(int i)
            {
                return new Rectangle(S(8), S(4) + i * S(76), Width - S(16), S(72));
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Palette p = Theme.Current;
                Graphics g = e.Graphics;
                g.Clear(p.Window);
                List<Metric> list = page.metrics;
                using (var name = new Font("Segoe UI Semibold", 10.5f))
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        Rectangle r = TileRect(i);
                        bool sel = i == page.selected;
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        if (sel || i == hover)
                        {
                            using (GraphicsPath path = ToolbarButton.Round(new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), S(4)))
                            using (var b = new SolidBrush(sel ? p.Selected : p.Hover)) g.FillPath(b, path);
                        }
                        g.SmoothingMode = SmoothingMode.Default;
                        var graph = new Rectangle(r.X + S(8), r.Y + S(10), S(86), S(52));
                        DrawGraph(g, graph, list[i], false, scale);
                        int x = graph.Right + S(10);
                        TextRenderer.DrawText(g, list[i].Name, name, new Rectangle(x, r.Y + S(10), r.Right - x - S(4), S(24)), p.Text,
                            TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                        TextRenderer.DrawText(g, list[i].Sub ?? "", Font, new Rectangle(x, r.Y + S(34), r.Right - x - S(4), S(28)), p.SubText,
                            TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.WordBreak);
                    }
                }
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                int h = -1;
                for (int i = 0; i < page.metrics.Count; i++)
                {
                    if (TileRect(i).Contains(e.Location)) h = i;
                }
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
                for (int i = 0; i < page.metrics.Count; i++)
                {
                    if (TileRect(i).Contains(e.Location)) { page.SelectedIndex = i; return; }
                }
            }
        }

        /// <summary>The chosen resource: large graph, numbers and details.</summary>
        private sealed class DetailPane : Control
        {
            private readonly PerformancePage page;
            private readonly float scale;

            public DetailPane(PerformancePage page)
            {
                this.page = page;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
            }

            private int S(int px)
            {
                return (int)Math.Round(px * scale);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Palette p = Theme.Current;
                Graphics g = e.Graphics;
                g.Clear(p.Window);
                if (page.selected < 0 || page.selected >= page.metrics.Count)
                {
                    TextRenderer.DrawText(g, "Reading...", Font, ClientRectangle, p.SubText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    return;
                }
                Metric m = page.metrics[page.selected];
                int left = S(16), right = Width - S(24), top = S(6);

                using (var big = new Font("Segoe UI", 20f))
                {
                    TextRenderer.DrawText(g, m.Name, big, new Rectangle(left, top, S(260), S(40)), p.Text, TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                    TextRenderer.DrawText(g, m.Device ?? "", Font, new Rectangle(left + S(200), top, right - left - S(200), S(40)), p.SubText,
                        TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                }
                TextRenderer.DrawText(g, m.Axis ?? "", Font, new Rectangle(left, top + S(46), S(300), S(20)), p.SubText, TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, m.MaxLabel ?? "", Font, new Rectangle(right - S(160), top + S(46), S(160), S(20)), p.SubText, TextFormatFlags.NoPrefix | TextFormatFlags.Right);

                int colWidth = S(150);
                int perRow = Math.Max(1, Math.Min(3, (right - left - S(260)) / colWidth));
                int statRows = Math.Max(1, (m.Stats.Count + perRow - 1) / perRow);
                int statsHeight = statRows * S(62);
                int graphTop = top + S(70);
                int graphHeight = Math.Max(S(90), Height - graphTop - statsHeight - S(44));
                var graph = new Rectangle(left, graphTop, right - left, graphHeight);
                DrawGraph(g, graph, m, true, scale);
                TextRenderer.DrawText(g, "60 seconds", Font, new Rectangle(left, graph.Bottom + S(2), S(200), S(20)), p.SubText, TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, "0", Font, new Rectangle(right - S(60), graph.Bottom + S(2), S(60), S(20)), p.SubText, TextFormatFlags.NoPrefix | TextFormatFlags.Right);
                if (m.HasB)
                {
                    string legend = m.Name == "Disk" ? "Solid: read    Dashed: write" : "Solid: send    Dashed: receive";
                    TextRenderer.DrawText(g, legend, Font, new Rectangle(left + S(200), graph.Bottom + S(2), right - left - S(260), S(20)), p.SubText,
                        TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter);
                }

                // Numbers: label above a large value, in columns; details to the right.
                int y = graph.Bottom + S(30);
                using (var value = new Font("Segoe UI", 15f))
                {
                    for (int i = 0; i < m.Stats.Count; i++)
                    {
                        int cx = left + (i % perRow) * colWidth, cy = y + (i / perRow) * S(62);
                        TextRenderer.DrawText(g, m.Stats[i].Key, Font, new Rectangle(cx, cy, colWidth - S(8), S(20)), p.SubText, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                        TextRenderer.DrawText(g, m.Stats[i].Value, value, new Rectangle(cx, cy + S(20), colWidth - S(8), S(30)), p.Text, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                    }
                }
                int sx = left + perRow * colWidth + S(30);
                for (int i = 0; i < m.Specs.Count; i++)
                {
                    TextRenderer.DrawText(g, m.Specs[i].Key, Font, new Rectangle(sx, y + i * S(24), S(140), S(22)), p.SubText, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                    TextRenderer.DrawText(g, m.Specs[i].Value, Font, new Rectangle(sx + S(140), y + i * S(24), Math.Max(0, right - sx - S(140)), S(22)), p.Text,
                        TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                }
            }
        }
    }
}
