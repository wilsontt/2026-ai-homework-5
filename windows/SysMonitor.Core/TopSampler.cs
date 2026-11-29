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

/// <summary>排行開啟期間何時更新畫面、多久後再取樣。</summary>
public static class RankingSchedule
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan FollowUpDelay = TimeSpan.FromSeconds(1);
    /// <summary>暫停時只檢查是否解除，間隔要短，還原後才能很快更新。</summary>
    private static readonly TimeSpan PausedPoll = TimeSpan.FromMilliseconds(250);

    /// <summary>暖機中沒有結果時保留畫面（舊清單或「讀取中…」）。</summary>
    public static bool ShouldPublish(TopAppsResult? result, bool warmingUp) => result is not null || !warmingUp;

    public static TimeSpan Delay(bool paused, bool warmingUp) =>
        paused ? PausedPoll : warmingUp ? FollowUpDelay : Interval;
}

/// <summary>保存前次樣本以計算速率。非執行緒安全，由呼叫端序列化。</summary>
public sealed class TopSampler(IProcessSource source, Func<DateTimeOffset> now)
{
    /// <summary>前次樣本超過此秒數即作廢，避免顯示長區間平均值。</summary>
    private const double StaleAge = 15;

    private (TopCategory Category, TopSample Sample)? _previous;

    /// <summary>上一次取樣沒有可用的前次樣本（第一次、換類別或已過期）；此時沒有結果不算讀取失敗。</summary>
    public bool IsWarmingUp { get; private set; }

    /// <returns>缺資料時為 null（速率類暖機中也是）。</returns>
    public TopAppsResult? Sample(TopCategory category)
    {
        IsWarmingUp = false; // 讀取丟例外時視為失敗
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
        IsWarmingUp = before is null;
        _previous = (category, current);
        // 總記憶體只用在 RAM 占比
        return TopRanking.Rank(category, before, current, Environment.ProcessorCount,
                               (ulong)GC.GetGCMemoryInfo().TotalAvailableMemoryBytes);
    }

    public void Reset() => _previous = null;
}
