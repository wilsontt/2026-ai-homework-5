namespace SysMonitor.Core;

/// <summary>顯示卡名稱、電池與溫度的原始值換算（純函式）。</summary>
public static class Sensors
{
    /// <summary>低於或高於此範圍的讀數多半是停用的感測器。</summary>
    private const double MinimumCelsius = 10, MaximumCelsius = 130;
    private const double KelvinOffset = 273.15;

    private static readonly Dictionary<Guid, string> PowerModes = new()
    {
        [new Guid("381b4222-f694-41f0-9685-ff5bb260df2e")] = "automatic",
        [new Guid("a1841308-3541-4fab-bc81-f87556f1d40a")] = "low",
        [new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c")] = "high",
    };

    /// <summary>實體（PCI）介面卡優先；沒有時（虛擬機）全部列出。</summary>
    public static string? GpuName(IEnumerable<DisplayAdapter> adapters)
    {
        var all = adapters.Where(a => !string.IsNullOrWhiteSpace(a.Name)).ToList();
        var physical = all.Where(a => a.DeviceId?.StartsWith(@"pci\", StringComparison.OrdinalIgnoreCase) == true)
                          .ToList();
        var names = (physical.Count > 0 ? physical : all).Select(a => a.Name.Trim()).Distinct().ToList();
        return names.Count > 0 ? string.Join("／", names) : null;
    }

    public static BatteryInfo Battery(PowerStatus? status, IReadOnlyList<BatteryCapacity> batteries, Guid? scheme)
    {
        if (status?.Present is not { } present) return BatteryInfo.Unavailable;
        if (!present) return new BatteryInfo(false, null, null, null, null, null);

        var known = batteries.Where(b => IsKnown(b.Design) && IsKnown(b.FullCharged)).ToList();
        double? health = known.Count > 0
            ? Math.Min(100, known.Sum(b => (double)b.FullCharged) / known.Sum(b => (double)b.Design) * 100)
            : null;
        var cycles = batteries.Select(b => b.CycleCount).Where(c => IsKnown(c) && c <= int.MaxValue)
                              .Select(c => (int?)c).Max();
        var source = status.OnAc switch
        {
            null => null,
            false => "battery",
            true => status.Charging == true ? "acCharging" : "ac",
        };
        var mode = scheme is { } id ? PowerModes.GetValueOrDefault(id) : null;
        return new BatteryInfo(true, status.ChargePercent, health, cycles, mode, source);
    }

    /// <summary>主機板熱區中最高的合理值；不是 CPU 晶片溫度，畫面需標示推估。</summary>
    public static ThermalInfo Thermal(IReadOnlyList<double>? zonesKelvin)
    {
        var highest = zonesKelvin?.Select(k => k - KelvinOffset)
            .Where(c => c is >= MinimumCelsius and < MaximumCelsius)
            .Select(c => (double?)c).Max();
        return ThermalInfo.Unavailable with { CpuCelsius = highest };
    }

    /// <summary>0 與全 1 代表裝置未提供。</summary>
    private static bool IsKnown(uint value) => value is not (0 or uint.MaxValue);
}
