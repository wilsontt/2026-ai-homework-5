namespace SysMonitor.Core;

/// <summary>`--dump-json` 的內容。</summary>
public static class Dump
{
    /// <summary>取樣兩次，才能得到 CPU 與網路速率。前 10 名在 4c 實作。</summary>
    public static DumpReport Create(IMetricsSource source, TimeSpan delay)
    {
        var sampler = new Sampler(source, () => DateTimeOffset.UtcNow);
        sampler.Sample(SamplingScope.Full, SettingsStore.DefaultScale);
        Thread.Sleep(delay);
        return new DumpReport(sampler.Sample(SamplingScope.Full, SettingsStore.DefaultScale), []);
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
}
