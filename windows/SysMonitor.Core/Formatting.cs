using System.Globalization;

namespace SysMonitor.Core;

public static class Formatting
{
    /// <summary>記憶體：1024 進位（同工作管理員）。</summary>
    public static string Memory(ulong bytes) => Capacity(bytes, 1024);

    /// <summary>磁碟：1000 進位（與 macOS 版一致）。</summary>
    public static string Storage(ulong bytes) => Capacity(bytes, 1000);

    public static string Speed(double bytesPerSec)
    {
        var value = Math.Max(0, bytesPerSec);
        // 以四捨五入後的結果決定單位，避免出現「1024 B/s」「1024 KB/s」
        if (Round(value) < 1024) return Invariant($"{Round(value):F0} B/s");
        if (Round(value / 1024) < 1024) return Invariant($"{Round(value / 1024):F0} KB/s");
        return Invariant($"{value / 1_048_576:F1} MB/s");
    }

    private static string Capacity(ulong bytes, double unit)
    {
        var mega = bytes / (unit * unit);
        // 不足 1 GB 用 MB，避免小型磁碟區顯示 0.0 GB
        if (Round(mega) < unit) return Invariant($"{Round(mega):F0} MB");
        var giga = mega / unit;
        // 999.95 GB 以上四捨五入會變成 1000.0 GB，改用 TB
        return giga < 999.95 ? Invariant($"{giga:F1} GB") : Invariant($"{giga / unit:F2} TB");
    }

    private static double Round(double value) => Math.Round(value, MidpointRounding.AwayFromZero);

    internal static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
