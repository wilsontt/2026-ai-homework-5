namespace SysMonitor.Core;

// 前 10 名 APP（規格 5.4）：原始樣本與合併、排序的純函式。

public enum TopCategory { Cpu, Gpu, Ram, Disk, Network, Battery, Thermal }

/// <summary>單一行程的累計值；StartTime 用來分辨重複使用的 PID。CpuTicks 以 100 奈秒為單位。</summary>
public record RawProcess(int Pid, long StartTime, string Name, ulong CpuTicks, ulong PrivateBytes, ulong IoBytes);

/// <summary>一次取樣；沒讀或讀不到的來源為 null。</summary>
public record TopSample(DateTimeOffset Time, IReadOnlyList<RawProcess>? Processes,
                        IReadOnlyDictionary<int, double>? GpuPercent, IReadOnlyDictionary<int, int>? Connections);

public static class TopRanking
{
    private const int Limit = 10;
    private const double TicksPerSecond = 10_000_000;
    private const double CpuWeight = 0.8, DiskWeight = 0.2;
    /// <summary>推估分數中，磁碟活動達此速率算滿分。</summary>
    private const double FullDiskRate = 100_000_000;

    /// <summary>Cpu（百分比）與 Disk（每秒位元組）供推估分數在合併後重算。</summary>
    private record Entry(int Pid, string Name, double Value, double Cpu = 0, double Disk = 0);

    /// <returns>缺少需要的資料（來源讀不到，或速率類沒有前次樣本）時為 null。</returns>
    public static TopAppsResult? Rank(TopCategory category, TopSample? previous, TopSample current,
                                      int coreCount, ulong totalMemory)
    {
        var entries = category switch
        {
            TopCategory.Ram => current.Processes?.Select(p => new Entry(p.Pid, p.Name, p.PrivateBytes)),
            TopCategory.Gpu => Named(current.GpuPercent?.Select(g => (g.Key, g.Value)), current.Processes),
            TopCategory.Network => Named(current.Connections?.Select(c => (c.Key, (double)c.Value)),
                                         current.Processes),
            _ => Rates(category, previous, current, coreCount),
        };
        if (entries is null) return null;
        return new TopAppsResult(category.ToString().ToLowerInvariant(), IsEstimate(category), Note(category),
                                 Top(entries.ToList(), category, totalMemory));
    }

    public static bool IsEstimate(TopCategory category) =>
        category is TopCategory.Disk or TopCategory.Network or TopCategory.Battery or TopCategory.Thermal;

    private static IEnumerable<Entry>? Named(IEnumerable<(int Pid, double Value)>? values,
                                             IReadOnlyList<RawProcess>? processes)
    {
        if (values is null) return null;
        var names = (processes ?? []).GroupBy(p => p.Pid).ToDictionary(g => g.Key, g => g.First().Name);
        return values.Select(v => new Entry(v.Pid, names.GetValueOrDefault(v.Pid) ?? $"PID {v.Pid}", v.Value));
    }

    private static IEnumerable<Entry>? Rates(TopCategory category, TopSample? previous, TopSample current,
                                             int coreCount)
    {
        if (previous?.Processes is not { } before || current.Processes is not { } now) return null;
        var elapsed = (current.Time - previous.Time).TotalSeconds;
        if (elapsed <= 0) return null;
        var old = before.GroupBy(p => p.Pid).ToDictionary(g => g.Key, g => g.First());
        var capacity = elapsed * TicksPerSecond * Math.Max(1, coreCount);
        return now.Where(p => old.TryGetValue(p.Pid, out var o) && o.StartTime == p.StartTime).Select(p =>
        {
            var then = old[p.Pid];
            var cpu = Delta(then.CpuTicks, p.CpuTicks) / capacity * 100;
            var disk = Delta(then.IoBytes, p.IoBytes) / elapsed;
            var value = category switch
            {
                TopCategory.Cpu => cpu,
                TopCategory.Disk => disk,
                _ => Score(cpu, disk),
            };
            return new Entry(p.Pid, p.Name, value, cpu, disk);
        });
    }

    /// <summary>電池與發熱的推估分數，0–100。</summary>
    private static double Score(double cpu, double disk) =>
        CpuWeight * Math.Min(100, cpu) + DiskWeight * Math.Min(100, disk / FullDiskRate * 100);

    private static double Delta(ulong before, ulong after) => after >= before ? after - before : 0;

    private static List<TopApp> Top(IReadOnlyList<Entry> entries, TopCategory category, ulong totalMemory)
    {
        var total = entries.Sum(e => e.Value);
        var (unit, whole) = category switch
        {
            TopCategory.Cpu or TopCategory.Gpu => ("%", 100d),
            TopCategory.Ram => ("bytes", (double)totalMemory),
            TopCategory.Disk => ("B/s", total),
            TopCategory.Network => ("connections", total),
            _ => ("score", 100d),
        };
        // 同名執行檔合併為一筆，名稱與 PID 取數值最大的行程
        return entries.GroupBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            // 推估分數有上限，必須先加總 CPU 與磁碟再套公式
            .Select(g => (Main: g.MaxBy(e => e.Value)!,
                          Value: category is TopCategory.Battery or TopCategory.Thermal
                              ? Score(g.Sum(e => e.Cpu), g.Sum(e => e.Disk))
                              : g.Sum(e => e.Value)))
            .Where(g => g.Value > 0)
            .OrderByDescending(g => g.Value).ThenBy(g => g.Main.Name, StringComparer.Ordinal)
            .Take(Limit)
            .Select(g => new TopApp(g.Main.Name, g.Main.Pid, g.Value, unit,
                                    whole > 0 ? Math.Min(1, g.Value / whole) : 0))
            .ToList();
    }

    private static string? Note(TopCategory category) => category switch
    {
        TopCategory.Cpu => "占整台電腦的百分比",
        TopCategory.Disk => "全機磁碟讀寫，不分磁碟區；含網路與裝置讀寫",
        TopCategory.Network => "依已建立的 TCP 連線數推估",
        TopCategory.Battery or TopCategory.Thermal => "依 CPU 與磁碟活躍度推估",
        _ => null,
    };
}
