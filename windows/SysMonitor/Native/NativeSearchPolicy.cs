using System.Runtime.InteropServices;

// 原生呼叫只用到系統內建 DLL，一律從 System32 載入，
// 避免執行檔旁邊（例如下載資料夾）的同名 DLL 被載入。
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
