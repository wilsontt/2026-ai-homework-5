using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SysMonitor.Native;

namespace SysMonitor;

/// <summary>
/// 讀取一個含萬用字元的 PDH 計數器；系統沒有該計數器時回傳 null。非執行緒安全。
/// 百分比類計數器需要兩次收集（needsTwoSamples）。
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed unsafe class PdhCounter(string path, bool needsTwoSamples) : IDisposable
{
    /// <summary>Windows 10 1709 起才有，Server 2016 上讀不到。</summary>
    public const string GpuEngine = @"\GPU Engine(*)\Utilization Percentage";
    /// <summary>主機板熱區溫度（克耳文）。</summary>
    public const string ThermalZone = @"\Thermal Zone Information(*)\Temperature";
    private const uint MaximumBytes = 16 * 1024 * 1024;
    private const uint ValidData = 0, NewData = 1;

    private nint _query, _counter;
    private bool _unavailable, _primed;

    public IReadOnlyList<(string Instance, double Value)>? Read()
    {
        if (!Open() || PerformanceApi.PdhCollectQueryData(_query) != 0) return null;
        if (needsTwoSamples && !_primed)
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
            && PerformanceApi.PdhAddEnglishCounterW(_query, path, 0, out _counter) == 0) return true;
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
