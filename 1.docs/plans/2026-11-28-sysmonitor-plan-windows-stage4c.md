# Windows 第 4c 階段（前 10 名 APP）Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Windows 版點任一列顯示該類別前 10 名 APP，CPU 頁含各核心環形圖。

**Architecture:** 解析、合併、排序、版面是 `SysMonitor.Core` 的純函式，行為以已驗收的 macOS 版為準；`SysMonitor` 只做 Win32 讀取與繪製。排行只在清單開啟時取樣，使用獨立背景工作。

**Tech Stack:** C#、.NET 10、Windows Forms、`ntdll`、`pdh.dll`、`iphlpapi.dll`、xUnit。

**Spec:** `1.docs/analysis/2026-11-26-sysmonitor-design.md` §5.3、§5.4、§7

## Global Constraints

- 零第三方套件、不需系統管理員權限、不安裝任何軟體。
- 同一個 `SysMonitor.exe` 支援 Windows 11 與 Server 2016。
- 最多 10 筆；清單開啟期間每 3 秒更新（第一次之後 1 秒再取一次）。
- 推估類別標示「推估」；讀不到一律「無法讀取」，不以 0 代替。
- 建置 0 警告；分支 `feat/windows-stage4c`；只做本機提交；指令一律帶 `DOTNET_CLI_TELEMETRY_OPTOUT=1`。

## 本計畫的排行定義

| 類別 | 來源 | 數值 | 推估 |
| :--- | :--- | :--- | :--- |
| CPU | `NtQuerySystemInformation(SystemProcessInformation)` | 占整台電腦百分比 | 否 |
| RAM | 同上，私用工作集 | 位元組 | 否 |
| 磁碟 | 同上，讀寫傳輸位元組差值 | 每秒位元組；註記「含網路與裝置讀寫」 | **是**（系統的行程 I/O 計數不只磁碟） |
| GPU | PDH `\GPU Engine(*)\Utilization Percentage` | 每行程取各引擎類型合計的最大值 | 否；沒有計數器時「無法讀取」 |
| 網路 | `GetExtendedTcpTable`（IPv4、IPv6） | 已建立且非本機迴路的 TCP 連線數 | 是 |
| 電池、發熱 | CPU 與磁碟 | `0.8 × CPU% + 0.2 × min(100, 磁碟每秒位元組 ÷ 100,000,000 × 100)` | 是 |

同名執行檔合併為一筆（名稱去掉 `.exe`）；排除 PID 0（閒置）；數值為 0 不列出；同值依名稱。

## Review Focus

1. 兩次取樣之間行程結束、PID 重複使用（Task 1 `ReusedPidIsNotCompared`）。
2. 系統回傳的行程緩衝區被截斷或位移不合理（Task 1 `TruncatedProcessBufferStopsSafely`）。
3. 行程清單在兩次呼叫之間變大（Task 3：依回傳長度放大重試，上限 4 次、64 MB）。
4. Server 2016 沒有 GPU 計數器（Task 1 `MissingGpuSourceGivesNull`＋驗收）。
5. 快速切換類別、清單開啟中關窗（Task 2 `ChangingCategoryDropsPreviousSample`；Task 4 以世代編號丟棄舊結果）。

---

### Task 1: 解析、合併與排序

**Files:** Create `SysMonitor.Core/{TopApps,TopParsing,TopAppsText}.cs`；Test 對應檔

**Interfaces:** Produces

```csharp
public enum TopCategory { Cpu, Gpu, Ram, Disk, Network, Battery, Thermal }
public record RawProcess(int Pid, long StartTime, string Name, ulong CpuTicks, ulong PrivateBytes, ulong IoBytes);
public record TopSample(DateTimeOffset Time, IReadOnlyList<RawProcess>? Processes,
    IReadOnlyDictionary<int, double>? GpuPercent, IReadOnlyDictionary<int, int>? Connections);
public static TopAppsResult? TopRanking.Rank(TopCategory category, TopSample? previous, TopSample current,
    int coreCount, ulong totalMemory);   // null 代表缺資料
public static IReadOnlyList<RawProcess> TopParsing.Processes(ReadOnlySpan<byte> buffer, ulong bufferAddress);
public static IReadOnlyDictionary<int, double> TopParsing.GpuUsage(IEnumerable<(string Instance, double Value)> items);
public static double? TopParsing.GpuOverall(IEnumerable<(string Instance, double Value)> items);
public static IReadOnlyList<int> TopParsing.TcpOwners(ReadOnlySpan<byte> table, bool ipv6);
public static TopCategory? TopAppsText.CategoryFor(string rowId);
public static string TopAppsText.Title(TopCategory c), Value(double v, string unit), WindowTitle(string? item), GpuSummary(GpuInfo g);
```

`unit`：`%`、`bytes`、`B/s`、`connections`（顯示「n 條連線」）、`score`（「n 分」）。CPU 時間單位為 100 奈秒。

- [ ] **Step 1:** 失敗測試：移植 `macos/Tests/SysMonitorCoreTests/{TopAppsTests,TopAppsTextTests}.swift` 的案例與期望值（依上表調整單位），另加 `ParsesProcessBuffer`（以固定位移組出兩筆）、`TruncatedProcessBufferStopsSafely`、`IdleProcessIsExcluded`、`GpuTakesBusiestEngineTypePerProcess`（`pid_4_…_engtype_3D` 兩筆 10、20 與 `engtype_Copy` 5 → 30）、`GpuOverallIsClamped`、`BadGpuInstanceIsIgnored`、`TcpCountsEstablishedNonLoopbackOnly`。
- [ ] **Step 2:** `./windows/test.sh` → 失敗。 **Step 3:** 實作。 **Step 4:** 通過。
- [ ] **Step 5:** Commit `feat(windows-core): rank top apps`

### Task 2: 排行取樣與版面

**Files:** Create `SysMonitor.Core/{TopSampler,CoreGroups,RankingLayout}.cs`；Modify `DetailLayout.cs`；Test 對應檔

**Interfaces:**

```csharp
public interface IProcessSource {
    IReadOnlyList<RawProcess>? Processes();
    IReadOnlyList<(string Instance, double Value)>? GpuCounters();
    IReadOnlyDictionary<int, int>? TcpConnections(); }
public sealed class TopSampler(IProcessSource source, Func<DateTimeOffset> now) {
    public TopAppsResult? Sample(TopCategory category); public void Reset(); }
public static int? DetailLayout.RowAt(int x, int y, int clientWidth, int rowCount, int dpi);
public static IReadOnlyList<CoreGroup> CoreGroups.Build(IReadOnlyList<CoreInfo> cores);
public static RankingPage RankingLayout.Compute(int clientWidth, IReadOnlyList<CoreGroup> groups,
    bool hasSummary, int appCount, bool hasNote, int dpi);   // 各環、摘要、各名次列、註記的矩形與總高
```

只讀該類別需要的來源；換類別或前次樣本超過 15 秒即作廢。環直徑 28、間距 8、自動換行；名次列高 36，偶數名次有底色。

- [ ] **Step 1:** 失敗測試：移植 `TopSamplerTests.swift`、`CoreUsageTests.swift` 的分組案例；`RowAtFindsCellOrNull`、`RingsWrapWithinWidth`、`RankingBlocksDoNotOverlap`（寬 347、16 核、10 筆、96 與 144 DPI）。
- [ ] **Step 2–4:** RED → 實作 → GREEN。 **Step 5:** Commit `feat(windows-core): sample rankings and lay out the ranking page`

### Task 3: Windows 資料來源、GPU 整體用量與 `--dump-json`

**Files:** Create `SysMonitor/{WindowsProcessSource.cs,Native/PerformanceApi.cs}`；Modify `Sampler.cs`、`IMetricsSource`（新增 `double? GpuUsage()`）、`Dump.cs`、`Program.cs`

- [ ] **Step 1:** 失敗測試：`SamplerReportsGpuUsage`、`MissingGpuCounterStaysUnreadable`、`DumpListsReadableCategories`。
- [ ] **Step 2–3:** 實作：行程緩衝區依回傳長度放大重試；PDH 用 `PdhAddEnglishCounterW`，查詢控制代碼跨取樣保留（需要兩次收集）；任一呼叫失敗回 `null`。主面板 GPU 列顯示整體使用率，名稱與核心數留待 4b。
- [ ] **Step 4:** `./windows/test.sh && ./windows/publish.sh` → 通過。 **Step 5:** Commit `feat(windows): read process, GPU and connection data`

### Task 4: 排行畫面

**Files:** Create `SysMonitor/Shell/{RankingPanel,RankingEngine}.cs`；Modify `RowPanel.cs`、`DetailForm.cs`、`TrayContext.cs`

- [ ] **Step 1:** 列可點（手形游標，`DetailLayout.RowAt`）；`RankingPanel` 自繪：「‹ 返回」、類別標題、「推估」標籤、CPU 頁各核心環（停留顯示「核心 n：x%」）、GPU 頁整體用量與「系統不提供 GPU 逐核使用量」、名次列（隔列底色、占比長條）、註記、「目前沒有活動」「讀取中…」「無法讀取」。視窗標題「系統資源監控 · 項目名稱」；`Esc`／返回回列表；關窗停止取樣。結果以世代編號丟棄過期者。
- [ ] **Step 2:** `./windows/test.sh && ./windows/publish.sh` → 0 警告。 **Step 3:** Commit `feat(windows): show top apps in the detail window`

### Task 5: 規格與驗收清單

**Files:** Modify `1.docs/analysis/2026-11-26-sysmonitor-design.md`（§5.4 Windows 欄：磁碟改推估、單位與合併規則）；Create `1.docs/acceptance/stage4c-acceptance.md`

- [ ] **Step 1:** 清單（Windows 11、2016 兩欄）：7 類可開啟與返回、推估標示、`powershell` 迴圈高負載進 CPU 前 3、各核心環數量與工作管理員一致、複製大檔上磁碟榜、播放影片時 GPU（2016 預期「無法讀取」）、下載程式在網路榜、快速切換與關窗重開、最小視窗可捲動、清單開啟 60 秒的 CPU 使用率、`--dump-json` 回傳。
- [ ] **Step 2:** Commit `docs: add Windows stage 4c acceptance checklist`
