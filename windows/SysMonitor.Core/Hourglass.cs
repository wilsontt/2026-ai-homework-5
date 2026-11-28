namespace SysMonitor.Core;

/// <summary>9 階沙漏色條規則（規格 5.1）。索引 0 為最下階。</summary>
public static class Hourglass
{
    public const int SegmentCount = 9;
    public static readonly IReadOnlyList<double> WidthRatios =
        [1.00, 0.67, 0.49, 0.34, 0.25, 0.34, 0.49, 0.67, 1.00];
    /// <summary>0xRRGGBB</summary>
    public static readonly IReadOnlyList<uint> LitColors =
        [0x18B852, 0x4EC457, 0x92C95A, 0xC9C84A, 0xF7B93A, 0xF58B33, 0xF26D32, 0xEE5B35, 0xEB4D3D];
    public const uint UnlitColor = 0x535353;

    /// <summary>點亮階數；讀不到或非有限值回傳 0。</summary>
    public static int LitCount(double? percent)
    {
        if (percent is not { } value || !double.IsFinite(value)) return 0;
        var clamped = Math.Clamp(value, 0, 100);
        if (clamped < 0.5) return 0;
        var level = (int)Math.Round(clamped / 100 * SegmentCount, MidpointRounding.AwayFromZero);
        return Math.Clamp(level, 1, SegmentCount);
    }

    /// <summary>數值文字取色用的階層索引；0% 仍用最低階顏色，null 代表讀不到。</summary>
    public static int? AccentIndex(double? percent) =>
        percent is { } value && double.IsFinite(value) ? Math.Max(0, LitCount(value) - 1) : null;
}
