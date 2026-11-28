namespace SysMonitor.Core;

/// <summary>排行用的系統原始資料；讀取失敗回傳 null。</summary>
public interface IProcessSource
{
    IReadOnlyList<RawProcess>? Processes();
    /// <summary>GPU Engine 計數器的各執行個體使用率。</summary>
    IReadOnlyList<(string Instance, double Value)>? GpuCounters();
    /// <summary>各行程已建立的 TCP 連線數。</summary>
    IReadOnlyDictionary<int, int>? TcpConnections();
}

/// <summary>保存前次樣本以計算速率。非執行緒安全，由呼叫端序列化。</summary>
public sealed class TopSampler(IProcessSource source, Func<DateTimeOffset> now)
{
    /// <summary>前次樣本超過此秒數即作廢，避免顯示長區間平均值。</summary>
    private const double StaleAge = 15;

    private (TopCategory Category, TopSample Sample)? _previous;

    /// <returns>缺資料時為 null（速率類第一次取樣也是）。</returns>
    public TopAppsResult? Sample(TopCategory category)
    {
        var gpu = category == TopCategory.Gpu ? source.GpuCounters() : null;
        var connections = category == TopCategory.Network ? source.TcpConnections() : null;
        var time = now();
        var current = new TopSample(time, source.Processes(),
                                    gpu is null ? null : TopParsing.GpuUsage(gpu), connections);
        TopSample? before = null;
        if (_previous is { } previous && previous.Category == category)
        {
            var age = (time - previous.Sample.Time).TotalSeconds;
            if (age is >= 0 and <= StaleAge) before = previous.Sample;
        }
        _previous = (category, current);
        // 總記憶體只用在 RAM 占比
        return TopRanking.Rank(category, before, current, Environment.ProcessorCount,
                               (ulong)GC.GetGCMemoryInfo().TotalAvailableMemoryBytes);
    }

    public void Reset() => _previous = null;
}
