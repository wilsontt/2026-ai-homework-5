using static SysMonitor.Core.Formatting;

namespace SysMonitor.Core;

/// <summary>明細視窗的一列（規格 5.2）；色階已算好，網頁只負責繪製。</summary>
public record DetailRow(string Id, string Title, int LitCount, int? AccentIndex, string Value,
                        IReadOnlyList<string> Details, bool IsEstimate = false);

public static class DetailRows
{
    public const string UnavailableText = "無法讀取";

    public static IReadOnlyList<DetailRow> Build(Snapshot s) =>
    [
        Cpu(s.Cpu), Gpu(s.Gpu), Memory(s.Memory),
        .. s.Volumes.Select(Volume),
        Network(s.Network),
        Battery(s.Battery),
        Thermal(s.Thermal),
    ];

    private static DetailRow Row(string id, string title, double? percent, string value,
                                 IReadOnlyList<string> details) =>
        new(id, title, Hourglass.LitCount(percent), Hourglass.AccentIndex(percent), value, details);

    private static string Percent(double? percent) =>
        percent is { } p ? Invariant($"{Math.Round(p, MidpointRounding.AwayFromZero):F0}%") : UnavailableText;

    private static DetailRow Cpu(CpuInfo info) => Row("cpu", "CPU", info.UsagePercent, Percent(info.UsagePercent),
    [
        info.UserPercent is { } user ? Invariant($"User {user:F1}%") : UnavailableText,
        info.SystemPercent is { } system ? Invariant($"System {system:F1}%") : UnavailableText,
        $"{info.CoreCount} 核心",
    ]);

    private static DetailRow Gpu(GpuInfo info) =>
        Row("gpu", "GPU", info.UsagePercent, Percent(info.UsagePercent), [info.Name ?? UnavailableText]);

    private static DetailRow Memory(MemoryInfo info) =>
        Row("ram", "RAM", info.UsagePercent, Percent(info.UsagePercent),
        [
            info.UsedBytes is { } used ? $"已用 {Formatting.Memory(used)}" : UnavailableText,
            $"總量 {(info.TotalBytes > 0 ? Formatting.Memory(info.TotalBytes) : UnavailableText)}",
        ]);

    private static DetailRow Volume(VolumeInfo info) =>
        Row($"volume:{info.MountPath}", info.Name, info.UsagePercent, Percent(info.UsagePercent),
        [
            $"已用 {Storage(info.UsedBytes)}",
            $"可用 {Storage(info.FreeBytes)}",
            $"總量 {Storage(info.TotalBytes)}",
        ]);

    /// <summary>色條代表已消耗電量，電量越低越紅；大字仍顯示剩餘電量。</summary>
    private static DetailRow Battery(BatteryInfo info)
    {
        if (info.Present is not { } present) return Row("battery", "電池", null, UnavailableText, []);
        if (!present) return Row("battery", "電池", null, "此裝置無電池", []);
        var mode = info.PowerMode switch { "automatic" => "平衡", "low" => "省電", "high" => "高效能", _ => null };
        var source = info.PowerSource switch
        {
            "battery" => "使用電池", "ac" => "電源供應器", "acCharging" => "充電中", _ => null,
        };
        return Row("battery", "電池", 100 - info.ChargePercent, Percent(info.ChargePercent),
        [
            $"健康度 {Percent(info.HealthPercent)}",
            info.CycleCount is { } cycles ? $"循環 {cycles} 次" : $"循環 {UnavailableText}",
            $"{mode ?? "模式" + UnavailableText} · {source ?? "供電" + UnavailableText}",
        ]);
    }

    /// <summary>主機板熱區溫度（推估）；色條 30°C 為 0、100°C 為 100。</summary>
    private static DetailRow Thermal(ThermalInfo info)
    {
        var text = info.CpuCelsius is { } c
            ? Invariant($"{Math.Round(c, MidpointRounding.AwayFromZero):F0}°C") : null;
        var percent = info.CpuCelsius is { } t ? Math.Clamp((t - 30) / 70 * 100, 0, 100) : (double?)null;
        return Row("thermal", "溫度與風扇", percent, text ?? UnavailableText,
        [
            $"系統熱區 {text ?? UnavailableText}",
            "GPU -- · 硬碟 --",
            $"風扇 {UnavailableText}",
        ]) with { IsEstimate = text is not null };
    }

    private static DetailRow Network(NetworkInfo info)
    {
        double? total = info.DownloadBytesPerSec + info.UploadBytesPerSec;
        var scale = info.ScaleMbps >= 1000
            ? Invariant($"{info.ScaleMbps / 1000:F0} Gbps") : Invariant($"{info.ScaleMbps:F0} Mbps");
        return Row("network", "網路", info.UsagePercent, total is { } t ? Speed(t) : UnavailableText,
        [
            info.DownloadBytesPerSec is { } down ? $"↓ {Speed(down)}" : UnavailableText,
            info.UploadBytesPerSec is { } up ? $"↑ {Speed(up)}" : UnavailableText,
            $"{info.InterfaceName ?? UnavailableText} · 基準 {scale}",
        ]);
    }
}
