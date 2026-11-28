namespace SysMonitor.Core;

public enum SamplingScope
{
    /// <summary>只取常駐圖示需要的資料（CPU）。</summary>
    IconOnly,
    Full,
}

public static class SamplingPolicy
{
    private static readonly TimeSpan ClosedInterval = TimeSpan.FromSeconds(2);

    /// <summary>明細關閉時固定每 2 秒、只取圖示資料；開啟時依使用者設定。</summary>
    public static (TimeSpan Interval, SamplingScope Scope) Plan(bool detailOpen, double userInterval)
    {
        if (!detailOpen) return (ClosedInterval, SamplingScope.IconOnly);
        var seconds = SettingsStore.Intervals.Contains(userInterval) ? userInterval : SettingsStore.DefaultInterval;
        return (TimeSpan.FromSeconds(seconds), SamplingScope.Full);
    }
}
