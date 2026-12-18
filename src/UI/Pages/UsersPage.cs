using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TaskManagerPro
{
    /// <summary>One signed-in session, from the Windows Terminal Services API.</summary>
    internal sealed class UserSession
    {
        public int Id;
        public string User, Domain;
        public bool Active;
    }

    internal static class Sessions
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct WTS_SESSION_INFO
        {
            public int SessionId;
            public IntPtr WinStationName;
            public int State;
        }

        [DllImport("wtsapi32.dll", EntryPoint = "WTSEnumerateSessionsW", SetLastError = true)]
        private static extern bool WTSEnumerateSessions(IntPtr server, int reserved, int version, out IntPtr info, out int count);
        [DllImport("wtsapi32.dll", EntryPoint = "WTSQuerySessionInformationW", SetLastError = true)]
        private static extern bool WTSQuerySessionInformation(IntPtr server, int session, int infoClass, out IntPtr buffer, out int bytes);
        [DllImport("wtsapi32.dll")]
        private static extern void WTSFreeMemory(IntPtr memory);
        [DllImport("wtsapi32.dll", SetLastError = true)]
        public static extern bool WTSDisconnectSession(IntPtr server, int session, bool wait);
        [DllImport("wtsapi32.dll", SetLastError = true)]
        public static extern bool WTSLogoffSession(IntPtr server, int session, bool wait);

        private const int WTSUserName = 5, WTSDomainName = 7, WTSActive = 0, WTSDisconnected = 4;

        /// <summary>Signed-in users (session 0, the services, is not a user).</summary>
        public static List<UserSession> List()
        {
            var list = new List<UserSession>();
            IntPtr info;
            int count;
            if (!WTSEnumerateSessions(IntPtr.Zero, 0, 1, out info, out count)) return list;
            try
            {
                int size = Marshal.SizeOf(typeof(WTS_SESSION_INFO));
                for (int i = 0; i < count; i++)
                {
                    var s = (WTS_SESSION_INFO)Marshal.PtrToStructure(new IntPtr(info.ToInt64() + (long)i * size), typeof(WTS_SESSION_INFO));
                    if (s.SessionId == 0 || (s.State != WTSActive && s.State != WTSDisconnected)) continue;
                    string user = Query(s.SessionId, WTSUserName);
                    if (string.IsNullOrEmpty(user)) continue;
                    list.Add(new UserSession { Id = s.SessionId, User = user, Domain = Query(s.SessionId, WTSDomainName), Active = s.State == WTSActive });
                }
            }
            finally
            {
                WTSFreeMemory(info);
            }
            return list;
        }

        private static string Query(int session, int infoClass)
        {
            IntPtr buffer;
            int bytes;
            if (!WTSQuerySessionInformation(IntPtr.Zero, session, infoClass, out buffer, out bytes)) return "";
            try
            {
                return Marshal.PtrToStringUni(buffer) ?? "";
            }
            finally
            {
                WTSFreeMemory(buffer);
            }
        }
    }

    /// <summary>
    /// The "Users" page: who is signed in, and what each user's apps use together, with the processes of a
    /// user one click away. Disconnect and Sign out are the Terminal Services calls Windows uses.
    /// </summary>
    internal sealed class UsersPage : Page
    {
        private readonly MainForm owner;
        private readonly SimpleTable table;
        private readonly ToolbarButton btnDisconnect, btnSignOut;
        private readonly HashSet<int> expanded = new HashSet<int>();
        private List<UserSession> sessions = new List<UserSession>();

        public UsersPage(MainForm owner) : base("Users")
        {
            this.owner = owner;
            table = new SimpleTable { Dock = DockStyle.Fill, EmptyText = "Reading users..." };
            table.Columns.Add(new TableColumn { Title = "User", Width = 0 });
            table.Columns.Add(new TableColumn { Title = "Status", Width = 120 });
            table.Columns.Add(new TableColumn { Title = "CPU", Width = 90, RightAlign = true, Numeric = true });
            table.Columns.Add(new TableColumn { Title = "Memory", Width = 120, RightAlign = true, Numeric = true });
            table.Columns.Add(new TableColumn { Title = "Disk", Width = 110, RightAlign = true, Numeric = true });
            table.Columns.Add(new TableColumn { Title = "Network", Width = 110, RightAlign = true, Numeric = true });
            var tableHost = new TableCard(table);
            Controls.Add(tableHost);
            tableHost.BringToFront(); // the Fill control must be first in z-order, the docked header behind it

            btnDisconnect = AddButton("", "Disconnect", "Disconnect the selected user. Their apps keep running.", delegate { Act(false); });
            btnSignOut = AddButton("", "Sign out", "Sign the selected user out. Their open apps are closed.", delegate { Act(true); });
            btnDisconnect.Enabled = btnSignOut.Enabled = false;

            table.SelectionChanged += delegate { UpdateButtons(); };
            table.RowActivated += (s, e) => Toggle(e.Row);
            table.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter && table.SelectedRow != null) Toggle(table.SelectedRow); };
            owner.SnapshotUpdated += delegate { if (Visible) Fill(); };
        }

        public override void OnActivated()
        {
            sessions = Sessions.List();
            Fill();
            table.Focus();
        }

        private UserSession SelectedSession()
        {
            TableRow row = table.SelectedRow;
            return row == null ? null : row.Tag as UserSession;
        }

        private void UpdateButtons()
        {
            btnDisconnect.Enabled = btnSignOut.Enabled = SelectedSession() != null;
        }

        private void Toggle(TableRow row)
        {
            var s = row.Tag as UserSession;
            if (s == null) return;
            if (!expanded.Remove(s.Id)) expanded.Add(s.Id);
            Fill();
        }

        private static string Mb(long bytes)
        {
            return (bytes / (1024.0 * 1024)).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
        }

        private void Fill()
        {
            MainForm.Snapshot snap = owner.LatestSnapshot;
            if (snap == null) return;
            sessions = Sessions.List();
            var rows = new List<TableRow>();
            foreach (UserSession u in sessions)
            {
                var procs = new List<ProcInfo>();
                double cpu = 0, disk = 0, net = 0;
                long mem = 0;
                foreach (ProcessGroup g in snap.Groups)
                {
                    foreach (ProcInfo p in g.Processes)
                    {
                        if (p.SessionId != (uint)u.Id) continue;
                        procs.Add(p);
                        cpu += p.CpuPercent; mem += p.PrivateBytes; disk += p.DiskBytesPerSec; net += p.NetBytesPerSec;
                    }
                }
                bool open = expanded.Contains(u.Id);
                string name = string.IsNullOrEmpty(u.Domain) ? u.User : u.Domain + "\\" + u.User;
                rows.Add(new TableRow
                {
                    Key = "u" + u.Id, Tag = u,
                    Cells = new[] { (open ? "\u25BE  " : "\u25B8  ") + name + " (" + procs.Count + ")", u.Active ? "Active" : "Disconnected",
                        cpu.ToString("0.0", CultureInfo.InvariantCulture) + "%", Mb(mem), (disk / (1024.0 * 1024)).ToString("0.0", CultureInfo.InvariantCulture) + " MB/s",
                        (net * 8 / 1e6).ToString("0.0", CultureInfo.InvariantCulture) + " Mbps" },
                    SortValues = new[] { 0, 0, cpu, mem, disk, net }
                });
                if (!open) continue;
                procs.Sort((a, b) => b.PrivateBytes.CompareTo(a.PrivateBytes));
                foreach (ProcInfo p in procs)
                {
                    AppInfo info;
                    snap.Info.TryGetValue(p.Pid, out info);
                    rows.Add(new TableRow
                    {
                        Key = "p" + p.Pid + ":" + p.CreateTime, Icon = info == null ? null : info.Icon,
                        Cells = new[] { "      " + (info != null && !string.IsNullOrEmpty(info.Description) ? info.Description : p.Name), "",
                            p.CpuPercent.ToString("0.0", CultureInfo.InvariantCulture) + "%", Mb(p.PrivateBytes),
                            (p.DiskBytesPerSec / (1024.0 * 1024)).ToString("0.0", CultureInfo.InvariantCulture) + " MB/s",
                            (p.NetBytesPerSec * 8 / 1e6).ToString("0.0", CultureInfo.InvariantCulture) + " Mbps" }
                    });
                }
            }
            table.SetRows(rows);
            UpdateButtons();
        }

        private void Act(bool signOut)
        {
            UserSession s = SelectedSession();
            if (s == null) return;
            string text = signOut
                ? "Sign out " + s.User + "?\n\nTheir open apps are closed and unsaved work is lost."
                : "Disconnect " + s.User + "?\n\nTheir apps keep running.";
            if (MessageBox.Show(FindForm(), text, signOut ? "Sign out" : "Disconnect", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            bool ok = signOut ? Sessions.WTSLogoffSession(IntPtr.Zero, s.Id, false) : Sessions.WTSDisconnectSession(IntPtr.Zero, s.Id, false);
            if (!ok) Toast.Show("Not done", "Windows didn't allow this for " + s.User + ".", ToastKind.Warning, "users", null);
        }
    }
}
