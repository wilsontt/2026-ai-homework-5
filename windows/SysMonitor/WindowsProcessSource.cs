using SysMonitor.Core;
using SysMonitor.Native;

namespace SysMonitor;

/// <summary>排行用的行程、GPU 與 TCP 資料，不需系統管理員權限；任一呼叫失敗回傳 null。非執行緒安全。</summary>
internal sealed unsafe class WindowsProcessSource : IProcessSource, IDisposable
{
    private const int Attempts = 4;
    private const uint MaximumBytes = 64 * 1024 * 1024;
    private const uint Headroom = 64 * 1024;

    private readonly PdhCounter _gpu = new(PdhCounter.GpuEngine, needsTwoSamples: true);
    private uint _processBytes = 1024 * 1024;

    public IReadOnlyList<RawProcess>? Processes()
    {
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            var buffer = new byte[_processBytes];
            fixed (byte* pointer = buffer)
            {
                var status = PerformanceApi.NtQuerySystemInformation(
                    PerformanceApi.SystemProcessInformation, pointer, _processBytes, out var needed);
                if (status == 0)
                {
                    var length = needed is > 0 && needed <= buffer.Length ? (int)needed : buffer.Length;
                    return TopParsing.Processes(buffer.AsSpan(0, length), (ulong)pointer);
                }
                if (status != PerformanceApi.StatusInfoLengthMismatch) return null;
                // 兩次呼叫之間行程可能增加，多留一些空間
                var next = Math.Max(needed, _processBytes) + Headroom;
                if (next > MaximumBytes) return null;
                _processBytes = next;
            }
        }
        return null;
    }

    public IReadOnlyList<(string Instance, double Value)>? GpuCounters() => _gpu.Read();

    public IReadOnlyDictionary<int, int>? TcpConnections()
    {
        var v4 = Owners(PerformanceApi.AddressFamilyIPv4, ipv6: false);
        var v6 = Owners(PerformanceApi.AddressFamilyIPv6, ipv6: true);
        if (v4 is null && v6 is null) return null;
        return (v4 ?? []).Concat(v6 ?? []).GroupBy(pid => pid).ToDictionary(g => g.Key, g => g.Count());
    }

    private static IReadOnlyList<int>? Owners(int family, bool ipv6)
    {
        uint size = 0;
        var status = PerformanceApi.GetExtendedTcpTable(null, ref size, false, family,
            PerformanceApi.TcpTableOwnerPidAll, 0);
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            if (status != PerformanceApi.ErrorInsufficientBuffer || size is 0 or > MaximumBytes) return null;
            size += Headroom;
            var buffer = new byte[size];
            fixed (byte* pointer = buffer)
            {
                status = PerformanceApi.GetExtendedTcpTable(pointer, ref size, false, family,
                    PerformanceApi.TcpTableOwnerPidAll, 0);
            }
            if (status == 0) return TopParsing.TcpOwners(buffer, ipv6);
        }
        return null;
    }

    public void Dispose() => _gpu.Dispose();
}
