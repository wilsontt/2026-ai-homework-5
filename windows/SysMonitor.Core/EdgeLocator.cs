namespace SysMonitor.Core;

/// <summary>尋找 Microsoft Edge 與組出啟動參數。</summary>
public static class EdgeLocator
{
    public const string MissingMessage = "找不到 Microsoft Edge。請先安裝 Microsoft Edge，再點一次工作列圖示。";

    public static string? Find(IEnumerable<string> programFolders, Func<string, bool> exists) =>
        programFolders.Where(folder => !string.IsNullOrEmpty(folder))
            .Select(folder => Path.Combine(folder, "Microsoft", "Edge", "Application", "msedge.exe"))
            .FirstOrDefault(exists);

    /// <summary>專屬設定檔讓視窗與使用者平常的 Edge 分開；權杖放在網址片段，不會送到伺服器紀錄。</summary>
    public static IReadOnlyList<string> Arguments(int port, string token, string profile, PixelSize size) =>
    [
        $"--app=http://127.0.0.1:{port}/#{token}",
        $"--user-data-dir={profile}",
        "--no-first-run",
        "--no-default-browser-check",
        $"--window-size={size.Width},{size.Height}",
    ];
}
