# 每核心使用量顯示 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans.

**Goal:** CPU 列下方顯示各核心使用率環形圖；GPU 列顯示核心數。

**Spec:** `1.docs/analysis/2026-11-28-per-core-design.md`（2026-11-28 核准）

**分支:** `feat/macos-per-core`

## Review Focus

核心數前後不一致、讀不到核心類型、類型只讀到一部分、第一筆樣本、明細關閉時不計算（皆由 Task 1 測試涵蓋）。

### Task 1: 資料

- `CPUInfo.cores: [CoreInfo]`（`usagePercent: Double?`、`kind: String?`，JSON 固定輸出 null）；`GPUInfo.coreCount: Int?`。
- `Calculations.coreUsages(previous:current:) -> [Double?]`：長度同 `current`；核心數不同或該核心沒有差值為 nil。
- `MetricsSource.coreKinds() -> [String?]`（依邏輯核心編號）；讀到非空結果後只讀一次。`RawGPU.coreCount`。
- `CoreGroups.build(_:) -> [CoreGroup]`：全部有類型時分「效能核心（P）」「節能核心（E）」（空組省略），否則一組「核心」；`averagePercent` 只計讀得到的核心。
- GPU 列細項：名稱、「n 核心」。
- 驗證：`./macos/test.sh`。

### Task 2: 畫面與文件

- `CoreUsageView`：橫跨整寬，插在含 CPU 的那一列格線之後；環直徑 28pt、自動換行；停留顯示「核心 n：x%」（n 從 1 起）。
- Darwin 讀取 `IODeviceTree` `cluster-type`、`logical-cpu-id` 與 `gpu-core-count`。
- 更新主規格 §5.2、§5.3、§6；新增 `1.docs/acceptance/per-core-acceptance.md`。
- 驗證：`./macos/test.sh && ./macos/bundle.sh`；`--dump-json` 核心數 16、P 12、E 4、GPU 40；執行 1 個 `yes` 時總使用率增加。
