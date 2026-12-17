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
        public Func<List<string>> Folders;   // folders whose content is removed (the folders themselves stay)
        public Func<List<string>> Files;     // single files (for example a memory dump)
        public bool OldOnly;                 // only files not changed for a day: keeps what a running installer still needs
        public bool RecycleBin;              // handled by the shell
        public bool Selected = true;
        public long Size = -1;               // -1 = not measured yet
        public int Count;
    }

    /// <summary>
    /// Finds and removes files Windows itself treats as disposable: temporary files, Windows Update downloads,
    /// error reports, memory dumps, shader and browser caches (never cookies, history or passwords), and the Recycle Bin.
    /// Rules that keep it safe: nothing is removed until it has been listed and confirmed; a file that is in use is
    /// left alone (the delete simply fails); folders behind links or junctions are never entered; temporary
    /// folders are only cleaned of files older than a day.
    /// </summary>
    internal static class Cleaner
    {
        private static readonly TimeSpan MinAge = TimeSpan.FromDays(1);

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        private struct SHQUERYRBINFO
        {
            public int cbSize;
            public long i64Size, i64NumItems;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHQueryRecycleBin(string root, ref SHQUERYRBINFO info);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHEmptyRecycleBin(IntPtr hwnd, string root, uint flags);

        public static List<CleanTarget> Targets()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string data = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            return new List<CleanTarget>
            {
                new CleanTarget { Id = "temp", Name = "Temporary files (your account)", Description = "Left behind by programs and installers. Only files older than a day.",
                    OldOnly = true, Folders = () => One(Path.GetTempPath()) },
                new CleanTarget { Id = "wintemp", Name = "Windows temporary files", Description = "The system's temporary folder. Only files older than a day.",
                    OldOnly = true, Folders = () => One(Path.Combine(win, "Temp")) },
                new CleanTarget { Id = "update", Name = "Windows Update downloads", Description = "Update files already installed. Windows downloads again if it needs them.",
                    Folders = () => One(Path.Combine(win, @"SoftwareDistribution\Download")) },
                new CleanTarget { Id = "delivery", Name = "Delivery Optimization files", Description = "Windows Update files kept to share with other PCs.",
                    Folders = () => One(Path.Combine(win, @"ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache")) },
                new CleanTarget { Id = "wer", Name = "Windows error reports", Description = "Crash reports waiting to be sent or already sent.",
                    Folders = () => Many(Path.Combine(data, @"Microsoft\Windows\WER\ReportArchive"), Path.Combine(data, @"Microsoft\Windows\WER\ReportQueue"),
                                         Path.Combine(local, @"Microsoft\Windows\WER\ReportArchive"), Path.Combine(local, @"Microsoft\Windows\WER\ReportQueue")) },
                new CleanTarget { Id = "dumps", Name = "System error memory dumps", Description = "Files written when Windows crashed. Only useful for diagnosing the crash.",
                    Files = () => One(Path.Combine(win, "MEMORY.DMP")), Folders = () => One(Path.Combine(win, "Minidump")) },
                new CleanTarget { Id = "shader", Name = "DirectX shader cache", Description = "Graphics data rebuilt automatically by games and apps.",
                    Folders = () => One(Path.Combine(local, "D3DSCache")) },
                new CleanTarget { Id = "chrome", Name = "Google Chrome cache", Description = "Cached web files only. Close Chrome for a full clean. Passwords, history and cookies stay.",
                    Folders = () => ChromiumCaches(Path.Combine(local, @"Google\Chrome\User Data")) },
                new CleanTarget { Id = "edge", Name = "Microsoft Edge cache", Description = "Cached web files only. Close Edge for a full clean. Passwords, history and cookies stay.",
                    Folders = () => ChromiumCaches(Path.Combine(local, @"Microsoft\Edge\User Data")) },
                new CleanTarget { Id = "firefox", Name = "Mozilla Firefox cache", Description = "Cached web files only. Close Firefox for a full clean. Passwords, history and cookies stay.",
                    Folders = () => FirefoxCaches(Path.Combine(local, @"Mozilla\Firefox\Profiles")) },
                new CleanTarget { Id = "recycle", Name = "Recycle Bin", Description = "Files you deleted. They can't be restored afterwards.", RecycleBin = true, Selected = false }
            };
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
                var info = new SHQUERYRBINFO { cbSize = Marshal.SizeOf(typeof(SHQUERYRBINFO)) };
                if (SHQueryRecycleBin(null, ref info) == 0) { size = info.i64Size; count = (int)info.i64NumItems; }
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
            if (t.Files != null)
            {
                foreach (string f in t.Files())
                {
                    if (File.Exists(f)) yield return f;
                }
            }
            if (t.Folders == null) yield break;
            foreach (string root in t.Folders())
            {
                foreach (string file in WalkFiles(root))
                {
                    if (t.OldOnly && applyAge)
                    {
                        DateTime stamp;
                        try { stamp = File.GetLastWriteTimeUtc(file); }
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
            if (t.Folders != null)
            {
                foreach (string root in t.Folders()) RemoveEmptyFolders(root, true);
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

    /// <summary>The "Cleaner" page: list what can be removed, choose, confirm, clean.</summary>
    internal sealed class CleanerPage : Page
    {
        private readonly SimpleTable table;
        private readonly ToolbarButton btnClean, btnScan;
        private readonly List<CleanTarget> targets = Cleaner.Targets();
        private bool busy, scanned;

        public CleanerPage() : base("Cleaner")
        {
            table = new SimpleTable { Dock = DockStyle.Fill, ShowCheckBoxes = true, EmptyText = "" };
            table.Columns.Add(new TableColumn { Title = "Remove", Width = 300 });
            table.Columns.Add(new TableColumn { Title = "Size", Width = 100, RightAlign = true, Numeric = true });
            table.Columns.Add(new TableColumn { Title = "Files", Width = 90, RightAlign = true, Numeric = true });
            table.Columns.Add(new TableColumn { Title = "What it is", Width = 0 });
            Controls.Add(table);
            table.BringToFront();

            btnClean = AddButton("", "Clean", "Remove the checked items. You are asked to confirm first.", delegate { Confirm(); });
            btnScan = AddButton("", "Scan again", "Measure everything again.", delegate { Scan(); });
            table.RowChecked += (s, e) =>
            {
                var t = e.Row.Tag as CleanTarget;
                if (t != null) t.Selected = e.Row.Checked;
                UpdateButtons();
            };
            Fill();
        }

        public override void OnActivated()
        {
            if (!scanned) Scan();
            table.Focus();
        }

        private void Fill()
        {
            var rows = new List<TableRow>();
            foreach (CleanTarget t in targets)
            {
                rows.Add(new TableRow
                {
                    Key = t.Id, Tag = t, Checked = t.Selected,
                    Cells = new[] { t.Name, t.Size < 0 ? "Measuring..." : Cleaner.FormatSize(t.Size), t.Size < 0 || t.RecycleBin && t.Count == 0 && t.Size == 0 ? "" : t.Count.ToString("N0", CultureInfo.InvariantCulture), t.Description },
                    SortValues = new double[] { 0, t.Size, t.Count, 0 }
                });
            }
            table.SetRows(rows);
            UpdateButtons();
        }

        private long SelectedSize()
        {
            long sum = 0;
            foreach (CleanTarget t in targets)
            {
                if (t.Selected && t.Size > 0) sum += t.Size;
            }
            return sum;
        }

        private void UpdateButtons()
        {
            long size = SelectedSize();
            btnClean.Text = size > 0 ? "Clean " + Cleaner.FormatSize(size) : "Clean";
            btnClean.Enabled = !busy && size > 0;
            btnScan.Enabled = !busy;
            LayoutHeader();
            btnClean.Invalidate();
        }

        private void Scan()
        {
            if (busy) return;
            busy = true;
            scanned = true;
            foreach (CleanTarget t in targets) t.Size = -1;
            Fill();
            ThreadPool.QueueUserWorkItem(delegate
            {
                foreach (CleanTarget t in targets)
                {
                    try { Cleaner.Measure(t); }
                    catch (Exception ex) { Log.Error("Measure " + t.Id, ex); t.Size = 0; }
                    try { BeginInvoke((Action)Fill); }
                    catch (InvalidOperationException) { return; }
                }
                try { BeginInvoke((Action)delegate { busy = false; UpdateButtons(); }); }
                catch (InvalidOperationException) { }
            });
        }

        private void Confirm()
        {
            var chosen = targets.FindAll(t => t.Selected && t.Size > 0);
            if (chosen.Count == 0) return;
            var text = new StringBuilder("These will be removed:\n\n");
            foreach (CleanTarget t in chosen) text.AppendLine("   " + t.Name + "   (" + Cleaner.FormatSize(t.Size) + ")");
            text.AppendLine().AppendLine("Total: " + Cleaner.FormatSize(SelectedSize()) + ". Files that are in use are left alone.");
            if (chosen.Exists(t => t.RecycleBin)) text.AppendLine("Emptying the Recycle Bin can't be undone.");
            if (MessageBox.Show(FindForm(), text.ToString(), "Clean up", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            Run(chosen);
        }

        private void Run(List<CleanTarget> chosen)
        {
            busy = true;
            UpdateButtons();
            ThreadPool.QueueUserWorkItem(delegate
            {
                long freed = 0;
                int skipped = 0;
                foreach (CleanTarget t in chosen)
                {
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
                        busy = false;
                        Toast.Show(freed > 0 ? "Freed " + Cleaner.FormatSize(freed) : "Nothing was removed",
                            skipped > 0 ? skipped + " file" + (skipped == 1 ? " is" : "s are") + " in use and was left alone." : "Everything you chose has been removed.",
                            freed > 0 ? ToastKind.Success : ToastKind.Info, "cleaner", null);
                        Scan();
                    });
                }
                catch (InvalidOperationException) { }
            });
        }
    }
}
