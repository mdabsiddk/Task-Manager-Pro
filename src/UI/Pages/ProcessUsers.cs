using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace TaskManagerPro
{
    /// <summary>
    /// The account a process runs as, read the way Windows does it: the process token's user SID, looked up
    /// with LookupAccountSid. Cached per process (PID + start time), so each process is asked once.
    /// A process that can't be opened (protected system processes) is shown as SYSTEM.
    /// </summary>
    internal static class ProcessUsers
    {
        private static readonly Dictionary<long, string> cache = new Dictionary<long, string>();

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool GetTokenInformation(IntPtr token, int infoClass, IntPtr info, int length, out int returned);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool LookupAccountSid(string system, IntPtr sid, StringBuilder name, ref int nameLength, StringBuilder domain, ref int domainLength, out int use);

        public static string Of(ProcInfo p)
        {
            long key = ((long)p.Pid << 40) ^ p.CreateTime;
            string name;
            lock (cache)
            {
                if (cache.TryGetValue(key, out name)) return name;
            }
            name = Lookup(p);
            lock (cache)
            {
                if (cache.Count > 4096) cache.Clear();
                cache[key] = name;
            }
            return name;
        }

        private static string Lookup(ProcInfo p)
        {
            if (p.Pid <= 4) return "SYSTEM";
            IntPtr process = NativeMethods.OpenProcessVerified(p.Pid, p.CreateTime, 0);
            if (process == IntPtr.Zero) return "SYSTEM";
            try
            {
                IntPtr token;
                if (!OpenProcessToken(process, 0x0008 /* TOKEN_QUERY */, out token)) return "SYSTEM";
                try
                {
                    int needed;
                    GetTokenInformation(token, 1 /* TokenUser */, IntPtr.Zero, 0, out needed);
                    if (needed <= 0) return "";
                    IntPtr buffer = Marshal.AllocHGlobal(needed);
                    try
                    {
                        if (!GetTokenInformation(token, 1, buffer, needed, out needed)) return "";
                        IntPtr sid = Marshal.ReadIntPtr(buffer); // TOKEN_USER.User.Sid
                        var user = new StringBuilder(256);
                        var domain = new StringBuilder(256);
                        int userLength = user.Capacity, domainLength = domain.Capacity, use;
                        if (!LookupAccountSid(null, sid, user, ref userLength, domain, ref domainLength, out use)) return "";
                        return user.ToString();
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(buffer);
                    }
                }
                finally
                {
                    NativeMethods.CloseHandle(token);
                }
            }
            finally
            {
                NativeMethods.CloseHandle(process);
            }
        }
    }
}
