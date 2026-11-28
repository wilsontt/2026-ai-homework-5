using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SysMonitor.Native;

namespace SysMonitor.Shell;

/// <summary>結束前的詢問；預設與 Esc 都是留下（規格 5.5）。</summary>
[SupportedOSPlatform("windows")]
internal static unsafe class QuitDialog
{
    private const int QuitId = 100, StayId = 101;

    /// <returns>使用者選擇結束程式時為 true。</returns>
    public static bool Confirm(nint owner)
    {
        const string title = "系統資源監控";
        const string instruction = "要結束系統資源監控嗎？";
        const string content = "選「留在工作列」會繼續在背景監控。";
        var strings = new[] { title, instruction, content, "結束程式", "留在工作列" }
            .Select(Marshal.StringToHGlobalUni).ToArray();
        try
        {
            var buttons = stackalloc ShellApi.TaskDialogButton[2];
            buttons[0] = new ShellApi.TaskDialogButton { Id = QuitId, Text = strings[3] };
            buttons[1] = new ShellApi.TaskDialogButton { Id = StayId, Text = strings[4] };
            var config = new ShellApi.TaskDialogConfig
            {
                Size = (uint)sizeof(ShellApi.TaskDialogConfig), Parent = owner,
                Flags = ShellApi.TaskDialogAllowCancel,
                WindowTitle = strings[0], MainInstruction = strings[1], Content = strings[2],
                ButtonCount = 2, Buttons = (nint)buttons, DefaultButton = StayId,
            };
            if (ShellApi.TaskDialogIndirect(in config, out var pressed, 0, 0) == 0) return pressed == QuitId;
            // 自訂按鈕的對話框開不起來時退回是／否
            return ShellApi.MessageBoxW(owner, instruction, title,
                ShellApi.MessageBoxYesNo | ShellApi.MessageBoxWarning | ShellApi.MessageBoxDefaultSecond
                | ShellApi.MessageBoxSetForeground | ShellApi.MessageBoxTopmost) == ShellApi.IdYes;
        }
        finally
        {
            foreach (var pointer in strings) Marshal.FreeHGlobal(pointer);
        }
    }
}
