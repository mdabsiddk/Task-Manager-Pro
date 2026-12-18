using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace TaskManagerPro
{
    /// <summary>
    /// The few switches that make Windows lighter, done the way Windows' own Settings app does them. Nothing here
    /// is a registry "tweak" of unknown effect: each one is a documented setting that the user can turn back.
    ///   power plan            powercfg /list, powercfg /setactive (the tool Windows ships)
    ///   transparency effects  HKCU\...\Themes\Personalize\EnableTransparency (Settings > Personalization > Colors)
    ///   animation effects     SystemParametersInfo SPI_GETCLIENTAREAANIMATION / SPI_SETCLIENTAREAANIMATION
    ///   hibernation file      powercfg /hibernate off (frees hiberfil.sys; needs administrator rights)
    /// </summary>
    internal static class WindowsTuning
    {
        private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        private const uint SPI_GETCLIENTAREAANIMATION = 0x1042, SPI_SETCLIENTAREAANIMATION = 0x1043;
        private const uint SPIF_UPDATEINIFILE = 1, SPIF_SENDCHANGE = 2;
        private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);
        private const uint WM_SETTINGCHANGE = 0x1A;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SystemParametersInfo(uint action, uint param, ref bool value, uint flags);
        [DllImport("user32.dll", SetLastError = true, EntryPoint = "SystemParametersInfoW")]
        private static extern bool SystemParametersInfoSet(uint action, uint param, IntPtr value, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, string lParam, uint flags, uint timeout, out IntPtr result);

        // ---------------- power plan ----------------

        private static readonly Regex PlanLine = new Regex(@"([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})\s+\((.+?)\)\s*(\*)?", RegexOptions.Compiled);

        /// <summary>The power plans of this PC (guid, name) and the active one's guid.</summary>
        public static List<KeyValuePair<string, string>> PowerPlans(out string active)
        {
            active = "";
            var list = new List<KeyValuePair<string, string>>();
            string output = Run("powercfg.exe", "/list", false);
            foreach (string line in output.Split('\n'))
            {
                Match m = PlanLine.Match(line);
                if (!m.Success) continue;
                list.Add(new KeyValuePair<string, string>(m.Groups[1].Value.ToLowerInvariant(), m.Groups[2].Value));
                if (m.Groups[3].Success) active = m.Groups[1].Value.ToLowerInvariant();
            }
            return list;
        }

        public static void SetPowerPlan(string guid)
        {
            Run("powercfg.exe", "/setactive " + guid, false);
        }

        // ---------------- visual effects ----------------

        public static bool Transparency
        {
            get
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(PersonalizeKey))
                {
                    object v = k == null ? null : k.GetValue("EnableTransparency");
                    return !(v is int) || (int)v != 0;
                }
            }
            set
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(PersonalizeKey)) k.SetValue("EnableTransparency", value ? 1 : 0, RegistryValueKind.DWord);
                // Tell the other windows, as Windows Settings does. On another thread: with a busy or hung window around
                // the broadcast can take seconds, and this window must not freeze meanwhile.
                System.Threading.ThreadPool.QueueUserWorkItem(delegate
                {
                    IntPtr result;
                    SendMessageTimeout(HWND_BROADCAST, WM_SETTINGCHANGE, IntPtr.Zero, "ImmersiveColorSet", 2 /* SMTO_ABORTIFHUNG */, 1000, out result);
                });
            }
        }

        public static bool Animations
        {
            get
            {
                bool on = true;
                SystemParametersInfo(SPI_GETCLIENTAREAANIMATION, 0, ref on, 0);
                return on;
            }
            set
            {
                // SPIF_SENDCHANGE broadcasts to every window and waits, so it runs on one worker thread, never on the UI
                // thread. Only the latest wish counts: quick clicks can't overtake each other.
                lock (animLock)
                {
                    animWanted = value;
                    if (animWorker) return;
                    animWorker = true;
                }
                System.Threading.ThreadPool.QueueUserWorkItem(delegate
                {
                    while (true)
                    {
                        bool want;
                        lock (animLock) want = animWanted;
                        SystemParametersInfoSet(SPI_SETCLIENTAREAANIMATION, 0, new IntPtr(want ? 1 : 0), SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
                        lock (animLock)
                        {
                            if (animWanted == want) { animWorker = false; return; }
                        }
                    }
                });
            }
        }

        private static readonly object animLock = new object();
        private static bool animWanted, animWorker;

        // ---------------- hibernation ----------------

        /// <summary>Size of hiberfil.sys in bytes, 0 if hibernation is off.</summary>
        public static long HibernationFileBytes()
        {
            try
            {
                string path = Path.Combine(Environment.GetEnvironmentVariable("SystemDrive") ?? "C:", "hiberfil.sys") ;
                if (!path.Contains("\\")) path = path.Insert(2, "\\");
                var fi = new FileInfo(path);
                return fi.Exists ? fi.Length : 0;
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>Turns hibernation off (also removes Fast Startup). Windows asks for administrator rights.</summary>
        public static bool TurnOffHibernation()
        {
            try
            {
                var psi = new ProcessStartInfo("powercfg.exe", "/hibernate off") { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
                using (Process p = Process.Start(psi))
                {
                    p.WaitForExit(15000);
                    return p.HasExited && p.ExitCode == 0;
                }
            }
            catch
            {
                return false; // the user declined the prompt, or Windows refused
            }
        }

        private static string Run(string exe, string args, bool wait)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
                using (Process p = Process.Start(psi))
                {
                    string output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(10000);
                    return output;
                }
            }
            catch (Exception ex)
            {
                Log.Error("Run " + exe, ex);
                return "";
            }
        }
    }
}
