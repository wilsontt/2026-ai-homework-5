using static SysMonitor.Core.Formatting;

namespace SysMonitor.Core;

/// <summary>一個核心環；Number 從 1 起。</summary>
public record CoreRing(int Number, double? Percent);

public record CoreGroup(string Title, double? AveragePercent, IReadOnlyList<CoreRing> Cores);

public static class CoreGroups
{
    private static readonly (string Kind, string Title)[] Kinds =
        [("performance", "效能核心（P）"), ("efficiency", "節能核心（E）")];

    /// <summary>每個核心的類型都認得時依類型分組，否則全部放在一組。</summary>
    public static IReadOnlyList<CoreGroup> Build(IReadOnlyList<CoreInfo> cores)
    {
        if (cores.Count == 0) return [];
        var numbered = cores.Select((info, i) => (Number: i + 1, Info: info)).ToList();
        if (!numbered.All(c => Kinds.Any(k => k.Kind == c.Info.Kind)))
            return [Group("核心", numbered)];
        return Kinds.Select(k => (k.Title, Members: numbered.Where(c => c.Info.Kind == k.Kind).ToList()))
            .Where(g => g.Members.Count > 0)
            .Select(g => Group(g.Title, g.Members))
            .ToList();
    }

    public static string Text(double? percent) => percent is { } p
        ? Invariant($"{Math.Round(p, MidpointRounding.AwayFromZero):F0}%") : DetailRows.UnavailableText;

    public static string Label(int number, double? percent) => $"核心 {number}：{Text(percent)}";

    private static CoreGroup Group(string title, List<(int Number, CoreInfo Info)> members)
    {
        var readings = members.Select(m => m.Info.UsagePercent).OfType<double>().ToList();
        return new CoreGroup(title, readings.Count > 0 ? readings.Average() : null,
                             members.Select(m => new CoreRing(m.Number, m.Info.UsagePercent)).ToList());
    }
}
