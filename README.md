# 系統資源監控小工具 (SysMonitor)

跨平台即時電腦資源監控工具，支援 **macOS（Swift 原生 App）** 與 **Windows 11（ASP.NET Core C#）**，安裝腳本會**自動判斷作業系統**並建置對應版本。

## 功能特色

1. **即時監控四大系統資源**
   - **CPU**：總使用率、User / System 百分比、核心數
   - **RAM 記憶體**：使用率、已使用容量 / 總記憶體（GB）
   - **HDD 硬碟**：使用率、已使用 / 可用空間（Windows 支援多磁碟機切換）
   - **Network 網路**：即時總流量、下載 `↓` / 上傳 `↑` 速度與頻寬比例（支援 `100M` / `1G` 基準切換）
2. **沙漏分段狀態用量圖 + 旁側數字顯示**
   - 依據 [狀態用量圖.png](狀態用量圖.png) 繪製 9 階對稱沙漏條（底部綠色 → 黃色 → 橘色 → 頂部紅色，未啟用階為深灰色）。
   - 每個狀態圖示右側皆搭配等寬數字即時顯示百分比 / 網速與詳細數值。
3. **跨平台自動偵測安裝**
   - 自動判斷目前 OS 為 macOS 或 Windows 11，並自動編譯、封裝與安裝對應版本。

## 專案結構

```text
.
├── install.sh                 # 跨平台 Shell 安裝程式（自動偵測 macOS / Windows）
├── install.ps1                # 跨平台 PowerShell 安裝程式（自動偵測 Windows 11 / macOS）
├── install.command            # macOS Finder 雙擊安裝入口
├── install.bat                # Windows 11 雙擊安裝入口
├── macos/                     # macOS 原生 Swift + SwiftUI + AppKit 專案
│   ├── Package.swift
│   ├── bundle.sh              # 編譯 Release 並封裝為 SysMonitor.app
│   └── Sources/SysMonitor/
│       ├── SysMonitorApp.swift       # 主視窗 + macOS 選單列即時狀態
│       ├── SystemMetrics.swift       # Darwin/Mach 核心 API 資源採集
│       ├── HourglassMeterView.swift  # 9 階沙漏狀態圖元件
│       └── DashboardView.swift       # 深色 HUD 儀表板介面
└── windows/                   # Windows 11 ASP.NET Core C# (.NET 8，零外部套件相依)
    └── SysMonitor.Web/
        ├── SysMonitor.Web.csproj
        ├── Program.cs                # 本機 Web 服務 + Edge App 模式獨立視窗啟動
        ├── Services/
        │   └── SystemMetricsService.cs  # Win32 API (GetSystemTimes / GlobalMemoryStatusEx) + DriveInfo + NetworkInterface
        └── wwwroot/
            ├── index.html
            ├── styles.css
            └── app.js                # 9 階沙漏 SVG 圖示與即時更新
```

## 快速安裝（自動判斷 OS）

### macOS
- **方式一（終端機）**：
  ```bash
  ./install.sh
  ```
- **方式二（雙擊）**：在 Finder 雙擊 `install.command`。
- 安裝程式會自動偵測 macOS、使用 Swift 編譯並封裝 `SysMonitor.app`，預設安裝至 `~/Applications/SysMonitor.app`（可加 `--system` 安裝至 `/Applications`），同時支援主視窗置頂與選單列（Menu Bar）即時監控。

### Windows 11
- **環境需求**：[.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)（零第三方 NuGet 套件相依）。
- **方式一（雙擊）**：直接雙擊 `install.bat`。
- **方式二（PowerShell）**：
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\install.ps1
  ```
- 安裝程式會自動偵測 Windows 11、使用 `dotnet publish` 建置並安裝至 `%LOCALAPPDATA%\SysMonitor`，自動建立桌面捷徑 `SysMonitor.lnk`，啟動後會以 Microsoft Edge App 模式開啟獨立監控小視窗（預設連線 `http://127.0.0.1:5288`）。

## 手動開發與測試指令

- **僅檢查 OS 偵測結果（Dry Run）**：
  ```bash
  ./install.sh --dry-run
  ```
- **macOS 僅編譯與封裝**：
  ```bash
  ./macos/bundle.sh
  open ./macos/dist/SysMonitor.app
  ```
- **Windows / 跨平台啟動 ASP.NET Core C# 服務**：
  ```bash
  dotnet run --project windows/SysMonitor.Web/SysMonitor.Web.csproj
  ```
