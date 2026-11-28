using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace SysMonitor.Native;

/// <summary>工作列圖示、視窗與對話框用到的 Win32 宣告。</summary>
[SupportedOSPlatform("windows")]
internal static unsafe partial class ShellApi
{
    public const int WmDestroy = 0x0002, WmClose = 0x0010, WmQueryEndSession = 0x0011, WmEndSession = 0x0016;
    public const int WmContextMenu = 0x007B, WmTimer = 0x0113, WmLButtonUp = 0x0202, WmRButtonUp = 0x0205;
    public const int WmApp = 0x8000;
    public const uint NimAdd = 0, NimModify = 1, NimDelete = 2;
    public const uint NifMessage = 1, NifIcon = 2, NifTip = 4;
    public const uint ExTopmost = 0x00000008, ExTransparent = 0x00000020, ExToolWindow = 0x00000080;
    public const int GwlExStyle = -20;
    public const int SmallIconWidth = 49;
    public const uint MenuString = 0, TrackReturnCommand = 0x0100, TrackRightButton = 0x0002;
    public const uint SwpNoSize = 0x0001, SwpNoMove = 0x0002, SwpNoZOrder = 0x0004, SwpNoActivate = 0x0010;
    public const nint HwndTopmost = -1, HwndNotTopmost = -2;
    public const int SwRestore = 9;
    public const int VirtualKeyLeftButton = 0x01;
    public const uint DwmExtendedFrameBounds = 9, DwmCloaked = 14;
    public const uint MessageBoxYesNo = 0x04, MessageBoxWarning = 0x30, MessageBoxDefaultSecond = 0x100;
    public const uint MessageBoxSetForeground = 0x10000, MessageBoxTopmost = 0x40000;
    public const int IdYes = 6;
    public const uint TaskDialogAllowCancel = 0x0008;

    [StructLayout(LayoutKind.Sequential)]
    public struct NotifyIconData
    {
        public uint Size;
        public nint Window;
        public uint Id, Flags, CallbackMessage;
        public nint Icon;
        public fixed char Tip[128];
        public uint State, StateMask;
        public fixed char Info[256];
        public uint Version;
        public fixed char InfoTitle[64];
        public uint InfoFlags;
        public Guid Item;
        public nint BalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WindowClass
    {
        public uint Size, Style;
        public nint WindowProcedure;
        public int ClassExtra, WindowExtra;
        public nint Instance, Icon, Cursor, Background, MenuName, ClassName, SmallIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Message
    {
        public nint Window;
        public uint Id;
        public nint WParam, LParam;
        public uint Time;
        public int X, Y;
        public uint Private;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct IconInfo
    {
        public int IsIcon;
        public uint HotspotX, HotspotY;
        public nint Mask, Color;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BitmapInfoHeader
    {
        public uint Size;
        public int Width, Height;
        public ushort Planes, BitCount;
        public uint Compression, SizeImage;
        public int XPixelsPerMeter, YPixelsPerMeter;
        public uint ColorsUsed, ColorsImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    public struct Point { public int X, Y; }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct TaskDialogButton
    {
        public int Id;
        public nint Text;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct TaskDialogConfig
    {
        public uint Size;
        public nint Parent, Instance;
        public uint Flags, CommonButtons;
        public nint WindowTitle, MainIcon, MainInstruction, Content;
        public uint ButtonCount;
        public nint Buttons;
        public int DefaultButton;
        public uint RadioButtonCount;
        public nint RadioButtons;
        public int DefaultRadioButton;
        public nint VerificationText, ExpandedInformation, ExpandedControlText, CollapsedControlText;
        public nint FooterIcon, Footer, Callback, CallbackData;
        public uint Width;
    }

    // ── 視窗與訊息 ──
    [LibraryImport("user32.dll", SetLastError = true)]
    public static partial ushort RegisterClassExW(in WindowClass windowClass);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    public static partial nint CreateWindowExW(uint exStyle, string className, string windowName, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

    [LibraryImport("user32.dll")]
    public static partial nint DefWindowProcW(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DestroyWindow(nint window);

    [LibraryImport("user32.dll")]
    public static partial int GetMessageW(out Message message, nint window, uint minimum, uint maximum);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool TranslateMessage(in Message message);

    [LibraryImport("user32.dll")]
    public static partial nint DispatchMessageW(in Message message);

    [LibraryImport("user32.dll")]
    public static partial void PostQuitMessage(int exitCode);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool PostMessageW(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial uint RegisterWindowMessageW(string name);

    [LibraryImport("user32.dll")]
    public static partial nint SetTimer(nint window, nint id, uint milliseconds, nint callback);

    [LibraryImport("kernel32.dll")]
    public static partial nint GetModuleHandleW(nint name);

    // ── 圖示與選單 ──
    [LibraryImport("shell32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool Shell_NotifyIconW(uint message, in NotifyIconData data);

    [LibraryImport("user32.dll")]
    public static partial int GetSystemMetrics(int index);

    [LibraryImport("gdi32.dll")]
    public static partial nint CreateDIBSection(nint context, in BitmapInfoHeader header, uint usage,
        out nint bits, nint section, uint offset);

    [LibraryImport("gdi32.dll")]
    public static partial nint CreateBitmap(int width, int height, uint planes, uint bitCount, byte* bits);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DeleteObject(nint handle);

    [LibraryImport("user32.dll")]
    public static partial nint CreateIconIndirect(in IconInfo info);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DestroyIcon(nint icon);

    [LibraryImport("user32.dll")]
    public static partial nint CreatePopupMenu();

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool AppendMenuW(nint menu, uint flags, nint id, string text);

    [LibraryImport("user32.dll")]
    public static partial int TrackPopupMenu(nint menu, uint flags, int x, int y, int reserved, nint window,
        nint rectangle);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DestroyMenu(nint menu);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetCursorPos(out Point point);

    // ── 其他程式的視窗 ──
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool EnumWindows(delegate* unmanaged<nint, nint, int> callback, nint parameter);

    [LibraryImport("user32.dll")]
    public static partial int GetClassNameW(nint window, char* buffer, int capacity);

    [LibraryImport("user32.dll")]
    public static partial int GetWindowTextW(nint window, char* buffer, int capacity);

    [LibraryImport("user32.dll")]
    public static partial uint GetWindowThreadProcessId(nint window, out uint processId);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsWindow(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsWindowVisible(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsIconic(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsZoomed(nint window);

    [LibraryImport("user32.dll")]
    public static partial nint GetWindowLongPtrW(nint window, int index);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetWindowRect(nint window, out Rect rectangle);

    [LibraryImport("user32.dll")]
    public static partial uint GetDpiForWindow(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height,
        uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ShowWindow(nint window, int command);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetForegroundWindow(nint window);

    [LibraryImport("user32.dll")]
    public static partial short GetAsyncKeyState(int key);

    [LibraryImport("dwmapi.dll")]
    public static partial int DwmGetWindowAttribute(nint window, uint attribute, void* value, uint size);

    // ── 對話框 ──
    [LibraryImport("comctl32.dll")]
    public static partial int TaskDialogIndirect(in TaskDialogConfig config, out int button, nint radio,
        nint verification);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int MessageBoxW(nint window, string text, string caption, uint type);
}
