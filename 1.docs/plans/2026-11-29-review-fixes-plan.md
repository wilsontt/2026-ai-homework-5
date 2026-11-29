# 程式審查修正計畫（10 項）

- 依據：2026-11-29 `/code-review` 結果，使用者核准修正 10 項。
- 主規格：`1.docs/analysis/2026-11-26-sysmonitor-design.md`
- 分支：`fix/review-findings`；TDD，一項（或一組）一個提交；使用者測試通過才合併回 `main`。

## 限制

- 零第三方套件、不需管理員權限、讀不到一律 `null`／「無法讀取」。
- 只改下列項目相關的程式。

## 工作

| 工作 | 項目 | 平台 | 決定 | 驗證 |
| :--- | :--- | :--- | :--- | :--- |
| T1 | 1 分數超過 100 | 兩者 | 電池、發熱排行先依程式加總 CPU 百分比與磁碟速率，再套 `0.8×min(100,CPU)+0.2×min(100,磁碟÷1e8×100)`；代表 PID 取單一行程分數最高者 | 3 個行程各 100 MB/s → 20 分 |
| T2 | 10 多欄文字欄變窄 | Windows | 欄數 = `max(1, 寬 ÷ P(440))` | 679／879 → 1 欄，880 → 2 欄；多欄文字欄 220 |
| T3 | 2 還原後顯示「無法讀取」 | Windows | `TopSampler.IsWarmingUp`：本次沒有可用的前次樣本。無結果且暖機中時不更新畫面（保留舊清單），1 秒後補取 | 首次、過期、換類別為 true；第二次讀取失敗為 false |
| T4 | 3、4 GPU 假 0% 與用量遺漏 | macOS | `gpuTimes()` 改回傳逐連線 `GPUClientTime(id, pid, nanos)`；沒有任何 `accumulatedGPUTime` 時回 `nil`。逐連線算差值：前次同一連線相減（倒退記 0）；既有行程的新連線整筆計入；新行程不計 | 一連線關閉時另一連線用量保留；缺欄位回 `nil` |
| T5 | 6 兩個選單列圖示 | macOS | 兩者啟動時間都有且不同時，較晚者退出；否則 PID 較大者退出 | PID 繞回案例 |
| T6 | 7 低耗電模式延遲 | macOS | 30 秒快取只保存 `pmset` 輸出 | 快取期間切換，下一次電池取樣即更新 |
| T7 | 8 SMC 重複列舉 | macOS | 鍵名快取改為 optional，空結果也保存 | 讀 IOKit，無單元測試；建置與實機確認 |
| T8 | 5 最大化狀態遺失 | Windows | 記住最小化前的 `WindowState` 並還原 | Windows 實機確認 |
| T9 | 9 誤收的 `windows/dump.json` | Windows | `git rm`，`.gitignore` 加 `dump.json` | `git ls-files` 無輸出 |
| T10 | 文件 | 兩者 | 規格、`README.md`、`CLAUDE.md`（含溫度列「--」例外）、驗收清單；重新產出兩個程式 | 全部測試通過 |

## 第二次審查追加（使用者核准）

| 工作 | 平台 | 決定 | 驗證 |
| :--- | :--- | :--- | :--- |
| T11 低耗電關閉後仍顯示舊模式 | macOS | 低耗電狀態改變時作廢 `pmset` 快取 | 開到關即更新 |
| T12 SMC 暫時失敗被永久快取 | macOS | 沒掃到鍵且有呼叫失敗時不快取 | `scanTemperatureKeys` 測試 |
| T13 睡眠喚醒後排行顯示「無法讀取」 | macOS | `TopSampler.isWarmingUp`，同 Windows | 暖機判斷測試 |
| T14 還原後更新慢、判斷未在 Core | Windows | `RankingSchedule`（暫停輪詢 250 ms）、`DetailWindowPolicy.RestoreMaximized` | xUnit |
| T15 啟動時間缺值 | macOS | 不修，寫入 `README.md` 已知限制 | — |
