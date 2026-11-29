using SysMonitor.Core;

namespace SysMonitor.Shell;

/// <summary>排行開啟期間在背景定時取樣；每次開啟用新的取樣器，舊結果直接丟棄。由介面執行緒控制。</summary>
internal sealed class RankingEngine(Control dispatcher, Action<TopAppsResult?, bool> publish)
{
    private CancellationTokenSource? _current;
    private volatile bool _paused;

    /// <summary>視窗最小化時暫停取樣。</summary>
    public bool Paused { set => _paused = value; }

    public void Start(TopCategory category)
    {
        Stop();
        var source = _current = new CancellationTokenSource();
        _ = Task.Run(() => Run(category, source));
    }

    public void Stop()
    {
        _current?.Cancel();
        _current = null;
    }

    private async Task Run(TopCategory category, CancellationTokenSource owner)
    {
        var token = owner.Token;
        using var source = new WindowsProcessSource();
        var sampler = new TopSampler(source, () => DateTimeOffset.UtcNow);
        var warmingUp = true;
        while (!token.IsCancellationRequested)
        {
            if (!_paused)
            {
                TopAppsResult? result;
                try { result = sampler.Sample(category); }
                // 單次讀取失敗顯示「無法讀取」，下一輪再試
                catch (Exception) { result = null; }
                warmingUp = sampler.IsWarmingUp;
                if (RankingSchedule.ShouldPublish(result, warmingUp))
                    Publish(owner, result, failed: result is null);
            }
            try { await Task.Delay(RankingSchedule.Delay(_paused, warmingUp), token); }
            catch (OperationCanceledException) { break; }
        }
        owner.Dispose();
    }

    private void Publish(CancellationTokenSource owner, TopAppsResult? result, bool failed)
    {
        try
        {
            dispatcher.BeginInvoke(() =>
            {
                // 在介面執行緒上比對，已換類別或關閉就丟棄
                if (ReferenceEquals(owner, _current)) publish(result, failed);
            });
        }
        catch (InvalidOperationException)
        {
            // 視窗正在關閉
        }
    }
}
