using System.Buffers.Binary;
using SysMonitor.Core;

namespace SysMonitor.Tests;

public class SensorsTests
{
    private static readonly Guid Balanced = new("381b4222-f694-41f0-9685-ff5bb260df2e");

    private static byte[] Information(uint capabilities, uint design, uint full, uint cycles)
    {
        var bytes = new byte[36];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, capabilities);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(12), design);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16), full);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(32), cycles);
        return bytes;
    }

    private static PowerStatus? Status(byte ac, byte flag, byte percent) =>
        NativeLayouts.PowerStatus(new byte[] { ac, flag, percent, 0, 0, 0, 0, 0, 0, 0, 0, 0 });

    [Fact]
    public void ParsesPowerStatus()
    {
        Assert.Equal(new PowerStatus(true, 80, true, true), Status(1, 8, 80));
        Assert.Equal(new PowerStatus(true, 55, false, false), Status(0, 1, 55));
        Assert.False(Status(1, 128, 255)!.Present);
        Assert.Null(NativeLayouts.PowerStatus(new byte[11]));
    }

    [Fact]
    public void UnknownPowerStatusStaysNull() =>
        Assert.Equal(new PowerStatus(null, null, null, null), Status(255, 255, 255));

    [Fact]
    public void ParsesBatteryInformation()
    {
        Assert.Equal(new BatteryCapacity(50000, 40000, 12),
                     NativeLayouts.BatteryInformation(Information(0x80000000, 50000, 40000, 12)));
        Assert.Null(NativeLayouts.BatteryInformation(new byte[35]));
    }

    [Fact]
    public void NonSystemBatteryIsIgnored() =>
        Assert.Null(NativeLayouts.BatteryInformation(Information(0, 50000, 40000, 12)));

    [Fact]
    public void PhysicalAdaptersPreferred()
    {
        Assert.Equal("Intel UHD/NVIDIA RTX".Replace("/", "／"), Sensors.GpuName(
        [
            new("Microsoft Remote Display Adapter", @"rdpidd_indirectdisplay"),
            new("Intel UHD", @"PCI\VEN_8086"),
            new("NVIDIA RTX", @"pci\ven_10de"),
            new("Intel UHD", @"pci\ven_8086"),
        ]));
        Assert.Equal("Microsoft Hyper-V Video",
                     Sensors.GpuName([new("Microsoft Hyper-V Video", @"vmbus\x"), new(" ", null)]));
        Assert.Null(Sensors.GpuName([]));
    }

    [Fact]
    public void HealthSumsBatteries()
    {
        var info = Sensors.Battery(new PowerStatus(true, 80, true, true),
            [new(50000, 40000, 3), new(50000, 45000, 7)], Balanced);
        Assert.Equal(new BatteryInfo(true, 80, 85, 7, "automatic", "acCharging"), info);
    }

    [Fact]
    public void UnknownCapacityGivesNoHealth()
    {
        var info = Sensors.Battery(new PowerStatus(true, 50, false, false),
            [new(0, 40000, 0), new(50000, uint.MaxValue, 0), new(uint.MaxValue, 1, 0)], null);
        Assert.Equal(new BatteryInfo(true, 50, null, null, null, "battery"), info);
    }

    [Fact]
    public void PowerModesAndSources()
    {
        var plugged = new PowerStatus(true, 100, true, false);
        Assert.Equal("low", Sensors.Battery(plugged, [], new("a1841308-3541-4fab-bc81-f87556f1d40a")).PowerMode);
        Assert.Equal("high", Sensors.Battery(plugged, [], new("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c")).PowerMode);
        Assert.Null(Sensors.Battery(plugged, [], Guid.NewGuid()).PowerMode);
        Assert.Equal("ac", Sensors.Battery(plugged, [], null).PowerSource);
    }

    [Fact]
    public void MissingBatteryIsDistinctFromUnreadable()
    {
        Assert.Equal(BatteryInfo.Unavailable, Sensors.Battery(null, [], Balanced));
        Assert.Equal(new BatteryInfo(false, null, null, null, null, null),
                     Sensors.Battery(new PowerStatus(false, null, true, false), [], Balanced));
    }

    [Fact]
    public void ImplausibleTemperaturesAreDropped()
    {
        var info = Sensors.Thermal([0, 318.15, 1000, double.NaN]);
        Assert.Equal(45, info.CpuCelsius!.Value, 6);
        Assert.Null(info.Fans);
        Assert.Null(info.HasFan);
        Assert.Equal(ThermalInfo.Unavailable, Sensors.Thermal([0]));
        Assert.Equal(ThermalInfo.Unavailable, Sensors.Thermal(null));
    }
}
