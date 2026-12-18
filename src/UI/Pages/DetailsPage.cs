using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace TaskManagerPro
{
    /// <summary>
    /// The "Details" page: every process on its own line, as the Windows Task Manager's Details tab does:
    /// name, PID, status, user name, CPU, memory. Uses the sampling the window already does (no extra work),
    /// and only rebuilds its rows while it is on screen.
    /// </summary>
    internal sealed class DetailsPage : Page
    {
        private const uint PROCESS_SET_INFORMATION = 0x0200;
        private readonly MainForm owner;
        private readonly SimpleTable table;
        private readonly ToolbarButton btnEnd;
        private readonly ContextMenuStrip menu;
        private int pendingSelectPid;

        public DetailsPage(MainForm owner) : base("Details")
        {
            this.owner = owner;
            table = new SimpleTable { Dock = DockStyle.Fill, EmptyText = "Reading processes..." };
            table.Columns.Add(new TableColumn { Title = "Name", Width = 230 });
            table.Columns.Add(new TableColumn { Title = "PID", Width = 80, RightAlign = true, Numeric = true });
            table.Columns.Add(new TableColumn { Title = "Status", Width = 100 });
            table.Columns.Add(new TableColumn { Title = "User name", Width = 170 });
            table.Columns.Add(new TableColumn { Title = "CPU", Width = 80, RightAlign = true, Numeric = true });
            table.Columns.Add(new TableColumn { Title = "Memory", Width = 120, RightAlign = true, Numeric = true });
            table.Columns.Add(new TableColumn { Title = "Description", Width = 0 });
            table.SortBy(1, true);
            var tableHost = new TableCard(table);
            Controls.Add(tableHost);
            tableHost.BringToFront(); // the Fill control must be first in z-order, the docked header behind it

            btnEnd = AddButton("", "End task", "End the selected process.", delegate { EndSelected(); });
            btnEnd.Enabled = false;
            AddButton("", "Run new task", "Start a program.", delegate { ProcessActions.RunNewTask(FindForm() == null ? IntPtr.Zero : FindForm().Handle); });

            menu = new ContextMenuStrip { Renderer = new ThemedMenuRenderer(), ShowImageMargin = true };
            table.SelectionChanged += delegate { btnEnd.Enabled = table.SelectedRow != null; };
            table.ContextRequested += (s, e) => ShowMenu(e.Row, e.ScreenLocation);
            table.KeyDown += (s, e) => { if (e.KeyCode == Keys.Delete) EndSelected(); };
            owner.SnapshotUpdated += delegate { if (Visible) Fill(); };
        }

        public override void OnActivated()
        {
            Fill();
            table.Focus();
        }

        /// <summary>Opens the page with this process selected ("Go to details" from the Services page).</summary>
        public void SelectPid(int pid)
        {
            pendingSelectPid = pid;
            Fill();
        }

        private static string FileName(MainForm.Snapshot snap, ProcInfo p)
        {
            AppInfo info;
            if (snap.Info.TryGetValue(p.Pid, out info) && !string.IsNullOrEmpty(info.Path)) return Path.GetFileName(info.Path);
            return p.Name;
        }

        private void Fill()
        {
            MainForm.Snapshot snap = owner.LatestSnapshot;
            if (snap == null) return;
            var rows = new List<TableRow>();
            foreach (ProcessGroup g in snap.Groups)
            {
                foreach (ProcInfo p in g.Processes)
                {
                    AppInfo info;
                    snap.Info.TryGetValue(p.Pid, out info);
                    rows.Add(new TableRow
                    {
                        Key = p.Pid.ToString(CultureInfo.InvariantCulture) + ":" + p.CreateTime.ToString(CultureInfo.InvariantCulture),
                        Tag = p, Icon = info == null ? null : info.Icon,
                        Cells = new[]
                        {
                            FileName(snap, p), p.Pid.ToString(CultureInfo.InvariantCulture), "Running", ProcessUsers.Of(p),
                            p.CpuPercent.ToString("0.0", CultureInfo.InvariantCulture) + "%",
                            (p.PrivateBytes / 1024).ToString("N0", CultureInfo.InvariantCulture) + " K",
                            info == null ? "" : info.Description
                        },
                        SortValues = new[] { 0, p.Pid, 0, 0, p.CpuPercent, p.PrivateBytes, 0 }
                    });
                }
            }
            table.SetRows(rows);
            if (pendingSelectPid != 0)
            {
                TableRow found = rows.Find(r => ((ProcInfo)r.Tag).Pid == pendingSelectPid);
                if (found != null) table.Select(found.Key);
                pendingSelectPid = 0;
            }
        }

        private ProcInfo Selected()
        {
            TableRow row = table.SelectedRow;
            return row == null ? null : row.Tag as ProcInfo;
        }

        private void EndSelected()
        {
            ProcInfo p = Selected();
            if (p == null) return;
            if (p.Pid == NativeMethods.GetCurrentProcessId())
            {
                Toast.Show("That's Task Manager Pro", "To close it, use Exit in the ••• menu on the Processes page.", ToastKind.Info, "end", null);
                return;
            }
            if (ProtectedProcesses.IsCritical(p.Name))
            {
                Toast.Show("Can't end " + p.Name, "Windows needs it. Ending it would shut down Windows or sign you out.", ToastKind.Warning, "end", null);
                return;
            }
            if (ProtectedProcesses.IsWindowsComponent(p.Name) &&
                MessageBox.Show(FindForm(), "Do you want to end the system process \"" + p.Name + "\"?\n\nEnding it can make Windows unstable until it restarts.",
                    "End process", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            int failed;
            ProcessActions.Terminate(new List<ProcInfo> { p }, out failed);
            if (failed > 0) Toast.Show("Not ended", "Windows didn't allow ending " + p.Name + ".", ToastKind.Warning, "end", null);
        }

        private void ShowMenu(TableRow row, System.Drawing.Point screen)
        {
            var p = row.Tag as ProcInfo;
            if (p == null) return;
            GlyphIcons.Clear(menu);
            menu.Items.Add(GlyphIcons.Item("End task", "\uE10A", delegate { EndSelected(); }));
            var priority = GlyphIcons.Item("Set priority", "\uE8AB", null);
            priority.DropDownItems.Add("High", null, delegate { SetPriority(p, 0x80); });
            priority.DropDownItems.Add("Above normal", null, delegate { SetPriority(p, 0x8000); });
            priority.DropDownItems.Add("Normal", null, delegate { SetPriority(p, 0x20); });
            priority.DropDownItems.Add("Below normal", null, delegate { SetPriority(p, 0x4000); });
            priority.DropDownItems.Add("Low", null, delegate { SetPriority(p, 0x40); });
            menu.Items.Add(priority);
            AppInfo info;
            MainForm.Snapshot snap = owner.LatestSnapshot;
            if (snap != null && snap.Info.TryGetValue(p.Pid, out info) && !string.IsNullOrEmpty(info.Path))
            {
                string path = info.Path;
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(GlyphIcons.Item("Open file location", "\uE8B7", delegate { ProcessActions.OpenFileLocation(path); }));
                menu.Items.Add(GlyphIcons.Item("Properties", "\uE946", delegate { ProcessActions.ShowProperties(path); }));
            }
            menu.Show(screen);
        }

        private static void SetPriority(ProcInfo p, uint priorityClass)
        {
            IntPtr h = NativeMethods.OpenProcessVerified(p.Pid, p.CreateTime, PROCESS_SET_INFORMATION);
            bool ok = false;
            if (h != IntPtr.Zero)
            {
                try { ok = NativeMethods.SetPriorityClass(h, priorityClass); }
                finally { NativeMethods.CloseHandle(h); }
            }
            if (!ok) Toast.Show("Priority not changed", "Windows didn't allow changing " + p.Name + ".", ToastKind.Warning, "priority", null);
        }
    }
}
