using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TaskManagerPro
{
    /// <summary>One program that starts when the user signs in.</summary>
    internal sealed class StartupEntry
    {
        public string Name, Publisher, Location, Command, Path;
        public bool Enabled;
        public Image Icon;
        // How to find and switch it, the way Windows does it.
        public RegistryHive Hive;
        public string KeyPath;          // the Run key
        public string ApprovedKey;      // the StartupApproved key holding its on/off flag
        public string ValueName;        // Run value name, or the shortcut file name

        public string Key
        {
            get { return Location + "|" + ValueName; }
        }
    }

    /// <summary>
    /// Reads and switches startup programs exactly where Windows (and its Task Manager) keeps them:
    /// the Run keys (HKCU, HKLM, WOW6432Node) and the two Startup folders. Whether an item is on is a flag in
    /// the StartupApproved keys of the current user: the first byte is even when it is on and odd when it is
    /// off, followed by the time it was switched off. Nothing is deleted: switching it back on restores it.
    /// </summary>
    internal static class StartupApps
    {
        private const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string Wow64RunPath = @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run";
        private const string ApprovedRoot = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

        public static List<StartupEntry> Read()
        {
            var list = new List<StartupEntry>();
            ReadRun(list, RegistryHive.CurrentUser, RunPath, "Run", "Registry (current user)");
            ReadRun(list, RegistryHive.LocalMachine, RunPath, "Run", "Registry (all users)");
            ReadRun(list, RegistryHive.LocalMachine, Wow64RunPath, "Run32", "Registry (all users, 32-bit)");
            ReadFolder(list, Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Startup folder (current user)");
            ReadFolder(list, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), "Startup folder (all users)");
            // Task Manager Pro's own sign-in task is a scheduled task, not listed here; nothing of ours is in these keys.
            return list;
        }

        private static void ReadRun(List<StartupEntry> list, RegistryHive hive, string path, string approvedName, string location)
        {
            try
            {
                using (RegistryKey root = RegistryKey.OpenBaseKey(hive, hive == RegistryHive.LocalMachine ? RegistryView.Registry64 : RegistryView.Default))
                using (RegistryKey run = root.OpenSubKey(path, false))
                {
                    if (run == null) return;
                    foreach (string name in run.GetValueNames())
                    {
                        string command = Convert.ToString(run.GetValue(name));
                        if (string.IsNullOrWhiteSpace(command)) continue;
                        var e = new StartupEntry
                        {
                            Name = name, Location = location, Command = command, Hive = hive, KeyPath = path, ValueName = name,
                            ApprovedKey = ApprovedRoot + approvedName
                        };
                        Describe(e, ExecutableOf(command));
                        e.Enabled = IsEnabled(e.ApprovedKey, name);
                        list.Add(e);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("Read startup " + location, ex);
            }
        }

        private static void ReadFolder(List<StartupEntry> list, string folder, string location)
        {
            try
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
                foreach (string file in Directory.GetFiles(folder))
                {
                    string name = System.IO.Path.GetFileName(file);
                    if (string.Equals(name, "desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                    var e = new StartupEntry
                    {
                        Name = System.IO.Path.GetFileNameWithoutExtension(file), Location = location, Command = file, Hive = RegistryHive.CurrentUser,
                        ApprovedKey = ApprovedRoot + "StartupFolder", ValueName = name
                    };
                    string target = file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? ShortcutTarget(file) : file;
                    Describe(e, target ?? file);
                    if (e.Icon == null) e.Icon = ProcessMetadata.FileIcon(file);
                    e.Enabled = IsEnabled(e.ApprovedKey, name);
                    list.Add(e);
                }
            }
            catch (Exception ex)
            {
                Log.Error("Read startup folder " + location, ex);
            }
        }

        private static void Describe(StartupEntry e, string exe)
        {
            e.Path = exe;
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) return;
            try
            {
                FileVersionInfo v = FileVersionInfo.GetVersionInfo(exe);
                if (!string.IsNullOrWhiteSpace(v.FileDescription)) e.Name = v.FileDescription.Trim();
                else if (!string.IsNullOrWhiteSpace(v.ProductName)) e.Name = v.ProductName.Trim();
                e.Publisher = (v.CompanyName ?? "").Trim();
            }
            catch
            {
                // no version resource
            }
            e.Icon = ProcessMetadata.FileIcon(exe);
        }

        /// <summary>The program in a Run command line: "C:\x y\a.exe" /arg  or  C:\a.exe /arg.</summary>
        private static string ExecutableOf(string command)
        {
            string c = Environment.ExpandEnvironmentVariables(command.Trim());
            Match quoted = Regex.Match(c, "^\"([^\"]+)\"");
            if (quoted.Success) return quoted.Groups[1].Value;
            Match plain = Regex.Match(c, @"^(.+?\.(exe|bat|cmd|com|lnk))(\s|$)", RegexOptions.IgnoreCase);
            if (plain.Success) return plain.Groups[1].Value;
            int space = c.IndexOf(' ');
            return space > 0 ? c.Substring(0, space) : c;
        }

        private static string ShortcutTarget(string lnk)
        {
            try
            {
                Type shell = Type.GetTypeFromProgID("WScript.Shell");
                if (shell == null) return null;
                object sh = Activator.CreateInstance(shell);
                object link = shell.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
                return Convert.ToString(link.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, link, null));
            }
            catch
            {
                return null;
            }
        }

        // ---------------- on / off ----------------

        private static bool IsEnabled(string approvedKey, string valueName)
        {
            // The current user's flag wins; otherwise the machine-wide one; no flag at all means on.
            foreach (RegistryHive hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
            {
                try
                {
                    using (RegistryKey root = RegistryKey.OpenBaseKey(hive, hive == RegistryHive.LocalMachine ? RegistryView.Registry64 : RegistryView.Default))
                    using (RegistryKey key = root.OpenSubKey(approvedKey, false))
                    {
                        byte[] data = key == null ? null : key.GetValue(valueName) as byte[];
                        if (data != null && data.Length > 0) return (data[0] & 1) == 0;
                    }
                }
                catch
                {
                    // unreadable key: treat as no flag
                }
            }
            return true;
        }

        public static bool SetEnabled(StartupEntry e, bool enabled)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(e.ApprovedKey))
                {
                    var data = new byte[12];
                    if (enabled)
                    {
                        data[0] = 2;
                    }
                    else
                    {
                        data[0] = 3;
                        BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()).CopyTo(data, 4);
                    }
                    key.SetValue(e.ValueName, data, RegistryValueKind.Binary);
                }
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("Switch startup item " + e.Name, ex);
                return false;
            }
        }
    }

    /// <summary>The "Startup apps" page: what starts with Windows, and a switch for each item.</summary>
    internal sealed class StartupPage : Page
    {
        private readonly SimpleTable table;
        private readonly ToolbarButton toggle;
        private readonly ContextMenuStrip menu;
        private List<StartupEntry> entries = new List<StartupEntry>();
        private bool loading;

        public StartupPage() : base("Startup apps")
        {
            table = new SimpleTable { Dock = DockStyle.Fill, EmptyText = "No startup apps found." };
            table.Columns.Add(new TableColumn { Title = "Name", Width = 0 });
            table.Columns.Add(new TableColumn { Title = "Publisher", Width = 230 });
            table.Columns.Add(new TableColumn { Title = "Status", Width = 110 });
            table.Columns.Add(new TableColumn { Title = "Location", Width = 220 });
            var tableHost = new TableCard(table);
            Controls.Add(tableHost);
            tableHost.BringToFront(); // the Fill control must be first in z-order, the docked header behind it

            toggle = AddButton("\uE7E8", "Disable", "Stop this app from starting when you sign in. Nothing is deleted.", delegate { Toggle(); });
            toggle.Enabled = false;
            AddButton("\uE72C", "Refresh", "Read the startup list again.", delegate { Load(); });

            menu = new ContextMenuStrip { Renderer = new ThemedMenuRenderer(), ShowImageMargin = true };
            table.SelectionChanged += delegate { UpdateButton(); };
            table.ContextRequested += (s, e) => ShowMenu(e.Row, e.ScreenLocation);
            table.RowActivated += delegate { Toggle(); };
        }

        public override void OnActivated()
        {
            Load();
            table.Focus();
        }

        private StartupEntry Selected()
        {
            TableRow row = table.SelectedRow;
            return row == null ? null : row.Tag as StartupEntry;
        }

        private void UpdateButton()
        {
            StartupEntry e = Selected();
            toggle.Enabled = e != null;
            toggle.Text = e != null && !e.Enabled ? "Enable" : "Disable";
            toggle.Glyph = e != null && !e.Enabled ? "\uE73E" : "\uE7E8";
            LayoutHeader();
            toggle.Invalidate();
        }

        private void Load()
        {
            if (loading) return;
            loading = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<StartupEntry> found = StartupApps.Read();
                try
                {
                    BeginInvoke((Action)delegate { entries = found; loading = false; Fill(); });
                }
                catch (InvalidOperationException)
                {
                    loading = false; // window closed
                }
            });
        }

        private void Fill()
        {
            var rows = new List<TableRow>();
            foreach (StartupEntry e in entries)
            {
                rows.Add(new TableRow
                {
                    Key = e.Key, Tag = e, Icon = e.Icon, Dimmed = !e.Enabled,
                    Cells = new[] { e.Name, e.Publisher ?? "", e.Enabled ? "Enabled" : "Disabled", e.Location }
                });
            }
            table.SetRows(rows);
            UpdateButton();
        }

        private void Toggle()
        {
            StartupEntry e = Selected();
            if (e == null) return;
            if (StartupApps.SetEnabled(e, !e.Enabled)) e.Enabled = !e.Enabled;
            else Toast.Show("Not changed", "Windows didn't allow changing this startup item.", ToastKind.Warning, "startup", null);
            Fill();
        }

        private void ShowMenu(TableRow row, Point screen)
        {
            var e = row.Tag as StartupEntry;
            if (e == null) return;
            GlyphIcons.Clear(menu);
            menu.Items.Add(GlyphIcons.Item(e.Enabled ? "Disable" : "Enable", e.Enabled ? "\uE7E8" : "\uE73E", delegate { Toggle(); }));
            if (!string.IsNullOrEmpty(e.Path) && File.Exists(e.Path))
                menu.Items.Add(GlyphIcons.Item("Open file location", "\uE8B7", delegate { ProcessActions.OpenFileLocation(e.Path); }));
            menu.Items.Add(GlyphIcons.Item("Copy command", "\uE8C8", delegate { try { Clipboard.SetText(e.Command); } catch (Exception ex) { Log.Error("Copy", ex); } }));
            menu.Show(screen);
        }

        public override void ApplyTheme()
        {
            base.ApplyTheme();
            if (table != null) table.Invalidate();
        }
    }
}
