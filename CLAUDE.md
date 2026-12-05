# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

SysMonitor：常駐選單列／工作列的電腦監控工具。macOS（Swift）與 Windows（C#）是兩支獨立程式，行為依同一份規格。使用方式與已知限制見 `README.md`。

## 指令

從專案根目錄執行。

```bash
./macos/test.sh                                   # macOS 全部測試（Swift Testing）
./macos/test.sh --filter TopAppsTests             # 單一測試檔（或給測試函式名稱）
./macos/bundle.sh                                 # macos/dist/SysMonitor.app
./windows/test.sh                                 # Windows 版測試（xUnit，可在 macOS 跑）
./windows/test.sh --filter "FullyQualifiedName~SensorsTests"
./windows/publish.sh                              # windows/dist/SysMonitor.exe
```

macOS 指令需以 `arch -arm64` 執行 Swift（shell 在 Rosetta 下時）；腳本已處理。

建置沒有獨立的 lint；警告視為錯誤（`windows/Directory.Build.props`），macOS 也應維持 0 警告。

### 沙箱內

- .NET 一律設定 `DOTNET_CLI_TELEMETRY_OPTOUT=1`。
- `dotnet test`／`build` 不加下列設定會卡住：

```bash
cd windows
export NUGET_PACKAGES="$PWD/../.local/nuget" DOTNET_CLI_HOME="$PWD/../.local/dotnet" \
  DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 MSBUILDDISABLENODEREUSE=1 DOTNET_CLI_USE_MSBUILD_SERVER=0
dotnet test SysMonitor.Tests --no-restore --disable-build-servers -m:1 -p:UseSharedCompilation=false
```

- `publish.sh` 需要還原套件時，沙箱內連 NuGet 會在 TLS 失敗；套件已在 `.local/nuget` 時，套用上述環境變數即可在沙箱內發佈。
- SwiftPM 自帶沙箱與外層衝突；`macos/*.sh` 可用 `SWIFT_BUILD_FLAGS` 附加參數（例如 `--disable-sandbox`）。
- 沙箱不能開啟 App；畫面行為由使用者依驗收清單確認。

## 架構

兩邊分層相同：**Core 放純邏輯並有測試，App 只做系統讀值與畫面**。新邏輯一律放 Core。

| 職責 | macOS | Windows |
| :--- | :--- | :--- |
| 模型、換算、排行、版面與視窗規則 | `macos/Sources/SysMonitorCore` | `windows/SysMonitor.Core` |
| 系統讀值 | Core 內 `Darwin*.swift`、`SMC.swift` | `windows/SysMonitor`（`Windows*Source.cs`、`BatteryReader.cs`、`PdhCounter.cs`、`Native/`） |
| 畫面與常駐圖示 | `macos/Sources/SysMonitor`（AppKit／SwiftUI） | `windows/SysMonitor/Shell`（Windows Forms 自繪） |

資料流：系統來源介面（`MetricsSource`／`IMetricsSource`、`ProcessSource`／`IProcessSource`）→ `Sampler`（保存前次樣本、快取、取樣範圍）→ `Snapshot` → `DetailRows` → 畫面。排行是另一條：`TopSampler` → 排名函式 → 清單，只在排行頁開啟時取樣。測試以假的來源介面驅動，不碰真實系統。

- Windows 測試專案只參照 Core；要檢查結構大小的原生宣告以 `<Compile Include Link>` 連結進測試專案，新增 `Native/` 結構時照做。
- Win32 位元組解析寫在 Core（`NativeLayouts.cs`、`TopParsing.cs`），以固定位移測試。
- Windows 版 `SysMonitor` 專案在 macOS 只能建置，無法執行。

## 不可違反的規則

- 讀不到的值是 `null`，畫面顯示「無法讀取」；不得用 0 或假數據代替。推估值標「推估」。唯一例外：溫度列細項的 GPU、硬碟溫度顯示「--」（規格 5.3）。
- 兩平台 `--dump-json` 結構相同（規格 5.3）；改模型時兩邊一起改。
- `spec/hourglass.json` 是兩平台色階的共用測試向量。
- 出貨程式零第三方套件（xUnit 僅測試用）、不需管理員權限、不開網路連接埠。
- macOS 非公開介面集中在單一檔案並各自容錯。
- 不在輸出、log 或檔案中印出或寫入任何機密；需要機密時放 .env 或系統鑰匙圈，而且 .env 必須列在 .gitignore；讀取其他工具的設定檔只讀不改。這樣之後讓 AI Agent 擴充功能時，它也會遵守同樣的界線。

## 流程與文件

- SDD：規格 → 計畫 → 實作（TDD）→ 人工驗收。
- `1.docs/analysis/`：規格與設計；主規格 `2026-11-26-sysmonitor-design.md`。行為變更先改它與 `README.md`。
- `1.docs/plans/`、`1.docs/acceptance/`：各階段計畫與驗收紀錄。
- 不修改三份原始文件：`analysis/20261126_利用AI開發小工具構想.md`、`analysis/product_overview.md`、`plans/implementation_plan.md`。後兩者描述的是舊版，與主規格衝突時以主規格為準。
- 文件與對話使用正體中文（臺灣用語）。
- 只做本機提交，不推送遠端。
