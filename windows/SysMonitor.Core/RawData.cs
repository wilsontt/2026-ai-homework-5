namespace SysMonitor.Core;

/// <summary>單一邏輯核心的累計時間；Kernel 含 Idle。</summary>
public record CpuTimes(ulong Idle, ulong Kernel, ulong User);

public record MemoryStatus(ulong Total, ulong Available);

public record InterfaceCounter(string Name, bool IsHardware, bool IsUp, ulong Received, ulong Sent);

public enum VolumeKind { Fixed, Removable, Network, Optical, Other }

public record RawVolume(string Name, string Root, VolumeKind Kind, bool IsReady, long? Total, long? Free,
                        bool IsSystem = false);

/// <summary>系統原始資料來源；讀取失敗回傳 null（清單類回傳空清單）。</summary>
public interface IMetricsSource
{
    IReadOnlyList<CpuTimes>? CpuTimes();
    /// <summary>依邏輯核心順序的類型（"performance"、"efficiency"、不明為 null）。</summary>
    IReadOnlyList<string?> CoreKinds();
    MemoryStatus? Memory();
    IReadOnlyList<InterfaceCounter>? Interfaces();
    IReadOnlyList<RawVolume> Volumes();
    /// <summary>整體 GPU 使用率；沒有計數器或還沒有兩次資料時為 null。</summary>
    double? GpuUsage();
}
