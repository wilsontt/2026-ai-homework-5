namespace SysMonitor.Core;

/// <summary>`--dump-json` 的內容。</summary>
public static class Dump
{
    /// <summary>取樣兩次，才能得到速率類數值。讀不到的排行類別不列入。</summary>
    public static DumpReport Create(IMetricsSource source, TimeSpan delay, IProcessSource? processes = null)
    {
        static DateTimeOffset Now() => DateTimeOffset.UtcNow;
        var sampler = new Sampler(source, Now);
        // 每一類各自保留前次樣本
        var rankings = processes is null ? [] : Enum.GetValues<TopCategory>()
            .Select(c => (Category: c, Sampler: new TopSampler(processes, Now))).ToList();
        sampler.Sample(SamplingScope.Full, SettingsStore.DefaultScale);
        foreach (var r in rankings) r.Sampler.Sample(r.Category);
        Thread.Sleep(delay);
        var snapshot = sampler.Sample(SamplingScope.Full, SettingsStore.DefaultScale);
        return new DumpReport(snapshot,
            rankings.Select(r => r.Sampler.Sample(r.Category)).OfType<TopAppsResult>().ToList());
    }
}

/// <summary>非 Windows 平台：硬體欄位一律讀不到，不做替代數值。</summary>
public sealed class UnsupportedMetricsSource : IMetricsSource
{
    public IReadOnlyList<CpuTimes>? CpuTimes() => null;
    public IReadOnlyList<string?> CoreKinds() => [];
    public MemoryStatus? Memory() => null;
    public IReadOnlyList<InterfaceCounter>? Interfaces() => null;
    public IReadOnlyList<RawVolume> Volumes() => [];
    public double? GpuUsage() => null;
    public string? GpuName() => null;
    public PowerStatus? PowerStatus() => null;
    public IReadOnlyList<BatteryCapacity> Batteries() => [];
    public Guid? PowerScheme() => null;
    public IReadOnlyList<double>? ThermalZonesKelvin() => null;
}
