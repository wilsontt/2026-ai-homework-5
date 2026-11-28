# macOS 第 2 階段：GPU、電池、溫度與風扇 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 明細視窗加入 GPU、電池、溫度與風扇三個項目。

**Architecture:** `DarwinMetricsSource` 只讀原始值；換算與顯示文字是 `SysMonitorCore` 的純函式。非公開的 SMC 存取集中在 `SMC.swift`。

**Tech Stack:** Swift（Swift 5 模式）、IOKit、`pmset`、Swift Testing。

**Spec:** `1.docs/analysis/2026-11-26-sysmonitor-design.md`（5.2、5.3、5.6、6、8 節）

## Global Constraints

- macOS 13 以上、無第三方套件、不需管理者權限。
- 讀不到的欄位為 `null`，畫面顯示「無法讀取」。
- 列順序：CPU、GPU、RAM、各磁碟區、網路、電池、溫度與風扇。
- 電池、溫度、風扇最快每 5 秒讀一次。
- 無電池顯示「此裝置無電池」；無風扇顯示「無風扇」。
- 電池色條 = 100 − 電量；溫度色條 30°C 為 0、100°C 為 100，線性。

## 本機探測結果（2026-11-28，Apple M4 Max）

| 資料 | 來源 | 結果 |
| :--- | :--- | :--- |
| GPU | `IOAccelerator` 的 `PerformanceStatistics["Device Utilization %"]` | 可讀 |
| 電池 | `AppleSmartBattery`；容量欄位位於 `BatteryData` 子字典 | 可讀 |
| 電力模式 | `pmset -g` 的 `powermode` | 可讀 |
| 溫度、風扇 | SMC（`Tp*`、`Te*`、`Tg*`、`TH0*`、`FNum`、`F<n>Ac`） | 可讀 |

## 裁定

- 溫度只用 SMC，不使用主設計第 6 節另列的 `IOHIDEventSystemClient`：SMC 已涵蓋三類溫度，少一個非公開介面。
- CPU、GPU、硬碟溫度取同類感測器中 10–130°C 讀值的平均。
- 電池健康度 = `NominalChargeCapacity`（缺少時用 `AppleRawMaxCapacity`）÷ `DesignCapacity`，上限 100。
- SMC 鍵名依 Apple 晶片；Intel 機型的溫度顯示「無法讀取」。

## Review Focus

- 桌機沒有電池、無風扇機型：顯示專屬文字而非「無法讀取」。（任務 1、2 測試）
- 感測器回傳 0、負值、`NaN`：排除，不拉低平均。（任務 1 測試）
- 風扇停轉 0 RPM：是有效值。（任務 1 測試）
- 充滿電時色條為 0：數值顏色不可變成「無法讀取」的灰色。（任務 2 測試）
- `pmset` 無回應：逾時放棄，不卡住取樣。（任務 3 實作限制 1 秒）

---

### Task 1: 原始值換算

**Files:** Create `macos/Sources/SysMonitorCore/Sensors.swift`；Test `macos/Tests/SysMonitorCoreTests/SensorsTests.swift`

**Produces:**
- `RawGPU(name: String?, utilization: Double?)`
- `BatteryValues(currentCapacity, maxCapacity, nominalCapacity, rawMaxCapacity, designCapacity, cycleCount: Int?, externalConnected, isCharging: Bool?)`
- `enum RawBattery { case absent; case present(BatteryValues) }`
- `RawThermal(temperatures: [String: Double], fanCount: Int?, fanRPMs: [Double])`
- `Calculations.gpu([RawGPU]) -> GPUInfo`、`.battery(RawBattery?, powerMode: String?) -> BatteryInfo`、`.thermal(RawThermal?) -> ThermalInfo`、`.powerMode(pmsetOutput: String?, lowPowerEnabled: Bool) -> String?`（`automatic`／`low`／`high`）
- `SMCValue.decode(type: String, bytes: [UInt8]) -> Double?`（`flt ` 小端序、`ui8 `、`ui32` 大端序）
- `powerSource` 值：`battery`／`ac`／`acCharging`

- [ ] **Step 1:** 寫測試。**Step 2:** `sandbox-test.sh` 預期編譯失敗。**Step 3:** 實作。**Step 4:** 預期全數通過。**Step 5:** Commit。

### Task 2: 取樣與明細列

**Files:** Modify `MetricsSource.swift`、`Sampler.swift`、`DetailRow.swift`、`Hourglass.swift`、`HourglassMeter.swift`、相關測試

**Interfaces:** `MetricsSource` 新增 `gpus() -> [RawGPU]`、`battery() -> RawBattery?`、`thermal() -> RawThermal?`、`pmsetOutput() -> String?`、`lowPowerModeEnabled() -> Bool`；`Hourglass.accentIndex(_ percent: Double?) -> Int?`

- [ ] 測試涵蓋：圖示模式不讀感測器；電池與溫度快取 5 秒、電力模式 30 秒；列順序與各列文字。
- [ ] RED → GREEN → Commit。

### Task 3: 系統讀取

**Files:** Create `SMC.swift`、`DarwinSensors.swift`；Modify `DarwinMetricsSource.swift`

- [ ] SMC 連線與溫度鍵清單只建立一次；`pmset` 逾時 1 秒即終止。
- [ ] 驗證：`./macos/test.sh`、`./macos/bundle.sh`、`--dump-json`，電池與 `pmset -g batt`、`ioreg` 比對。

### Task 4: 文件與自我審查

- [ ] 建立 `1.docs/acceptance/stage2-acceptance.md`；主設計第 6 節資料來源改為 SMC；`git diff` 自我審查。
