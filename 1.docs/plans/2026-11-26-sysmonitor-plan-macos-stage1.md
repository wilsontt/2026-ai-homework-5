# SysMonitor macOS 第 0–1 階段 實作計畫

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 產出免安裝、只常駐選單列的 `SysMonitor.app`，含明細面板、結束詢問，以及 CPU、RAM、各磁碟區、網路四類監控。

**Architecture:** `SysMonitorCore` 放資料模型、純計算、取樣與系統呼叫（以 `MetricsSource` 協定隔離，可用假資料測試）；`SysMonitor` 只放 AppKit／SwiftUI 畫面與生命週期。

**Tech Stack:** Swift 6.4（Swift 5 語言模式）、Swift Package Manager、AppKit、SwiftUI、Swift Testing；零第三方套件。

**Spec:** `1.docs/analysis/2026-11-26-sysmonitor-design.md`

本計畫只涵蓋第 0、1 階段。第 2、3、4、5 階段各自在前一階段驗收後另寫計畫。

## Global Constraints

- `swift-tools-version: 5.9`，`platforms: [.macOS(.v13)]`；零第三方套件；不需 `sudo`。
- Swift 指令一律 `arch -arm64 swift ...`。在受沙箱限制的環境執行時加 `--disable-sandbox`。
- 讀不到的值是 `nil`（JSON `null`），畫面顯示「無法讀取」；不得以 0 或假值代替。
- 色條寬度比例（下→上）：`1.00, 0.67, 0.49, 0.34, 0.25, 0.34, 0.49, 0.67, 1.00`。
- 色條顏色（下→上）：`#18B852 #4EC457 #92C95A #C9C84A #F7B93A #F58B33 #F26D32 #EE5B35 #EB4D3D`，未點亮 `#535353`。
- 更新頻率 0.5／1／2／5 秒，預設 1；網路基準 100／1000 Mbps，預設 100；明細關閉時每 2 秒、只取圖示資料；磁碟區最快每 5 秒讀一次。
- Bundle ID `com.local.sysmonitor`，`LSUIElement = true`。
- 命名：變數與函式 `camelCase`、型別 `PascalCase`；介面文字與註解用正體中文。
- 不修改 `1.docs/` 內既有的構想原稿、`product_overview.md`、`implementation_plan.md`。
- 只做本機提交，不推送。commit 訊息結尾附工作階段指定的 `Co-Authored-By`／`Claude-Session` 行。

## Review Focus

1. 外接非 APFS 磁碟的「重要用途可用容量」回報 0 → 改用一般可用容量，不可顯示 100% 滿（Task 4）。
2. 明細關閉很久或電腦睡眠後重開 → 網路速率第一筆顯示無法讀取，不可用長區間平均值（Task 5）。
3. 網路介面中途出現、消失或計數器歸零 → 不可出現暴衝速率（Task 4）。
4. 磁碟區中途退出或數量很多 → 清單更新且可捲動（Task 5、Task 7）。
5. 偏好設定存了無效值（例如更新頻率 0）→ 回到預設值（Task 6）。

## 檔案結構

```text
.gitignore
spec/hourglass.json                     兩平台共用的色階測試向量
macos/Package.swift
macos/test.sh                           執行測試的固定入口
macos/bundle.sh                         建置並封裝 .app
macos/Sources/SysMonitorCore/
  Hourglass.swift                       色階規則
  Models.swift                          資料模型與 JSON
  Calculations.swift                    差值、百分比、磁碟區篩選
  Formatting.swift                      容量與速率文字
  MetricsSource.swift                   協定與原始資料型別
  DarwinMetricsSource.swift             系統呼叫實作
  Sampler.swift                         取樣狀態與快取
  SamplingPolicy.swift                  取樣頻率與偏好設定
  DetailRow.swift                       快照 → 明細列
  QuitPolicy.swift                      是否需要詢問
macos/Sources/SysMonitor/
  main.swift                            參數處理與啟動
  AppDelegate.swift                     生命週期
  SamplingEngine.swift                  背景計時器
  StatusItemController.swift            選單列圖示、面板、右鍵選單
  DetailView.swift                      明細面板
  HourglassMeter.swift                  色條繪製（SwiftUI 與選單列圖示共用）
  QuitConfirmation.swift                詢問對話框
macos/Tests/SysMonitorCoreTests/        每個 Core 檔案一個對應測試檔
```

---

### Task 1: 清空舊版、建立套件骨架、確認測試可執行（第 0 階段）

**Files:**
- Delete: `README.md`、`CLAUDE.md`（第 5 階段重寫）
- Modify: `.gitignore`
- Create: `macos/Package.swift`、`macos/test.sh`、`macos/Sources/SysMonitorCore/Hourglass.swift`、`macos/Sources/SysMonitor/main.swift`、`macos/Tests/SysMonitorCoreTests/SmokeTests.swift`

**Interfaces:**
- Produces: library target `SysMonitorCore`、executable target `SysMonitor`、test target `SysMonitorCoreTests`；`./macos/test.sh [swift test 參數]`。

- [ ] **Step 1: 刪除舊文件並改寫 `.gitignore`**

`.gitignore` 內容：`.DS_Store`、`.claude/`、`macos/.build/`、`macos/dist/`、`windows/dist/`、`windows/**/bin/`、`windows/**/obj/`、`.local/`、`Library/`。

- [ ] **Step 2: 提交舊版移除**

Run: `git add -A && git commit -m "chore: remove v1 and add rebuild spec and plan"`
Expected: `git status --short` 無輸出。

- [ ] **Step 3: 建立套件與示範測試**

`Package.swift` 定義上述三個 target；`Hourglass.swift` 先放 `public enum Hourglass { public static let segmentCount = 9 }`；`main.swift` 先放 `print("SysMonitor")`。

```swift
import Testing
@testable import SysMonitorCore

@Test func segmentCountIsNine() { #expect(Hourglass.segmentCount == 9) }
```

- [ ] **Step 4: 寫 `test.sh` 並執行**

`test.sh` 執行 `arch -arm64 swift test --package-path <macos 目錄> "$@"`。

Run: `./macos/test.sh`
Expected: 1 個測試通過。

若出現 `no such module 'Testing'` 或載入 `Testing.framework` 失敗，在 `test.sh` 固定加上（`F=/Library/Developer/CommandLineTools/Library/Developer/Frameworks`）：
`-Xswiftc -F -Xswiftc $F -Xlinker -F -Xlinker $F -Xlinker -rpath -Xlinker $F`
仍失敗則停下回報，不改用其他測試框架。

- [ ] **Step 5: Commit** — `chore(macos): scaffold swift package with test runner`

---

### Task 2: 色階規則

**Files:**
- Create: `spec/hourglass.json`、`macos/Tests/SysMonitorCoreTests/HourglassTests.swift`
- Modify: `macos/Sources/SysMonitorCore/Hourglass.swift`
- Delete: `SmokeTests.swift`

**Interfaces:**
- Produces: `Hourglass.litCount(_ percent: Double?) -> Int`、`Hourglass.widthRatios: [Double]`、`Hourglass.litColors: [UInt32]`、`Hourglass.unlitColor: UInt32`（索引 0 為最下階，顏色為 `0xRRGGBB`）。

- [ ] **Step 1: 寫測試向量與測試**

`spec/hourglass.json`：

```json
{ "cases": [
  {"percent": null, "lit": 0}, {"percent": -5, "lit": 0}, {"percent": 0, "lit": 0},
  {"percent": 0.4, "lit": 0}, {"percent": 0.5, "lit": 1}, {"percent": 5.5, "lit": 1},
  {"percent": 16.6, "lit": 1}, {"percent": 16.7, "lit": 2}, {"percent": 50, "lit": 5},
  {"percent": 83, "lit": 7}, {"percent": 94.5, "lit": 9}, {"percent": 100, "lit": 9},
  {"percent": 150, "lit": 9}
] }
```

測試 `litCountMatchesSharedVectors`：以 `#filePath` 往上找到 `spec/hourglass.json`，逐筆 `#expect(Hourglass.litCount(c.percent) == c.lit)`。
測試 `nonFiniteIsUnlit`：`litCount(.nan) == 0`、`litCount(.infinity) == 0`。
測試 `paletteHasNineEntries`：寬度與顏色各 9 筆，`litColors.first == 0x18B852`、`litColors.last == 0xEB4D3D`、`widthRatios[4] == 0.25`。

- [ ] **Step 2:** Run `./macos/test.sh` → FAIL（`litCount` 未定義）。
- [ ] **Step 3: 實作**（規則見規格 5.1；常數見 Global Constraints）。
- [ ] **Step 4:** Run `./macos/test.sh` → PASS。
- [ ] **Step 5: Commit** — `feat(core): add hourglass level rules and shared vectors`

---

### Task 3: 資料模型與 JSON

**Files:**
- Create: `Models.swift`、`ModelsTests.swift`

**Interfaces:**
- Produces（皆 `public struct`、`Codable`、`Equatable`，含 public memberwise init）：
  - `Snapshot { timestamp: Date; cpu: CPUInfo; gpu: GPUInfo; memory: MemoryInfo; volumes: [VolumeInfo]; network: NetworkInfo; battery: BatteryInfo; thermal: ThermalInfo }`
  - `CPUInfo { usagePercent, userPercent, systemPercent: Double?; coreCount: Int }`
  - `GPUInfo { name: String?; usagePercent: Double? }`
  - `MemoryInfo { usagePercent: Double?; usedBytes: UInt64?; totalBytes: UInt64 }`
  - `VolumeInfo { name, mountPath: String; usagePercent: Double; usedBytes, freeBytes, totalBytes: UInt64 }`
  - `NetworkInfo { interfaceName: String?; downloadBytesPerSec, uploadBytesPerSec, usagePercent: Double?; scaleMbps: Double }`
  - `BatteryInfo { present: Bool?; chargePercent, healthPercent: Double?; cycleCount: Int?; powerMode, powerSource: String? }`
  - `ThermalInfo { cpuCelsius, gpuCelsius, diskCelsius: Double?; fans: [FanInfo]?; hasFan: Bool? }`、`FanInfo { rpm: Double }`
  - `GPUInfo.unavailable`、`BatteryInfo.unavailable`、`ThermalInfo.unavailable`（全 `nil`）
  - `TopAppsResult { category: String; isEstimate: Bool; note: String?; apps: [TopApp] }`、`TopApp { name: String; pid: Int32; value: Double; unit: String; share: Double }`
  - `DumpReport { snapshot: Snapshot; topApps: [TopAppsResult] }`
  - `DumpReport.jsonString() throws -> String`（ISO 8601 日期、排序鍵、縮排）

Swift 合成的編碼會省略 `nil` 鍵；所有 `Optional` 欄位套用下列包裝，使鍵固定存在：

```swift
@propertyWrapper
public struct NullEncoded<Value: Codable & Equatable>: Codable, Equatable {
    public var wrappedValue: Value?
    public init(wrappedValue: Value?) { self.wrappedValue = wrappedValue }
    public init(from decoder: Decoder) throws {
        let c = try decoder.singleValueContainer()
        wrappedValue = c.decodeNil() ? nil : try c.decode(Value.self)
    }
    public func encode(to encoder: Encoder) throws {
        var c = encoder.singleValueContainer()
        if let wrappedValue { try c.encode(wrappedValue) } else { try c.encodeNil() }
    }
}
```

- [ ] **Step 1: 測試** `unavailableFieldsEncodeAsNull`：全 `nil` 的快照編碼後，字串含 `"usagePercent" : null`、`"chargePercent" : null`、`"fans" : null`。`reportRoundTrips`：編碼再解碼與原值相等。`topLevelKeys`：解析後頂層鍵恰為 `snapshot`、`topApps`，`snapshot` 鍵恰為上列 8 個。
- [ ] **Step 2:** Run `./macos/test.sh` → FAIL。
- [ ] **Step 3: 實作** `Models.swift`。
- [ ] **Step 4:** → PASS。
- [ ] **Step 5: Commit** — `feat(core): add snapshot model with explicit nulls`

---

### Task 4: 純計算與文字格式

**Files:**
- Create: `MetricsSource.swift`（本任務只放原始資料型別）、`Calculations.swift`、`Formatting.swift`、`CalculationsTests.swift`、`FormattingTests.swift`

**Interfaces:**
- Produces 原始型別：
  - `CPUTicks { user, system, idle, nice: UInt32 }`
  - `MemoryPages { internalPages, purgeable, wired, compressed, pageSize, totalBytes: UInt64 }`
  - `InterfaceCounter { name: String; received, sent: UInt64 }`
  - `RawVolume { name, mountPath: String; isLocal: Bool; totalBytes: Int64?; importantAvailableBytes: Int64?; basicAvailableBytes: Int64? }`
- Produces `public enum Calculations`：
  - `cpuUsage(previous: [CPUTicks], current: [CPUTicks]) -> (usage: Double, user: Double, system: Double)?`
  - `memory(_ pages: MemoryPages) -> MemoryInfo`
  - `networkRate(previous: [InterfaceCounter], current: [InterfaceCounter], elapsed: TimeInterval) -> (down: Double, up: Double, interfaceName: String)?`
  - `bandwidthPercent(bytesPerSec: Double, scaleMbps: Double) -> Double`
  - `volume(_ raw: RawVolume) -> VolumeInfo?`
- Produces `public enum Formatting`：`memory(_ bytes: UInt64) -> String`（1024 進位）、`storage(_ bytes: UInt64) -> String`（1000 進位）、`speed(_ bytesPerSec: Double) -> String`。

- [ ] **Step 1: 測試**

```swift
@Test func cpuDelta() {
    let r = Calculations.cpuUsage(previous: [.init(user: 100, system: 50, idle: 850, nice: 0)],
                                  current:  [.init(user: 160, system: 70, idle: 920, nice: 0)])!
    #expect(abs(r.user - 40) < 0.01); #expect(abs(r.system - 13.33) < 0.01); #expect(abs(r.usage - 53.33) < 0.01)
}
@Test func cpuCounterWraps() {
    let r = Calculations.cpuUsage(previous: [.init(user: .max - 9, system: 0, idle: 0, nice: 0)],
                                  current:  [.init(user: 10, system: 0, idle: 20, nice: 0)])!
    #expect(abs(r.usage - 50) < 0.01)
}
@Test func cpuUnusableInput() {  // 核心數不同、無差值
    let a = CPUTicks(user: 1, system: 1, idle: 1, nice: 0)
    #expect(Calculations.cpuUsage(previous: [], current: [a]) == nil)
    #expect(Calculations.cpuUsage(previous: [a], current: [a]) == nil)
}
@Test func memoryUsed() {
    let m = Calculations.memory(.init(internalPages: 300, purgeable: 100, wired: 200, compressed: 100,
                                      pageSize: 16384, totalBytes: 16384 * 1000))
    #expect(m.usedBytes == 16384 * 500); #expect(m.usagePercent == 50)
}
@Test func networkDelta() {
    let r = Calculations.networkRate(previous: [.init(name: "en0", received: 1000, sent: 500)],
        current: [.init(name: "en0", received: 5_001_000, sent: 1_250_500),
                  .init(name: "en5", received: 9_000_000_000, sent: 0)], elapsed: 2)!
    #expect(r.down == 2_500_000); #expect(r.up == 625_000); #expect(r.interfaceName == "en0")
    #expect(Calculations.bandwidthPercent(bytesPerSec: r.down + r.up, scaleMbps: 100) == 25)
    #expect(Calculations.bandwidthPercent(bytesPerSec: 99_000_000, scaleMbps: 100) == 100)
}
@Test func networkResetAndRemoval() {
    let r = Calculations.networkRate(previous: [.init(name: "en0", received: 900, sent: 900), .init(name: "en1", received: 5, sent: 5)],
        current: [.init(name: "en0", received: 10, sent: 10)], elapsed: 1)!
    #expect(r.down == 0); #expect(r.up == 0)
    #expect(Calculations.networkRate(previous: [], current: [], elapsed: 1) == nil)
}
@Test func externalVolumeFallsBackToBasicCapacity() {
    let v = Calculations.volume(.init(name: "USB", mountPath: "/Volumes/USB", isLocal: true,
        totalBytes: 1000, importantAvailableBytes: 0, basicAvailableBytes: 400))!
    #expect(v.freeBytes == 400); #expect(v.usedBytes == 600); #expect(v.usagePercent == 60)
}
@Test func excludedVolumes() {
    func raw(_ path: String, local: Bool = true, total: Int64? = 10, basic: Int64? = 5) -> RawVolume {
        .init(name: "x", mountPath: path, isLocal: local, totalBytes: total, importantAvailableBytes: nil, basicAvailableBytes: basic)
    }
    #expect(Calculations.volume(raw("/Volumes/nas", local: false)) == nil)
    #expect(Calculations.volume(raw("/System/Volumes/Data")) == nil)
    #expect(Calculations.volume(raw("/Volumes/a", total: 0)) == nil)
    #expect(Calculations.volume(raw("/Volumes/b", basic: nil)) == nil)
    #expect(Calculations.volume(raw("/")) != nil)
}
@Test func formats() {
    #expect(Formatting.memory(17_179_869_184) == "16.0 GB")
    #expect(Formatting.storage(500_000_000_000) == "500.0 GB")
    #expect(Formatting.storage(2_000_000_000_000) == "2.00 TB")
    #expect(Formatting.speed(512) == "512 B/s"); #expect(Formatting.speed(2048) == "2 KB/s")
    #expect(Formatting.speed(1_572_864) == "1.5 MB/s")
}
```

- [ ] **Step 2:** Run `./macos/test.sh` → FAIL。
- [ ] **Step 3: 實作。** CPU 以每核心 `&-` 取差後加總，`user` 含 `nice`。記憶體已用 =（internal − purgeable + wired + compressed）× pageSize，夾在總量內。網路只比對同名介面，任一方向倒退該方向記 0；`current` 空則 `nil`；介面名取差值最大者。
- [ ] **Step 4:** → PASS。
- [ ] **Step 5: Commit** — `feat(core): add metric calculations and formatting`

---

### Task 5: 取樣器、系統資料來源、`--dump-json`

**Files:**
- Modify: `MetricsSource.swift`、`macos/Sources/SysMonitor/main.swift`
- Create: `Sampler.swift`、`DarwinMetricsSource.swift`、`SamplerTests.swift`

**Interfaces:**
- Consumes: Task 3 模型、Task 4 型別與函式。
- Produces:
  - `public protocol MetricsSource { func cpuTicks() -> [CPUTicks]?; func memoryPages() -> MemoryPages?; func interfaceCounters() -> [InterfaceCounter]?; func volumes() -> [RawVolume] }`
  - `public enum SamplingScope { case iconOnly, full }`
  - `public final class Sampler { init(source: MetricsSource, now: @escaping () -> Date = Date.init); func sample(scope: SamplingScope, scaleMbps: Double) -> Snapshot }`（非執行緒安全，由呼叫端序列化）
  - `public struct DarwinMetricsSource: MetricsSource`

- [ ] **Step 1: 測試**（測試內定義可改值並計數的 `FakeSource`，時間由閉包注入）
  - `firstSampleHasNoRates`：CPU 百分比與網路速率皆 `nil`，記憶體與磁碟區有值。
  - `secondSampleHasRates`：1 秒後再取樣，數值符合假資料差值。
  - `staleNetworkSampleIsDiscarded`：兩次完整取樣間隔 11 秒 → 網路速率 `nil`；再 1 秒後有值。
  - `iconOnlySkipsOtherSources`：`.iconOnly` 時磁碟區與網路呼叫次數為 0。
  - `volumesCachedForFiveSeconds`：4.9 秒內只呼叫 1 次；假資料移除一個磁碟區後，滿 5 秒取樣結果少一筆。
  - `failedSourceYieldsNil`：來源回 `nil` → `cpu.usagePercent`、`memory.usedBytes`、`network.interfaceName` 皆 `nil`，`memory.totalBytes` 仍為實體記憶體量。
  - `unimplementedSectionsAreUnavailable`：`gpu`、`battery`、`thermal` 等於各自的 `.unavailable`。
- [ ] **Step 2:** Run `./macos/test.sh` → FAIL。
- [ ] **Step 3: 實作 `Sampler`。** 網路前次樣本超過 10 秒視為無前次；`coreCount` 與實體記憶體取自 `ProcessInfo`。
- [ ] **Step 4:** → PASS。
- [ ] **Step 5: 實作 `DarwinMetricsSource`**
  - CPU：`host_processor_info(PROCESSOR_CPU_LOAD_INFO)`，逐核心，用畢 `vm_deallocate`。
  - RAM：`host_statistics64(HOST_VM_INFO64)`。
  - 網路：`sysctl([CTL_NET, PF_ROUTE, 0, 0, NET_RT_IFLIST2, 0])`，讀 `if_msghdr2.ifm_data`（64 位元），僅 `en*` 且 `IFF_UP`、`IFF_RUNNING`。
  - 磁碟區：`mountedVolumeURLs(includingResourceValuesForKeys:options: [.skipHiddenVolumes])`，讀名稱、`volumeIsLocalKey`、總容量與兩種可用容量。
- [ ] **Step 6: `--dump-json`。** `main.swift` 偵測到參數時：取樣、等 1 秒、再取樣，印出 `DumpReport(snapshot:, topApps: [])` 後以 0 結束，不建立 `NSApplication`。

Run: `arch -arm64 swift run --package-path macos SysMonitor --dump-json`
Expected: JSON；`cpu`、`memory`、`network` 的數值非 `null`；`volumes` 至少含 `/`；`gpu.usagePercent` 為 `null`。

- [ ] **Step 7: 交叉比對。** 執行 `df -H /` 與 `netstat -ib`，根磁碟區總容量誤差 1% 內，所列網路介面與 `netstat` 的 `en*` 相符。
- [ ] **Step 8: Commit** — `feat(core): add sampler, darwin metrics source and json dump`

---

### Task 6: 取樣頻率、偏好設定、明細列、結束規則

**Files:**
- Create: `SamplingPolicy.swift`、`DetailRow.swift`、`QuitPolicy.swift` 與三個對應測試檔

**Interfaces:**
- Produces:
  - `public enum SamplingPolicy { static func plan(detailOpen: Bool, userInterval: Double) -> (interval: TimeInterval, scope: SamplingScope) }`
  - `public final class SettingsStore { init(defaults: UserDefaults = .standard); var refreshInterval: Double; var networkScaleMbps: Double; static let intervals: [Double]; static let scales: [Double] }`
  - `public struct DetailRow: Identifiable, Equatable { id: String; title: String; percent: Double?; value: String; details: [String] }`
  - `public enum DetailRows { static func build(from snapshot: Snapshot) -> [DetailRow] }`
  - `public enum QuitPolicy { static func shouldAsk(isSystemInitiated: Bool) -> Bool }`

- [ ] **Step 1: 測試**
  - `closedDetailSlowsDown`：`plan(false, 0.5) == (2, .iconOnly)`；`plan(true, 0.5) == (0.5, .full)`。
  - `defaultsAndInvalidValues`：使用獨立 `suiteName`；空白時 1 與 100；寫入 0、-1、3、字串後讀回 1／100；寫 5 與 1000 可保留。
  - `rowOrder`：兩個磁碟區時 `id` 依序 `cpu, ram, volume:/, volume:/Volumes/USB, network`。
  - `rowTexts`：CPU 53.4 → `value "53%"`、`details ["User 40.0%", "System 13.4%", "<n> 核心"]`；RAM details `["已用 8.0 GB", "總量 16.0 GB"]`；磁碟區 `title` 為卷宗名、details `["已用 …", "可用 …", "總量 …"]`；網路 `value` 為合計速率、details `["↓ …", "↑ …", "<介面> · 基準 100 Mbps"]`（1000 顯示 `1 Gbps`）。
  - `unavailableRows`：`nil` 值時 `percent == nil`、`value == "無法讀取"`、該細項文字為 `"無法讀取"`。
  - `quit`：`shouldAsk(false) == true`、`shouldAsk(true) == false`。
- [ ] **Step 2:** → FAIL。 **Step 3:** 實作（磁碟區用 `Formatting.storage`、RAM 用 `Formatting.memory`）。 **Step 4:** → PASS。
- [ ] **Step 5: Commit** — `feat(core): add sampling policy, settings, detail rows and quit policy`

---

### Task 7: 選單列、明細面板、打包

**Files:**
- Create: `AppDelegate.swift`、`SamplingEngine.swift`、`StatusItemController.swift`、`DetailView.swift`、`HourglassMeter.swift`、`macos/bundle.sh`
- Modify: `main.swift`

**Interfaces:**
- Consumes: `Sampler`、`SamplingPolicy`、`SettingsStore`、`DetailRows`、`Hourglass`。
- Produces:
  - `final class SamplingEngine: ObservableObject { @Published private(set) var snapshot: Snapshot?; let settings: SettingsStore; var detailOpen: Bool; var refreshInterval: Double; var networkScaleMbps: Double; func start() }`（序列背景佇列上的 `DispatchSourceTimer`，結果回主執行緒；屬性變更立即重排並取樣）
  - `struct HourglassMeter: View { init(percent: Double?, width: CGFloat, height: CGFloat) }`、`HourglassMeter.statusImage(percent: Double?) -> NSImage`
  - `final class StatusItemController { init(engine: SamplingEngine, onQuitRequest: @escaping () -> Void) }`
  - `DetailView(engine:onCloseDetail:onQuitRequest:)`

- [ ] **Step 1: 實作畫面**
  - 啟動：`setActivationPolicy(.accessory)`，不建立任何視窗。
  - 選單列：迷你色條 + `"CPU %"`（無值時 `"CPU --"`），等寬數字。
  - 左鍵：切換 `NSPopover`（`behavior = .transient`，寬 360）。開啟時 `detailOpen = true`，任何方式關閉（含點外部）都經 `popoverDidClose` 設回 `false`。
  - 右鍵與 Control+點擊：選單「開啟明細」、「關閉常駐圖示／結束…」。
  - 面板：每列左側色條、中間標題與細項、右側大字數字；列清單放 `ScrollView`，最高 520；底部有更新頻率、網路基準、「關閉明細（留在選單列）」、「關閉常駐圖示／結束…」。尚無快照時顯示「讀取中…」。
  - 色條與數字顏色依 `Hourglass`；未點亮或無值時數字用灰色。
  - 本階段點明細列不做動作（排行榜屬第 3 階段），不顯示箭頭。
  - 本任務的 `onQuitRequest` 暫接 `NSApp.terminate`。
- [ ] **Step 2: 寫 `bundle.sh`**：`arch -arm64 swift build -c release --package-path <macos> ${SWIFT_BUILD_FLAGS:-}`，由 `--show-bin-path` 取執行檔，組出 `macos/dist/SysMonitor.app`（`Info.plist` 含 `CFBundleIdentifier`、`CFBundleDisplayName 系統資源監控`、版本 `2.0.0`、`LSMinimumSystemVersion 13.0`、`LSUIElement true`、`NSHighResolutionCapable true`），最後 `codesign --force --sign -`。
- [ ] **Step 3: 驗證**

Run: `./macos/test.sh && ./macos/bundle.sh && plutil -p macos/dist/SysMonitor.app/Contents/Info.plist | grep LSUIElement && codesign --verify macos/dist/SysMonitor.app`
Expected: 測試全過、建置 0 警告、`"LSUIElement" => true`、codesign 無輸出。

Run: `open macos/dist/SysMonitor.app`（沙箱擋下時請使用者執行）
Expected: 無視窗、無 Dock 圖示；選單列出現圖示；面板列出每個磁碟區；點面板外會關閉且程式仍在。

- [ ] **Step 4: Commit** — `feat(macos): add menu bar app with detail popover and bundling`

---

### Task 8: 結束詢問與單一執行個體

**Files:**
- Create: `QuitConfirmation.swift`
- Modify: `AppDelegate.swift`

**Interfaces:**
- Consumes: `QuitPolicy.shouldAsk(isSystemInitiated:)`。
- Produces: `enum QuitChoice { case stay, quit }`、`QuitConfirmation.run() -> QuitChoice`（主執行緒、模態）。

- [ ] **Step 1: 實作對話框。** 文字「要結束 SysMonitor，還是留在選單列？」；第一顆「留在選單列」（Return 預設），第二顆「結束程式」；以本地鍵盤事件監看讓 `Esc` 回傳 `.stay`；顯示前 `NSApp.activate`。
- [ ] **Step 2: 接上生命週期**
  - 所有使用者結束入口都呼叫 `NSApp.terminate`，由 `applicationShouldTerminate` 統一判斷；選 `.stay` 回 `.terminateCancel`，對話框已開啟時的第二次要求直接取消。
  - 系統發起：收到 `NSWorkspace.willPowerOffNotification`，或目前 Apple Event 帶 `kAEQuitReason` → `.terminateNow`。
  - 建立含 `⌘Q` 的主選單，使面板取得焦點時快捷鍵有效。
  - 啟動時若同 bundle ID 已有其他執行個體，直接結束新的（不詢問）。
- [ ] **Step 3: 驗證** — `./macos/test.sh && ./macos/bundle.sh` 通過，開啟 App 後人工確認：

| 操作 | 預期 |
| :--- | :--- |
| 右鍵 →「關閉常駐圖示／結束…」 | 出現對話框 |
| 面板按鈕、`⌘Q` | 出現同一對話框 |
| `Return`、`Esc`、「留在選單列」 | 程式留下 |
| 「結束程式」 | 圖示消失，行程結束 |
| 連按兩次結束 | 只有一個對話框 |
| `open -n macos/dist/SysMonitor.app` | 仍只有一個圖示 |
| 登出 | 不被對話框阻擋 |

- [ ] **Step 4: Commit** — `feat(macos): add quit confirmation and single instance guard`

---

### Task 9: 第 1 階段驗收

**Files:**
- Create: `1.docs/acceptance/stage1-acceptance.md`（逐項結果與實測值）

- [ ] **Step 1: 乾淨建置** — `rm -rf macos/.build macos/dist && ./macos/test.sh && ./macos/bundle.sh`：0 錯誤、0 警告、測試全過。
- [ ] **Step 2: 數值比對** — 開啟 App，與「活動監視器」比較 CPU、RAM（各取 3 次，差距 5 個百分點內）；磁碟區與 `df -H` 比較；下載一個大檔確認 ↓ 速率上升。
- [ ] **Step 3: 自身耗能** — 明細關閉 60 秒後，`ps -o %cpu= -p $(pgrep -x SysMonitor)` 取 5 次，平均低於 2。
- [ ] **Step 4: 規格 5.5 節逐項實機確認**，需使用者操作的項目列清單請使用者回報；未驗到的標「未驗證」。
- [ ] **Step 5: Commit** — `docs: record macOS stage 1 acceptance`，回報使用者並等待確認後才進第 2 階段。
