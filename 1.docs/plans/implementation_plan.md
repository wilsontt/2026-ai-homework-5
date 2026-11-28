# SysMonitor 跨平台系統資源監控免安裝小工具 — 實作計畫 (Implementation Plan)

> 狀態：**已依最新修訂版構想與產品介紹完成對齊，待核准後開始實作**
> 依據文件（均保留原貌不更動）：
> - 構想原稿：[20261126_利用AI開發小工具構想.md](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/20261126_利用AI開發小工具構想.md)
> - 產品介紹：[1.docs/product_overview.md](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/1.docs/product_overview.md)
> - 視覺參考：[狀態用量圖.png](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/狀態用量圖.png)

## Goal Description

打造一款 **免安裝、不判斷 OS、常駐於選單列／工作列** 的跨平台電腦資源監控工具 **SysMonitor**，分別以 **macOS（Swift）** 與 **Windows 11（ASP.NET Core C# + Edge 獨立視窗）** 實作：

1. **完整 7 大監控模組（含多磁碟區）**：
   - **CPU、GPU、RAM 記憶體**使用率與細項。
   - **HDD 硬碟**：**列出每一個已掛載磁碟區**的使用量（每個磁碟區獨立顯示一條色條＋數字）。
   - **Network 網路**：即時下載 / 上傳速度與頻寬比例。
   - **電池使用**：電力模式（低耗電 / 一般 / 高效能 / 插電狀態）與電池健康度（最大容量 %、循環次數）。
   - **風扇監控**：CPU、GPU、HDD/SSD 溫度（°C）與風扇轉速（RPM）。
2. **使用量狀態與互動**：
   - **直向 9 階堆疊色條**（比照 `狀態用量圖.png` 之對稱沙漏寬度輪廓，由下往上 綠 → 黃 → 橘 → 紅，未使用為灰），圖示旁邊即時顯示清晰數字。
   - **點一下任一監控項目，跳出前 10 個高佔比使用的 APP（Top 10）**（全 7 類項目皆支援）。
3. **常駐生命週期與視窗行為（核心互動規範）**：
   - **啟動時不自動打開主視窗**：只常駐在 macOS 頂部選單列（Menu Bar）或 Windows 11 工作列系統匣（System Tray）。
   - **點常駐圖示才跳出明細**：明細裡每個監控項目（含每一個硬碟磁碟區）各有一條直向 9 階色條加數字。
   - **關閉明細不等於結束程式**：關掉明細視窗後，程式仍持續常駐於選單列／工作列。
   - **關閉常駐圖示時跳出詢問對話框**：明確詢問使用者要「**結束程式**」，還是「**留在選單列／工作列**」（絕不靜默直接關閉）。

### 構想文件與產品介紹一致性檢核

已完整比對 [20261126_利用AI開發小工具構想.md](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/20261126_利用AI開發小工具構想.md) 與 [1.docs/product_overview.md](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/1.docs/product_overview.md)，兩者核心規格已完全對齊：

| 規格項目 | 構想文件 | `product_overview.md` | 計畫實作方式 |
| :--- | :--- | :--- | :--- |
| 監控項目 | CPU/GPU/RAM、HDD 每一個磁碟區、Network、電池（電力模式＋健康度）、風扇（CPU/GPU/HDD 溫度＋風速） | 完全一致 | 雙平台皆完整實作（Windows 採方案 A 零依賴 WMI，不支援感測器誠實標示） |
| 狀態用量圖 | `狀態用量圖.png`：直向 9 階堆疊色條，綠→黃→橘→紅，未使用為灰，旁加數字 | 9 階沙漏色階圖，由下往上綠→黃→橘→紅，未點亮為灰，旁加大字數字 | 精準重現 `狀態用量圖.png`（直向 9 階堆疊＋對稱沙漏輪廓），並於明細每列右側顯示等寬數字 |
| 點擊互動 | 點一下任一監控項目，跳出前 10 高佔比 APP | 點常駐圖示開明細 → 再點任一項目看前 10 高佔比 APP | 全 7 類皆支援 Top 10 APP 彈窗（含各硬碟磁碟區項目） |
| 啟動與常駐 | 常駐選單列/工作列，啟動不開主視窗；點圖示才開明細 | 完全一致 | macOS 使用 `LSUIElement` + `NSStatusItem`；Windows 使用 Win32 `Shell_NotifyIconW`（無黑框 `WinExe`），點圖示才開 Edge `--app` 明細視窗 |
| 關閉與結束 | 關閉明細≠結束；關閉常駐圖示時詢問要結束還是留在選單列/工作列 | 完全一致 | 關閉明細只隱藏/關閉視窗；執行關閉常駐圖示或結束時彈出系統確認視窗（「結束程式」vs「留在選單列/工作列」） |
| 安裝模式 | 免安裝，不判斷 OS | 免安裝 `.app` / `.exe` | 刪除所有舊安裝腳本（`install.*`）與暫存目錄（`.local/`、`Library/`） |

### 系統與生命週期架構圖

```mermaid
stateDiagram-v2
    [*] --> Resident: 雙擊免安裝 App 啟動\n(不開啟主視窗)
    Resident --> DetailOpen: 點擊選單列 / 工作列常駐圖示
    DetailOpen --> Top10Open: 點擊明細中任一監控項目
    Top10Open --> DetailOpen: 關閉 Top 10 彈窗
    DetailOpen --> Resident: 關閉明細視窗\n(程式繼續常駐)
    Resident --> ConfirmExit: 選擇「關閉常駐圖示 / 結束」
    DetailOpen --> ConfirmExit: 點擊「關閉常駐圖示 / 結束」
    ConfirmExit --> Resident: 選擇「留在選單列 / 工作列」
    ConfirmExit --> [*]: 選擇「結束程式」
```

---

## User Review Required

> [!IMPORTANT]
> **Windows 11 常駐工作列圖示（零外部套件實現方式）**
> 為同時滿足「**ASP.NET Core C# + Edge 獨立視窗（啟動不自動開）**」、「**零外部 NuGet 套件（方案 A）**」與「**工作列系統匣常駐圖示 + 詢問對話框**」，Windows 版將透過純 Win32 P/Invoke（`shell32.dll` `Shell_NotifyIconW`、`user32.dll` 訊息迴圈 / `TrackPopupMenu` / `MessageBoxW`）直接內建工作列常駐圖示：
> - 啟動時背景啟動本機 ASP.NET Core 服務（`127.0.0.1:5288`），**不彈黑框（`WinExe`）、不自動開啟 Edge 視窗**。
> - **左鍵點工作列圖示**：開啟 Edge `--app=http://127.0.0.1:5288` 獨立明細視窗（關閉此視窗不影響背景常駐）。
> - **右鍵點工作列圖示**：顯示「開啟監控明細」、「關閉常駐圖示／結束」，選擇後彈出確認視窗詢問「**要結束 SysMonitor，還是繼續留在工作列？**」。

> [!NOTE]
> **macOS 選單列（Menu Bar）互動設計**
> - 以 `LSUIElement = true` + `NSApplication.setActivationPolicy(.accessory)` 啟動，不佔用 Dock、不自動開啟主視窗。
> - 頂部選單列常駐顯示迷你 9 階色條與精簡即時數值；**點一下常駐圖示**開啟明細面板（Popover／浮動視窗）。
> - 明細內提供「關閉明細（留在選單列）」與「關閉常駐圖示」按鈕，點擊「關閉常駐圖示」或右鍵選單「結束」皆彈出 `NSAlert` 詢問「**結束程式**」或「**留在選單列**」。

---

## Proposed Changes

### 0. Git 版本控制初始化（最先執行）

在刪除任何舊檔或修改程式碼之前，先建立本機 Git 版本庫並留存基準紀錄，確保後續每階段重構皆可清楚比對與回溯。

#### [MODIFY] [.gitignore](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/.gitignore)
- 補充忽略 `windows/dist/`、`.local/`、`Library/`，確保編譯產物與 `.NET` CLI 暫存資料夾不會進入版控。

#### Git 初始化與分階段提交規劃
1. **初始化本機倉庫**：執行 `git init -b main`（沿用既有全域設定 `wilsontt <wilsontt@icloud.com>`，僅操作本機，不推送遠端）。
2. **建立基準提交（Baseline Commit）**：將目前構想原稿（`20261126_利用AI開發小工具構想.md`）、`狀態用量圖.png`、`1.docs/` 與現有 v1 檔案納入第一次 commit，保留完整修改軌跡。
3. **後續原子化提交節奏（Atomic Commits）**：
   - `chore: initialize git repository and baseline snapshot`
   - `chore: remove legacy installer scripts and temp directories`
   - `feat(macos): implement portable menu-bar SysMonitor with GPU, battery, thermal/fan, multi-disk and Top 10 apps`
   - `feat(windows): implement portable ASP.NET Core + Win32 tray + Edge detail SysMonitor`
   - `docs: sync README with portable SysMonitor user guide`

---

### 1. 清理舊安裝腳本與暫存檔案

因構想已明確改為「免安裝，不判斷 OS」，在完成 Git 基準提交後全數刪除上一輪產生的安裝檔與暫存目錄：

#### [DELETE] [install.sh](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/install.sh)
#### [DELETE] [install.ps1](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/install.ps1)
#### [DELETE] [install.command](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/install.command)
#### [DELETE] [install.bat](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/install.bat)
#### [DELETE] `.local/`、`Library/`（先前 `.NET` 預設目錄產生的暫存資料夾）

---

### 2. macOS Swift 免安裝常駐 App (`macos/`)

#### [NEW] [HardwareSensors.swift](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/macos/Sources/SysMonitor/HardwareSensors.swift)
- 封裝 `IOKit` 無需 `sudo` 的原生讀取：
  - **GPU**：`IOAccelerator` → `PerformanceStatistics`（`Device Utilization %`、`Renderer Utilization %`、`Tiler Utilization %`、`In use system memory`）。
  - **電池**：`AppleSmartBattery`（電量 %、`AppleRawMaxCapacity / DesignCapacity` 健康度 %、`CycleCount`、插電/充電狀態）＋ `ProcessInfo.isLowPowerModeEnabled` / `pmset -g`（電力模式：低耗電 / 一般 / 高效能）。
  - **溫度與風扇**：`IOHIDEventSystemClient` 讀取 CPU（PMU/SoC）、GPU、NVMe SSD 溫度（°C）；`AppleSMC` 讀取風扇數量與 RPM（無風扇機型標示「靜音無風扇」並顯示 `ThermalState`）。

#### [NEW] [TopAppsService.swift](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/macos/Sources/SysMonitor/TopAppsService.swift)
- 支援全 7 類別的 Top 10 高佔比 APP 採集（背景非同步執行，整合 `NSRunningApplication` 圖示與友善名稱）：
  - `cpu`：`ps -axo pid,pcpu,comm` 彙整同 App 排序前 10。
  - `ram`：`ps -axo pid,pmem,rss,comm` 依實際佔用 MB 排序前 10。
  - `gpu`：結合圖形進程與高運算負荷排序前 10。
  - `hdd`：`proc_pid_rusage`（`ri_diskio_bytesread + ri_diskio_byteswritten` 差值）排序前 10。
  - `network`：`nettop -P -L 1 -J bytes_in,bytes_out` 排序前 10。
  - `battery`：依綜合耗能影響力（CPU % + 磁碟 I/O 活躍度）排序前 10。
  - `thermal`：依高發熱負荷（CPU % + 圖形/運算活躍度）排序前 10。

#### [NEW] [TopAppsPopoverView.swift](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/macos/Sources/SysMonitor/TopAppsPopoverView.swift)
- 點擊明細中任一監控項目時彈出（支援返回明細或獨立浮動顯示），列出 #1–#10 APP 圖示、名稱、PID、迷你佔比條與數值，附即時重新整理鈕。

#### [MODIFY] [SystemMetrics.swift](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/macos/Sources/SysMonitor/SystemMetrics.swift)
- **HDD 改為多磁碟區清單 `disks: [DiskMetrics]`**：透過 `FileManager.default.mountedVolumeURLs(includingResourceValuesForKeys:options:[.skipHiddenVolumes])` 列出**每一個磁碟區**（卷宗名稱、掛載路徑、使用率 %、已用/可用/總容量），避免重複計算同一個 APFS 容器內的系統輔助卷宗。
- 納入 `GPUMetrics`、`BatteryMetrics`、`ThermalFanMetrics`，全面實作 `Codable` 支援 `--dump-json` 自動化驗證。

#### [MODIFY] [HourglassMeterView.swift](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/macos/Sources/SysMonitor/HourglassMeterView.swift)
- 維持精準的「直向 9 階堆疊沙漏色條（綠→黃→橘→紅，未點亮為灰）」，支援明細列緊湊尺寸與選單列迷你圖示尺寸。

#### [MODIFY] [DashboardView.swift](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/macos/Sources/SysMonitor/DashboardView.swift)
- 改為符合「**點圖示跳出明細，明細裡每個監控項目一條色條加數字**」的清晰明細清單／卡片佈局：
  - CPU、GPU、RAM、**HDD（每一個磁碟區各一列色條＋數字）**、Network、電池（電力模式＋健康度）、風扇與溫度（CPU/GPU/HDD 溫度＋風速 RPM）。
  - 每一列皆可點擊（Hover 高亮＋提示箭頭），點一下即展開該項目的 **Top 10 高佔比 APP**。
  - 底部提供更新頻率切換、網路基準切換、「關閉明細（留在選單列）」與「關閉常駐圖示…」按鈕。

#### [MODIFY] [SysMonitorApp.swift](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/macos/Sources/SysMonitor/SysMonitorApp.swift)
- 改為選單列常駐模式（`app.setActivationPolicy(.accessory)`），**啟動時不自動開啟主視窗**。
- **左鍵點選單列圖示**：開啟／收合明細面板（`NSPanel` / `NSPopover`，關閉面板不結束程式）。
- **右鍵點選單列圖示（或按明細中的關閉常駐圖示）**：呼叫 `confirmCloseTrayIcon()` 彈出 `NSAlert` 詢問：「**要結束 SysMonitor，還是留在選單列？**」（按鈕：`留在選單列` / `結束程式`）。
- 支援 `--dump-json` CLI 測試模式。

#### [MODIFY] [bundle.sh](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/macos/bundle.sh)
- 改為純免安裝打包腳本：連結 `-framework IOKit`，在 `Info.plist` 設定 `LSUIElement = true`，產出雙擊即常駐選單列的免安裝 `macos/dist/SysMonitor.app`。

---

### 3. Windows 11 ASP.NET Core C# + Edge 獨立視窗免安裝 App (`windows/SysMonitor.Web/`)

#### [NEW] [WindowsTrayHost.cs](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/windows/SysMonitor.Web/Services/WindowsTrayHost.cs)
- 僅於 Windows 執行時啟用，使用純 Win32 P/Invoke（`Shell_NotifyIconW`、`CreateWindowExW`、`CreatePopupMenu`、`TrackPopupMenu`、`MessageBoxW`），**零第三方套件**：
  - 啟動時在 Windows 11 工作列系統匣建立常駐圖示，**不自動開啟 Edge 視窗**。
  - **左鍵點擊常駐圖示**：呼叫 Microsoft Edge App 模式（`msedge.exe --app=http://127.0.0.1:5288 --window-size=480,720`）開啟明細獨立視窗；關閉 Edge 視窗時程式持續常駐背景。
  - **右鍵點擊常駐圖示**：彈出原生選單（「開啟監控明細」、「關閉常駐圖示…」）。
  - **選擇「關閉常駐圖示…」**（或從明細介面呼叫 `POST /api/request-close-tray`）：彈出原生 `MessageBoxW` 詢問「**要結束 SysMonitor，還是繼續留在工作列？**」（`是` = 結束程式並移除圖示；`否` = 留在工作列）。

#### [MODIFY] [SystemMetricsService.cs](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/windows/SysMonitor.Web/Services/SystemMetricsService.cs)
- **HDD 改為列出每一個磁碟區 `Disks: DiskMetrics[]`**：列舉全部已就緒的本地／外接磁碟機（如 `C:\`、`D:\`、`E:\`），每一個皆計算使用率 %、已用與剩餘容量。
- 採**方案 A（零外部套件）**補齊：
  - **GPU**：背景輪詢 Windows Performance Counter / PowerShell CIM 讀取 `GPU Engine` 使用率與顯卡名稱（支援時顯示真實數值，不支援時明確標示）。
  - **電池**：Win32 `GetSystemPowerStatus`（電量、充電、省電模式）＋ `PowerGetActiveScheme`（電力模式名稱）＋ WMI `root\wmi` `BatteryStaticData` / `BatteryFullChargedCapacity`（電池健康度 %）。
  - **風扇與溫度**：WMI `MSAcpi_ThermalZoneTemperature`、`Win32_Fan`、Storage Reliability Counter（硬碟溫度）；裝置未開放感測器時誠實回傳 `available: false` 供前端標示。

#### [NEW] [TopAppsService.cs](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/windows/SysMonitor.Web/Services/TopAppsService.cs)
- 支援全 7 類別（`cpu`、`gpu`、`ram`、`hdd`、`network`、`battery`、`thermal`）的前 10 高佔比進程查詢（使用 `Process.GetProcesses()` 時間差計算 CPU %、`WorkingSet64` 計算 RAM、Win32 `GetProcessIoCounters` 計算磁碟 I/O 與能源／發熱影響力排序）。

#### [MODIFY] [Program.cs](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/windows/SysMonitor.Web/Program.cs)
- 啟動時**不自動開啟瀏覽器／Edge 視窗**，改由 `WindowsTrayHost` 監聽工作列常駐圖示點擊事件才開啟 Edge 獨立明細視窗。
- 新增 `GET /api/top-apps?category={category}`、`POST /api/request-close-tray`（觸發「結束或留在工作列」詢問視窗）與 `--dump-json` 自動化測試參數。

#### [MODIFY] [index.html](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/windows/SysMonitor.Web/wwwroot/index.html) / [styles.css](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/windows/SysMonitor.Web/wwwroot/styles.css) / [app.js](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/windows/SysMonitor.Web/wwwroot/app.js)
- 明細介面採清晰直向列表設計：每個監控項目（CPU、GPU、RAM、**每一個 HDD 磁碟區**、Network、電池、風扇與溫度）各顯示一條 **直向 9 階堆疊沙漏色條 SVG + 右側大字數字與細項**。
- 點擊任一項目即跳出 **Top 10 高佔比 APP Modal**。
- 右上／底部提供「關閉常駐圖示…」按鈕（呼叫 `/api/request-close-tray` 觸發「結束程式 vs 留在工作列」詢問）；直接按視窗 `X` 關閉明細則自動留在工作列。

#### [NEW] [build-portable.ps1](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/windows/build-portable.ps1)
- 以 `-p:OutputType=WinExe -r win-x64 --self-contained true -p:PublishSingleFile=true` 建置無黑框、單一免安裝執行檔 `windows/dist/SysMonitor.exe`。

---

### 4. 文件同步

#### [MODIFY] [README.md](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/README.md)
- 同步採用 [1.docs/product_overview.md](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/1.docs/product_overview.md) 的一般使用者說明（含常駐選單列/工作列、點圖示開明細、關明細不等於結束、關閉常駐圖示詢問等完整流程），並附上開發者免安裝建置方式。
- **絕不更動** [20261126_利用AI開發小工具構想.md](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/20261126_利用AI開發小工具構想.md) 與 [1.docs/product_overview.md](file:///Users/wilson/4.Lab/test/2026-ai-homework-5/1.docs/product_overview.md)。

---

## Verification Plan

### Automated Tests & Build Checks
0. **Git 版本庫與提交狀態驗證**：
   ```bash
   git status
   git log --oneline -n 6
   ```
   - 確認位於 `main` 分支、工作區乾淨（無未追蹤暫存檔）、各階段 commit 清楚分離且未納入 `bin/`、`obj/`、`dist/`、`.local/`、`Library/`。
1. **macOS Swift 免安裝編譯與實機資料驗證**：
   ```bash
   ./macos/bundle.sh
   file macos/dist/SysMonitor.app/Contents/MacOS/SysMonitor
   plutil -p macos/dist/SysMonitor.app/Contents/Info.plist | grep LSUIElement
   ./macos/dist/SysMonitor.app/Contents/MacOS/SysMonitor --dump-json
   ```
   - 確認 0 error / 0 warning、`LSUIElement = 1`、`--dump-json` 回傳真實 CPU、GPU、RAM、所有已掛載 HDD 磁碟區、Network、電池（電力模式＋健康度）、溫度與風扇，以及全部 7 類 Top 10 APP 資料。
2. **Windows 11 ASP.NET Core C# 編譯與資料驗證**：
   ```bash
   DOTNET_CLI_HOME=/tmp NUGET_PACKAGES=/tmp/.nuget/packages dotnet build windows/SysMonitor.Web/SysMonitor.Web.csproj -c Release
   DOTNET_CLI_HOME=/tmp dotnet windows/SysMonitor.Web/bin/Release/net8.0/SysMonitor.dll --dump-json
   node --check windows/SysMonitor.Web/wwwroot/app.js
   ```
   - 確認 0 error / 0 warning、`--dump-json` 輸出完整多磁碟區與 7 類 Top 10 結構、前端 JS 無語法錯誤。
3. **舊檔清理與原稿保護檢查**：
   - 確認 `install.sh`、`install.ps1`、`install.command`、`install.bat`、`.local/`、`Library/` 皆已清除，且 `20261126_利用AI開發小工具構想.md` 與 `1.docs/product_overview.md` 原貌未動。

### Manual Verification
1. **macOS 實機測試**：
   - 雙擊 `macos/dist/SysMonitor.app` → 確認**不自動開視窗**，僅出現在頂部選單列。
   - 點選單列圖示 → 確認開啟明細，含 CPU、GPU、RAM、**所有磁碟區**、Network、電池、風扇溫度，每項皆為直向 9 階色條＋數字。
   - 點任一項目 → 確認跳出 Top 10 高佔比 APP。
   - 關掉明細 → 確認程式仍留在選單列；點「關閉常駐圖示」→ 確認跳出「結束程式 / 留在選單列」詢問對話框。
2. **Windows 11 實機測試**：
   - 執行 `windows\build-portable.ps1` 產出免安裝 `SysMonitor.exe` 並雙擊執行 → 確認無黑框、**不自動開視窗**，僅出現於工作列常駐圖示。
   - 點工作列圖示 → 開啟 Edge 獨立明細視窗，逐一驗證 7 大項目、多磁碟區與點擊 Top 10 彈窗。
   - 關掉 Edge 明細視窗 → 確認仍留在工作列；從常駐圖示選擇結束／關閉 → 確認跳出「結束程式 / 留在工作列」詢問視窗。
