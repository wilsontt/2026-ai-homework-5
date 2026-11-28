# Windows 第 4b 階段（顯示卡名稱、電池、溫度與風扇）Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Windows 版主畫面的 GPU 名稱、電池、溫度與風扇三處顯示實際讀值；讀不到的欄位維持「無法讀取」。

**Architecture:** 位元組解析與換算是 `SysMonitor.Core` 的純函式；`SysMonitor` 只做 Win32 讀取。全部在本程式內讀取，不啟動 PowerShell 或其他程式。

**Tech Stack:** C#、.NET 10、`kernel32`、`powrprof`、`setupapi`、`pdh.dll`、`Microsoft.Win32.Registry`、xUnit。

**Spec:** `1.docs/analysis/2026-11-26-sysmonitor-design.md` §5.2、§5.3、§5.6、§7

## Global Constraints

- 零第三方套件、不需系統管理員權限、不安裝任何軟體或驅動程式。
- 同一個 `SysMonitor.exe` 支援 Windows 11 與 Server 2016。
- 讀不到一律 `null`／「無法讀取」，不以 0 代替；推估值標「推估」。
- 電池、溫度、風扇最快每 5 秒讀一次，只在明細視窗開啟時讀。
- 建置 0 警告；分支 `feat/windows-stage4b`；只做本機提交；指令一律帶 `DOTNET_CLI_TELEMETRY_OPTOUT=1`。

## 資料來源與預期結果

| 欄位 | 來源 | 預期 |
| :--- | :--- | :--- |
| GPU 名稱 | 登錄檔顯示介面卡類別 `{4d36e968-e325-11ce-bfc1-08002be10318}` 的 `DriverDesc`、`MatchingDeviceId` | 兩台都有 |
| 電量、供電狀態 | `GetSystemPowerStatus` | 筆電有；無電池顯示「此裝置無電池」 |
| 電力模式 | `PowerGetActiveScheme`，只認系統三個內建方案 | 自訂方案顯示「模式無法讀取」 |
| 健康度、循環次數 | 電池裝置 `IOCTL_BATTERY_QUERY_INFORMATION` | 多數筆電有健康度；循環次數常讀不到 |
| 溫度 | PDH `\Thermal Zone Information(*)\Temperature` | **主機板熱區，不是 CPU 晶片溫度**，標「推估」；許多桌機與虛擬機沒有 |
| GPU、硬碟溫度、風扇 | 不讀（需要管理員權限或廠商驅動） | 「--」／「無法讀取」 |

與原規格不同（核准本計畫即同意）：原定以背景 PowerShell CIM 查詢健康度與溫度，改為程式內直接讀取。原因：溫度的 CIM 類別需要管理員權限；啟動 PowerShell 也容易被防毒或伺服器原則攔截。

## Review Focus

1. 電池回報容量 0 或 `0xFFFFFFFF`、循環次數 0（Task 1 `UnknownCapacityGivesNoHealth`）。
2. 電源狀態回報 255（未知）（Task 1 `UnknownPowerStatusStaysNull`）。
3. 熱區回報 0 K 或離譜數值（Task 1 `ImplausibleTemperaturesAreDropped`）。
4. 沒有熱區計數器、沒有電池裝置的伺服器（Task 1 `ServerWithoutSensorsShowsUnreadable`＋驗收）。
5. 明細關閉時不讀感測器（Task 1 `IconOnlyScopeSkipsSensors`）。

---

### Task 1: 解析、換算、取樣與畫面文字

**Files:** Create `SysMonitor.Core/Sensors.cs`；Modify `NativeLayouts.cs`、`RawData.cs`、`Sampler.cs`、`DetailRows.cs`、`Dump.cs`；Test `SensorsTests.cs`（新）、`SamplerTests.cs`、`DetailRowsTests.cs`、`SamplingServiceTests.cs`

**Interfaces:** Produces

```csharp
public record PowerStatus(bool? Present, double? ChargePercent, bool? OnAc, bool? Charging);
public record BatteryCapacity(uint Design, uint FullCharged, uint CycleCount);
public record DisplayAdapter(string Name, string? DeviceId);

// 加入 IMetricsSource
string? GpuName();
PowerStatus? PowerStatus();
IReadOnlyList<BatteryCapacity> Batteries();
Guid? PowerScheme();
IReadOnlyList<double>? ThermalZonesKelvin();

public static PowerStatus? NativeLayouts.PowerStatus(ReadOnlySpan<byte> bytes);          // SYSTEM_POWER_STATUS，12 位元組
public static BatteryCapacity? NativeLayouts.BatteryInformation(ReadOnlySpan<byte> bytes); // 36 位元組；設計 @12、滿充 @16、循環 @32；非系統電池（Capabilities 無 0x80000000）回 null
public static string? Sensors.GpuName(IEnumerable<DisplayAdapter> adapters);
public static BatteryInfo Sensors.Battery(PowerStatus? status, IReadOnlyList<BatteryCapacity> batteries, Guid? scheme);
public static ThermalInfo Sensors.Thermal(IReadOnlyList<double>? zonesKelvin);
```

規則：

- `PowerStatus`：ACLineStatus 0／1／其他 → 電池／外接／`null`；BatteryFlag 255 → `Present` `null`，含 128 → 無電池，含 8 → 充電中；電量 > 100 → `null`；長度不足回 `null`。
- GPU 名稱：`DeviceId` 以 `pci\` 開頭者優先，一個都沒有就用全部；去重後以「／」連接；沒有任何名稱回 `null`。
- 健康度 = 各電池滿充容量總和 ÷ 設計容量總和 × 100，上限 100；任一值 0 或 `0xFFFFFFFF` 的電池不計。循環次數取最大值，0 視為讀不到。
- 電力模式：`381b4222-f694-41f0-9685-ff5bb260df2e` → `automatic`、`a1841308-3541-4fab-bc81-f87556f1d40a` → `low`、`8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c` → `high`。畫面文字 Windows 用「平衡」「省電」「高效能」。
- `PowerSource`：`battery`、`ac`、`acCharging`（同 macOS）。
- 溫度：攝氏 = K − 273.15，只收 10 ≤ t < 130，取最高值放入 `CpuCelsius`；`Fans`、`HasFan`、`GpuCelsius`、`DiskCelsius` 為 `null`。
- 電池列比照 macOS `DetailRow.swift`：色條 = 100 − 電量；細項「健康度 x%」「循環 n 次」「模式 · 供電」。
- 溫度列：有讀值時大字「45°C」、色條 (t − 30) ÷ 70、`IsEstimate`；細項「系統熱區 45°C」「GPU -- · 硬碟 --」「風扇 無法讀取」。沒有讀值時大字「無法讀取」，第一個細項「系統熱區 無法讀取」。
- 取樣：電池與溫度快取 5 秒，`IconOnly` 不呼叫；顯示卡名稱讀到後沿用。

- [ ] **Step 1:** 寫失敗測試（含 Review Focus 五項）：`ParsesPowerStatus`、`UnknownPowerStatusStaysNull`（`{255,255,255,…}`）、`ParsesBatteryInformation`、`NonSystemBatteryIsIgnored`、`PhysicalAdaptersPreferred`、`HealthSumsBatteries`（50000/40000 與 50000/45000 → 85）、`UnknownCapacityGivesNoHealth`、`NoBatteryShowsNoBatteryText`、`BatteryRowMatchesMacRules`（電量 80 → 色條依 20）、`ImplausibleTemperaturesAreDropped`（`{0, 318.15, 1000}` → 45）、`ThermalRowIsEstimate`、`ServerWithoutSensorsShowsUnreadable`、`IconOnlyScopeSkipsSensors`、`SensorsAreCachedForFiveSeconds`。
- [ ] **Step 2:** `./test.sh`（於 `windows/`）→ 失敗。
- [ ] **Step 3:** 實作。`UnsupportedMetricsSource` 新方法回 `null`／空清單。
- [ ] **Step 4:** `./test.sh` → 全部通過。
- [ ] **Step 5:** Commit `feat(windows-core): derive GPU name, battery and thermal readings`

### Task 2: Windows 讀值與推估標籤

**Files:** Rename `SysMonitor/GpuCounter.cs` → `PdhCounter.cs`；Create `SysMonitor/Native/PowerApi.cs`、`SysMonitor/BatteryReader.cs`；Modify `WindowsMetricsSource.cs`、`WindowsProcessSource.cs`、`Shell/RowPanel.cs`；Test `SysMonitor.Tests`（連結 `PowerApi.cs` 檢查結構大小）

**Interfaces:** Consumes Task 1 的 `IMetricsSource` 新方法與 `NativeLayouts`。Produces `internal PdhCounter(string path, bool needsTwoSamples)`，`Read()` 簽章不變。

- [ ] **Step 1:** 失敗測試 `PowerStructSizes`：`BatteryQueryInformation` 12 位元組、`DeviceInterfaceData` 32 位元組。
- [ ] **Step 2:** `./test.sh` → 失敗。
- [ ] **Step 3:** 實作。`BatteryReader`：以 `{72631e54-78a4-11d0-bcf7-00aa00b7b32a}` 列舉（`DIGCF_PRESENT | DIGCF_DEVICEINTERFACE` = `0x12`），最多 8 個；開啟裝置後 `IOCTL_BATTERY_QUERY_TAG` (`0x294040`)、`IOCTL_BATTERY_QUERY_INFORMATION` (`0x294044`)；所有控制代碼用完即關，任一步失敗略過該電池。溫度用 `PdhCounter`（`needsTwoSamples: false`）。登錄檔只讀四位數字子機碼，無權限者略過。`RowPanel`：`IsEstimate` 時在標題旁畫「推估」。
- [ ] **Step 4:** `./test.sh && ./publish.sh` → 通過、0 警告。
- [ ] **Step 5:** Commit `feat(windows): read GPU name, battery and thermal zones`

### Task 3: 規格與驗收清單

**Files:** Modify `1.docs/analysis/2026-11-26-sysmonitor-design.md`（§7.3 刪除 PowerShell 例外；§7.4 三列改為上表來源；§7.5、§10 註明溫度為熱區推估、`--dump-json` 的 `cpuCelsius` 在 Windows 是熱區溫度）；Create `1.docs/acceptance/stage4b-acceptance.md`

- [ ] **Step 1:** 清單（Windows 11、2016 兩欄）：顯示卡名稱與裝置管理員一致；電池列（筆電：電量與系統相差 2 個百分點內、插拔電源 10 秒內更新、切換電源方案；桌機與伺服器：「此裝置無電池」）；健康度與 `powercfg /batteryreport` 相差 3 個百分點內或「無法讀取」；溫度列顯示推估值或「無法讀取」；風扇「無法讀取」；最小視窗文字不重疊；`--dump-json` 回傳。
- [ ] **Step 2:** Commit `docs: add Windows stage 4b acceptance checklist`
