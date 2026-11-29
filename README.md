# SysMonitor（系統資源監控）

常駐在 macOS 選單列或 Windows 工作列的免安裝電腦監控工具。電腦變卡、發燙、掉電快時，點一下圖示看狀態，再點一列找出占用資源的程式。

macOS 與 Windows 是兩支獨立的程式，行為依同一份規格。

## 解決什麼問題

給想隨時看自己電腦狀況的人。CPU、記憶體、磁碟、網路、電池、溫度要開活動監視器或工作管理員才看得到，還得在幾個分頁之間切。SysMonitor 常駐在選單列或工作列，用 9 階色條加數字顯示用量；點一列就列出該項目前 10 名程式。

## 功能特色

每個監控項用一條直向 9 階色條（綠 → 黃 → 橘 → 紅，未點亮為灰）加數字，比一長串百分比好掃。點任一列看該類別前 10 名程式。免安裝：macOS 雙擊 `.app`，Windows 雙擊 `.exe`。

| 項目 | 主畫面顯示 |
| :--- | :--- |
| CPU | 使用率、User、System、核心數 |
| GPU | 使用率、顯示卡名稱（macOS 另有核心數） |
| RAM | 使用率、已用／總量 |
| 磁碟區（每個一列） | 容量使用率、已用／可用／總量 |
| 網路 | 上下傳速率、介面、色條基準（100 Mbps／1 Gbps） |
| 電池 | 電量、健康度、循環次數、電力模式、供電狀態 |
| 溫度與風扇 | 溫度、風扇轉速 |

- 點任一列顯示該類別前 10 名程式，每 3 秒更新。CPU 頁另有各核心環形圖。
- 讀不到的數值顯示「無法讀取」，不以 0 或假數據代替（溫度列細項的 GPU、硬碟溫度因版面限制顯示「--」）；含推估成分的數值標示「推估」。
- 明細視窗可縮放、可置頂；更新頻率 0.5／1／2／5 秒。

## 畫面

<table>
  <tr>
    <th>macOS</th>
    <th>Windows</th>
  </tr>
  <tr>
    <td valign="top"><img src="1.docs/images/SysMonitor-macOS.png" alt="macOS 版選單列圖示與明細視窗" width="320"></td>
    <td valign="top"><img src="1.docs/images/SysMonitor-Windows.png" alt="Windows 版明細視窗與工作列" width="374"></td>
  </tr>
</table>

## 運作概念

```mermaid
flowchart LR
    subgraph sources [本機資料來源]
        mac["macOS：Mach、IOKit、SMC、nettop"]
        win["Windows：Win32、效能計數器、登錄檔"]
    end
    sources --> sampler["定時取樣"]
    sampler --> snap["整理成一筆狀態"]
    snap --> rows["每項一列：9 階色條加數字"]
    rows --> icon["選單列或工作列圖示"]
    rows --> window["點圖示才開啟的明細"]
    window --> top["點某一列才取前 10 名程式"]
```

## 使用方式

免安裝。拿到對應平台的檔案後直接執行，不需另裝 .NET 或瀏覽器。

| | macOS | Windows |
| :--- | :--- | :--- |
| 版本 | macOS 13 以上，Apple 晶片 | Windows 11；Windows Server 2016 以上（桌面體驗版，不支援 Server Core） |
| 權限 | 不需管理員權限 | 不需系統管理員權限 |
| 啟動 | `open macos/dist/SysMonitor.app` | 把 `SysMonitor.exe` 複製到電腦任一資料夾後雙擊 |
| 首次警告 | 執行檔只做 ad-hoc 簽章；若系統阻擋，到「系統設定 → 隱私權與安全性」按「仍要打開」 | 執行檔未簽章；SmartScreen 出現時按「其他資訊」→「仍要執行」 |
| 開啟明細 | 左鍵點選單列圖示 | 左鍵點通知區域圖示（可能收在隱藏圖示區） |
| 選單 | 右鍵或 Control＋點擊 | 右鍵 |
| 關閉視窗（程式留下） | `⌘W` | `Ctrl+W` |
| 結束程式 | `⌘Q`，再選「結束程式」 | `Ctrl+Q`，再選「結束程式」 |
| 排行頁返回 | `Esc` 或「‹ 返回」 | 同左 |
| 設定位置 | `UserDefaults`（`com.local.sysmonitor`） | `%LOCALAPPDATA%\SysMonitor\settings.json` |

實機驗收環境：Apple M4 Max 筆電（macOS 27.2.1）、Windows 11、Windows Server 2016。Intel Mac 未支援（建置指令只產出 arm64）。

同一使用者只會有一個執行個體；更新版本前先結束舊版，否則新版不會出現。

### 匯出讀值（排查用）

```bash
macos/dist/SysMonitor.app/Contents/MacOS/SysMonitor --dump-json > dump.json
```

```bat
SysMonitor.exe --dump-json > dump.json
```

兩平台輸出相同結構。檔案內含執行中程式的名稱，傳給他人前先確認。

## 建置

兩個版本都在 macOS 上建置，指令從專案根目錄執行。使用者若已拿到建好的 `.app` 或 `.exe`，可略過這節。

### macOS

需要 Command Line Tools 或 Xcode（實測 Swift 6.4.2）。

```bash
./macos/test.sh      # 單元測試
./macos/bundle.sh    # 產出 macos/dist/SysMonitor.app
```

### Windows

需要 .NET 10 SDK（實測 10.0.201）。第一次建置需連線到 nuget.org 下載測試套件與執行階段。使用者執行已建好的 `SysMonitor.exe` 不會連線。

```bash
./windows/test.sh      # 單元測試
./windows/publish.sh   # 產出 windows/dist/SysMonitor.exe（win-x64 自包含單一檔，約 49 MB）
```

## 技術選型

各平台用該平台現在寫桌面程式的主流語言，才能直接做選單列／工作列，也不必叫使用者另外裝執行環境。

- **macOS 用 Swift。** 選單列、視窗與硬體讀值都走系統原生介面（AppKit、IOKit）。Swift 是目前寫這類 Mac App 的主流語言。
- **Windows 用 C#、.NET 10、Windows Forms。** C# 是 Windows 桌面程式的主流語言。.NET 10 可產出自包含的單一 `SysMonitor.exe`，同一支涵蓋 Windows 11 與 Server 2016（需有桌面）。明細視窗由程式自己畫，因為用 Edge 開視窗時，沒有安裝 Edge 的 Server 2016 無法開啟。
- **兩支程式分開做。** 兩邊執行檔格式不同。合成一支還要先安裝共用執行環境，就不是免安裝。

## 開發過程

全程用 **Claude Code**，依規格 → 計畫 → 實作 → 驗收。對話紀錄只保存在開發者本機，沒有放進版本庫。

1. 11/26：定規格。監控 CPU、GPU、RAM、每個磁碟區、網路、電池、溫度與風扇；9 階色條；點項目看前 10 名。
2. 11/27–11/28：先做 macOS 版。明細視窗、排行、各核心圖，以及網路接收計數為 0 時改用 `nettop` 並標「推估」。
3. 11/28：Windows 不與 macOS 合成一支，改用 .NET 10。明細視窗原先靠 Edge，Server 2016 不允許安裝 Edge 就開不了，改成 Windows Forms 自己畫。
4. 11/29：做程式碼審查與修正。讀不到的值顯示「無法讀取」，不用 0 代替。

## 資料與權限

執行時不連任何網址，不送出任何資料，不開啟網路連接埠。不讀密碼、Token 或瀏覽器登入資料，也不修改系統或其他程式的設定。

只讀這台電腦的狀態：

| | 讀取內容 |
| :--- | :--- |
| macOS | CPU、記憶體、磁碟區、網路計數、行程、電池、SMC 溫度與風扇、GPU。會執行兩個系統內建指令：`/usr/bin/pmset -g`（讀電力模式）；`/usr/bin/nettop -n`（網路排行與下載推估，輸出含各連線位址，不做位址轉名稱）。 |
| Windows | CPU、記憶體、磁碟區、網路介面、行程、電源狀態、電池、GPU 效能計數器、主機板熱區。網路排行讀取 TCP 連線表（含連線位址，只用來計算各行程的連線數）。顯示卡名稱讀登錄檔機碼 `SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}`。 |

讀到的連線位址只在記憶體中使用，不寫入檔案。

自己的設定寫在本機：macOS 為 `UserDefaults`（`com.local.sysmonitor`），Windows 為 `%LOCALAPPDATA%\SysMonitor\settings.json`。另外，Windows 版是自包含單一執行檔，啟動時 .NET 會把內含的原生程式庫解壓到 `%TEMP%\.net`。

開發者第一次建置 Windows 版時，SDK 會連 `nuget.org` 下載套件。使用者執行已建好的程式不會連線。

## 已知限制

### macOS

- 溫度與風扇讀自非公開介面 SMC，macOS 改版後可能失效；溫度是同類感測器的平均值。
- 部分電腦的網路接收計數恆為 0，此時下載速率改用 `nettop` 逐連線加總並標「推估」（約每 5 秒更新）。
- CPU、RAM、磁碟排行讀不到其他使用者與系統行程，清單下方註明數量。
- 網路排行開啟約 4 秒後出現第一份結果；經防毒程式代收的流量可能同時列在原程式與防毒程式。
- 網路只計 `en*` 實體介面，不含 VPN 虛擬介面。
- 直接執行 App 內的執行檔（不經 `open` 或 Finder）時讀不到啟動時間；若系統的行程編號剛好繞回，可能出現兩個選單列圖示。

### Windows

- 溫度只有主機板熱區（標「推估」），**不是 CPU 晶片溫度**；許多電腦與虛擬機沒有此資料，顯示「無法讀取」。
- 風扇轉速、GPU 與硬碟溫度不讀取。
- GPU 使用率與排行需要系統的 GPU Engine 計數器；沒有時顯示「無法讀取」。
- 電池循環次數多數裝置不提供；自訂電源計劃的電力模式顯示「無法讀取」。
- 磁碟排行（含網路與裝置讀寫）與網路排行（依 TCP 連線數，不含 UDP）是推估。
- 同名執行檔（例如 `svchost`）合併為一筆。
- 單欄且視窗較窄時，過長的細項（顯示卡名稱、網路介面、電力模式）以刪節號顯示；拉寬即可看到較多文字。寬度達兩欄（96 DPI 下約 880px）後文字欄固定為最寬。
- 顯示卡名稱取自登錄檔，可能包含已移除介面卡的殘留項目。

### 共同

- 兩次取樣之間才啟動或結束的行程不計入排行。
- 電池、溫度排行是依 CPU 與磁碟活躍度的推估。
- 不提供安裝程式、歷史紀錄、警示通知、開機自動啟動。

## 目錄

```text
1.docs/
  analysis/       需求原稿與規格、設計文件
  plans/          各階段實作計畫
  acceptance/     各階段驗收紀錄
  images/         README 使用的畫面截圖
macos/            Swift 版（SwiftPM）
windows/          C# 版（.NET 10、Windows Forms）
spec/             兩平台共用的測試向量
```

主要規格：[`1.docs/analysis/2026-11-26-sysmonitor-design.md`](1.docs/analysis/2026-11-26-sysmonitor-design.md)。功能行為有變更時，先更新規格與本檔。
