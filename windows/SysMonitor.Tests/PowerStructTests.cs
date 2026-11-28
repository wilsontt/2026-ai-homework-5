using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SysMonitor.Native;

namespace SysMonitor.Tests;

[SupportedOSPlatform("windows")]
public class PowerStructTests
{
    [Fact]
    public void PowerStructSizes()
    {
        Assert.Equal(12, Marshal.SizeOf<PowerApi.BatteryQueryInformation>());
        Assert.Equal(32, Marshal.SizeOf<PowerApi.DeviceInterfaceData>());
    }
}
