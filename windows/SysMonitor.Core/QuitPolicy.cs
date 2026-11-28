namespace SysMonitor.Core;

public enum QuitDecision { Terminate, Ask, Ignore }

public static class QuitPolicy
{
    /// <summary>系統發起（登出、關機）一律放行；使用者發起則詢問，對話框已開啟時忽略重複要求（規格 5.5）。</summary>
    public static QuitDecision Decide(bool systemInitiated, bool dialogOpen) =>
        systemInitiated ? QuitDecision.Terminate : dialogOpen ? QuitDecision.Ignore : QuitDecision.Ask;
}

public static class StatusText
{
    /// <summary>工作列圖示的提示文字。</summary>
    public static string Title(double? cpuPercent) => cpuPercent is { } value && double.IsFinite(value)
        ? $"CPU {Math.Round(value, MidpointRounding.AwayFromZero):F0}%" : "CPU --";
}
