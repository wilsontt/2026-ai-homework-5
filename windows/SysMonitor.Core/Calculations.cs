namespace SysMonitor.Core;

/// <summary>由原始計數推導指標的純函式。</summary>
public static class Calculations
{
    /// <summary>所有核心合計的使用率；核心數不同或沒有任何差值時為 null。</summary>
    public static (double Usage, double User, double System)? CpuUsage(
        IReadOnlyList<CpuTimes> previous, IReadOnlyList<CpuTimes> current)
    {
        if (current.Count == 0 || previous.Count != current.Count) return null;
        double idle = 0, kernel = 0, user = 0;
        for (var i = 0; i < current.Count; i++)
        {
            if (Delta(previous[i], current[i]) is not { } delta) continue;
            idle += delta.Idle;
            kernel += delta.Kernel;
            user += delta.User;
        }
        var total = kernel + user;
        if (total <= 0) return null;
        var userPercent = user / total * 100;
        var systemPercent = Math.Max(0, kernel - idle) / total * 100;
        return (Math.Min(100, userPercent + systemPercent), userPercent, systemPercent);
    }

    /// <summary>各核心使用率；長度同 current，無法比較的核心為 null。</summary>
    public static IReadOnlyList<double?> CoreUsages(
        IReadOnlyList<CpuTimes> previous, IReadOnlyList<CpuTimes> current) =>
        current.Select((now, i) => previous.Count == current.Count
            ? CpuUsage([previous[i]], [now])?.Usage : null).ToList();

    /// <summary>任一計數倒退代表重置，該核心不比較。</summary>
    private static CpuTimes? Delta(CpuTimes before, CpuTimes after) =>
        after.Idle >= before.Idle && after.Kernel >= before.Kernel && after.User >= before.User
            ? new CpuTimes(after.Idle - before.Idle, after.Kernel - before.Kernel, after.User - before.User)
            : null;

    public static MemoryInfo Memory(MemoryStatus status)
    {
        if (status.Total == 0) return new MemoryInfo(null, null, 0);
        var used = status.Total - Math.Min(status.Available, status.Total);
        return new MemoryInfo((double)used / status.Total * 100, used, status.Total);
    }

    /// <summary>
    /// 只計啟用中的實體介面且前後都存在者（完全沒有則為 null）；計數倒退的方向記 0。
    /// InterfaceName 為流量差值最大者。
    /// </summary>
    public static (double Down, double Up, string InterfaceName)? NetworkRate(
        IReadOnlyList<InterfaceCounter> previous, IReadOnlyList<InterfaceCounter> current, double elapsed)
    {
        if (elapsed <= 0) return null;
        var old = previous.GroupBy(c => c.Name).ToDictionary(g => g.Key, g => g.First());
        ulong down = 0, up = 0, busiestBytes = 0;
        string? busiest = null;
        foreach (var now in current.Where(c => c.IsHardware && c.IsUp))
        {
            if (!old.TryGetValue(now.Name, out var before)) continue;
            var received = now.Received >= before.Received ? now.Received - before.Received : 0;
            var sent = now.Sent >= before.Sent ? now.Sent - before.Sent : 0;
            down += received;
            up += sent;
            if (busiest is null || received + sent > busiestBytes)
                (busiest, busiestBytes) = (now.Name, received + sent);
        }
        return busiest is null ? null : (down / elapsed, up / elapsed, busiest);
    }

    public static double BandwidthPercent(double bytesPerSec, double scaleMbps)
    {
        var capacity = scaleMbps * 1_000_000 / 8;
        return capacity > 0 ? Math.Clamp(bytesPerSec / capacity * 100, 0, 100) : 0;
    }

    /// <summary>不列出的磁碟區（網路、光碟、未就緒、容量不明）回傳 null。</summary>
    public static VolumeInfo? Volume(RawVolume raw)
    {
        if (raw.Kind is not (VolumeKind.Fixed or VolumeKind.Removable) || !raw.IsReady) return null;
        if (raw.Total is not > 0 || raw.Free is not >= 0) return null;
        var total = (ulong)raw.Total.Value;
        var free = Math.Min((ulong)raw.Free.Value, total);
        var name = string.IsNullOrWhiteSpace(raw.Name) ? raw.Root.TrimEnd('\\') : raw.Name;
        return new VolumeInfo(name, raw.Root, (double)(total - free) / total * 100, total - free, free, total);
    }
}
