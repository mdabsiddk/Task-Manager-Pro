using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace TaskManagerPro
{
    internal sealed class ServiceInfo
    {
        public string Name, DisplayName, Description, Group;
        public int Pid;
        public uint State;          // SERVICE_STOPPED ... SERVICE_PAUSED
        public uint Accepts;        // controls the service accepts (stop, pause)

        public string StatusText
        {
            get
            {
                switch (State)
                {
                    case 1: return "Stopped";
                    case 2: return "Starting";
                    case 3: return "Stopping";
                    case 4: return "Running";
                    case 5: return "Continue pending";
                    case 6: return "Pause pending";
                    case 7: return "Paused";
                    default: return "";
                }
            }
        }

        public bool CanStop
        {
            get { return State == 4 && (Accepts & 1) != 0; }
        }
    }

    /// <summary>
    /// Lists and controls Windows services through the Service Control Manager, the same API Windows
    /// (and its Task Manager) uses: EnumServicesStatusEx for the list, QueryServiceConfig / QueryServiceConfig2 for
    /// the group and description, StartService and ControlService to start and stop.
    /// </summary>
    internal static class ServiceControl
    {
        private const uint SC_MANAGER_CONNECT = 0x1, SC_MANAGER_ENUMERATE_SERVICE = 0x4;
        private const uint SERVICE_QUERY_CONFIG = 0x1, SERVICE_QUERY_STATUS = 0x4, SERVICE_START = 0x10, SERVICE_STOP = 0x20;
        private const uint SERVICE_WIN32 = 0x30, SERVICE_STATE_ALL = 3;
        private const int SC_ENUM_PROCESS_INFO = 0, SERVICE_CONFIG_DESCRIPTION = 1;
        private const int ERROR_MORE_DATA = 234;

        [StructLayout(LayoutKind.Sequential)]
        private struct SERVICE_STATUS_PROCESS
        {
            public uint dwServiceType, dwCurrentState, dwControlsAccepted, dwWin32ExitCode, dwServiceSpecificExitCode, dwCheckPoint, dwWaitHint, dwProcessId, dwServiceFlags;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ENUM_SERVICE_STATUS_PROCESS
        {
            public IntPtr lpServiceName, lpDisplayName;
            public SERVICE_STATUS_PROCESS ServiceStatusProcess;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct QUERY_SERVICE_CONFIG
        {
            public uint dwServiceType, dwStartType, dwErrorControl;
            public IntPtr lpBinaryPathName, lpLoadOrderGroup;
            public uint dwTagId;
            public IntPtr lpDependencies, lpServiceStartName, lpDisplayName;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SERVICE_STATUS
        {
            public uint dwServiceType, dwCurrentState, dwControlsAccepted, dwWin32ExitCode, dwServiceSpecificExitCode, dwCheckPoint, dwWaitHint;
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr OpenSCManager(string machine, string database, uint access);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr OpenService(IntPtr scm, string name, uint access);
        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool CloseServiceHandle(IntPtr handle);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool EnumServicesStatusEx(IntPtr scm, int infoLevel, uint type, uint state, IntPtr buffer, uint size,
            out uint needed, out uint returned, ref uint resume, string group);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool QueryServiceConfig(IntPtr service, IntPtr buffer, uint size, out uint needed);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool QueryServiceConfig2(IntPtr service, int level, IntPtr buffer, uint size, out uint needed);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool StartService(IntPtr service, uint argc, IntPtr argv);
        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool ControlService(IntPtr service, uint control, out SERVICE_STATUS status);

        private static readonly Dictionary<string, string[]> details = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        /// <summary>All Win32 services with their state. The slow parts (description, group) are read once per service.</summary>
        public static List<ServiceInfo> List(bool withDetails)
        {
            var result = new List<ServiceInfo>();
            IntPtr scm = OpenSCManager(null, null, SC_MANAGER_ENUMERATE_SERVICE | SC_MANAGER_CONNECT);
            if (scm == IntPtr.Zero) return result;
            try
            {
                uint resume = 0, needed, returned;
                EnumServicesStatusEx(scm, SC_ENUM_PROCESS_INFO, SERVICE_WIN32, SERVICE_STATE_ALL, IntPtr.Zero, 0, out needed, out returned, ref resume, null);
                IntPtr buffer = Marshal.AllocHGlobal((int)needed + 4096);
                try
                {
                    resume = 0;
                    bool ok = EnumServicesStatusEx(scm, SC_ENUM_PROCESS_INFO, SERVICE_WIN32, SERVICE_STATE_ALL, buffer, needed + 4096, out needed, out returned, ref resume, null);
                    if (!ok && Marshal.GetLastWin32Error() != ERROR_MORE_DATA) return result;
                    int size = Marshal.SizeOf(typeof(ENUM_SERVICE_STATUS_PROCESS));
                    for (int i = 0; i < returned; i++)
                    {
                        var e = (ENUM_SERVICE_STATUS_PROCESS)Marshal.PtrToStructure(new IntPtr(buffer.ToInt64() + (long)i * size), typeof(ENUM_SERVICE_STATUS_PROCESS));
                        var s = new ServiceInfo
                        {
                            Name = Marshal.PtrToStringUni(e.lpServiceName),
                            DisplayName = Marshal.PtrToStringUni(e.lpDisplayName),
                            State = e.ServiceStatusProcess.dwCurrentState,
                            Accepts = e.ServiceStatusProcess.dwControlsAccepted,
                            Pid = (int)e.ServiceStatusProcess.dwProcessId
                        };
                        if (withDetails)
                        {
                            string[] d = Details(scm, s.Name);
                            s.Description = d[0];
                            s.Group = d[1];
                        }
                        result.Add(s);
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
            finally
            {
                CloseServiceHandle(scm);
            }
            return result;
        }

        private static string[] Details(IntPtr scm, string name)
        {
            string[] cached;
            lock (details)
            {
                if (details.TryGetValue(name, out cached)) return cached;
            }
            string description = "", group = "";
            IntPtr svc = OpenService(scm, name, SERVICE_QUERY_CONFIG);
            if (svc != IntPtr.Zero)
            {
                try
                {
                    uint needed;
                    QueryServiceConfig2(svc, SERVICE_CONFIG_DESCRIPTION, IntPtr.Zero, 0, out needed);
                    if (needed > 0)
                    {
                        IntPtr b = Marshal.AllocHGlobal((int)needed);
                        try
                        {
                            if (QueryServiceConfig2(svc, SERVICE_CONFIG_DESCRIPTION, b, needed, out needed))
                            {
                                IntPtr text = Marshal.ReadIntPtr(b);
                                if (text != IntPtr.Zero) description = Marshal.PtrToStringUni(text) ?? "";
                            }
                        }
                        finally { Marshal.FreeHGlobal(b); }
                    }

                    QueryServiceConfig(svc, IntPtr.Zero, 0, out needed);
                    if (needed > 0)
                    {
                        IntPtr b = Marshal.AllocHGlobal((int)needed);
                        try
                        {
                            if (QueryServiceConfig(svc, b, needed, out needed))
                            {
                                var cfg = (QUERY_SERVICE_CONFIG)Marshal.PtrToStructure(b, typeof(QUERY_SERVICE_CONFIG));
                                string path = cfg.lpBinaryPathName == IntPtr.Zero ? "" : Marshal.PtrToStringUni(cfg.lpBinaryPathName);
                                Match k = Regex.Match(path ?? "", @"svchost\.exe""?\s+-k\s+(\S+)", RegexOptions.IgnoreCase);
                                group = k.Success ? k.Groups[1].Value : "";
                            }
                        }
                        finally { Marshal.FreeHGlobal(b); }
                    }
                }
                finally
                {
                    CloseServiceHandle(svc);
                }
            }
            var d = new[] { description, group };
            lock (details) { details[name] = d; }
            return d;
        }

        /// <summary>Starts a stopped service. Returns an error message, or null on success.</summary>
        public static string Start(string name)
        {
            return Run(name, SERVICE_START, delegate (IntPtr svc) { return StartService(svc, 0, IntPtr.Zero); });
        }

        public static string Stop(string name)
        {
            return Run(name, SERVICE_STOP | SERVICE_QUERY_STATUS, delegate (IntPtr svc)
            {
                SERVICE_STATUS st;
                return ControlService(svc, 1 /* SERVICE_CONTROL_STOP */, out st);
            });
        }

        private static string Run(string name, uint access, Func<IntPtr, bool> action)
        {
            IntPtr scm = OpenSCManager(null, null, SC_MANAGER_CONNECT);
            if (scm == IntPtr.Zero) return new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()).Message;
            try
            {
                IntPtr svc = OpenService(scm, name, access);
                if (svc == IntPtr.Zero) return new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()).Message;
                try
                {
                    return action(svc) ? null : new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()).Message;
                }
                finally
                {
                    CloseServiceHandle(svc);
                }
            }
            finally
            {
                CloseServiceHandle(scm);
            }
        }

        /// <summary>Waits until the service is stopped (for Restart). True if it stopped in time.</summary>
        public static bool WaitStopped(string name, int timeoutMs)
        {
            DateTime end = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < end)
            {
                foreach (ServiceInfo s in List(false))
                {
                    if (string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase) && s.State == 1) return true;
                }
                Thread.Sleep(300);
            }
            return false;
        }
    }

    /// <summary>The "Services" page.</summary>
    internal sealed class ServicesPage : Page
    {
        private readonly SimpleTable table;
        private readonly ToolbarButton btnStart, btnStop, btnRestart;
        private readonly ContextMenuStrip menu;
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 2000 };
        private volatile bool loading;

        /// <summary>Raised when the user asks to see a service's process on the Details page.</summary>
        public event EventHandler<PidEventArgs> GoToDetails;

        public ServicesPage() : base("Services")
        {
            table = new SimpleTable { Dock = DockStyle.Fill, EmptyText = "No services found." };
            table.Columns.Add(new TableColumn { Title = "Name", Width = 190 });
            table.Columns.Add(new TableColumn { Title = "PID", Width = 80, RightAlign = true, Numeric = true });
            table.Columns.Add(new TableColumn { Title = "Description", Width = 0 });
            table.Columns.Add(new TableColumn { Title = "Status", Width = 110 });
            table.Columns.Add(new TableColumn { Title = "Group", Width = 210 });
            var tableHost = new TableCard(table);
            Controls.Add(tableHost);
            tableHost.BringToFront(); // the Fill control must be first in z-order, the docked header behind it

            btnStart = AddButton("", "Start", "Start the selected service.", delegate { Act("start"); });
            btnStop = AddButton("", "Stop", "Stop the selected service.", delegate { Act("stop"); });
            btnRestart = AddButton("", "Restart", "Stop the selected service and start it again.", delegate { Act("restart"); });
            AddButton("", "Open Services", "Open the Windows Services console.", delegate { OpenServicesConsole(); });
            SetButtons(null);

            menu = new ContextMenuStrip { Renderer = new ThemedMenuRenderer(), ShowImageMargin = true };
            table.SelectionChanged += delegate { SetButtons(Selected()); };
            table.ContextRequested += (s, e) => ShowMenu(e.Row, e.ScreenLocation);
            timer.Tick += delegate { Reload(false); };
        }

        public override void OnActivated()
        {
            Reload(true);
            timer.Start();
            table.Focus();
        }

        public override void OnDeactivated()
        {
            timer.Stop();
        }

        private ServiceInfo Selected()
        {
            TableRow row = table.SelectedRow;
            return row == null ? null : row.Tag as ServiceInfo;
        }

        private void SetButtons(ServiceInfo s)
        {
            btnStart.Enabled = s != null && s.State == 1;
            btnStop.Enabled = s != null && s.CanStop;
            btnRestart.Enabled = s != null && s.CanStop;
        }

        private void Reload(bool first)
        {
            if (loading) return;
            loading = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<ServiceInfo> list = ServiceControl.List(true);
                try
                {
                    BeginInvoke((Action)delegate { loading = false; Fill(list); });
                }
                catch (InvalidOperationException)
                {
                    loading = false;
                }
            });
        }

        private void Fill(List<ServiceInfo> list)
        {
            var rows = new List<TableRow>(list.Count);
            foreach (ServiceInfo s in list)
            {
                rows.Add(new TableRow
                {
                    Key = s.Name, Tag = s, Dimmed = s.State == 1,
                    Cells = new[] { s.Name, s.Pid > 0 ? s.Pid.ToString() : "", string.IsNullOrEmpty(s.Description) ? s.DisplayName : s.Description, s.StatusText, s.Group ?? "" },
                    SortValues = new[] { 0.0, s.Pid, 0, 0, 0 }
                });
            }
            table.SetRows(rows);
            SetButtons(Selected());
        }

        private void Act(string action)
        {
            ServiceInfo s = Selected();
            if (s == null) return;
            string name = s.Name, shown = string.IsNullOrEmpty(s.DisplayName) ? s.Name : s.DisplayName;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string error = null;
                if (action == "start") error = ServiceControl.Start(name);
                else if (action == "stop") error = ServiceControl.Stop(name);
                else
                {
                    error = ServiceControl.Stop(name);
                    if (error == null)
                    {
                        if (!ServiceControl.WaitStopped(name, 15000)) error = "It did not stop in time.";
                        else error = ServiceControl.Start(name);
                    }
                }
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        if (error != null) Toast.Show("Couldn't " + action + " " + shown, error, ToastKind.Warning, "service", null);
                        Reload(false);
                    });
                }
                catch (InvalidOperationException) { }
            });
        }

        private static void OpenServicesConsole()
        {
            try
            {
                Process.Start(new ProcessStartInfo("services.msc") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Log.Error("Open services.msc", ex);
            }
        }

        private void ShowMenu(TableRow row, Point screen)
        {
            var s = row.Tag as ServiceInfo;
            if (s == null) return;
            GlyphIcons.Clear(menu);
            ToolStripItem start = GlyphIcons.Item("Start", "\uE768", delegate { Act("start"); });
            ToolStripItem stop = GlyphIcons.Item("Stop", "\uE71A", delegate { Act("stop"); });
            ToolStripItem restart = GlyphIcons.Item("Restart", "\uE72C", delegate { Act("restart"); });
            menu.Items.Add(start);
            menu.Items.Add(stop);
            menu.Items.Add(restart);
            start.Enabled = s.State == 1;
            stop.Enabled = restart.Enabled = s.CanStop;
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(GlyphIcons.Item("Open Services", "\uE713", delegate { OpenServicesConsole(); }));
            if (s.Pid > 0 && GoToDetails != null)
                menu.Items.Add(GlyphIcons.Item("Go to details", "\uE8AD", delegate { GoToDetails(this, new PidEventArgs(s.Pid)); }));
            menu.Show(screen);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }
    }

    internal sealed class PidEventArgs : EventArgs
    {
        public readonly int Pid;

        public PidEventArgs(int pid)
        {
            Pid = pid;
        }
    }
}
