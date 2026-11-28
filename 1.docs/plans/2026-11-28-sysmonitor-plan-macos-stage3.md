# macOS 第 3 階段（前 10 名 APP）Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 點明細視窗任一列，顯示該類別前 10 名 APP；並修正網路接收計數失效時顯示假 0 的問題。

**Architecture:** 解析、合併、排序是 `SysMonitorCore` 的純函式；系統讀取走獨立的 `ProcessSource` 協定。排行只在清單開啟時取樣，用自己的背景佇列，不拖慢主面板。

**Tech Stack:** Swift（SwiftPM tools 5.9、macOS 13）、Swift Testing、`libproc`、IOKit `AGXDeviceUserClient`、`/usr/bin/nettop`、SwiftUI。

**Spec:** `1.docs/analysis/2026-11-26-sysmonitor-design.md` §5.3、§5.4、§8

## Global Constraints

- 零第三方套件；不要求管理員權限。
- 清單最多 10 筆；同一 APP 的多個行程合併為一筆；開啟期間每 3 秒更新。
- 推估類別（電池、溫度與風扇）標示「推估」。
- 任何磁碟區列顯示同一份全機磁碟讀寫排行，註明「不分磁碟區」。
- 讀不到一律「無法讀取」／`null`，不以 0 代替。
- 分支 `feat/macos-stage3`；只做本機提交。
- 建置 0 錯誤、測試用 `./macos/test.sh`、封裝用 `./macos/bundle.sh`。

## 探測結果（2026-11-28，Apple M4 Max、macOS 27.2.1）

| 項目 | 結果 |
| :--- | :--- |
| 每行程 GPU | 可實測：`ioreg` 類別 `AGXDeviceUserClient` 的 `IOUserClientCreator`（`pid N, 名稱`）與 `AppUsage[].accumulatedGPUTime`，不需權限。規格 §5.4 的 GPU 定為**實測** |
| 每行程網路 | `nettop -P -x -L 1 -t wifi -t wired -J bytes_in,bytes_out` 可用，執行一次約 1.6 秒 |
| 行程可見度 | 本使用者 654 個、其他使用者 352 個；後者以 `libproc` 讀不到，清單下方註明 |
| 網路接收計數 | 本機 `en0` 的接收位元組與封包數恆為 0（`NET_RT_IFLIST2`、`getifaddrs`、`netstat` 三者一致，傳送正常）。原因未確認 |

## 本計畫代為決定的事項

| 項目 | 決定 |
| :--- | :--- |
| CPU 數值 | 占整台電腦的百分比（與主面板一致，不是「活動監視器」的單核心百分比） |
| 推估分數 | `0.8 × CPU 百分比 + 0.2 × min(100, 磁碟位元組每秒 ÷ 100,000,000 × 100)`，範圍 0–100 |
| 歸屬 APP | 執行檔路徑中最外層的 `.app`；沒有 `.app` 就用行程名稱 |
| 零值 | 數值為 0 的 APP 不列出；全部為 0 顯示「目前沒有活動」 |
| 接收計數失效 | 下載、合計、色條顯示「無法讀取」，上傳照常顯示。不用其他來源替代 |

## Review Focus

1. 取樣之間行程結束、PID 被重複使用：不得出現巨大數值（Task 2 `reusedPidIsNotCompared`）。
2. 累計值倒退（GPU client 關閉、nettop 計數重置）：記 0（Task 2 `decreasingCountersCountAsZero`）。
3. 行程名稱含逗號或句點時的解析（Task 2 `parsesAwkwardNames`）。
4. `nettop` 失敗、逾時或空輸出：顯示「無法讀取」，不是空榜（Task 2 `missingSourceGivesNil`）。
5. 清單開啟時關閉視窗或快速切換類別：舊結果不得蓋掉新畫面（Task 4 以世代編號丟棄，人工驗收第 7 項）。

---

### Task 1: 接收計數失效時不顯示假 0

**Files:**
- Modify: `macos/Sources/SysMonitorCore/{Calculations,Sampler,DetailRow}.swift`
- Test: `macos/Tests/SysMonitorCoreTests/{CalculationsTests,SamplerTests,DetailRowTests}.swift`

**Interfaces:**
- Produces: `Calculations.networkRate(...) -> (down: Double?, up: Double, interfaceName: String)?`

- [ ] **Step 1: 寫失敗測試**

```swift
@Test func deadReceiveCounterMakesDownloadUnknown() {
    let before = [InterfaceCounter(name: "en0", received: 0, sent: 2_000_000)]
    let after = [InterfaceCounter(name: "en0", received: 0, sent: 2_001_000)]
    let rate = Calculations.networkRate(previous: before, current: after, elapsed: 1)
    #expect(rate?.down == nil)
    #expect(rate?.up == 1000)
}
@Test func idleInterfaceWithLittleTrafficStaysZero() {
    let counters = [InterfaceCounter(name: "en7", received: 0, sent: 220)]
    #expect(Calculations.networkRate(previous: counters, current: counters, elapsed: 1)?.down == 0)
}
```

另加：Sampler 在 `down == nil` 時 `usagePercent == nil`；明細列大字與下載細項為「無法讀取」，上傳細項有值。

- [ ] **Step 2:** `./macos/test.sh` → 編譯失敗或上述測試失敗。
- [ ] **Step 3: 實作。** 常數 `deadReceiveThreshold: UInt64 = 1_000_000`；任一可比較介面 `received == 0 && sent >= 門檻` 時 `down = nil`。
- [ ] **Step 4:** `./macos/test.sh` → 全數通過。
- [ ] **Step 5:** `git commit -m "fix(core): report download as unreadable when the receive counter is dead"`

### Task 2: 解析、合併與排序

**Files:**
- Create: `macos/Sources/SysMonitorCore/TopApps.swift`、`TopAppsParsing.swift`
- Test: `macos/Tests/SysMonitorCoreTests/TopAppsTests.swift`

**Interfaces:**
- Produces:

```swift
public enum TopCategory: String, CaseIterable { case cpu, gpu, ram, disk, network, battery, thermal
    public init?(rowID: String) }   // "volume:…" → disk
public struct AppIdentity: Equatable { public var key, name: String }
public struct RawProcess: Equatable { public var pid: Int32; public var startTime: UInt64
    public var app: AppIdentity; public var cpuNanos, footprintBytes, diskBytes: UInt64 }
public struct ProcessList: Equatable { public var processes: [RawProcess]; public var hiddenCount: Int }
public struct RawTraffic: Equatable { public var name: String; public var bytes: UInt64 }
public struct TopSample { public var time: Date; public var list: ProcessList?
    public var gpuNanos: [Int32: UInt64]?; public var traffic: [Int32: RawTraffic]? }
public enum TopRanking {
    public static func rank(_ category: TopCategory, previous: TopSample?, current: TopSample,
                            coreCount: Int, totalMemory: UInt64) -> TopAppsResult? }
public enum TopParsing {
    public static func nettop(_ output: String) -> [Int32: RawTraffic]
    public static func gpuCreator(_ text: String) -> Int32?
    public static func appIdentity(path: String?, fallback: String) -> AppIdentity }
```

`rank` 回傳 nil 代表缺資料（缺來源，或速率類缺前次樣本）。`TopApp.pid` 取群組中數值最大的行程。`value`／`unit`／`share`：cpu、gpu 為百分比／`"%"`／value÷100；ram 為位元組／`"bytes"`／value÷總量；disk、network 為每秒位元組／`"B/s"`／value÷全部合計；battery、thermal 為分數／`"score"`／value÷100。排序依 value 遞減，同值依名稱。GPU 與網路的 pid 對得到 `list` 時沿用其 APP 名稱，否則用該來源的名稱或 `PID n`。

註記文字（以「；」串接）：disk「全機磁碟讀寫，不分磁碟區」；battery、thermal「依 CPU 與磁碟活躍度推估」；cpu、ram、disk、battery、thermal 在 `hiddenCount > 0` 時加「n 個行程因權限無法讀取」；cpu 加「占整台電腦的百分比」。

- [ ] **Step 1: 寫失敗測試**，至少涵蓋：
  - `mergesProcessesOfOneApp`：同 key 兩行程 footprint 100、300 → 一筆 400、pid 為 300 者。
  - `keepsTopTen`：12 個 APP → 10 筆，遞減。
  - `cpuPercentOfWholeMachine`：1 秒內 `cpuNanos` 增加 2,000,000,000、8 核 → 25。
  - `reusedPidIsNotCompared`：同 pid 不同 `startTime` → 不列出。
  - `decreasingCountersCountAsZero`
  - `rateCategoriesNeedPreviousSample`：cpu、gpu、disk、network、battery、thermal 回 nil；ram 有結果。
  - `missingSourceGivesNil`：`traffic == nil` → network 回 nil。
  - `estimateScore`：CPU 50%、磁碟 50,000,000 B/s → 50，`isEstimate == true`。
  - `parsesNettop`：`",bytes_in,bytes_out,\napsd.413,10,5,\n"` → `[413: ("apsd", 15)]`；壞行略過。
  - `parsesAwkwardNames`：`"com.kaspersky.k.594,1,2,"` → pid 594、名稱 `com.kaspersky.k`；名稱含逗號仍取最後兩欄為數字。
  - `parsesGPUCreator`：`"pid 442, WindowServer"` → 442；`"x"` → nil。
  - `appIdentityUsesOutermostBundle`：`/Applications/A.app/Contents/Frameworks/B.app/Contents/MacOS/B` → name `A`；`/usr/sbin/cfg` → fallback。
- [ ] **Step 2:** `./macos/test.sh` → 失敗（型別未定義）。
- [ ] **Step 3: 實作**上述介面。`TopApp`、`TopAppsResult` 沿用 `Models.swift`。
- [ ] **Step 4:** `./macos/test.sh` → 全數通過。
- [ ] **Step 5:** `git commit -m "feat(core): rank top apps from process, GPU and network samples"`

### Task 3: 系統讀取與 `--dump-json`

**Files:**
- Create: `macos/Sources/SysMonitorCore/DarwinProcessSource.swift`、`TopSampler.swift`
- Modify: `macos/Sources/SysMonitor/main.swift`
- Test: `macos/Tests/SysMonitorCoreTests/TopSamplerTests.swift`

**Interfaces:**
- Consumes: Task 2 全部型別。
- Produces:

```swift
public protocol ProcessSource {
    func processes() -> ProcessList?
    func gpuTimes() -> [Int32: UInt64]?
    func networkTraffic() -> [Int32: RawTraffic]? }
public final class TopSampler {   // 非執行緒安全
    public init(source: ProcessSource, now: @escaping () -> Date = Date.init)
    public func sample(_ category: TopCategory) -> TopAppsResult?
    public func reset() }
```

`TopSampler` 只讀該類別需要的來源（network 才執行 `nettop`；gpu 才讀 IORegistry，兩者另讀行程清單取名稱）；換類別或前次樣本超過 15 秒就作廢。

- [ ] **Step 1: 寫失敗測試**（假來源計次）：`readsOnlyNeededSources`（cpu 類不呼叫 `networkTraffic`、`gpuTimes`）、`changingCategoryDropsPreviousSample`、`stalePreviousSampleIsDropped`。
- [ ] **Step 2:** `./macos/test.sh` → 失敗。
- [ ] **Step 3: 實作。** `proc_listallpids`、`proc_pid_rusage`（`RUSAGE_INFO_V4`；`ri_user_time + ri_system_time` 以 `mach_timebase_info` 換算為奈秒；`ri_phys_footprint`；`ri_diskio_bytesread + byteswritten`；`ri_proc_start_abstime`）、`proc_pidpath`、`proc_name`；rusage 失敗計入 `hiddenCount`。`nettop` 邊執行邊讀輸出（避免塞滿管線），逾時 5 秒回 nil，空結果回 nil。
- [ ] **Step 4:** `--dump-json` 的 `topApps` 填入 7 類（兩次取樣間隔 1 秒）。
- [ ] **Step 5:** `./macos/test.sh && ./macos/bundle.sh`；沙箱外執行 `--dump-json`。Expected: 7 類；cpu 前幾名與 `ps -Ao pcpu,comm -r` 相符。
- [ ] **Step 6: 高負載驗證。** 執行 `yes > /dev/null &`（4 個），dump 後 cpu 前 3 名含 `yes`，結束後 `kill`。
- [ ] **Step 7:** `git commit -m "feat(core): read per-process usage and dump top apps"`

### Task 4: 明細視窗內的排行畫面

**Files:**
- Create: `macos/Sources/SysMonitorCore/TopAppsText.swift`、`macos/Sources/SysMonitor/{TopAppsEngine,TopAppsView}.swift`
- Modify: `macos/Sources/SysMonitor/{DetailView,DetailWindowController}.swift`
- Test: `macos/Tests/SysMonitorCoreTests/TopAppsTextTests.swift`

**Interfaces:**
- Consumes: `TopSampler`、`TopCategory(rowID:)`。
- Produces: `TopAppsText.title(_:) -> String`（「CPU 前 10 名」、「GPU…」、「RAM…」、「磁碟讀寫…」、「網路…」、「耗電…」、「發熱…」）；`TopAppsText.value(_:unit:) -> String`（`12.3%`、`Formatting.memory`、`Formatting.speed`、`42 分`）。

- [ ] **Step 1:** 寫 `TopAppsText` 失敗測試（上列每種單位與標題各一斷言）。
- [ ] **Step 2:** `./macos/test.sh` → 失敗。
- [ ] **Step 3:** 實作 `TopAppsText`。
- [ ] **Step 4:** `TopAppsEngine`（`ObservableObject`）：`open(_:)`、`close()`、`@Published category`、`result`、`failed`；獨立序列佇列；開啟即取樣，0.5 秒後再取一次，之後每 3 秒；以世代編號丟棄過期結果。第一次結果前顯示「讀取中…」，速率類第二次仍為 nil 顯示「無法讀取」。
- [ ] **Step 5:** 畫面：整列可點（指標變手形、有無障礙標籤）；清單覆蓋列表區，上方「‹ 返回」、標題、推估類別的「推估」標籤；每筆顯示名次、名稱（單行、中段截斷）、數值、占比長條；下方註記；空清單「目前沒有活動」。頁尾設定與按鈕保留。關閉視窗時 `close()`。
- [ ] **Step 6:** `./macos/test.sh && ./macos/bundle.sh` → 通過。
- [ ] **Step 7:** `git commit -m "feat(app): show top apps when a metric row is clicked"`

### Task 5: 文件與驗收清單

**Files:**
- Create: `1.docs/acceptance/stage3-acceptance.md`
- Modify: `1.docs/analysis/2026-11-26-sysmonitor-design.md`（§5.4 GPU 定為實測、推估公式、CPU 百分比定義；§10 加接收計數限制）

- [ ] **Step 1:** 更新主規格。
- [ ] **Step 2:** 驗收清單：①7 類皆可開啟 ②推估類別有標示 ③4 個 `yes` 進 CPU 前 3 ④拷貝大檔時 Finder 或其服務行程出現在磁碟榜 ⑤播放影片時 GPU 榜有數值 ⑥下載時網路榜有數值 ⑦快速切換類別、清單開啟中關窗再開，畫面正確 ⑧最窄視窗 10 筆可捲動 ⑨清單開啟 60 秒的本程式 CPU 使用率（記錄數值）。
- [ ] **Step 3:** `git commit -m "docs: add stage 3 acceptance checklist"`
