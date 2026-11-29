using System.Reflection;
using System.Runtime.InteropServices;
using SysMonitor.Native;

namespace SysMonitor.Tests;

public class NativeSearchPathTests
{
    [Fact]
    public void NativeLibrariesLoadOnlyFromSystem32()
    {
        // 測試組件連結主專案的同一份宣告檔，因此帶有相同的組件屬性
        var attribute = typeof(NativeSearchPathTests).Assembly.GetCustomAttribute<DefaultDllImportSearchPathsAttribute>();

        Assert.Equal(DllImportSearchPath.System32, attribute?.Paths);
    }
}
