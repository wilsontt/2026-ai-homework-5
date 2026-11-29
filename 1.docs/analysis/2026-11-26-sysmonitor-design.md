# SysMonitor 設計文件（SDD 規格與技術設計）

- 日期：2026-11-26
- 狀態：**已核准**；階段 0–4 已實作，人工驗收全部通過（2026-11-28，見 [驗收紀錄](../acceptance/)）
- 依據：`20261126_利用AI開發小工具構想.md`（下稱「構想原稿」）、`product_overview.md`、`../plans/implementation_plan.md`、`狀態用量圖.png`
- 優先順序：構想原稿與本文件已定案事項 > `product_overview.md` > `implementation_plan.md`。實作面與舊計畫不同者，以本文件為準。上述三份既有文件不修改。

標示 **〔提案〕** 的項目是撰寫者代為決定，核准本文件即視為同意。

## 1. 目的

讓使用者在電腦變卡、發燙、掉電快時，不開任何主視窗就能從選單列／工作列看到狀態，並在幾秒內找出佔用資源的 APP。

## 2. 範圍

### 目標

1. 7 大監控項目：CPU、GPU、RAM、硬碟（每一個磁碟區）、網路、電池（電力模式與健康度）、溫度與風扇。
2. 每個項目一條直向 9 階色條加數字。
3. 點任一項目顯示前 10 名高佔比 APP。
4. 免安裝；啟動只常駐選單列（macOS）或工作列（Windows），不開主視窗。
5. 關閉明細不結束程式；關閉常駐圖示時詢問「結束」或「留下」。

### 非目標

安裝程式、歷史曲線與紀錄、警示通知、開機自動啟動、結束他人行程、遠端監控、自動更新、多語系、程式簽章與公證。

### 反目標（出現即視為失敗）

- 以假數據或 0 代替讀不到的數值。
- 推估的排行榜未標示「推估」。
- 要求管理員權限或 `sudo`。
- 監控工具本身進入自己的耗能前幾名。

## 3. 限制

| 項目 | 內容 |
| :--- | :--- |
| 開發語言 | macOS：Swift；Windows：C#（.NET 10）+ Windows Forms 原生視窗（2026-11-28 修訂：.NET 8 已停止支援；伺服器不允許安裝 Edge，改用原生視窗） |
| 程式形式 | macOS、Windows 各一支，不做單一跨平台程式（2026-11-28 定案） |
| Windows 版本 | Windows 11；Windows Server 2016 以上（桌面體驗版，不支援 Server Core）。不需安裝任何軟體 |
| 相依 | 出貨程式零第三方套件（Microsoft 官方 SDK 與 runtime pack 不算） |
| 權限 | 一般使用者權限 |
| 開發機 | macOS 27.2、Swift 6.4.2、僅 Command Line Tools（無 Xcode、無 XCTest，有 Swift Testing）、.NET SDK 8 與 10 |
| shell | 可能在 Rosetta（x86_64）下執行，Swift 指令需加 `arch -arm64` |
| 驗收 | Windows 工作列與感測器只能在 Windows 實機驗收；使用者提供 Windows 11 與 Windows Server 2016 |

## 4. 方案比較

| 方案 | 內容 | 取捨 | 結果 |
| :--- | :--- | :--- | :--- |
| 1. macOS 先行、分階段 | 先定共同規格，macOS 逐階段完成驗收，再做 Windows | 每階段可實機確認；Windows 較晚 | **採用** |
| 2. 雙平台依功能同步 | 每個功能兩邊一起做 | 進度一致；Windows 錯誤累積 | 不採用 |
| 3. 照舊計畫整套做 | 每個平台一次完成 | 缺少中途驗收點 | 不採用 |

讀不到硬體數據的處理：採用「保留 7 大項，讀不到標示『無法讀取』，推估標示『推估』」；不採用「延後溫度與風扇」與「引入第三方感測套件（需管理員權限）」。

## 5. 共同規格（兩平台一致）

### 5.1 色條

- 9 階，由上而下寬度對稱呈沙漏形。由下往上寬度比例：`1.00, 0.67, 0.49, 0.34, 0.25, 0.34, 0.49, 0.67, 1.00`。
- 由下往上顏色：`#18B852, #4EC457, #92C95A, #C9C84A, #F7B93A, #F58B33, #F26D32, #EE5B35, #EB4D3D`；未點亮 `#535353`。
- 點亮階數：數值夾在 0–100；小於 0.5 為 0；否則 `round(值 / 100 × 9)` 並限制在 1–9（0.5 進位）。
- 數值讀不到時 9 階全灰。
- 共用測試向量放在 `spec/hourglass.json`，兩平台測試讀同一份。〔提案〕

### 5.2 明細列

依序：CPU、GPU、RAM、各磁碟區、網路、電池、溫度與風扇。

| 列 | 色條代表 | 大字數字 | 細項 |
| :--- | :--- | :--- | :--- |
| CPU | 總使用率 | % | User、System、核心數；排行頁上方有各核心環形圖（見[每核心設計](2026-11-28-per-core-design.md)） |
| GPU | 使用率 | % | 名稱、核心數（系統不提供逐核使用量） |
| RAM | 使用率 | % | 已用／總量 |
| 磁碟區（每個一列） | 容量使用率 | % | 名稱、已用／可用／總量 |
| 網路 | 上下傳合計 ÷ 基準頻寬 | 合計速率 | ↓、↑、介面、基準（100 Mbps／1 Gbps） |
| 電池〔提案〕 | **已消耗電量**（100 − 電量），電量越低越紅 | 電量 % | 健康度、循環次數、電力模式、供電狀態 |
| 溫度與風扇〔提案〕 | 最高溫度，30°C 為 0、100°C 為 100，線性 | 最高溫 °C | CPU／GPU／硬碟溫度、風扇 RPM |

- 無電池的機器顯示「此裝置無電池」；無風扇機型顯示「無風扇」。
- 磁碟區只列本機與外接，不含網路磁碟與系統隱藏卷宗。〔提案〕

### 5.3 資料模型

兩平台 `--dump-json` 輸出相同結構（camelCase）：

```text
snapshot
├─ timestamp
├─ cpu      { usagePercent, userPercent, systemPercent, coreCount, cores[]{ usagePercent, kind } }
├─ gpu      { name, usagePercent, coreCount }
├─ memory   { usagePercent, usedBytes, totalBytes }
├─ volumes[]{ name, mountPath, usagePercent, usedBytes, freeBytes, totalBytes }
├─ network  { interfaceName, downloadBytesPerSec, uploadBytesPerSec, usagePercent, scaleMbps, isDownloadEstimated }
├─ battery  { present, chargePercent, healthPercent, cycleCount, powerMode, powerSource }
└─ thermal  { cpuCelsius, gpuCelsius, diskCelsius, fans[]{ rpm }, hasFan }

topApps
└─ { category, isEstimate, note, apps[]{ name, pid, value, unit, share } }   // 最多 10 筆
```

讀不到的欄位一律為 `null`，畫面顯示「無法讀取」。

唯一例外（2026-11-29 定案）：溫度列細項的 GPU、硬碟溫度讀不到時顯示「--」，因版面放不下完整文字；匯出值仍為 `null`。

### 5.4 前 10 名 APP

- 同一 APP 的多個行程合併為一筆。
- 點擊後在明細視窗內覆蓋顯示，有返回鈕；開啟期間每 3 秒更新。〔提案〕
- 開啟期間視窗上方標題為「系統資源監控 · 所點項目名稱」。
- 任何磁碟區列都顯示同一份「全機磁碟讀寫速率」排行，並註明不分磁碟區。〔提案〕
- 因權限而看不到其他使用者或系統行程時，清單下方註明。
- CPU 排行的百分比是占整台電腦的比例。
- 推估分數（0–100）= `0.8 × CPU 百分比 + 0.2 × min(100, 磁碟位元組每秒 ÷ 100,000,000 × 100)`。同一 APP 的多個行程先加總 CPU 百分比與磁碟速率再套公式（2026-11-29 修訂）。
- 同一 APP 以執行檔路徑中最外層的 `.app` 判定；沒有 `.app` 用行程名稱。數值為 0 的 APP 不列出。

| 類別 | macOS | Windows |
| :--- | :--- | :--- |
| CPU、RAM | 實測 | 實測 |
| 磁碟 | 實測（限可讀取的行程） | 實測（同左） |
| 網路 | 實測（`nettop`） | 推估：依 TCP 連線數 |
| GPU | 實測（各行程累計 GPU 時間；2026-11-28 試作確認） | 實測（PDH `GPU Engine`），不支援則「無法讀取」 |
| 電池、溫度 | 推估：CPU 與磁碟活躍度 | 推估：同左 |

Windows 版排行定義（2026-11-28 定案）：

- 同名執行檔合併為一筆（名稱去掉 `.exe`）；看得到系統行程，不需註記讀不到的行程。
- 磁碟標「推估」：系統的行程讀寫量包含網路與裝置，註記說明。數值為每秒位元組。
- 網路標「推估」：依已建立且非本機迴路的 TCP 連線數排名，不含 UDP。
- GPU：每行程取各引擎類型合計的最大值；系統沒有 GPU Engine 計數器時顯示「無法讀取」。主面板 GPU 列的整體使用率用同一來源（取最忙的引擎）。

### 5.5 生命週期

| 操作 | 結果 |
| :--- | :--- |
| 啟動 | 只出現常駐圖示 |
| 左鍵點圖示 | 開啟明細視窗或帶到最前面；視窗完整看得到時關閉 |
| 右鍵點圖示 | 選單：「開啟明細」、「關閉常駐圖示／結束…」 |
| 切到其他 App | 明細視窗保留；可開「置頂」浮在上層 |
| 紅色關閉鈕、`⌘W`、「關閉明細」 | 關閉視窗，程式留下 |
| 選「關閉常駐圖示／結束…」、明細內同名按鈕、macOS `⌘Q` | 對話框：「結束程式」／「留在選單列（工作列）」；預設與 `Esc` 為留下 |
| 系統登出、關機 | 直接結束，不詢問 |
| 重複啟動 | 只保留一個執行個體 |

### 5.6 取樣

- 取樣在背景執行緒，不阻塞介面。
- 更新頻率 0.5／1／2／5 秒，預設 1 秒；網路基準預設 100 Mbps。兩項設定重開後保留。
- 明細關閉時只取樣常駐圖示所需資料，每 2 秒一次。〔提案〕
- 溫度、風扇、電池、磁碟區最快每 5 秒讀一次。〔提案〕
- 明細關閉時，本程式平均 CPU 使用率目標低於 2%（單一核心計）。〔提案〕

## 6. macOS 技術設計

- Swift Package 分兩個 target：`SysMonitorCore`（採集、計算、資料模型，不依賴畫面）與 `SysMonitor`（AppKit／SwiftUI）。
- 純計算（差值、百分比、色階、排行合併）與系統呼叫分離，以便用固定輸入測試。
- 常駐：`NSStatusItem` + 可縮放的 `NSWindow`（macOS 細節見[明細視窗改版設計](2026-11-27-detail-window-design.md)），`LSUIElement = true`。選單列只顯示迷你色條與 CPU %，避免佔寬。〔提案〕
- 打包：`macos/bundle.sh` 以 `swift build -c release` 建置（單一建置定義，不另寫 `swiftc` 參數），產出 ad-hoc 簽章的 `macos/dist/SysMonitor.app`。〔提案〕
- 資料來源：

| 資料 | 來源 |
| :--- | :--- |
| CPU、RAM | Mach `host_processor_info`、`host_statistics64`；核心類型讀 `IODeviceTree` 的 `cluster-type` |
| 磁碟區 | `FileManager.mountedVolumeURLs` |
| 網路 | `sysctl` `NET_RT_IFLIST2`（64 位元計數器），實體介面 |
| GPU | IOKit `AGXDeviceUserClient` 累計 GPU 時間的差值；硬體不提供時用 `IOAccelerator` 的 `PerformanceStatistics`（2026-11-28 修訂：後者在有負載時常回報 0） |
| 電池、電力模式 | IOKit `AppleSmartBattery`、`ProcessInfo`、`pmset` |
| 溫度、風扇 | `AppleSMC`（非公開介面，讀不到即 `null`；2026-11-28 修訂，不使用 `IOHIDEventSystemClient`） |
| 排行榜 | `libproc`（`proc_pid_rusage`）、`nettop` |

非公開介面可能隨 macOS 版本失效，因此集中在單一檔案並各自容錯。

## 7. Windows 技術設計

### 7.1 結構

- 單一 Windows Forms 程式（無主控台），內含工作列圖示、明細視窗、採集；Windows 11 與 Server 共用同一個執行檔。不開網路連接埠，不依賴瀏覽器。
- 啟動後依各資料來源是否讀得到決定顯示內容，不以版本號寫死功能開關；讀不到顯示「無法讀取」。
- 專案：`windows/SysMonitor.Core`（模型、純計算、版面與視窗規則，可在 macOS 測試）、`windows/SysMonitor`（Win32 讀值與畫面，`net10.0-windows`）、`windows/SysMonitor.Tests`（只參照 Core；需要檢查的原生宣告以原始檔連結）。
- 發佈為自包含單一檔 `windows/dist/SysMonitor.exe`（win-x64）。
- `--dump-json` 以導向輸出使用（`SysMonitor.exe --dump-json > out.json`）。開發機以單元測試驗證 JSON 結構。

### 7.2 常駐與明細視窗

- 工作列圖示用 `NotifyIcon`：畫 9 階色條，提示文字為「CPU x%」；右鍵選單「開啟明細」、「關閉常駐圖示／結束…」。
- 左鍵點圖示：未開啟則開啟；被蓋住或最小化則帶到前景；完整看得到則關閉。
- 明細視窗：深色、可縮放、可置頂；最小尺寸 380 × 360（96 DPI，依顯示比例放大），拖曳時直接擋住。欄寬至少 340px，每欄可達 440px 時才增加一欄，放不下時垂直捲動；細項文字欄 120px 起，隨欄寬加寬到 220px（2026-11-29 修訂）；數值過長時縮小字級，最小 70%。
- 第一次開啟於工作區右下角；大小與位置重開後保留，位置在畫面外時移回主螢幕。
- 保留最小化按鈕（Windows 可從工作列還原）。
- 關閉鈕、`Ctrl+W`、「關閉明細」只關視窗；`Ctrl+Q` 與「關閉常駐圖示／結束…」跳出對話框「結束程式」／「留在工作列」，預設與 `Esc` 為留下。登出、關機直接結束。
- 每個登入工作階段只保留一個執行個體（遠端桌面各使用者各自一個）。
- 設定存於 `%LOCALAPPDATA%\SysMonitor\settings.json`。
- Server 2016 的視窗標題列維持系統樣式（不一定是深色）。

### 7.3 安全

不監聽任何連接埠，不啟動其他程式。設定檔內容視為不可信。程式自己的原生呼叫只從 `System32` 載入 DLL（2026-11-29 資安審查追加）。

### 7.4 資料來源

| 資料 | 來源 |
| :--- | :--- |
| CPU（含每核心） | `NtQuerySystemInformationEx` 逐處理器群組讀取（伺服器超過 64 核心也完整） |
| RAM | `GlobalMemoryStatusEx` |
| 磁碟區 | `DriveInfo`（固定與卸除式磁碟） |
| 網路 | `GetIfTable2`，只計啟用中的實體介面（排除 Hyper-V 等虛擬介面） |
| GPU 使用率 | `pdh.dll` `GPU Engine`；系統沒有此計數器時「無法讀取」 |
| GPU 名稱 | 登錄檔顯示介面卡類別的 `DriverDesc`；實體（PCI）介面卡優先，多張以「／」連接 |
| 電量、供電、電力模式 | `GetSystemPowerStatus`、`PowerGetActiveScheme`（只認平衡、省電、高效能三個內建方案） |
| 電池健康度、循環次數 | 電池裝置 `IOCTL_BATTERY_QUERY_INFORMATION`；多顆電池加總，只計系統電池 |
| 溫度（推估） | PDH `Thermal Zone Information`：主機板熱區最高值，**不是 CPU 晶片溫度** |
| GPU、硬碟溫度、風扇 | 不讀取（需系統管理員權限或廠商驅動程式） |

### 7.5 與 macOS 版的差異

比照 macOS：各核心顯示（CPU 排行頁）、標題加項目名稱、排行隔列底色（皆於 4c）。不做：下載推估（只因 macOS 測試機的計數異常）。畫面由程式自行繪製。溫度列顯示「系統熱區」並標「推估」；`--dump-json` 的 `thermal.cpuCelsius` 在 Windows 版是熱區溫度。電力模式文字為「平衡」「省電」「高效能」。

## 8. 開發階段與驗收條件

| 階段 | 內容 | 驗收條件 |
| :--- | :--- | :--- |
| 0 | 提交舊版移除、`.gitignore`、確認 `swift test` 在僅有 Command Line Tools 時可用 | 一個示範測試通過 |
| 1 | macOS：常駐、明細、結束詢問、CPU、RAM、磁碟區、網路 | 5.5 節逐項實機通過；數值與「活動監視器」相差在 5 個百分點內；每個磁碟區一列 |
| 2 | macOS：GPU、電池、溫度與風扇 | 欄位為實測值或「無法讀取」；電池健康度與系統資訊相差在 3 個百分點內 |
| 3 | macOS：排行榜 | 7 類皆可開啟；推估類別有標示；以高負載程式驗證其進入 CPU 前 3 名 |
| 4a–4c | Windows：依 1–3 同樣順序 | 開發機：建置 0 警告、測試通過（含 JSON 結構）；Windows 11 與 Server 2016 實機由使用者依清單驗收 |
| 5 | 重寫 `README.md`、`CLAUDE.md` | 與實際指令一致 |

每階段結束時建置 0 錯誤 0 警告、測試通過、本機提交一次（不推送遠端），經使用者確認再進下一階段。

## 9. 測試

- macOS：Swift Testing，測 `SysMonitorCore`。
- Windows：獨立測試專案，允許使用 xUnit（僅測試用，不進出貨程式）。〔提案〕
- Windows 色階測試讀同一份 `spec/hourglass.json`（2026-11-28 修訂：改原生視窗後沒有網頁端邏輯）。
- 涵蓋：色階向量、差值與計數器歸零、單位換算、排行合併與取前 10、`null` 序列化、Windows 版面與視窗規則。
- 常駐圖示與對話框以人工清單驗收。

## 10. 交付與已知限制

- 交付兩個免安裝產物：`SysMonitor.app` 與 `SysMonitor.exe`。
- Windows：溫度只有主機板熱區（部分電腦回報固定值或沒有熱區）；讀不到風扇、GPU 與硬碟溫度；顯示卡名稱取自登錄檔，可能包含已移除介面卡的殘留項目。
- macOS：介面的接收計數恆為 0 時（測試機 Wi-Fi 重開機後仍如此），明細開啟期間每 5 秒執行一次 `nettop`，以實體介面各連線的接收量差值加總作為下載速率，標示「推估」；取不到時下載、合計與色條顯示「無法讀取」。不得用每行程總數加總（代收流量的防毒程式與原程式會重複計算）。兩次取樣之間就結束的連線算不到。
- macOS：網路排行以行程為單位，經防毒程式代收的流量可能同時列在原程式與防毒程式，占比因此偏低。
- 未簽章公證，經網路下載後首次開啟會被 Gatekeeper／SmartScreen 攔下，需手動允許。
- Windows 多數機器在一般權限下讀不到 CPU 溫度與風扇轉速。
- Windows Server 2016 延伸支援到 2027-01-12；之後不保證 .NET 繼續支援。
- 從 macOS 交叉發佈 Windows 單一執行檔，需下載 Microsoft runtime pack；於階段 4a 開頭確認可行。

## 11. 留給實作者決定

版面間距與字級、類別與檔案切分、PowerShell 查詢語法、圖示繪製細節。
