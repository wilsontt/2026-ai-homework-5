namespace SysMonitor.Core;

/// <summary>依明細是否開啟決定取樣範圍與頻率，保存最新結果。可由多個執行緒存取。</summary>
public sealed class SamplingService(Sampler sampler, SettingsStore settings)
{
    private static readonly TimeSpan FollowUpDelay = TimeSpan.FromSeconds(0.5);

    private readonly Lock _lock = new();
    private readonly SemaphoreSlim _wake = new(0, 1);
    private bool _detailOpen;
    private bool _needsFollowUp;
    private Snapshot? _detail;

    /// <summary>每次取樣後觸發（在取樣執行緒上）。</summary>
    public event Action<Snapshot>? Updated;

    public bool DetailOpen
    {
        get { lock (_lock) return _detailOpen; }
        set
        {
            lock (_lock)
            {
                if (_detailOpen == value) return;
                _detailOpen = value;
                _needsFollowUp = value;
                _detail = null;
            }
            Wake();
        }
    }

    /// <summary>明細開啟期間的最新完整樣本。</summary>
    public Snapshot? Detail
    {
        get { lock (_lock) return _detail; }
    }

    /// <summary>明細列；未開啟或第一筆尚未到達時為空。</summary>
    public IReadOnlyList<DetailRow> Rows()
    {
        lock (_lock) return _detail is null ? [] : DetailRows.Build(_detail);
    }

    /// <summary>設定改變時提早取下一筆。</summary>
    public void Wake()
    {
        try { _wake.Release(); }
        catch (SemaphoreFullException) { /* 已經在等待喚醒 */ }
    }

    /// <summary>取樣一次，回傳距下次取樣的時間。只能由單一執行緒呼叫。</summary>
    public TimeSpan Tick()
    {
        var open = DetailOpen;
        var plan = SamplingPolicy.Plan(open, settings.RefreshInterval);
        var snapshot = sampler.Sample(plan.Scope, settings.NetworkScaleMbps);
        var delay = plan.Interval;
        lock (_lock)
        {
            // 取樣期間開關狀態改變時，這筆結果不放進明細
            if (open && _detailOpen)
            {
                _detail = snapshot;
                if (_needsFollowUp && delay > FollowUpDelay) delay = FollowUpDelay;
                _needsFollowUp = false;
            }
        }
        Updated?.Invoke(snapshot);
        return delay;
    }

    public async Task RunAsync(CancellationToken cancellation)
    {
        while (!cancellation.IsCancellationRequested)
        {
            TimeSpan delay;
            try { delay = Tick(); }
            // 單次取樣失敗不可讓背景迴圈停掉，下一輪再試
            catch (Exception) { delay = TimeSpan.FromSeconds(SettingsStore.DefaultInterval); }
            try { await _wake.WaitAsync(delay, cancellation); }
            catch (OperationCanceledException) { return; }
        }
    }
}
