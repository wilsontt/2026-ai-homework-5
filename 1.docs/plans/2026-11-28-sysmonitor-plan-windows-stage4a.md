# Windows 第 4a 階段 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Windows 11 與 Server 2016 上可常駐工作列、開啟明細視窗，顯示 CPU、RAM、磁碟區、網路。

**Architecture:** `SysMonitor.Core` 放模型、計算與決策（不碰系統呼叫，macOS 上可測）；`SysMonitor` 放 P/Invoke、取樣、本機服務與嵌入網頁。網頁只畫伺服器算好的列。行為以已驗收的 macOS 版（`macos/Sources/SysMonitorCore`）為準。

**Tech Stack:** C#、.NET 10、ASP.NET Core minimal API、Win32 P/Invoke、原生 HTML／CSS／JS、xUnit（僅測試）。

**Spec:** `1.docs/analysis/2026-11-26-sysmonitor-design.md` §5、§7、§8

## Global Constraints

- 出貨程式零第三方套件（Microsoft SDK 與 runtime pack 不算）；xUnit 只在測試專案。
- 不要求系統管理員權限。
- 同一個 `SysMonitor.exe` 支援 Windows 11 與 Server 2016（桌面體驗）；win-x64、自包含、單一檔。
- 讀不到一律 `null`／「無法讀取」，不以 0 代替。
- 建置 0 警告（`TreatWarningsAsErrors`）；`Nullable` 啟用。
- `--dump-json` 鍵名與 macOS 版一致（camelCase，含 `null` 欄位）。
- 分支 `feat/windows-stage4a`；只做本機提交。
- 命名：型別與方法 `PascalCase`、區域變數 `camelCase`。

## 本階段範圍外

GPU、電池、溫度與風扇（4b，本階段列出並顯示「無法讀取」）；前 10 名 APP、各核心畫面（4c）。

## Review Focus

1. 伺服器的虛擬網卡、網卡小組、超過 64 個邏輯處理器（Task 3 `SumsOnlyHardwareInterfaces`、`MergesProcessorGroups`）。
2. 網路磁碟、光碟機、未就緒的卸除式磁碟（Task 3 `SkipsNetworkOpticalAndNotReadyVolumes`）。
3. 其他本機使用者或網頁呼叫本機 API（Task 5 `RejectsMissingTokenAndForeignHost`）。
4. Server 2016 沒有 Edge、預設瀏覽器是舊版（Task 7 `MissingEdgeShowsInstallPrompt`）。
5. 檔案總管重啟、登出、重複啟動、遠端桌面多使用者（Task 6 與人工驗收清單）。

---

### Task 1: 方案骨架與交叉發佈確認

**Files:** Create `windows/SysMonitor.sln`、`windows/{SysMonitor.Core,SysMonitor,SysMonitor.Tests}/*.csproj`、`windows/publish.sh`

**Interfaces:** Produces `./windows/test.sh`、`./windows/publish.sh`

- [ ] **Step 1:** 建三個專案（`net10.0`）；`SysMonitor` 為 `Microsoft.NET.Sdk.Web`、`OutputType=WinExe`、嵌入 manifest（comctl32 v6、`asInvoker`、PerMonitorV2）。
- [ ] **Step 2:** `publish.sh`：`dotnet publish -c Release -r win-x64 --self-contained`，開啟 `PublishSingleFile`、`IncludeNativeLibrariesForSelfExtract`、`EnableCompressionInSingleFile`，輸出 `windows/dist/`。需從 `api.nuget.org` 下載 Microsoft runtime pack 與 xUnit。
- [ ] **Step 3:** Run `./windows/publish.sh && file windows/dist/SysMonitor.exe`。Expected: `PE32+ executable (GUI) x86-64`。**失敗則停止並回報，不繼續後續任務。**
- [ ] **Step 4:** 空測試通過；Commit `chore(windows): add solution skeleton and publish script`

### Task 2: 模型、色階與格式

**Files:** Create `SysMonitor.Core/{Models,Hourglass,Formatting}.cs`；Test `SysMonitor.Tests/{ModelsTests,HourglassTests,FormattingTests}.cs`

**Interfaces:** Produces records `Snapshot`、`CpuInfo(…, IReadOnlyList<CoreInfo> Cores)`、`GpuInfo`、`MemoryInfo`、`VolumeInfo`、`NetworkInfo(…, bool IsDownloadEstimated)`、`BatteryInfo`、`ThermalInfo`、`TopAppsResult`、`DumpReport`（欄位與 `macos/Sources/SysMonitorCore/Models.swift` 一一對應，可空欄位用 `?`）；`Json.Serialize(DumpReport)`；`Hourglass.LitCount(double?)`、`AccentIndex(double?)`；`Formatting.Memory/Storage(ulong)`、`Speed(double)`。

- [ ] **Step 1:** 失敗測試：`LitCountMatchesSharedVectors`（讀 `spec/hourglass.json` 全部案例）、`NaNIsUnlit`、`JsonKeysMatchMacOS`（`cpu` 為 `usagePercent,userPercent,systemPercent,coreCount,cores`，`network` 含 `isDownloadEstimated`，`null` 欄位保留鍵名）、格式測試照抄 `macos/Tests/SysMonitorCoreTests/FormattingTests.swift` 的案例與期望值。
- [ ] **Step 2:** `./windows/test.sh` → 失敗。
- [ ] **Step 3:** 依對應 Swift 檔實作（四捨五入用 `MidpointRounding.AwayFromZero`）。
- [ ] **Step 4:** `./windows/test.sh` → 通過。Commit `feat(windows-core): add models, meter scale and formatting`

### Task 3: 計算、取樣與明細列

**Files:** Create `SysMonitor.Core/{RawData,IMetricsSource,Calculations,Sampler,DetailRows,SamplingPolicy,Settings}.cs`；Test 對應檔

**Interfaces:**
- Produces:

```csharp
public record CpuTimes(ulong Idle, ulong Kernel, ulong User);   // Kernel 含 Idle
public record InterfaceCounter(string Name, bool IsHardware, bool IsUp, ulong Received, ulong Sent);
public record RawVolume(string Name, string Root, VolumeKind Kind, bool IsReady, long? Total, long? Free);
public record MemoryStatus(ulong Total, ulong Available);
public interface IMetricsSource {
    IReadOnlyList<CpuTimes>? CpuTimes(); IReadOnlyList<string?> CoreKinds();
    MemoryStatus? Memory(); IReadOnlyList<InterfaceCounter>? Interfaces(); IReadOnlyList<RawVolume> Volumes(); }
public sealed class Sampler(IMetricsSource source, Func<DateTimeOffset> now) {
    public Snapshot Sample(SamplingScope scope, double scaleMbps); }
public record DetailRow(string Id, string Title, int LitCount, int? AccentIndex, string Value,
                        IReadOnlyList<string> Details, bool IsEstimate);
public static IReadOnlyList<DetailRow> DetailRows.Build(Snapshot s);
public sealed class SettingsStore(string path)   // RefreshInterval 0.5/1/2/5 預設 1；NetworkScaleMbps 100/1000 預設 100；IsPinned 預設 false
```

取樣常數同 macOS：最短間隔 0.2 秒、網路前次樣本 10 秒作廢、磁碟區快取 5 秒、明細關閉每 2 秒只取 CPU。多處理器群組由來源攤平成單一清單。

- [ ] **Step 1:** 失敗測試：移植 `SamplerTests.swift`、`CalculationsTests.swift`、`DetailRowTests.swift` 中 CPU、RAM、磁碟區、網路案例，另加 `SumsOnlyHardwareInterfaces`（虛擬與停用介面不計）、`MergesProcessorGroups`（128 核）、`SkipsNetworkOpticalAndNotReadyVolumes`、`SystemVolumeComesFirst`、`CorruptSettingsFallBackToDefaults`（壞 JSON、範圍外數值）、GPU／電池／溫度三列顯示「無法讀取」。
- [ ] **Step 2:** `./windows/test.sh` → 失敗。 **Step 3:** 實作。 **Step 4:** 通過。
- [ ] **Step 5:** Commit `feat(windows-core): sample CPU, memory, volumes and network`

### Task 4: Windows 資料來源與 `--dump-json`

**Files:** Create `SysMonitor/Native/*.cs`、`SysMonitor/{WindowsMetricsSource,UnsupportedMetricsSource,Program}.cs`；Test `DumpTests.cs`

**Interfaces:** Consumes `IMetricsSource`。Produces `SysMonitor --dump-json`。

- [ ] **Step 1:** 失敗測試 `UnsupportedPlatformDumpsNulls`。
- [ ] **Step 2–3:** 實作：`GetActiveProcessorGroupCount` + `NtQuerySystemInformationEx(SystemProcessorPerformanceInformation)`、`GetSystemCpuSetInformation`（`EfficiencyClass` 有兩種以上時，最高者 `performance`、其餘 `efficiency`；只有一種為 `null`）、`GlobalMemoryStatusEx`、`DriveInfo`、`GetIfTable2`（`HardwareInterface` 旗標）。任一呼叫失敗回 `null`。非 Windows 用 `UnsupportedMetricsSource`。
- [ ] **Step 4:** Run `dotnet run --project windows/SysMonitor -- --dump-json`（macOS）。Expected: 結構完整、硬體欄位 `null`。比對鍵名與 macOS `--dump-json` 一致。
- [ ] **Step 5:** Commit `feat(windows): read system metrics through Win32`

### Task 5: 本機服務與網頁

**Files:** Create `SysMonitor/Web/{Server,ApiSecurity,SamplingService}.cs`、`SysMonitor/wwwroot/{index.html,app.js,styles.css}`；Test `ApiTests.cs`

**Interfaces:** Produces `GET /api/state` → `{rows, refreshInterval, networkScaleMbps, isPinned}`；`POST /api/settings`、`/api/window/close`、`/api/quit-request`。`IDetailHost { void CloseWindow(); void RequestQuit(); void ApplyPinned(bool); }`

- [ ] **Step 1:** 失敗測試（`Microsoft.AspNetCore.Mvc.Testing` 或實際啟動於空閒埠）：`RejectsMissingTokenAndForeignHost`（401／403）、`RejectsInvalidSettings`（400，原值不變）、`StateReturnsRowsInSpecOrder`、`FallsBackWhenPortBusy`。
- [ ] **Step 2–3:** 實作。只綁 `127.0.0.1`；權杖 32 位元組亂數，固定時間比較。網頁：色條、多欄格線（欄寬 300px，最少 1 欄）、置頂開關、更新頻率、網路基準、兩個按鈕、`Esc`／`Ctrl+Q`；以 `<script type="module">` 載入，`<script nomodule>` 顯示「請使用 Microsoft Edge」；內容一律用 `textContent` 寫入。
- [ ] **Step 4:** `./windows/test.sh` → 通過；macOS 上啟動服務，以瀏覽器檢查版面（硬體值為「無法讀取」）。
- [ ] **Step 5:** Commit `feat(windows): serve the detail page from a token-protected local API`

### Task 6: 工作列圖示、結束對話框、單一執行個體

**Files:** Create `SysMonitor.Core/{QuitPolicy,TrayImage}.cs`、`SysMonitor/Shell/{TrayIcon,MessageLoop,QuitDialog,SingleInstance}.cs`；Test `QuitPolicyTests.cs`、`TrayImageTests.cs`

**Interfaces:** Produces `TrayImage.Draw(int size, double? percent) -> uint[]`（BGRA）；`QuitPolicy.Decide(bool systemInitiated, bool dialogOpen)`。

- [ ] **Step 1:** 失敗測試：`DrawsLitSegmentsFromBottom`、`UnreadableDrawsAllUnlit`、`SizesFrom16To64AreOpaqueWithinBounds`、結束決策三案例。
- [ ] **Step 2–3:** 實作：`Shell_NotifyIconW`、隱藏視窗訊息迴圈（STA 執行緒）、`TaskbarCreated` 重新加入、右鍵選單「開啟明細」「關閉常駐圖示／結束…」、`TaskDialogIndirect`（按鈕「結束程式」「留在工作列」，預設後者）、`WM_QUERYENDSESSION` 直接放行、`Local\SysMonitor` mutex。
- [ ] **Step 4:** `./windows/test.sh && ./windows/publish.sh` → 通過。
- [ ] **Step 5:** Commit `feat(windows): add tray icon, quit prompt and single instance`

### Task 7: Edge 明細視窗

**Files:** Create `SysMonitor.Core/{DetailWindowPolicy,EdgeLocator}.cs`、`SysMonitor/Shell/EdgeWindow.cs`；Test 對應檔

**Interfaces:** Produces `DetailWindowPolicy.IconClick(bool exists, bool minimized, bool covered) -> Open|Show|Close`；`IsCovered(window, frontToBack)`；`EdgeLocator.Find(Func<string,bool> exists, …) -> string?`。

- [ ] **Step 1:** 失敗測試：移植 `DetailWindowPolicyTests.swift` 的遮蓋案例、`MinimizedWindowIsShown`、`MinimumSizeEnlargesOnlyWhenSmaller`、`MissingEdgeShowsInstallPrompt`（`Find` 回 `null`）、`FindsEdgeInEitherProgramFiles`。
- [ ] **Step 2–3:** 實作：以 `--app=http://127.0.0.1:<port>/#<token>`、`--user-data-dir`、`--no-first-run` 啟動；以類別 `Chrome_WidgetWin_1`、標題「系統資源監控」且屬於本設定檔的行程找視窗；`EnumWindows` 判斷遮蓋；`SetWindowPos` 置頂與最小尺寸；`WM_CLOSE` 關閉。視窗不存在即降為只取圖示資料。
- [ ] **Step 4:** `./windows/test.sh && ./windows/publish.sh` → 通過。
- [ ] **Step 5:** Commit `feat(windows): control the Edge detail window`

### Task 8: 驗收清單

**Files:** Create `1.docs/acceptance/stage4a-acceptance.md`

- [ ] **Step 1:** 清單分 Windows 11、Server 2016 兩欄：啟動無黑框無主視窗、圖示與提示、左鍵三種情況、右鍵選單、置頂、最小尺寸、欄數、關閉三種方式、結束對話框（按鈕、`Esc`、登出）、重開保留設定、重複啟動、重啟檔案總管、CPU／RAM 與工作管理員相差 5 個百分點內、每個磁碟區一列、下載時速率上升、關窗 60 秒後 CPU 使用率低於 2%、`--dump-json` 輸出存檔回傳；Server 2016 另加未裝 Edge 的提示、遠端桌面兩個使用者各自執行。
- [ ] **Step 2:** Commit `docs: add Windows stage 4a acceptance checklist`
