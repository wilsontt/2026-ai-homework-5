using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace SysMonitor.Web.Services;

public sealed record CpuMetrics(
    double UsagePercent,
    double UserPercent,
    double SystemPercent,
    int CoreCount);

public sealed record MemoryMetrics(
    double UsagePercent,
    ulong UsedBytes,
    ulong TotalBytes,
    ulong FreeBytes);

public sealed record DiskMetrics(
    double UsagePercent,
    ulong UsedBytes,
    ulong TotalBytes,
    ulong FreeBytes,
    string DriveName,
    string[] AvailableDrives);

public sealed record NetworkMetrics(
    double UsagePercent,
    double DownloadBytesPerSec,
    double UploadBytesPerSec,
    double TotalBytesPerSec,
    string InterfaceName,
    double ScaleMbps);

public sealed record SystemSnapshot(
    CpuMetrics Cpu,
    MemoryMetrics Memory,
    DiskMetrics Disk,
    NetworkMetrics Network,
    string Hostname,
    string OsDescription,
    DateTimeOffset Timestamp);

public sealed class SystemMetricsService
{
    private readonly object _lock = new();
    private ulong _prevIdle;
    private ulong _prevKernel;
    private ulong _prevUser;
    private bool _hasPrevWinCpu;

    private DateTimeOffset _prevFallbackCpuTime;
    private TimeSpan _prevProcessCpuTime;

    private long _prevRxBytes;
    private long _prevTxBytes;
    private DateTimeOffset _prevNetTime;
    private bool _hasPrevNet;

    public SystemMetricsService()
    {
        // Prime initial delta counters
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            if (TryGetWindowsSystemTimes(out var idle, out var kernel, out var user))
            {
                _prevIdle = idle;
                _prevKernel = kernel;
                _prevUser = user;
                _hasPrevWinCpu = true;
            }
        }
        else
        {
            _prevFallbackCpuTime = DateTimeOffset.UtcNow;
            _prevProcessCpuTime = Process.GetCurrentProcess().TotalProcessorTime;
        }

        var (rx, tx, _) = ReadNetworkCounters();
        _prevRxBytes = rx;
        _prevTxBytes = tx;
        _prevNetTime = DateTimeOffset.UtcNow;
        _hasPrevNet = true;
    }

    public SystemSnapshot Collect(string? drive = null, double networkScaleMbps = 100.0)
    {
        lock (_lock)
        {
            var scale = networkScaleMbps > 0 ? networkScaleMbps : 100.0;
            return new SystemSnapshot(
                Cpu: CollectCpu(),
                Memory: CollectMemory(),
                Disk: CollectDisk(drive),
                Network: CollectNetwork(scale),
                Hostname: Environment.MachineName,
                OsDescription: RuntimeInformation.OSDescription,
                Timestamp: DateTimeOffset.UtcNow
            );
        }
    }

    private CpuMetrics CollectCpu()
    {
        int cores = Environment.ProcessorCount;

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows) &&
            TryGetWindowsSystemTimes(out var idle, out var kernel, out var user))
        {
            if (!_hasPrevWinCpu)
            {
                _prevIdle = idle;
                _prevKernel = kernel;
                _prevUser = user;
                _hasPrevWinCpu = true;
                return new CpuMetrics(0, 0, 0, cores);
            }

            ulong idleDiff = idle >= _prevIdle ? idle - _prevIdle : 0;
            ulong kernelDiff = kernel >= _prevKernel ? kernel - _prevKernel : 0;
            ulong userDiff = user >= _prevUser ? user - _prevUser : 0;

            _prevIdle = idle;
            _prevKernel = kernel;
            _prevUser = user;

            // On Windows, kernelTime includes idleTime
            ulong systemActive = kernelDiff >= idleDiff ? kernelDiff - idleDiff : 0;
            ulong total = kernelDiff + userDiff;

            if (total == 0)
            {
                return new CpuMetrics(0, 0, 0, cores);
            }

            double userPct = (double)userDiff / total * 100.0;
            double sysPct = (double)systemActive / total * 100.0;
            double usagePct = Math.Clamp(userPct + sysPct, 0.0, 100.0);

            return new CpuMetrics(
                Math.Round(usagePct, 1),
                Math.Round(userPct, 1),
                Math.Round(sysPct, 1),
                cores);
        }

        // Cross-platform fallback for non-Windows smoke testing
        var now = DateTimeOffset.UtcNow;
        var procTime = Process.GetCurrentProcess().TotalProcessorTime;
        var elapsedMs = Math.Max(1.0, (now - _prevFallbackCpuTime).TotalMilliseconds);
        var cpuDeltaMs = Math.Max(0.0, (procTime - _prevProcessCpuTime).TotalMilliseconds);
        _prevFallbackCpuTime = now;
        _prevProcessCpuTime = procTime;

        double fallbackPct = Math.Clamp(cpuDeltaMs / (elapsedMs * cores) * 100.0, 0.0, 100.0);
        return new CpuMetrics(Math.Round(fallbackPct, 1), Math.Round(fallbackPct, 1), 0, cores);
    }

    private MemoryMetrics CollectMemory()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows) &&
            TryGetWindowsMemoryStatus(out var total, out var avail))
        {
            ulong used = total >= avail ? total - avail : 0;
            double pct = total > 0 ? Math.Clamp((double)used / total * 100.0, 0.0, 100.0) : 0.0;
            return new MemoryMetrics(Math.Round(pct, 1), used, total, avail);
        }

        // Cross-platform fallback
        var gcInfo = GC.GetGCMemoryInfo();
        ulong totalMem = (ulong)Math.Max(1L, gcInfo.TotalAvailableMemoryBytes);
        ulong usedMem = (ulong)Math.Max(0L, gcInfo.MemoryLoadBytes);
        if (usedMem == 0)
        {
            usedMem = (ulong)Math.Max(0L, Process.GetCurrentProcess().WorkingSet64);
        }
        usedMem = Math.Min(totalMem, usedMem);
        ulong freeMem = totalMem - usedMem;
        double fallbackPct = Math.Clamp((double)usedMem / totalMem * 100.0, 0.0, 100.0);
        return new MemoryMetrics(Math.Round(fallbackPct, 1), usedMem, totalMem, freeMem);
    }

    private DiskMetrics CollectDisk(string? requestedDrive)
    {
        var readyDrives = DriveInfo.GetDrives()
            .Where(d => d.IsReady && (d.DriveType == DriveType.Fixed || d.Name == "/"))
            .ToArray();

        if (readyDrives.Length == 0)
        {
            readyDrives = DriveInfo.GetDrives().Where(d => d.IsReady).ToArray();
        }

        var availableNames = readyDrives.Select(d => d.Name).Distinct().ToArray();

        DriveInfo? selected = null;
        if (!string.IsNullOrWhiteSpace(requestedDrive))
        {
            selected = readyDrives.FirstOrDefault(d =>
                string.Equals(d.Name, requestedDrive, StringComparison.OrdinalIgnoreCase));
        }

        selected ??= readyDrives.FirstOrDefault(d =>
                         d.Name.StartsWith("C:", StringComparison.OrdinalIgnoreCase) || d.Name == "/")
                     ?? readyDrives.FirstOrDefault();

        if (selected is null)
        {
            return new DiskMetrics(0, 0, 1, 1, "N/A", Array.Empty<string>());
        }

        ulong total = (ulong)Math.Max(1L, selected.TotalSize);
        ulong free = (ulong)Math.Max(0L, selected.AvailableFreeSpace);
        ulong used = total >= free ? total - free : 0;
        double pct = Math.Clamp((double)used / total * 100.0, 0.0, 100.0);

        return new DiskMetrics(
            Math.Round(pct, 1),
            used,
            total,
            free,
            selected.Name,
            availableNames);
    }

    private NetworkMetrics CollectNetwork(double scaleMbps)
    {
        var now = DateTimeOffset.UtcNow;
        var (rx, tx, primaryName) = ReadNetworkCounters();

        if (!_hasPrevNet)
        {
            _prevRxBytes = rx;
            _prevTxBytes = tx;
            _prevNetTime = now;
            _hasPrevNet = true;
            return new NetworkMetrics(0, 0, 0, 0, primaryName, scaleMbps);
        }

        double elapsed = Math.Max(0.1, (now - _prevNetTime).TotalSeconds);
        long rxDiff = rx >= _prevRxBytes ? rx - _prevRxBytes : 0;
        long txDiff = tx >= _prevTxBytes ? tx - _prevTxBytes : 0;

        _prevRxBytes = rx;
        _prevTxBytes = tx;
        _prevNetTime = now;

        double downBps = rxDiff / elapsed;
        double upBps = txDiff / elapsed;
        double totalBps = downBps + upBps;

        double maxBytesPerSec = Math.Max(1.0, scaleMbps * 1_000_000.0 / 8.0);
        double pct = Math.Clamp(totalBps / maxBytesPerSec * 100.0, 0.0, 100.0);

        return new NetworkMetrics(
            Math.Round(pct, 1),
            Math.Round(downBps, 1),
            Math.Round(upBps, 1),
            Math.Round(totalBps, 1),
            primaryName,
            scaleMbps);
    }

    private static (long Rx, long Tx, string PrimaryName) ReadNetworkCounters()
    {
        long totalRx = 0;
        long totalTx = 0;
        string bestName = "Network";
        long bestTraffic = -1;

        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up)
                continue;
            if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                continue;

            try
            {
                var stats = nic.GetIPStatistics();
                long rx = Math.Max(0L, stats.BytesReceived);
                long tx = Math.Max(0L, stats.BytesSent);
                totalRx += rx;
                totalTx += tx;
                if (rx + tx > bestTraffic)
                {
                    bestTraffic = rx + tx;
                    bestName = nic.Name;
                }
            }
            catch
            {
                // Ignore transient adapter read failures
            }
        }

        return (totalRx, totalTx, bestName);
    }

    // MARK: - Windows Native Win32 P/Invoke (Zero external packages)
    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME
    {
        public uint dwLowDateTime;
        public uint dwHighDateTime;
        public ulong ToUInt64() => ((ulong)dwHighDateTime << 32) | dwLowDateTime;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(
        out FILETIME lpIdleTime,
        out FILETIME lpKernelTime,
        out FILETIME lpUserTime);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    private static bool TryGetWindowsSystemTimes(out ulong idle, out ulong kernel, out ulong user)
    {
        if (GetSystemTimes(out var i, out var k, out var u))
        {
            idle = i.ToUInt64();
            kernel = k.ToUInt64();
            user = u.ToUInt64();
            return true;
        }
        idle = kernel = user = 0;
        return false;
    }

    private static bool TryGetWindowsMemoryStatus(out ulong totalBytes, out ulong availBytes)
    {
        var status = new MEMORYSTATUSEX
        {
            dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>()
        };
        if (GlobalMemoryStatusEx(ref status))
        {
            totalBytes = status.ullTotalPhys;
            availBytes = status.ullAvailPhys;
            return true;
        }
        totalBytes = availBytes = 0;
        return false;
    }
}
