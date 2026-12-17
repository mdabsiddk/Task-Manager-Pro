using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace TaskManagerPro
{
    /// <summary>
    /// What the Performance page shows, read with the same Windows APIs the Windows Task Manager relies on:
    /// GetSystemTimes (CPU), GetPerformanceInfo (memory, handles, threads), CallNtPowerInformation (current clock
    /// speed), the disk driver's counters (see DiskMonitor), the network interface statistics, and the PDH
    /// "GPU Engine" / "GPU Adapter Memory" counters (GPU). Everything is created when the page opens and released
    /// when it closes, so nothing runs while the page is hidden.
    /// </summary>
    internal sealed class SystemMetrics : IDisposable
    {
        // ---- CPU ----
        public double CpuPercent;
        public int CurrentMhz, BaseMhz, LogicalProcessors, Cores;
        public string CpuName = "";

        // ---- memory ----
        public double MemoryPercent;
        public long TotalPhys, AvailPhys, CommitTotal, CommitLimit, Cached, PagedPool, NonPagedPool;

        // ---- system counts ----
        public int Processes, Threads, Handles;
        public TimeSpan UpTime;

        // ---- disk ----
        public double DiskActive, DiskRead, DiskWrite, DiskResponseMs;

        // ---- network ----
        public string NetName = "", NetIPv4 = "", NetType = "";
        public double NetSend, NetReceive, NetSpeed; // bits per second

        // ---- GPU ----
        public bool GpuAvailable;
        public string GpuName = "";
        public double GpuPercent;
        public long GpuDedicatedUsed, GpuSharedUsed;

        private readonly DiskMonitor disk = new DiskMonitor();
        private readonly Dictionary<string, long[]> netPrevious = new Dictionary<string, long[]>();
        private long lastIdle, lastKernel, lastUser;
        private long lastTicks;
        private readonly Gpu gpu = new Gpu();

        public SystemMetrics()
        {
            LogicalProcessors = Environment.ProcessorCount;
            ReadCpuIdentity();
            GpuAvailable = gpu.Open();
            if (GpuAvailable) GpuName = ReadGpuName();
        }

        // =====================================================================

        [StructLayout(LayoutKind.Sequential)]
        private struct PERFORMANCE_INFORMATION
        {
            public int cb;
            public UIntPtr CommitTotal, CommitLimit, CommitPeak, PhysicalTotal, PhysicalAvailable, SystemCache, KernelTotal, KernelPaged, KernelNonpaged, PageSize;
            public int HandleCount, ProcessCount, ThreadCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESSOR_POWER_INFORMATION
        {
            public uint Number, MaxMhz, CurrentMhz, MhzLimit, MaxIdleState, CurrentIdleState;
        }

        [DllImport("psapi.dll")]
        private static extern bool GetPerformanceInfo(out PERFORMANCE_INFORMATION info, int size);
        [DllImport("kernel32.dll")]
        private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        [DllImport("kernel32.dll")]
        private static extern ulong GetTickCount64();
        [DllImport("powrprof.dll")]
        private static extern uint CallNtPowerInformation(int level, IntPtr input, int inputSize, IntPtr output, int outputSize);

        private void ReadCpuIdentity()
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                {
                    if (k != null)
                    {
                        CpuName = Convert.ToString(k.GetValue("ProcessorNameString")).Trim();
                        BaseMhz = Convert.ToInt32(k.GetValue("~MHz"));
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("CPU name", ex);
            }
            Cores = LogicalProcessors;
            try
            {
                // GetLogicalProcessorInformation: one RelationProcessorCore entry per physical core.
                uint length = 0;
                GetLogicalProcessorInformation(IntPtr.Zero, ref length);
                if (length > 0)
                {
                    IntPtr buffer = Marshal.AllocHGlobal((int)length);
                    try
                    {
                        if (GetLogicalProcessorInformation(buffer, ref length))
                        {
                            int entry = IntPtr.Size == 8 ? 32 : 24, cores = 0;
                            for (int offset = 0; offset + entry <= length; offset += entry)
                            {
                                if (Marshal.ReadInt32(buffer, offset + IntPtr.Size) == 0 /* RelationProcessorCore */) cores++;
                            }
                            if (cores > 0) Cores = cores;
                        }
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(buffer);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("Core count", ex);
            }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetLogicalProcessorInformation(IntPtr buffer, ref uint length);

        private string ReadGpuName()
        {
            try
            {
                using (RegistryKey cls = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                {
                    if (cls == null) return "";
                    foreach (string sub in cls.GetSubKeyNames())
                    {
                        using (RegistryKey k = cls.OpenSubKey(sub))
                        {
                            string name = k == null ? null : k.GetValue("DriverDesc") as string;
                            if (!string.IsNullOrEmpty(name) && !name.StartsWith("Microsoft Basic", StringComparison.OrdinalIgnoreCase)) return name;
                        }
                    }
                }
            }
            catch
            {
                // not readable
            }
            return "";
        }

        // =====================================================================

        /// <summary>Reads everything once. Rates (CPU, disk, network, GPU) need two reads: call it once a second.</summary>
        public void Update()
        {
            long ticks = Environment.TickCount;
            double seconds = lastTicks == 0 ? 0 : Math.Max(0.1, (ticks - lastTicks) / 1000.0);
            lastTicks = ticks;

            long idle, kernel, user;
            if (GetSystemTimes(out idle, out kernel, out user))
            {
                long total = (kernel - lastKernel) + (user - lastUser); // kernel time includes idle
                if (lastKernel != 0 && total > 0) CpuPercent = Math.Max(0, Math.Min(100, 100.0 * (total - (idle - lastIdle)) / total));
                lastIdle = idle; lastKernel = kernel; lastUser = user;
            }
            ReadClock();
            ReadPerformanceInfo();
            UpTime = TimeSpan.FromMilliseconds(GetTickCount64());

            DiskActive = disk.ActivePercent();
            DiskRead = disk.ReadBytesPerSec;
            DiskWrite = disk.WriteBytesPerSec;
            DiskResponseMs = disk.ResponseMs;

            ReadNetwork(seconds);
            if (GpuAvailable) gpu.Read(out GpuPercent, out GpuDedicatedUsed, out GpuSharedUsed);
        }

        private void ReadClock()
        {
            try
            {
                int count = Math.Max(1, LogicalProcessors);
                int size = Marshal.SizeOf(typeof(PROCESSOR_POWER_INFORMATION));
                IntPtr buffer = Marshal.AllocHGlobal(size * count);
                try
                {
                    if (CallNtPowerInformation(11 /* ProcessorInformation */, IntPtr.Zero, 0, buffer, size * count) == 0)
                    {
                        long sum = 0;
                        for (int i = 0; i < count; i++)
                        {
                            var p = (PROCESSOR_POWER_INFORMATION)Marshal.PtrToStructure(new IntPtr(buffer.ToInt64() + (long)i * size), typeof(PROCESSOR_POWER_INFORMATION));
                            sum += p.CurrentMhz;
                        }
                        CurrentMhz = (int)(sum / count);
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
            catch (Exception ex)
            {
                Log.Error("CPU clock", ex);
            }
        }

        private void ReadPerformanceInfo()
        {
            PERFORMANCE_INFORMATION pi;
            if (!GetPerformanceInfo(out pi, Marshal.SizeOf(typeof(PERFORMANCE_INFORMATION)))) return;
            long page = (long)pi.PageSize.ToUInt64();
            TotalPhys = (long)pi.PhysicalTotal.ToUInt64() * page;
            AvailPhys = (long)pi.PhysicalAvailable.ToUInt64() * page;
            CommitTotal = (long)pi.CommitTotal.ToUInt64() * page;
            CommitLimit = (long)pi.CommitLimit.ToUInt64() * page;
            Cached = (long)pi.SystemCache.ToUInt64() * page;
            PagedPool = (long)pi.KernelPaged.ToUInt64() * page;
            NonPagedPool = (long)pi.KernelNonpaged.ToUInt64() * page;
            Processes = pi.ProcessCount;
            Threads = pi.ThreadCount;
            Handles = pi.HandleCount;
            MemoryPercent = TotalPhys > 0 ? 100.0 * (TotalPhys - AvailPhys) / TotalPhys : 0;
        }

        private void ReadNetwork(double seconds)
        {
            try
            {
                NetworkInterface best = null;
                double bestRate = -1, bestSend = 0, bestReceive = 0;
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback
                        || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    IPInterfaceStatistics st = ni.GetIPStatistics();
                    long[] last;
                    double send = 0, receive = 0;
                    if (seconds > 0 && netPrevious.TryGetValue(ni.Id, out last))
                    {
                        send = Math.Max(0, st.BytesSent - last[0]) * 8.0 / seconds;
                        receive = Math.Max(0, st.BytesReceived - last[1]) * 8.0 / seconds;
                    }
                    netPrevious[ni.Id] = new[] { st.BytesSent, st.BytesReceived };
                    // The adapter that carries the traffic; with none busy, the first one with a link speed.
                    double rate = send + receive + (ni.Speed > 0 ? 0.5 : 0);
                    if (rate > bestRate)
                    {
                        best = ni; bestRate = rate; bestSend = send; bestReceive = receive;
                    }
                }
                if (best == null) return;
                NetName = best.Name;
                NetType = best.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi" : best.NetworkInterfaceType == NetworkInterfaceType.Ethernet ? "Ethernet" : best.NetworkInterfaceType.ToString();
                NetSpeed = best.Speed;
                NetSend = bestSend;
                NetReceive = bestReceive;
                NetIPv4 = "";
                foreach (UnicastIPAddressInformation ip in best.GetIPProperties().UnicastAddresses)
                {
                    if (ip.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork) { NetIPv4 = ip.Address.ToString(); break; }
                }
            }
            catch (Exception ex)
            {
                Log.Error("Network statistics", ex);
            }
        }

        public void Dispose()
        {
            disk.Dispose();
            gpu.Dispose();
        }

        // =====================================================================

        /// <summary>The PDH counters Windows uses for the GPU numbers: busiest engine, and dedicated / shared memory in use.</summary>
        private sealed class Gpu : IDisposable
        {
            private const uint PDH_FMT_DOUBLE = 0x200, PDH_FMT_LARGE = 0x400;
            private const uint PDH_MORE_DATA = 0x800007D2;
            private IntPtr query, engines, dedicated, shared;
            private bool open;

            [StructLayout(LayoutKind.Sequential)]
            private struct PDH_FMT_COUNTERVALUE
            {
                public uint CStatus;
                public double Value;
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct PDH_FMT_COUNTERVALUE_ITEM
            {
                public IntPtr Name;
                public PDH_FMT_COUNTERVALUE Value;
            }

            [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
            private static extern uint PdhOpenQuery(string source, IntPtr user, out IntPtr query);
            [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
            private static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr user, out IntPtr counter);
            [DllImport("pdh.dll")]
            private static extern uint PdhCollectQueryData(IntPtr query);
            [DllImport("pdh.dll")]
            private static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint bufferSize, out uint count, IntPtr buffer);
            [DllImport("pdh.dll")]
            private static extern uint PdhCloseQuery(IntPtr query);

            public bool Open()
            {
                try
                {
                    if (PdhOpenQuery(null, IntPtr.Zero, out query) != 0) return false;
                    if (PdhAddEnglishCounter(query, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out engines) != 0) { Dispose(); return false; }
                    PdhAddEnglishCounter(query, @"\GPU Adapter Memory(*)\Dedicated Usage", IntPtr.Zero, out dedicated);
                    PdhAddEnglishCounter(query, @"\GPU Adapter Memory(*)\Shared Usage", IntPtr.Zero, out shared);
                    PdhCollectQueryData(query);
                    open = true;
                    return true;
                }
                catch (Exception ex)
                {
                    Log.Error("GPU counters", ex);
                    return false;
                }
            }

            public void Read(out double percent, out long dedicatedUsed, out long sharedUsed)
            {
                percent = 0;
                dedicatedUsed = sharedUsed = 0;
                if (!open) return;
                try
                {
                    if (PdhCollectQueryData(query) != 0) return;
                    // Like Task Manager: add up each engine type over all processes, and show the busiest type.
                    var perType = new Dictionary<string, double>();
                    foreach (KeyValuePair<string, double> kv in Items(engines))
                    {
                        int at = kv.Key.IndexOf("engtype_", StringComparison.Ordinal);
                        string type = at >= 0 ? kv.Key.Substring(at + 8) : kv.Key;
                        double sum;
                        perType.TryGetValue(type, out sum);
                        perType[type] = sum + kv.Value;
                    }
                    foreach (double v in perType.Values) percent = Math.Max(percent, v);
                    percent = Math.Min(100, percent);
                    foreach (KeyValuePair<string, double> kv in Items(dedicated)) dedicatedUsed += (long)kv.Value;
                    foreach (KeyValuePair<string, double> kv in Items(shared)) sharedUsed += (long)kv.Value;
                }
                catch (Exception ex)
                {
                    Log.Error("GPU read", ex);
                }
            }

            private static IEnumerable<KeyValuePair<string, double>> Items(IntPtr counter)
            {
                var result = new List<KeyValuePair<string, double>>();
                if (counter == IntPtr.Zero) return result;
                uint size = 0, count;
                if (PdhGetFormattedCounterArray(counter, PDH_FMT_DOUBLE, ref size, out count, IntPtr.Zero) != PDH_MORE_DATA || size == 0) return result;
                IntPtr buffer = Marshal.AllocHGlobal((int)size);
                try
                {
                    if (PdhGetFormattedCounterArray(counter, PDH_FMT_DOUBLE, ref size, out count, buffer) != 0) return result;
                    int item = Marshal.SizeOf(typeof(PDH_FMT_COUNTERVALUE_ITEM));
                    for (int i = 0; i < count; i++)
                    {
                        var it = (PDH_FMT_COUNTERVALUE_ITEM)Marshal.PtrToStructure(new IntPtr(buffer.ToInt64() + (long)i * item), typeof(PDH_FMT_COUNTERVALUE_ITEM));
                        if (it.Value.CStatus == 0 || it.Value.CStatus == 0x00000000) result.Add(new KeyValuePair<string, double>(Marshal.PtrToStringUni(it.Name) ?? "", it.Value.Value));
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
                return result;
            }

            public void Dispose()
            {
                if (query != IntPtr.Zero) PdhCloseQuery(query);
                query = IntPtr.Zero;
                open = false;
            }
        }
    }
}
