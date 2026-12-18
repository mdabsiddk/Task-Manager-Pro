using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace TaskManagerPro
{
    /// <summary>One group of files the cleaner can remove.</summary>
    internal sealed class CleanTarget
    {
        public string Id, Name, Description;
        public string Group;                 // the tab it belongs to
        public string Glyph;                 // icon-font glyph of its row icon
        public Color Color;                  // colour of the icon tile
        public string Program;               // browsers: the program whose own icon is shown (App Paths name)
        public Func<List<string>> Folders;   // folders whose content is removed (the folders themselves stay)
        public Func<List<string>> Files;     // single files (for example a memory dump)
        public bool OldOnly;                 // only files not changed for a day: keeps what a running installer still needs
        public bool RecycleBin;              // handled by the shell
        public string WindowsKey;            // a cleaner Windows itself provides (Disk Cleanup); run by the helper process
        public bool Selected = true;
        public long Size = -1;               // -1 = not measured yet
        public int Count;
        public string Risk;                  // what the Risk column says; null = Safe
        public string LastUsed;              // age groups: the "Last used" column
        public bool Aged;                    // split into age groups (see Children): temp files and caches
        public List<CleanTarget> Children;   // the age groups of an Aged target; these are the rows the user ticks
        public CleanTarget Parent;           // an age group points to the Aged target whose folders it reads
        public int Bucket;                   // age group: 0 = not used for 7+ days, 1 = 2-7 days, 2 = last 2 days
    }

    /// <summary>
    /// Finds and removes files Windows itself treats as disposable: temporary files, Windows Update downloads,
    /// error reports, memory dumps, shader and browser caches (never cookies, history or passwords), and the Recycle Bin.
    /// Rules that keep it safe: nothing is removed until it has been listed and confirmed; a file that is in use is
    /// left alone (the delete simply fails); folders behind links or junctions are never entered; temporary
    /// folders are only cleaned of files not used for 7 days (the rule Windows' own temporary-files cleaner has,
    /// its LastAccess value). The cleaners Windows ships for Disk Cleanup are run as Windows runs them.
    /// </summary>
    internal static class Cleaner
    {
        private static readonly TimeSpan MinAge = TimeSpan.FromDays(7);

        // shellapi.h declares SHQUERYRBINFO with 8-byte packing on 64-bit Windows and 1-byte packing on 32-bit.
        // Passing the wrong size makes SHQueryRecycleBin fail with E_INVALIDARG, and the bin looked empty.
        [StructLayout(LayoutKind.Sequential)]
        private struct RbInfo64
        {
            public int cbSize;
            public long i64Size, i64NumItems;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct RbInfo32
        {
            public int cbSize;
            public long i64Size, i64NumItems;
        }

        [DllImport("shell32.dll", EntryPoint = "SHQueryRecycleBinW", CharSet = CharSet.Unicode)]
        private static extern int SHQueryRecycleBin64(string root, ref RbInfo64 info);
        [DllImport("shell32.dll", EntryPoint = "SHQueryRecycleBinW", CharSet = CharSet.Unicode)]
        private static extern int SHQueryRecycleBin32(string root, ref RbInfo32 info);

        /// <summary>Size and item count of the Recycle Bins of all drives (what Explorer shows). False if Windows refuses.</summary>
        public static bool QueryRecycleBin(out long size, out long items)
        {
            size = 0;
            items = 0;
            if (IntPtr.Size == 8)
            {
                var info = new RbInfo64 { cbSize = Marshal.SizeOf(typeof(RbInfo64)) };
                if (SHQueryRecycleBin64(null, ref info) != 0) return false;
                size = info.i64Size;
                items = info.i64NumItems;
            }
            else
            {
                var info = new RbInfo32 { cbSize = Marshal.SizeOf(typeof(RbInfo32)) };
                if (SHQueryRecycleBin32(null, ref info) != 0) return false;
                size = info.i64Size;
                items = info.i64NumItems;
            }
            return true;
        }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHEmptyRecycleBin(IntPtr hwnd, string root, uint flags);

        public static List<CleanTarget> Targets()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string data = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            var list = new List<CleanTarget>
            {
                new CleanTarget { Id = "temp", Aged = true, Glyph = "\uE7C3", Color = Color.FromArgb(0, 120, 212), Group = "Temp files", Name = "Temporary files (your account)", Description = "Left behind by programs and installers.",
                    Folders = () => One(Path.GetTempPath()) },
                new CleanTarget { Id = "wintemp", Aged = true, Glyph = "\uE7F4", Color = Color.FromArgb(0, 99, 177), Group = "Temp files", Name = "Windows temporary files", Description = "The system's temporary folder.",
                    Folders = () => One(Path.Combine(win, "Temp")) },
                new CleanTarget { Id = "update", Glyph = "\uE895", Color = Color.FromArgb(16, 124, 16), Group = "Windows Update", Name = "Windows Update downloads", Description = "Update files already installed. Windows downloads again if it needs them.",
                    Folders = () => One(Path.Combine(win, @"SoftwareDistribution\Download")) },
                new CleanTarget { Id = "wer", Glyph = "\uE7BA", Color = Color.FromArgb(202, 80, 16), Group = "System files", Name = "Windows error reports", Description = "Crash reports waiting to be sent or already sent.",
                    Folders = () => Many(Path.Combine(data, @"Microsoft\Windows\WER\ReportArchive"), Path.Combine(data, @"Microsoft\Windows\WER\ReportQueue"),
                                         Path.Combine(local, @"Microsoft\Windows\WER\ReportArchive"), Path.Combine(local, @"Microsoft\Windows\WER\ReportQueue")) },
                new CleanTarget { Id = "dumps", Glyph = "\uE9D9", Color = Color.FromArgb(118, 118, 118), Group = "System files", Name = "System error memory dumps", Description = "Files written when Windows crashed. Only useful for diagnosing the crash.",
                    Files = () => One(Path.Combine(win, "MEMORY.DMP")), Folders = () => One(Path.Combine(win, "Minidump")) },
                new CleanTarget { Id = "logs", Glyph = "\uE8E4", Color = Color.FromArgb(105, 121, 126), Group = "System files", Name = "Windows log files", Description = "Setup and servicing logs (CBS). Only files not used for 7 days.",
                    OldOnly = true, Folders = () => One(Path.Combine(win, @"Logs\CBS")) },
                new CleanTarget { Id = "shader", Aged = true, Glyph = "\uE7FC", Color = Color.FromArgb(136, 23, 152), Group = "Cache", Name = "DirectX shader cache", Description = "Graphics data rebuilt automatically by games and apps.",
                    Folders = () => One(Path.Combine(local, "D3DSCache")) },
                new CleanTarget { Id = "chrome", Aged = true, Glyph = "\uE774", Color = Color.FromArgb(0, 120, 212), Program = "chrome.exe", Group = "Cache", Name = "Google Chrome cache", Description = "Cached web files only. Close Chrome for a full clean. Passwords, history and cookies stay.",
                    Folders = () => ChromiumCaches(Path.Combine(local, @"Google\Chrome\User Data")) },
                new CleanTarget { Id = "edge", Aged = true, Glyph = "\uE774", Color = Color.FromArgb(0, 120, 212), Program = "msedge.exe", Group = "Cache", Name = "Microsoft Edge cache", Description = "Cached web files only. Close Edge for a full clean. Passwords, history and cookies stay.",
                    Folders = () => ChromiumCaches(Path.Combine(local, @"Microsoft\Edge\User Data")) },
                new CleanTarget { Id = "firefox", Aged = true, Glyph = "\uE774", Color = Color.FromArgb(230, 96, 0), Program = "firefox.exe", Group = "Cache", Name = "Mozilla Firefox cache", Description = "Cached web files only. Close Firefox for a full clean. Passwords, history and cookies stay.",
                    Folders = () => FirefoxCaches(Path.Combine(local, @"Mozilla\Firefox\Profiles")) },
                new CleanTarget { Id = "recycle", Glyph = "\uE74D", Color = Color.FromArgb(0, 153, 188), Group = "Recycle Bin", Name = "Recycle Bin", Description = "Files you deleted. They can't be restored afterwards.", RecycleBin = true, Selected = false, Risk = "Permanent" }
            };
            foreach (CleanTarget t in list) { if (t.Aged) MakeAgeGroups(t); }
            return list;
        }

        // How the age groups are told apart: the last time a file was written or opened (what Windows' own Temporary Files cleaner looks at).
        private static readonly TimeSpan Week = TimeSpan.FromDays(7), TwoDays = TimeSpan.FromDays(2);

        private static int BucketOf(DateTime stampUtc)
        {
            TimeSpan age = DateTime.UtcNow - stampUtc;
            return age >= Week ? 0 : age >= TwoDays ? 1 : 2;
        }

        private static void MakeAgeGroups(CleanTarget t)
        {
            bool cache = t.Group == "Cache";
            string[] label = { "7+ days ago", "2-7 days ago", "Last 2 days" };
            string[] risk = { "Safe", cache ? "Low" : "Medium", "High" };
            string[] text = cache
                ? new[] { "Cached copies nobody has needed for a week. Safe to remove.",
                          "Used within the last week. Removing them only makes the app load them again (a slower first start).",
                          "Used in the last 2 days, so probably open right now. Close the app first, or it may reload slowly or complain." }
                : new[] { "Leftovers nothing has touched for a week. Safe to remove.",
                          "Used within the last week. A program or installer you use now and then may still want them.",
                          "Used in the last 2 days, probably by something running now. Removing them can make a program or installer fail or crash." };
            t.Children = new List<CleanTarget>();
            for (int i = 0; i < 3; i++)
            {
                t.Children.Add(new CleanTarget
                {
                    Id = t.Id + ":" + i, Parent = t, Bucket = i, Group = t.Group, Name = t.Name, LastUsed = label[i], Description = text[i], Risk = risk[i],
                    Glyph = i == 0 ? t.Glyph : "\uE7BA", Program = i == 0 ? t.Program : null,
                    Color = i == 0 ? t.Color : i == 1 ? Color.FromArgb(196, 120, 0) : Color.FromArgb(205, 43, 49),
                    Selected = i == 0
                });
            }
        }

        private static List<string> One(string path)
        {
            return new List<string> { path };
        }

        private static List<string> Many(params string[] paths)
        {
            return new List<string>(paths);
        }

        private static List<string> ChromiumCaches(string userData)
        {
            var list = new List<string>();
            try
            {
                if (!Directory.Exists(userData)) return list;
                foreach (string profile in Directory.GetDirectories(userData))
                {
                    string name = Path.GetFileName(profile);
                    if (name != "Default" && !name.StartsWith("Profile ", StringComparison.Ordinal)) continue;
                    foreach (string cache in new[] { "Cache", "Code Cache", "GPUCache" }) list.Add(Path.Combine(profile, cache));
                }
            }
            catch (Exception ex)
            {
                Log.Error("Browser cache folders", ex);
            }
            return list;
        }

        private static List<string> FirefoxCaches(string profiles)
        {
            var list = new List<string>();
            try
            {
                if (!Directory.Exists(profiles)) return list;
                foreach (string profile in Directory.GetDirectories(profiles)) list.Add(Path.Combine(profile, "cache2"));
            }
            catch (Exception ex)
            {
                Log.Error("Firefox cache folders", ex);
            }
            return list;
        }

        // ---------------- measuring ----------------

        public static void Measure(CleanTarget t)
        {
            long size = 0;
            int count = 0;
            if (t.RecycleBin)
            {
                long items;
                if (QueryRecycleBin(out size, out items)) count = (int)items;
                else Log.Write("SHQueryRecycleBin failed");
            }
            else if (t.Aged)
            {
                // one walk fills all three age groups
                var sizes = new long[3];
                var counts = new int[3];
                foreach (string file in FilesOf(t, false))
                {
                    try
                    {
                        var fi = new FileInfo(file);
                        DateTime stamp = fi.LastWriteTimeUtc;
                        if (fi.LastAccessTimeUtc > stamp) stamp = fi.LastAccessTimeUtc;
                        int b = BucketOf(stamp);
                        sizes[b] += fi.Length;
                        counts[b]++;
                    }
                    catch
                    {
                        // vanished or unreadable
                    }
                }
                for (int i = 0; i < 3; i++)
                {
                    t.Children[i].Size = sizes[i];
                    t.Children[i].Count = counts[i];
                    size += sizes[i];
                    count += counts[i];
                }
            }
            else
            {
                foreach (string file in FilesOf(t, true))
                {
                    try
                    {
                        size += new FileInfo(file).Length;
                        count++;
                    }
                    catch
                    {
                        // vanished or unreadable
                    }
                }
            }
            t.Size = size;
            t.Count = count;
        }

        /// <summary>Every file the target would remove (age rule applied).</summary>
        private static IEnumerable<string> FilesOf(CleanTarget t, bool applyAge)
        {
            DateTime limit = DateTime.UtcNow - MinAge;
            CleanTarget src = t.Parent ?? t; // an age group reads the folders of its target
            if (src.Files != null)
            {
                foreach (string f in src.Files())
                {
                    if (File.Exists(f)) yield return f;
                }
            }
            if (src.Folders == null) yield break;
            foreach (string root in src.Folders())
            {
                foreach (string file in WalkFiles(root))
                {
                    if (t.Parent != null)
                    {
                        DateTime used;
                        try
                        {
                            used = File.GetLastWriteTimeUtc(file);
                            DateTime opened = File.GetLastAccessTimeUtc(file);
                            if (opened > used) used = opened;
                        }
                        catch { continue; }
                        if (BucketOf(used) != t.Bucket) continue;
                    }
                    else if (t.OldOnly && applyAge)
                    {
                        DateTime stamp;
                        try
                        {
                            stamp = File.GetLastWriteTimeUtc(file);
                            DateTime used = File.GetLastAccessTimeUtc(file);
                            if (used > stamp) stamp = used;
                        }
                        catch { continue; }
                        if (stamp > limit) continue;
                    }
                    yield return file;
                }
            }
        }

        /// <summary>All files below a folder. Folders behind a link or junction are not entered.</summary>
        private static IEnumerable<string> WalkFiles(string root)
        {
            var pending = new Stack<string>();
            if (!Directory.Exists(root) || IsLink(root)) yield break;
            pending.Push(root);
            while (pending.Count > 0)
            {
                string dir = pending.Pop();
                string[] files = null, dirs = null;
                try
                {
                    files = Directory.GetFiles(dir);
                    dirs = Directory.GetDirectories(dir);
                }
                catch
                {
                    // no access: skip this folder
                }
                if (files != null)
                {
                    foreach (string f in files) yield return f;
                }
                if (dirs == null) continue;
                foreach (string d in dirs)
                {
                    if (!IsLink(d)) pending.Push(d);
                }
            }
        }

        private static bool IsLink(string path)
        {
            try
            {
                return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
            }
            catch
            {
                return true; // can't tell: don't go in
            }
        }

        // ---------------- cleaning ----------------

        /// <summary>Removes what the target lists. Files in use are skipped. Returns the bytes freed.</summary>
        public static long Clean(CleanTarget t, out int skipped)
        {
            skipped = 0;
            long freed = 0;
            if (t.RecycleBin)
            {
                // The shell's own call, without its confirmation and progress windows (ours was shown before).
                const uint NoConfirmation = 0x1, NoProgressUi = 0x2, NoSound = 0x4;
                long before = t.Size;
                if (SHEmptyRecycleBin(IntPtr.Zero, null, NoConfirmation | NoProgressUi | NoSound) == 0) freed = before;
                return freed;
            }
            foreach (string file in new List<string>(FilesOf(t, true)))
            {
                try
                {
                    long length = new FileInfo(file).Length;
                    FileAttributes a = File.GetAttributes(file);
                    if ((a & FileAttributes.ReadOnly) != 0) File.SetAttributes(file, a & ~FileAttributes.ReadOnly);
                    File.Delete(file);
                    freed += length;
                }
                catch
                {
                    skipped++; // in use or protected
                }
            }
            CleanTarget owner = t.Parent ?? t;
            if (owner.Folders != null)
            {
                foreach (string root in owner.Folders()) RemoveEmptyFolders(root, true);
            }
            return freed;
        }

        private static void RemoveEmptyFolders(string dir, bool isRoot)
        {
            string[] subs;
            try
            {
                if (IsLink(dir)) return;
                subs = Directory.GetDirectories(dir);
            }
            catch
            {
                return;
            }
            foreach (string s in subs) RemoveEmptyFolders(s, false);
            if (isRoot) return; // the folder itself stays
            try
            {
                if (Directory.GetFileSystemEntries(dir).Length == 0) Directory.Delete(dir);
            }
            catch
            {
                // not empty or in use
            }
        }

        // ---------------- the cleaners Windows ships (Disk Cleanup) ----------------

        // Disk Cleanup shows these; they are put under the tab they belong to. Anything unlisted goes to System files.
        private static readonly Dictionary<string, string> WindowsTabs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Delivery Optimization Files", "Windows Update" }, { "Update Cleanup", "Windows Update" }, { "Previous Installations", "Windows Update" },
            { "Windows ESD installation files", "Windows Update" }, { "Upgrade Discarded Files", "Windows Update" }, { "Windows Upgrade Log Files", "Windows Update" },
            { "Device Driver Packages", "Windows Update" }, { "Language Pack", "Windows Update" }, { "BranchCache", "Windows Update" },
            { "Thumbnail Cache", "Cache" }, { "Internet Cache Files", "Cache" }, { "Downloaded Program Files", "Cache" }, { "Offline Pages Files", "Cache" },
            { "Active Setup Temp Folders", "Temp files" }, { "Temporary Sync Files", "Temp files" }, { "Temporary Setup Files", "Temp files" }
        };

        // Not listed: this app already has its own item for them, or they are the user's own files (Downloads).
        private static readonly HashSet<string> WindowsSkip = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Recycle Bin", "DownloadsFolder", "Temporary Files", "D3D Shader Cache", "Windows Error Reporting Files",
            "System error memory dump files", "System error minidump files"
        };

        /// <summary>
        /// Asks Windows' own cleaners what they could remove (read only). They run in a helper process of this exe,
        /// as in Disk Cleanup, so a fault inside one cannot hurt the window. Slow: call it off the UI thread.
        /// </summary>
        public static List<CleanTarget> ScanWindows()
        {
            var result = new List<CleanTarget>();
            foreach (string line in RunHelper("--cleaners-scan", TimeSpan.FromMinutes(3)))
            {
                string[] f = line.Split('\t');
                if (f.Length < 5 || f[0] != "I" || WindowsSkip.Contains(f[1])) continue;
                long size;
                if (!long.TryParse(f[2], NumberStyles.None, CultureInfo.InvariantCulture, out size) || size <= 0) continue;
                string tab;
                if (!WindowsTabs.TryGetValue(f[1], out tab)) tab = "System files";
                result.Add(new CleanTarget
                {
                    Id = "win:" + f[1], WindowsKey = f[1], Group = tab, Name = f[3], Description = f[4].Length > 0 ? f[4] : "Cleaned by Windows itself.",
                    Glyph = tab == "Windows Update" ? "\uE895" : tab == "Cache" ? "\uE7B8" : tab == "Temp files" ? "\uE7C3" : "\uE713",
                    Color = tab == "Windows Update" ? Color.FromArgb(16, 124, 16) : tab == "Cache" ? Color.FromArgb(136, 23, 152) : tab == "Temp files" ? Color.FromArgb(0, 120, 212) : Color.FromArgb(105, 121, 126),
                    Selected = false, // as in Disk Cleanup for anything that is not plain scratch data: the user chooses
                    Size = size
                });
            }
            return result;
        }

        /// <summary>Runs the chosen Windows cleaners (helper process, as Disk Cleanup does). Returns the bytes freed.</summary>
        public static long CleanWindows(List<CleanTarget> chosen, out int failed)
        {
            failed = 0;
            var args = new StringBuilder("--cleaners-purge");
            foreach (CleanTarget t in chosen) args.Append(" \"").Append(t.WindowsKey).Append('"');
            long freed = 0;
            int answered = 0;
            foreach (string line in RunHelper(args.ToString(), TimeSpan.FromMinutes(30)))
            {
                string[] f = line.Split('\t');
                if (f.Length < 3 || f[0] != "P") continue;
                answered++;
                long n;
                if (long.TryParse(f[2], NumberStyles.None, CultureInfo.InvariantCulture, out n)) freed += n;
                else failed++;
            }
            if (answered < chosen.Count) failed += chosen.Count - answered;
            return freed;
        }

        private static List<string> RunHelper(string arguments, TimeSpan timeout)
        {
            var lines = new List<string>();
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo(Application.ExecutablePath, arguments)
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
                    StandardOutputEncoding = new UTF8Encoding(false)
                };
                using (var p = System.Diagnostics.Process.Start(psi))
                {
                    p.OutputDataReceived += (s, e) => { if (e.Data != null) lock (lines) lines.Add(e.Data); };
                    p.BeginOutputReadLine();
                    if (!p.WaitForExit((int)timeout.TotalMilliseconds))
                    {
                        Log.Write("Windows cleaners helper timed out");
                        try { p.Kill(); } catch { }
                    }
                    else p.WaitForExit(); // flush the rest of the output
                }
            }
            catch (Exception ex)
            {
                Log.Error("Windows cleaners helper", ex);
            }
            lock (lines) return new List<string>(lines);
        }

        public static string FormatSize(long bytes)
        {
            if (bytes < 0) return "";
            double v = bytes;
            string[] units = { "B", "KB", "MB", "GB", "TB" };
            int u = 0;
            while (v >= 1024 && u < units.Length - 1) { v /= 1024; u++; }
            return (u == 0 ? v.ToString("0") : v.ToString(v >= 100 ? "0" : "0.0", CultureInfo.InvariantCulture)) + " " + units[u];
        }
    }

    /// <summary>
    /// The "Cleaner" page. A tab bar on top lists the kinds of cleaning (Temp files, Cache, Windows Update,
    /// System files, Recycle Bin); the chosen tab shows its items below. Nothing is measured or removed until a tab
    /// is opened, and nothing is removed without a confirmation. "Temp files" is open by default.
    /// </summary>
    internal sealed class CleanerPage : Page
    {
        private readonly TabStrip tabs;
        private readonly SimpleTable table;
        private readonly ToolbarButton btnClean, btnScan;
        private readonly Panel footer;
        private readonly Label summary;
        private readonly PrimaryButton cleanNow;
        private readonly List<CleanTarget> targets = Cleaner.Targets();
        private readonly List<string> groups = new List<string> { "Temp files", "Cache", "Windows Update", "System files", "Recycle Bin" };
        private readonly string[] groupGlyphs = { "\uE7C3", "\uE7B8", "\uE895", "\uE90F", "\uE74D" };
        private readonly HashSet<string> scanned = new HashSet<string>();
        private readonly HashSet<string> scanning = new HashSet<string>();
        private string group = "Temp files";
        private bool windowsScanned, windowsBusy;   // the Windows cleaners are asked once for all tabs, in a helper process

        public CleanerPage() : base("Cleaner")
        {
            table = new SimpleTable { Dock = DockStyle.Fill, ShowCheckBoxes = true, EmptyText = "" };
            table.Columns.Add(new TableColumn { Title = "Remove", Width = 290 });
            table.Columns.Add(new TableColumn { Title = "Last used", Width = 100 });
            table.Columns.Add(new TableColumn { Title = "Risk", Width = 80 });
            table.Columns.Add(new TableColumn { Title = "Size", Width = 100, RightAlign = true, Numeric = true });
            table.Columns.Add(new TableColumn { Title = "Files", Width = 90, RightAlign = true, Numeric = true });
            table.Columns.Add(new TableColumn { Title = "What it is", Width = 0 });
            // The action bar under the list: what is chosen, and the Clean button.
            footer = new Panel { Dock = DockStyle.Bottom, Height = S(84) };
            footer.Paint += PaintFooter;
            summary = new Label { AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, BackColor = Color.Transparent };
            // Red on purpose: pressing it removes files, and it must be unmistakable where to do that.
            cleanNow = new PrimaryButton("\uEA99", "Clean now") { Font = Font, FillColor = Color.FromArgb(205, 43, 49) };
            cleanNow.Click += delegate { Confirm(); };
            footer.Controls.Add(summary);
            footer.Controls.Add(cleanNow);
            footer.Resize += delegate { LayoutFooter(); };
            tabs = new TabStrip { Font = Font };
            for (int i = 0; i < groups.Count; i++) tabs.Add(groupGlyphs[i], groups[i]);
            var tableHost = new TableCard(table);
            Controls.Add(tableHost);
            Controls.Add(footer);
            Controls.Add(tabs);
            tabs.BringToFront();
            footer.BringToFront();
            tableHost.BringToFront(); // z-order: table (fills), footer, tabs, header (on top)

            btnClean = AddButton("\uEA99", "Clean", "Remove the checked items of this tab. You are asked to confirm first.", delegate { Confirm(); });
            btnScan = AddButton("\uE72C", "Scan again", "Measure this tab again.", delegate { windowsScanned = false; Scan(group, true); });
            AddButton("\uE713", "Windows Disk Cleanup", "Open the Disk Cleanup tool that comes with Windows.", delegate { OpenDiskCleanup(); });
            tabs.SelectionChanged += delegate { group = groups[tabs.SelectedIndex]; ShowTab(); };
            table.RowChecked += (s, e) =>
            {
                var t = e.Row.Tag as CleanTarget;
                if (t != null) t.Selected = e.Row.Checked;
                UpdateButtons();
            };
            ShowTab();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            if (tabs != null) tabs.Font = Font;
            if (cleanNow != null) { cleanNow.Font = Font; summary.Font = Font; LayoutFooter(); }
        }

        private void LayoutFooter()
        {
            int w = cleanNow.PreferredWidth + S(24), h = S(48);
            cleanNow.Bounds = new Rectangle(footer.Width - w - S(28), (footer.Height - h) / 2 - S(2), w, h);
            summary.Bounds = new Rectangle(S(32), S(8), Math.Max(0, cleanNow.Left - S(48)), footer.Height - S(18));
        }

        /// <summary>The action bar is a card with a soft shadow, so the Clean button reads as the page's main control.</summary>
        private void PaintFooter(object sender, PaintEventArgs e)
        {
            Palette p = Theme.Current;
            e.Graphics.Clear(p.Window);
            Visuals.DrawCard(e.Graphics, new Rectangle(S(16), S(6), footer.Width - S(32) - 1, footer.Height - S(18)), S(10), Dpi, p);
        }

        public override void ApplyTheme()
        {
            base.ApplyTheme();
            if (footer == null) return;
            Palette p = Theme.Current;
            footer.BackColor = p.Window;
            summary.ForeColor = p.SubText;
            footer.Invalidate(true);
        }

        public override void OnActivated()
        {
            Scan(group, false); // only the open tab is measured
            table.Focus();
        }

        private List<CleanTarget> Current()
        {
            // The rows of the open tab: an Aged target shows its age groups instead of itself.
            var rows = new List<CleanTarget>();
            foreach (CleanTarget t in targets)
            {
                if (t.Group != group) continue;
                if (t.Aged) rows.AddRange(t.Children);
                else rows.Add(t);
            }
            return rows;
        }

        private void ShowTab()
        {
            Fill();
            Scan(group, false);
        }

        private void Fill()
        {
            var rows = new List<TableRow>();
            foreach (CleanTarget t in Current())
            {
                rows.Add(new TableRow
                {
                    Key = t.Id, Tag = t, Checked = t.Selected, Icon = RowIcon(t),
                    Cells = new[] { t.Name, t.LastUsed ?? "", t.Risk ?? "Safe", t.Size < 0 ? "Measuring..." : Cleaner.FormatSize(t.Size), t.Size < 0 || t.Count <= 0 ? "" : t.Count.ToString("N0", CultureInfo.InvariantCulture), t.Description },
                    SortValues = new double[] { 0, t.Bucket, 0, t.Size, t.Count, 0 }
                });
            }
            table.SetRows(rows);
            UpdateButtons();
        }

        private static readonly Dictionary<string, Image> programIcons = new Dictionary<string, Image>();

        /// <summary>A browser shows its own icon; everything else a coloured tile with a fitting glyph.</summary>
        private static Image RowIcon(CleanTarget t)
        {
            if (t.Program != null)
            {
                Image icon;
                if (!programIcons.TryGetValue(t.Program, out icon))
                {
                    icon = GlyphIcons.ProgramIcon(t.Program);
                    programIcons[t.Program] = icon;
                }
                if (icon != null) return icon;
            }
            return GlyphIcons.Tile(t.Glyph ?? "\uE7C3", t.Color.IsEmpty ? Color.FromArgb(0, 120, 212) : t.Color);
        }

        private long SelectedSize()
        {
            long sum = 0;
            foreach (CleanTarget t in Current())
            {
                if (t.Selected && t.Size > 0) sum += t.Size;
            }
            return sum;
        }

        private void UpdateButtons()
        {
            long size = SelectedSize();
            bool busy = scanning.Contains(group) || windowsBusy;
            btnClean.Text = size > 0 ? "Clean " + Cleaner.FormatSize(size) : "Clean";
            btnClean.Enabled = !busy && size > 0;
            btnScan.Enabled = !busy;
            LayoutHeader();
            btnClean.Invalidate();

            // The action bar: say what will happen, and keep the Clean button where the eyes are.
            int count = Current().FindAll(t => t.Selected && t.Size > 0).Count;
            cleanNow.Enabled = btnClean.Enabled;
            cleanNow.Text = size > 0 ? "Clean " + Cleaner.FormatSize(size) : "Clean now";
            summary.Text = busy ? "Working..."
                : size > 0 ? count + (count == 1 ? " item" : " items") + " ticked. " + Cleaner.FormatSize(size) + " will be freed. You are asked to confirm first."
                : "Tick the items you want to remove, then press Clean.";
            LayoutFooter();
            cleanNow.Invalidate();
        }

        /// <summary>Measures the targets of one tab (once, unless asked again).</summary>
        private void Scan(string tab, bool force)
        {
            if (scanning.Contains(tab) || (!force && scanned.Contains(tab))) return;
            scanning.Add(tab);
            scanned.Add(tab);
            var list = targets.FindAll(t => t.Group == tab && t.WindowsKey == null); // Windows' own items come from the helper
            foreach (CleanTarget t in list)
            {
                t.Size = -1;
                if (t.Aged) foreach (CleanTarget c in t.Children) c.Size = -1;
            }
            if (tab == group) Fill();
            ScanWindows();
            ThreadPool.QueueUserWorkItem(delegate
            {
                foreach (CleanTarget t in list)
                {
                    try { Cleaner.Measure(t); }
                    catch (Exception ex) { Log.Error("Measure " + t.Id, ex); t.Size = 0; }
                    try { BeginInvoke((Action)delegate { if (tab == group) Fill(); }); }
                    catch (InvalidOperationException) { return; }
                }
                try { BeginInvoke((Action)delegate { scanning.Remove(tab); if (tab == group) UpdateButtons(); }); }
                catch (InvalidOperationException) { }
            });
        }

        /// <summary>
        /// Windows' own cleaners (the ones behind Disk Cleanup) add their items to the tabs. Asked once per scan,
        /// in a helper process; their items replace the ones from the last time.
        /// </summary>
        private void ScanWindows()
        {
            if (windowsScanned || windowsBusy) return;
            windowsScanned = true;
            windowsBusy = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<CleanTarget> found;
                try { found = Cleaner.ScanWindows(); }
                catch (Exception ex) { Log.Error("Scan Windows cleaners", ex); found = new List<CleanTarget>(); }
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        targets.RemoveAll(t => t.WindowsKey != null);
                        targets.AddRange(found);
                        windowsBusy = false;
                        Fill();
                    });
                }
                catch (InvalidOperationException) { }
            });
        }

        private static void OpenDiskCleanup()
        {
            try
            {
                string drive = Environment.GetEnvironmentVariable("SystemDrive") ?? "C:";
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cleanmgr.exe", "/d " + drive.TrimEnd('\\', ':')) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Log.Error("Open Disk Cleanup", ex);
                Toast.Show("Couldn't open Disk Cleanup", "Windows didn't start it. You can find it in the Start menu.", ToastKind.Warning, "cleaner", null);
            }
        }

        private void Confirm()
        {
            var chosen = Current().FindAll(t => t.Selected && t.Size > 0);
            if (chosen.Count == 0) return;
            var text = new StringBuilder("These will be removed:\n\n");
            foreach (CleanTarget t in chosen) text.AppendLine("   " + t.Name + (t.LastUsed != null ? ", used " + t.LastUsed.ToLowerInvariant() : "") + "   (" + Cleaner.FormatSize(t.Size) + ")");
            text.AppendLine().AppendLine("Total: " + Cleaner.FormatSize(SelectedSize()) + ". Files that are in use are left alone.");
            if (chosen.Exists(t => t.RecycleBin)) text.AppendLine("Emptying the Recycle Bin can't be undone.");
            if (chosen.Exists(t => t.Parent != null && t.Bucket == 2))
                text.AppendLine().AppendLine("Warning: this includes files used in the last 2 days. Programs that are running may fail, crash or reload slowly. Close them first if you can.");
            else if (chosen.Exists(t => t.Parent != null && t.Bucket == 1))
                text.AppendLine().AppendLine("Note: this includes files used in the last week. Programs may need to rebuild them.");
            if (MessageBox.Show(FindForm(), text.ToString(), "Clean up", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            Run(chosen);
        }

        private void Run(List<CleanTarget> chosen)
        {
            string tab = group;
            scanning.Add(tab);
            UpdateButtons();
            ThreadPool.QueueUserWorkItem(delegate
            {
                long freed = 0;
                int skipped = 0;
                var windows = chosen.FindAll(t => t.WindowsKey != null);
                if (windows.Count > 0)
                {
                    try
                    {
                        int failed;
                        freed += Cleaner.CleanWindows(windows, out failed);
                        skipped += failed;
                    }
                    catch (Exception ex)
                    {
                        Log.Error("Clean Windows cleaners", ex);
                    }
                }
                foreach (CleanTarget t in chosen)
                {
                    if (t.WindowsKey != null) continue;
                    try
                    {
                        int s;
                        freed += Cleaner.Clean(t, out s);
                        skipped += s;
                    }
                    catch (Exception ex)
                    {
                        Log.Error("Clean " + t.Id, ex);
                    }
                }
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        scanning.Remove(tab);
                        windowsScanned = false; // sizes changed: ask Windows again
                        Toast.Show(freed > 0 ? "Freed " + Cleaner.FormatSize(freed) : "Nothing was removed",
                            skipped > 0 ? skipped + (skipped == 1 ? " item is" : " items are") + " in use or protected and was left alone." : "Everything you chose has been removed.",
                            freed > 0 ? ToastKind.Success : ToastKind.Info, "cleaner", null);
                        Scan(tab, true);
                    });
                }
                catch (InvalidOperationException) { }
            });
        }
    }
}
