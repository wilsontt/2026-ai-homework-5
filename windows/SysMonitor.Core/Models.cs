using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SysMonitor.Core;

// 兩平台共用的資料模型（規格 5.3）。讀不到的欄位為 null，JSON 固定保留鍵名。

public record CoreInfo(double? UsagePercent, string? Kind);

public record CpuInfo(double? UsagePercent, double? UserPercent, double? SystemPercent, int CoreCount,
                      IReadOnlyList<CoreInfo> Cores);

public record GpuInfo(string? Name, double? UsagePercent, int? CoreCount = null)
{
    public static readonly GpuInfo Unavailable = new(null, null);
}

public record MemoryInfo(double? UsagePercent, ulong? UsedBytes, ulong TotalBytes);

public record VolumeInfo(string Name, string MountPath, double UsagePercent, ulong UsedBytes, ulong FreeBytes,
                         ulong TotalBytes);

public record NetworkInfo(string? InterfaceName, double? DownloadBytesPerSec, double? UploadBytesPerSec,
                          double? UsagePercent, double ScaleMbps, bool IsDownloadEstimated = false);

public record BatteryInfo(bool? Present, double? ChargePercent, double? HealthPercent, int? CycleCount,
                          string? PowerMode, string? PowerSource)
{
    public static readonly BatteryInfo Unavailable = new(null, null, null, null, null, null);
}

public record FanInfo(double Rpm);

public record ThermalInfo(double? CpuCelsius, double? GpuCelsius, double? DiskCelsius, IReadOnlyList<FanInfo>? Fans,
                          bool? HasFan)
{
    public static readonly ThermalInfo Unavailable = new(null, null, null, null, null);
}

public record Snapshot(DateTimeOffset Timestamp, CpuInfo Cpu, GpuInfo Gpu, MemoryInfo Memory,
                       IReadOnlyList<VolumeInfo> Volumes, NetworkInfo Network, BatteryInfo Battery,
                       ThermalInfo Thermal);

public record TopApp(string Name, int Pid, double Value, string Unit, double Share);

public record TopAppsResult(string Category, bool IsEstimate, string? Note, IReadOnlyList<TopApp> Apps);

public record DumpReport(Snapshot Snapshot, IReadOnlyList<TopAppsResult> TopApps);

public static class Json
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new UtcSecondsConverter() },
    };

    public static string Serialize(DumpReport report) => JsonSerializer.Serialize(report, Options);

    /// <summary>與 macOS 版相同的時間格式：UTC、精確到秒。</summary>
    private sealed class UtcSecondsConverter : JsonConverter<DateTimeOffset>
    {
        private const string Format = "yyyy-MM-dd'T'HH:mm:ss'Z'";

        public override DateTimeOffset Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            DateTimeOffset.Parse(reader.GetString()!, CultureInfo.InvariantCulture);

        public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.UtcDateTime.ToString(Format, CultureInfo.InvariantCulture));
    }
}
