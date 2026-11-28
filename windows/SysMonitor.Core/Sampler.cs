namespace SysMonitor.Core;

/// <summary>保存差值計算所需的前次樣本與快取。非執行緒安全，由呼叫端序列化。</summary>
public sealed class Sampler(IMetricsSource source, Func<DateTimeOffset> now)
{
    /// <summary>間隔短於此值時沿用上次結果，避免極短區間造成跳動。</summary>
    private const double MinimumInterval = 0.2;
    /// <summary>網路前次樣本超過此時間即作廢，避免顯示長區間平均值。</summary>
    private const double StaleSampleAge = 10;
    private const double VolumeCacheAge = 5;
    private const double SensorCacheAge = 5;

    private (IReadOnlyList<CpuTimes> Times, DateTimeOffset Time)? _previousCpu;
    private (double Usage, double User, double System)? _lastCpu;
    private IReadOnlyList<double?> _lastCores = [];
    private IReadOnlyList<string?> _coreKinds = [];
    private (IReadOnlyList<InterfaceCounter> Counters, DateTimeOffset Time)? _previousNetwork;
    private (double Down, double Up, string InterfaceName)? _lastNetwork;
    private (IReadOnlyList<VolumeInfo> Value, DateTimeOffset Time)? _volumes;
    private ulong _totalMemory;
    private (double? Value, DateTimeOffset Time)? _gpu;
    private string? _gpuName;
    private (BatteryInfo Battery, ThermalInfo Thermal, DateTimeOffset Time)? _sensors;

    public Snapshot Sample(SamplingScope scope, double scaleMbps)
    {
        var time = now();
        var full = scope == SamplingScope.Full;
        SampleCpu(time);
        var memory = full && source.Memory() is { } status ? Calculations.Memory(status) : null;
        if (memory is { TotalBytes: > 0 }) _totalMemory = memory.TotalBytes;
        var rate = full ? SampleNetwork(time) : null;
        // 顯示卡名稱不會常變，讀到後就沿用
        if (full) _gpuName ??= source.GpuName();
        var sensors = full ? SampleSensors(time) : (BatteryInfo.Unavailable, ThermalInfo.Unavailable);

        return new Snapshot(
            time,
            new CpuInfo(_lastCpu?.Usage, _lastCpu?.User, _lastCpu?.System,
                        _previousCpu?.Times.Count ?? Environment.ProcessorCount, full ? Cores() : []),
            full ? new GpuInfo(_gpuName, SampleGpu(time)) : GpuInfo.Unavailable,
            memory ?? new MemoryInfo(null, null, _totalMemory),
            full ? SampleVolumes(time) : [],
            new NetworkInfo(
                rate?.InterfaceName, rate?.Down, rate?.Up,
                rate is { } r ? Calculations.BandwidthPercent(r.Down + r.Up, scaleMbps) : null,
                scaleMbps),
            sensors.Item1,
            sensors.Item2);
    }

    private void SampleCpu(DateTimeOffset time)
    {
        if (source.CpuTimes() is not { Count: > 0 } times)
        {
            (_previousCpu, _lastCpu, _lastCores) = (null, null, []);
            return;
        }
        if (_previousCpu is { } previous)
        {
            var elapsed = (time - previous.Time).TotalSeconds;
            if (elapsed is >= 0 and < MinimumInterval) return;
            _lastCpu = Calculations.CpuUsage(previous.Times, times);
            _lastCores = Calculations.CoreUsages(previous.Times, times);
        }
        else
        {
            _lastCores = times.Select(_ => (double?)null).ToList();
        }
        _previousCpu = (times, time);
    }

    private List<CoreInfo> Cores()
    {
        // 核心類型不會變，讀到後就沿用
        if (_coreKinds.Count == 0) _coreKinds = source.CoreKinds();
        // 讀不到使用率時仍保留各核心位置
        var usages = _lastCores.Count > 0 ? _lastCores : new double?[Environment.ProcessorCount];
        return usages.Select((usage, i) => new CoreInfo(usage, i < _coreKinds.Count ? _coreKinds[i] : null))
                     .ToList();
    }

    private (double Down, double Up, string InterfaceName)? SampleNetwork(DateTimeOffset time)
    {
        if (source.Interfaces() is not { } counters)
        {
            (_previousNetwork, _lastNetwork) = (null, null);
            return null;
        }
        (double, double, string)? rate = null;
        if (_previousNetwork is { } previous)
        {
            var elapsed = (time - previous.Time).TotalSeconds;
            if (elapsed is >= 0 and < MinimumInterval) return _lastNetwork;
            if (elapsed <= StaleSampleAge) rate = Calculations.NetworkRate(previous.Counters, counters, elapsed);
        }
        _previousNetwork = (counters, time);
        _lastNetwork = rate;
        return rate;
    }

    private double? SampleGpu(DateTimeOffset time)
    {
        double? gap = _gpu is { } previous ? (time - previous.Time).TotalSeconds : null;
        if (gap is >= 0 and < MinimumInterval) return _gpu!.Value.Value;
        var value = source.GpuUsage();
        // 中斷太久後的第一筆是整段期間的平均，不顯示
        if (gap > StaleSampleAge) value = null;
        _gpu = (value, time);
        return value;
    }

    private (BatteryInfo, ThermalInfo) SampleSensors(DateTimeOffset time)
    {
        if (_sensors is { } cache && (time - cache.Time).TotalSeconds is >= 0 and < SensorCacheAge)
            return (cache.Battery, cache.Thermal);
        var battery = Sensors.Battery(source.PowerStatus(), source.Batteries(), source.PowerScheme());
        var thermal = Sensors.Thermal(source.ThermalZonesKelvin());
        _sensors = (battery, thermal, time);
        return (battery, thermal);
    }

    private IReadOnlyList<VolumeInfo> SampleVolumes(DateTimeOffset time)
    {
        if (_volumes is { } cache)
        {
            var elapsed = (time - cache.Time).TotalSeconds;
            if (elapsed is >= 0 and < VolumeCacheAge) return cache.Value;
        }
        var raw = source.Volumes();
        var system = raw.Where(v => v.IsSystem).Select(v => v.Root).ToHashSet();
        var value = raw.Select(Calculations.Volume).OfType<VolumeInfo>()
            // 系統磁碟排第一，其餘依磁碟代號，順序固定避免列表跳動
            .OrderBy(v => system.Contains(v.MountPath) ? 0 : 1)
            .ThenBy(v => v.MountPath, StringComparer.OrdinalIgnoreCase)
            .ToList();
        _volumes = (value, time);
        return value;
    }
}
