using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace TaskManagerPro
{
    // The Disk Cleanup handler interfaces (emptyvc.h). Disk Cleanup (cleanmgr) and the Windows cleaners are
    // built on them: every cleaner registers under ...\Explorer\VolumeCaches, and a host calls
    // Initialize, GetSpaceUsed, Purge and Deactivate on it.

    [ComImport, Guid("8FCE5227-04DA-11d1-A004-00805F8ABE06"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IEmptyVolumeCache
    {
        [PreserveSig] int Initialize(IntPtr hkRegKey, [MarshalAs(UnmanagedType.LPWStr)] string volume,
            [MarshalAs(UnmanagedType.LPWStr)] out string displayName, [MarshalAs(UnmanagedType.LPWStr)] out string description, ref uint flags);
        [PreserveSig] int GetSpaceUsed(out ulong spaceUsed, [MarshalAs(UnmanagedType.Interface)] IEmptyVolumeCacheCallBack callback);
        [PreserveSig] int Purge(ulong spaceToFree, [MarshalAs(UnmanagedType.Interface)] IEmptyVolumeCacheCallBack callback);
        [PreserveSig] int ShowProperties(IntPtr hwnd);
        [PreserveSig] int Deactivate(out uint flags);
    }

    [ComImport, Guid("02b7e3ba-4db3-11d2-b2d9-00c04f8eec8c"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IEmptyVolumeCache2 : IEmptyVolumeCache
    {
        [PreserveSig] new int Initialize(IntPtr hkRegKey, [MarshalAs(UnmanagedType.LPWStr)] string volume,
            [MarshalAs(UnmanagedType.LPWStr)] out string displayName, [MarshalAs(UnmanagedType.LPWStr)] out string description, ref uint flags);
        [PreserveSig] new int GetSpaceUsed(out ulong spaceUsed, [MarshalAs(UnmanagedType.Interface)] IEmptyVolumeCacheCallBack callback);
        [PreserveSig] new int Purge(ulong spaceToFree, [MarshalAs(UnmanagedType.Interface)] IEmptyVolumeCacheCallBack callback);
        [PreserveSig] new int ShowProperties(IntPtr hwnd);
        [PreserveSig] new int Deactivate(out uint flags);
        [PreserveSig] int InitializeEx(IntPtr hkRegKey, [MarshalAs(UnmanagedType.LPWStr)] string volume, [MarshalAs(UnmanagedType.LPWStr)] string keyName,
            [MarshalAs(UnmanagedType.LPWStr)] out string displayName, [MarshalAs(UnmanagedType.LPWStr)] out string description,
            [MarshalAs(UnmanagedType.LPWStr)] out string button, ref uint flags);
    }

    [ComImport, Guid("6E793361-73C6-11d0-8469-00AA00442901"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IEmptyVolumeCacheCallBack
    {
        [PreserveSig] int ScanProgress(ulong spaceUsed, uint flags, [MarshalAs(UnmanagedType.LPWStr)] string status);
        [PreserveSig] int PurgeProgress(ulong spaceFreed, ulong spaceToFree, uint flags, [MarshalAs(UnmanagedType.LPWStr)] string status);
    }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    internal sealed class CleanerCallback : IEmptyVolumeCacheCallBack
    {
        public ulong Freed;

        public int ScanProgress(ulong spaceUsed, uint flags, string status)
        {
            return 0;
        }

        public int PurgeProgress(ulong spaceFreed, ulong spaceToFree, uint flags, string status)
        {
            if (spaceFreed > Freed) Freed = spaceFreed;
            return 0;
        }
    }

    /// <summary>
    /// Hosts the cleaners Windows itself uses for Disk Cleanup, the way cleanmgr does. It runs in a helper process
    /// ("--cleaners-scan" and "--cleaners-purge"), never in the window: the cleaners are Windows' own DLLs, and a
    /// problem inside one must not take the window down. Output is one line per item, tab separated, UTF-8:
    ///   I  key  size  display  description  iconPath     a cleaner that has something to clean (scan)
    ///   P  key  freed|error                              result of a purge
    ///   D                                                finished
    /// </summary>
    internal static class WindowsCleaners
    {
        private const string VolumeCaches = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\VolumeCaches";
        private static readonly TimeSpan ScanTimeout = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan PurgeTimeout = TimeSpan.FromMinutes(15);

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
        private static extern int SHLoadIndirectString(string source, StringBuilder output, int length, IntPtr reserved);

        public static string Volume
        {
            get { return (Environment.GetEnvironmentVariable("SystemDrive") ?? "C:") + "\\"; }
        }

        public static int RunScan(TextWriter output)
        {
            foreach (string key in Keys())
            {
                string line = null;
                if (!RunWithTimeout(delegate { line = Scan(key); }, ScanTimeout)) line = null; // stuck: skipped
                if (line != null) output.WriteLine(line);
                output.Flush();
            }
            output.WriteLine("D");
            output.Flush();
            return 0;
        }

        public static int RunPurge(IEnumerable<string> keys, TextWriter output)
        {
            foreach (string key in keys)
            {
                string result = "error";
                if (!RunWithTimeout(delegate { result = Purge(key); }, PurgeTimeout)) result = "error timeout";
                output.WriteLine("P\t" + key + "\t" + result);
                output.Flush();
            }
            output.WriteLine("D");
            output.Flush();
            return 0;
        }

        private static List<string> Keys()
        {
            var list = new List<string>();
            try
            {
                using (RegistryKey root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey caches = root.OpenSubKey(VolumeCaches))
                {
                    if (caches != null) list.AddRange(caches.GetSubKeyNames());
                }
            }
            catch (Exception ex)
            {
                Log.Error("List Windows cleaners", ex);
            }
            return list;
        }

        /// <summary>Every call into a cleaner runs on its own apartment thread and is abandoned if it hangs.</summary>
        private static bool RunWithTimeout(ThreadStart work, TimeSpan timeout)
        {
            var thread = new Thread(work) { IsBackground = true };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            return thread.Join(timeout);
        }

        private sealed class Handler
        {
            public IEmptyVolumeCache V1;
            public string Display = "", Description = "";
        }

        private static Handler Open(RegistryKey key, string name)
        {
            string clsid = key.GetValue(null) as string;
            if (string.IsNullOrEmpty(clsid)) return null;
            object obj = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid(clsid)));
            var v1 = obj as IEmptyVolumeCache;
            if (v1 == null) return null;
            var h = new Handler { V1 = v1 };
            string display = null, description = null, button = null;
            uint flags = 0;
            IntPtr hk = key.Handle.DangerousGetHandle();
            var v2 = obj as IEmptyVolumeCache2;
            int hr = v2 != null
                ? v2.InitializeEx(hk, Volume, name, out display, out description, out button, ref flags)
                : v1.Initialize(hk, Volume, out display, out description, ref flags);
            if (hr != 0) return null; // S_FALSE: nothing to clean here (as Disk Cleanup hides it); anything else: not usable
            h.Display = display ?? "";
            h.Description = description ?? "";
            return h;
        }

        private static string Resolve(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            if (value[0] != '@') return value;
            var sb = new StringBuilder(512);
            return SHLoadIndirectString(value, sb, sb.Capacity, IntPtr.Zero) == 0 ? sb.ToString() : "";
        }

        private static string Scan(string name)
        {
            try
            {
                using (RegistryKey root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey key = root.OpenSubKey(VolumeCaches + "\\" + name))
                {
                    if (key == null) return null;
                    Handler h = Open(key, name);
                    if (h == null) return null;
                    try
                    {
                        ulong space;
                        if (h.V1.GetSpaceUsed(out space, new CleanerCallback()) != 0) return null;
                        string display = Resolve(key.GetValue("Display") as string);
                        if (display.Length == 0) display = h.Display;
                        string description = Resolve(key.GetValue("Description") as string);
                        if (description.Length == 0) description = h.Description;
                        string icon = key.GetValue("IconPath") as string ?? "";
                        return "I\t" + name + "\t" + space + "\t" + Clean(display.Length == 0 ? name : display) + "\t" + Clean(description) + "\t" + Clean(icon);
                    }
                    finally
                    {
                        uint flags;
                        h.V1.Deactivate(out flags);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("Scan Windows cleaner " + name, ex);
                return null;
            }
        }

        /// <summary>Like Disk Cleanup: Initialize, GetSpaceUsed (some cleaners collect their files there), Purge, Deactivate.</summary>
        private static string Purge(string name)
        {
            try
            {
                using (RegistryKey root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey key = root.OpenSubKey(VolumeCaches + "\\" + name))
                {
                    if (key == null) return "error not found";
                    Handler h = Open(key, name);
                    if (h == null) return "error nothing to clean";
                    var callback = new CleanerCallback();
                    try
                    {
                        ulong space;
                        int hr = h.V1.GetSpaceUsed(out space, callback);
                        if (hr != 0) return "error 0x" + hr.ToString("x");
                        hr = h.V1.Purge(space, callback);
                        if (hr != 0) return "error 0x" + hr.ToString("x");
                        return (callback.Freed > 0 ? callback.Freed : space).ToString();
                    }
                    finally
                    {
                        uint flags;
                        h.V1.Deactivate(out flags);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("Purge Windows cleaner " + name, ex);
                return "error " + ex.GetType().Name;
            }
        }

        private static string Clean(string s)
        {
            return (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
        }
    }
}
