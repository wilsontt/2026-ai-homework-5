using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using SysMonitor.Native;

namespace SysMonitor.Tests;

/// <summary>Win32 結構大小（x64 SDK 值）；大小錯誤時系統呼叫會默默失敗。</summary>
// 只量大小、不呼叫系統，在任何平台都能跑
[SupportedOSPlatform("windows")]
public class NativeStructTests
{
    [Fact]
    public void SizesMatchWindowsSdk()
    {
        Assert.Equal(64, Unsafe.SizeOf<SystemApi.MemoryStatusEx>());
        Assert.Equal(976, Unsafe.SizeOf<ShellApi.NotifyIconData>());
        Assert.Equal(80, Unsafe.SizeOf<ShellApi.WindowClass>());
        Assert.Equal(48, Unsafe.SizeOf<ShellApi.Message>());
        Assert.Equal(32, Unsafe.SizeOf<ShellApi.IconInfo>());
        Assert.Equal(40, Unsafe.SizeOf<ShellApi.BitmapInfoHeader>());
        Assert.Equal(16, Unsafe.SizeOf<ShellApi.Rect>());
        // commctrl.h 以 1 位元組對齊
        Assert.Equal(160, Unsafe.SizeOf<ShellApi.TaskDialogConfig>());
        Assert.Equal(12, Unsafe.SizeOf<ShellApi.TaskDialogButton>());
    }
}
