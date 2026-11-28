using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SysMonitor.Native;

namespace SysMonitor;

/// <summary>
/// `\GPU Engine(*)\Utilization Percentage`。Windows 10 1709 起才有，Server 2016 上回傳 null。
/// 百分比需要兩次收集；非執行緒安全。
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed unsafe class GpuCounter : IDisposable
{
    private const string Path = @"\GPU Engine(*)\Utilization Percentage";
    private const uint MaximumBytes = 16 * 1024 * 1024;
    private const uint ValidData = 0, NewData = 1;

    private nint _query, _counter;
    private bool _unavailable, _primed;

    public IReadOnlyList<(string Instance, double Value)>? Read()
    {
        if (!Open() || PerformanceApi.PdhCollectQueryData(_query) != 0) return null;
        if (!_primed)
        {
            _primed = true;
            return null;
        }
        uint size = 0;
        if (PerformanceApi.PdhGetFormattedCounterArrayW(_counter, PerformanceApi.PdhFormatDouble, ref size,
                out var count, null) != PerformanceApi.PdhMoreData || size is 0 or > MaximumBytes) return null;
        var buffer = new byte[size];
        fixed (byte* pointer = buffer)
        {
            if (PerformanceApi.PdhGetFormattedCounterArrayW(_counter, PerformanceApi.PdhFormatDouble, ref size,
                    out count, pointer) != 0) return null;
            if (count > size / sizeof(PerformanceApi.CounterItem)) return null;
            var items = (PerformanceApi.CounterItem*)pointer;
            var result = new List<(string, double)>((int)count);
            for (var i = 0; i < count; i++)
            {
                if (items[i].Status is not (ValidData or NewData)) continue;
                if (Marshal.PtrToStringUni(items[i].Name) is { } name) result.Add((name, items[i].Value));
            }
            return result;
        }
    }

    private bool Open()
    {
        if (_unavailable) return false;
        if (_query != 0) return true;
        if (PerformanceApi.PdhOpenQueryW(0, 0, out _query) == 0
            && PerformanceApi.PdhAddEnglishCounterW(_query, Path, 0, out _counter) == 0) return true;
        Dispose();
        _unavailable = true;
        return false;
    }

    public void Dispose()
    {
        if (_query != 0) _ = PerformanceApi.PdhCloseQuery(_query);
        (_query, _counter, _primed) = (0, 0, false);
    }
}
