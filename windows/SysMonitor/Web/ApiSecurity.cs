using System.Security.Cryptography;
using System.Text;

namespace SysMonitor.Web;

/// <summary>本機服務的存取檢查（規格 7.3）。</summary>
public static class ApiSecurity
{
    public const string TokenHeader = "X-SysMonitor-Token";

    public static string NewToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    /// <summary>Host 必須正是本服務位址，擋下 DNS rebinding。</summary>
    public static bool IsLocalHost(string? host, int port) => host == $"127.0.0.1:{port}";

    public static bool IsValidToken(string? provided, string expected) =>
        provided is not null && CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(provided), Encoding.UTF8.GetBytes(expected));
}
