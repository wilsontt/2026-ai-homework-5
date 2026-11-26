# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## 專案概觀

SysMonitor：電腦資源監控小工具，macOS（Swift / SwiftUI / AppKit）與 Windows 11（ASP.NET Core .NET 8 + Edge App 視窗）是**兩套各自獨立的實作**，不共用程式碼。兩邊皆零第三方套件相依。

## 規格文件與現況落差（動工前必讀）

現有程式碼是 v1，目標規格是 v2，兩者差異很大：

| 文件 | 角色 |
| :--- | :--- |
| `20261126_利用AI開發小工具構想.md` | 需求原稿，**不得修改** |
| `1.docs/product_overview.md` | v2 產品介紹，**不得修改** |
| `1.docs/implementation_plan.md` | v2 實作計畫（檔內狀態：待核准後開始實作），含分階段提交與驗收步驟 |
| `README.md` | 描述 v1 現況；功能行為變更時需同步更新 |

- **v1（現況）**：CPU、RAM、單一磁碟、Network 四項；啟動即開主視窗；以 `install.*` 腳本偵測 OS 後安裝。
- **v2（目標）**：加上 GPU、電池、溫度與風扇、全部磁碟區、各項目 Top 10 APP；免安裝、不判斷 OS；啟動只常駐選單列／工作列；關閉常駐圖示時詢問「結束」或「留下」；移除 `install.*`、`.local/`、`Library/`。

計畫中提到的 `--dump-json`、`/api/top-apps`、`/api/request-close-tray`、`build-portable.ps1` 等在 v1 **尚不存在**。

## 常用指令

目前沒有測試專案、也沒有 lint 設定，因此無「執行單一測試」的指令；以建置成功與實際執行結果驗證。

```bash
# macOS：編譯並封裝 macos/dist/SysMonitor.app
./macos/bundle.sh
./macos/bundle.sh ~/Applications      # 同時複製到指定目錄
open ./macos/dist/SysMonitor.app

# Windows 版（macOS 上也能啟動做冒煙測試）
dotnet build windows/SysMonitor.Web/SysMonitor.Web.csproj -c Release
dotnet run --project windows/SysMonitor.Web/SysMonitor.Web.csproj -- --no-browser --port=5288
curl 'http://127.0.0.1:5288/api/metrics?scaleMbps=100'
curl 'http://127.0.0.1:5288/api/health'
node --check windows/SysMonitor.Web/wwwroot/app.js

# v1 安裝腳本的 OS 偵測（不實際安裝）
./install.sh --dry-run
```

環境注意事項：

- 本機 shell 可能跑在 Rosetta（x86_64）下，直接執行 `swift` 會出現 `libxcrun.dylib ... missing compatible architecture`。改用 `arch -arm64 swift ...`；`bundle.sh` 已自行處理。
- `bundle.sh` 直接呼叫 `swiftc`，**不經過** `Package.swift`。新增系統 framework（例如 `IOKit`）要加到 `bundle.sh` 的 `-framework` 清單；`Info.plist` 內容也寫死在該腳本的 heredoc。模組快取位於 `/tmp/sysmonitor-swift-module-cache`，沙箱內可能無法寫入。
- 專案根目錄與 `windows/SysMonitor.Web/` 下的 `.local/`、`Library/` 是 `.NET` CLI 產生的暫存資料夾，不是原始碼。

## 架構

### macOS（`macos/Sources/SysMonitor/`）

- 進入點是 `SysMonitorApp.swift` 的 `SysMonitorMain`（非 SwiftUI `App`），由 `AppDelegate` 手動管理 `NSWindow` 與 `NSStatusItem`。
- `SystemMetrics.swift` 的 `SystemMonitorService` 以 Timer 取樣（Mach `host_processor_info` / `host_statistics64`、`getifaddrs`），發布 `@Published snapshot`；同一個實例同時驅動 SwiftUI 儀表板與選單列標題。
- CPU 與網路是**兩次取樣的差值**，所以服務需保留前次計數，初始化時先預讀一次。網路只計 `en*` 與 `pdp_ip*` 介面。

### Windows（`windows/SysMonitor.Web/`）

- `Program.cs`：只綁 `127.0.0.1` 的 minimal API + 靜態前端，啟動後開 Edge `--app` 視窗。
- `Services/SystemMetricsService.cs`：Singleton，用 Win32 P/Invoke、`DriveInfo`、`NetworkInterface` 採集；差值計數器是共享狀態，以 lock 保護。多個用戶端同時輪詢會互相縮短取樣區間。
- 非 Windows 平台走 fallback（CPU 只反映本行程、記憶體取自 GC 資訊），**數值只供冒煙測試**，不能用來驗證正確性。
- `wwwroot/app.js` 以原生 JS 輪詢 `/api/metrics` 並產生 SVG；沒有打包流程。C# record 欄位在 JSON 中為 camelCase，改欄位需同步改 `app.js`。

### 跨平台必須一致的 9 階沙漏色條

依 `狀態用量圖.png`：寬度比例、由下往上的 9 個顏色、點亮階數公式（`< 0.5%` 為 0，否則四捨五入到 1–9）。同一套邏輯**重複寫在三處**，修改時要一起改：

1. `macos/.../HourglassMeterView.swift`
2. `macos/.../SysMonitorApp.swift` 的 `renderMiniHourglassIcon`（選單列圖示）
3. `windows/.../wwwroot/app.js`
