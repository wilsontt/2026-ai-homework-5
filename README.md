# SysMonitor（系統資源監控）

常駐在 macOS 選單列或 Windows 工作列的免安裝電腦監控工具。電腦變卡、發燙、掉電快時，點一下圖示看狀態，再點一列找出占用資源的程式。

macOS 與 Windows 是兩支獨立的程式，行為依同一份規格。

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

## 功能

| 項目 | 主畫面顯示 |
| :--- | :--- |
| CPU | 使用率、User、System、核心數 |
| GPU | 使用率、顯示卡名稱（macOS 另有核心數） |
| RAM | 使用率、已用／總量 |
| 磁碟區（每個一列） | 容量使用率、已用／可用／總量 |
| 網路 | 上下傳速率、介面、色條基準（100 Mbps／1 Gbps） |
| 電池 | 電量、健康度、循環次數、電力模式、供電狀態 |
| 溫度與風扇 | 溫度、風扇轉速 |

- 每列一條直向 9 階色條加數字。
- 點任一列顯示該類別前 10 名程式，每 3 秒更新。CPU 頁另有各核心環形圖。
- 讀不到的數值顯示「無法讀取」，不以 0 或假數據代替（溫度列細項的 GPU、硬碟溫度因版面限制顯示「--」）；含推估成分的數值標示「推估」。
- 明細視窗可縮放、可置頂；更新頻率 0.5／1／2／5 秒。

## 系統需求

| | macOS | Windows |
| :--- | :--- | :--- |
| 版本 | macOS 13 以上，Apple 晶片 | Windows 11；Windows Server 2016 以上（桌面體驗版，不支援 Server Core） |
| 安裝 | 免安裝 | 免安裝，不需另裝 .NET 或瀏覽器 |
| 權限 | 不需管理員權限 | 不需系統管理員權限 |

實機驗收環境：Apple M4 Max 筆電（macOS 27.2.1）、Windows 11、Windows Server 2016。Intel Mac 未支援（建置指令只產出 arm64）。

## 建置

兩個版本都在 macOS 上建置，指令從專案根目錄執行。

### macOS

需要 Command Line Tools 或 Xcode（實測 Swift 6.4.2）。

```bash
./macos/test.sh      # 單元測試
./macos/bundle.sh    # 產出 macos/dist/SysMonitor.app
```

### Windows

需要 .NET 10 SDK（實測 10.0.201）。第一次建置需連線到 nuget.org 下載測試套件與執行階段。

```bash
./windows/test.sh      # 單元測試
./windows/publish.sh   # 產出 windows/dist/SysMonitor.exe（win-x64 自包含單一檔，約 49 MB）
```

## 執行

| | macOS | Windows |
| :--- | :--- | :--- |
| 啟動 | `open macos/dist/SysMonitor.app` | 把 `SysMonitor.exe` 複製到電腦任一資料夾後雙擊 |
| 首次警告 | 執行檔只做 ad-hoc 簽章；若系統阻擋，到「系統設定 → 隱私權與安全性」按「仍要打開」 | 執行檔未簽章；SmartScreen 出現時按「其他資訊」→「仍要執行」 |
| 開啟明細 | 左鍵點選單列圖示 | 左鍵點通知區域圖示（可能收在隱藏圖示區） |
| 選單 | 右鍵或 Control＋點擊 | 右鍵 |
| 關閉視窗（程式留下） | `⌘W` | `Ctrl+W` |
| 結束程式 | `⌘Q`，再選「結束程式」 | `Ctrl+Q`，再選「結束程式」 |
| 排行頁返回 | `Esc` 或「‹ 返回」 | 同左 |
| 設定位置 | `UserDefaults`（`com.local.sysmonitor`） | `%LOCALAPPDATA%\SysMonitor\settings.json` |

同一使用者只會有一個執行個體；更新版本前先結束舊版，否則新版不會出現。

### 匯出讀值（排查用）

```bash
macos/dist/SysMonitor.app/Contents/MacOS/SysMonitor --dump-json > dump.json
```

```bat
SysMonitor.exe --dump-json > dump.json
```

兩平台輸出相同結構。檔案內含執行中程式的名稱，傳給他人前先確認。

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
  analysis/     需求原稿與規格、設計文件
  plans/        各階段實作計畫
  acceptance/   各階段驗收紀錄
  images/       README 使用的畫面截圖
macos/          Swift 版（SwiftPM）
windows/        C# 版（.NET 10、Windows Forms）
spec/           兩平台共用的測試向量
```

主要規格：[`1.docs/analysis/2026-11-26-sysmonitor-design.md`](1.docs/analysis/2026-11-26-sysmonitor-design.md)。功能行為有變更時，先更新規格與本檔。
