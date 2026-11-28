using System.Text.Json;
using SysMonitor.Core;

namespace SysMonitor.Tests;

public class ModelsTests
{
    private static JsonElement Dump()
    {
        var snapshot = new Snapshot(
            DateTimeOffset.UnixEpoch,
            new CpuInfo(null, null, null, 8, [new CoreInfo(null, null)]),
            GpuInfo.Unavailable,
            new MemoryInfo(null, null, 16),
            [new VolumeInfo("A", @"C:\", 50, 1, 1, 2)],
            new NetworkInfo(null, null, null, null, 100),
            BatteryInfo.Unavailable,
            ThermalInfo.Unavailable);
        return JsonDocument.Parse(Json.Serialize(new DumpReport(snapshot, []))).RootElement;
    }

    private static string[] Keys(JsonElement element) =>
        element.EnumerateObject().Select(p => p.Name).Order().ToArray();

    private static string[] Sorted(params string[] keys) => keys.Order().ToArray();

    [Fact]
    public void JsonKeysMatchMacOS()
    {
        var root = Dump();
        Assert.Equal(Sorted("snapshot", "topApps"), Keys(root));
        var s = root.GetProperty("snapshot");
        Assert.Equal(Sorted("timestamp", "cpu", "gpu", "memory", "volumes", "network", "battery", "thermal"), Keys(s));
        Assert.Equal(Sorted("usagePercent", "userPercent", "systemPercent", "coreCount", "cores"),
                     Keys(s.GetProperty("cpu")));
        Assert.Equal(Sorted("usagePercent", "kind"), Keys(s.GetProperty("cpu").GetProperty("cores")[0]));
        Assert.Equal(Sorted("name", "usagePercent", "coreCount"), Keys(s.GetProperty("gpu")));
        Assert.Equal(Sorted("usagePercent", "usedBytes", "totalBytes"), Keys(s.GetProperty("memory")));
        Assert.Equal(Sorted("name", "mountPath", "usagePercent", "usedBytes", "freeBytes", "totalBytes"),
                     Keys(s.GetProperty("volumes")[0]));
        Assert.Equal(Sorted("interfaceName", "downloadBytesPerSec", "uploadBytesPerSec", "usagePercent",
                            "scaleMbps", "isDownloadEstimated"), Keys(s.GetProperty("network")));
        Assert.Equal(Sorted("present", "chargePercent", "healthPercent", "cycleCount", "powerMode", "powerSource"),
                     Keys(s.GetProperty("battery")));
        Assert.Equal(Sorted("cpuCelsius", "gpuCelsius", "diskCelsius", "fans", "hasFan"),
                     Keys(s.GetProperty("thermal")));
    }

    [Fact]
    public void UnreadableFieldsStayAsNull()
    {
        var s = Dump().GetProperty("snapshot");
        Assert.Equal(JsonValueKind.Null, s.GetProperty("cpu").GetProperty("usagePercent").ValueKind);
        Assert.Equal(JsonValueKind.Null, s.GetProperty("thermal").GetProperty("fans").ValueKind);
        Assert.Equal("1970-01-01T00:00:00Z", s.GetProperty("timestamp").GetString());
    }
}
