using static SysMonitor.Core.Formatting;

namespace SysMonitor.Core;

/// <summary>排行畫面的文字。</summary>
public static class TopAppsText
{
    public const string GpuPerCoreNote = "系統不提供 GPU 逐核使用量";

    /// <summary>明細列的 id；任何磁碟區列都對應全機磁碟排行。</summary>
    public static TopCategory? CategoryFor(string rowId) => rowId switch
    {
        "cpu" => TopCategory.Cpu,
        "gpu" => TopCategory.Gpu,
        "ram" => TopCategory.Ram,
        "network" => TopCategory.Network,
        "battery" => TopCategory.Battery,
        "thermal" => TopCategory.Thermal,
        _ => rowId.StartsWith("volume:", StringComparison.Ordinal) ? TopCategory.Disk : null,
    };

    public static string Title(TopCategory category) => category switch
    {
        TopCategory.Cpu => "CPU 前 10 名",
        TopCategory.Gpu => "GPU 前 10 名",
        TopCategory.Ram => "RAM 前 10 名",
        TopCategory.Disk => "磁碟讀寫前 10 名",
        TopCategory.Network => "網路前 10 名",
        TopCategory.Battery => "耗電前 10 名",
        _ => "發熱前 10 名",
    };

    public static string Value(double value, string unit)
    {
        if (!double.IsFinite(value)) return DetailRows.UnavailableText;
        return unit switch
        {
            "bytes" => Memory((ulong)Math.Clamp(value, 0, 1e18)),
            "B/s" => Speed(value),
            "connections" => Invariant($"{value:F0} 條連線"),
            "score" => Invariant($"{value:F0} 分"),
            _ => Invariant($"{value:F1}%"),
        };
    }

    /// <summary>視窗標題；開啟排行時附上所點項目的名稱。</summary>
    public static string WindowTitle(string? item) => item is null ? "系統資源監控" : $"系統資源監控 · {item}";

    public static string GpuSummary(GpuInfo info)
    {
        var usage = info.UsagePercent is { } p ? Invariant($"整體 {p:F0}%") : $"整體 {DetailRows.UnavailableText}";
        return info.CoreCount is { } cores ? $"{usage} · {cores} 核心" : usage;
    }
}
