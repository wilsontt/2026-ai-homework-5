# Windows 原生視窗改版 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 以 Windows Forms 原生視窗取代 Edge 與本機網頁，Windows 11 與 Server 2016 用同一個免安裝執行檔。

**Architecture:** 版面、視窗位置與點擊判斷是 `SysMonitor.Core` 的純函式；`SysMonitor` 只做繪製與 Win32 呼叫。取樣、色階、明細列、圖示像素沿用 4a 既有程式。

**Tech Stack:** C#、.NET 10、Windows Forms（`net10.0-windows`、`EnableWindowsTargeting`）、xUnit。

**Spec:** `1.docs/analysis/2026-11-26-sysmonitor-design.md` §5、§7

## Global Constraints

- 出貨程式零第三方套件（Microsoft SDK 與 runtime pack 不算）。
- 不安裝任何軟體、不需系統管理員權限、不監聽連接埠。
- win-x64、自包含、單一檔 `windows/dist/SysMonitor.exe`。
- 讀不到一律 `null`／「無法讀取」。
- 建置 0 警告；分支 `feat/windows-stage4a`；只做本機提交。
- 最小視窗 380 × 360、欄寬 340、首次大小 400 × 620（皆為 96 DPI 值）。

## Review Focus

1. 125%／150% 顯示比例、拖到不同比例的螢幕：文字不被切（Task 2 `ScalesWithDpi`＋驗收）。
2. 儲存的位置在已拔除的螢幕上或超出工作區（Task 2 `OffScreenBoundsMoveToPrimary`）。
3. 磁碟很多、視窗很矮：可捲到最後一列（Task 2 `ContentHeightCoversAllRows`）。
4. 超長磁碟名稱與數值（Task 2 `ValueFontShrinksNotBelowSeventyPercent`；名稱以刪節號截斷）。
5. 取樣執行緒更新畫面時視窗正在關閉（Task 4：一律經 `BeginInvoke` 並檢查控制代碼）。

---

### Task 1: 專案改為 Windows Forms（可行性確認）

**Files:** Modify `windows/SysMonitor/SysMonitor.csproj`、`app.manifest`、`windows/SysMonitor.Tests/SysMonitor.Tests.csproj`、`windows/publish.sh`

- [ ] **Step 1:** 主專案改 `Microsoft.NET.Sdk`、`net10.0-windows`、`UseWindowsForms`、`EnableWindowsTargeting`、`ApplicationHighDpiMode=PerMonitorV2`；manifest 移除 DPI 設定。測試專案移除對主專案的參照，改以原始檔連結 `Native/SystemApi.cs`。
- [ ] **Step 2:** 暫以只開一個空視窗與 `NotifyIcon` 的 `Program.cs` 發佈。需從 `api.nuget.org` 下載 Microsoft Windows Desktop 套件。
- [ ] **Step 3:** Run `./windows/publish.sh && file windows/dist/SysMonitor.exe`。Expected: `PE32+ executable (GUI) x86-64`，且 PE 資源含 manifest。**失敗則停止回報**（備案：以 Win32 自行繪製，需另寫計畫）。
- [ ] **Step 4:** Commit `build(windows): switch to Windows Forms`

### Task 2: 版面與視窗規則

**Files:** Create `SysMonitor.Core/DetailLayout.cs`；Modify `DetailWindowPolicy.cs`、`Settings.cs`；Test `LayoutTests.cs`（改寫）、`ShellPolicyTests.cs`、`SettingsTests.cs`

**Interfaces:** Produces

```csharp
public record RowCell(PixelRect Bounds, PixelRect Meter, PixelRect Text, PixelRect Value);
public static class DetailLayout {
    public static IReadOnlyList<RowCell> Compute(int clientWidth, int rowCount, int dpi);
    public static int ContentHeight(int clientWidth, int rowCount, int dpi);
    public static double ValueScale(int textWidth, int availableWidth); }   // 0.7–1.0
// DetailWindowPolicy
public static PixelRect InitialBounds(PixelRect workArea, PixelSize size);
public static PixelRect RestoredBounds(PixelRect saved, PixelSize minimum, IReadOnlyList<PixelRect> workAreas);
// SettingsStore
public PixelRect? WindowBounds { get; set; }
```

96 DPI：欄寬至少 340、列高 76、左右內距 14、色條 40×54、間距 10、文字欄 120、其餘給數值。

- [ ] **Step 1:** 失敗測試：`ColumnCountFollowsWidth`（339→1、679→1、680→2、1020→3、0 與負值→1）、`CellsDoNotOverlapAndStayInside`、`ValueGetsAtLeast125AtOneColumn`、`ScalesWithDpi`（144 DPI 全部 ×1.5）、`ContentHeightCoversAllRows`、`ValueFontShrinksNotBelowSeventyPercent`、`InitialBoundsSitAtBottomRight`、`OffScreenBoundsMoveToPrimary`、`RestoredSizeIsClamped`、`BoundsPersistAndRejectGarbage`。
- [ ] **Step 2:** `./windows/test.sh` → 失敗。 **Step 3:** 實作（位置規則照 `macos/…/DetailWindowPolicy.swift` 的 `WindowPlacement`，改為左上原點）。 **Step 4:** 通過。
- [ ] **Step 5:** Commit `feat(windows-core): add detail layout and window placement`

### Task 3: 工作列圖示與結束詢問

**Files:** Create `SysMonitor/Shell/TrayContext.cs`；Modify `Program.cs`、`WindowsHost.cs`；Delete `ShellApp.cs`、`TrayIcon.cs`、`QuitDialog.cs`

**Interfaces:** `TrayContext : ApplicationContext(SamplingService, SettingsStore)`

- [ ] **Step 1:** `NotifyIcon`（圖示由 `TrayImage.Draw` 產生，更換時釋放舊的控制代碼）、右鍵選單、`TaskDialog`（「結束程式」「留在工作列」，預設後者、可取消）；以 `QuitPolicy` 決定；`FormClosing` 的 `WindowsShutDown` 直接放行；`Local\SysMonitor` mutex；取樣更新經 `SynchronizationContext` 回介面執行緒。
- [ ] **Step 2:** `./windows/test.sh && ./windows/publish.sh` → 通過。
- [ ] **Step 3:** Commit `feat(windows): drive the tray with Windows Forms`

### Task 4: 明細視窗，移除網頁

**Files:** Create `SysMonitor/Shell/{DetailForm,RowPanel}.cs`；Delete `Shell/EdgeWindow.cs`、`Web/`、`wwwroot/`、`SysMonitor.Core/EdgeLocator.cs`、`ApiTests.cs`；`Native/ShellApi.cs` 只留視窗列舉所需宣告

- [ ] **Step 1:** `RowPanel`：雙緩衝自繪、依 `DetailLayout` 畫色條、文字（刪節號）、數值（`ValueScale`）；顏色取自 `Hourglass`。
- [ ] **Step 2:** `DetailForm`：標題「系統資源監控」、置頂核取方塊、可捲動列表、更新頻率與網路基準單選、兩個按鈕、`Ctrl+W`／`Ctrl+Q`；`MinimumSize` 依 DPI；位置大小存入 `SettingsStore`；關閉時釋放。圖示左鍵依 `DetailWindowPolicy.IconClick`（遮蓋判斷沿用既有視窗列舉）。視窗開啟且未最小化時 `DetailOpen = true`。
- [ ] **Step 3:** `./windows/test.sh && ./windows/publish.sh` → 通過、0 警告。
- [ ] **Step 4:** Commit `feat(windows): draw the detail window natively and drop the web page`

### Task 5: 文件與驗收清單

**Files:** Modify `1.docs/acceptance/stage4a-acceptance.md`

- [ ] **Step 1:** 清單改版：移除 Edge 與網頁項目，加入「重開後保留大小位置」「拔除螢幕後可見」「150% 顯示比例」「Server 2016 無需安裝任何軟體即可開啟」；Windows 11 與 2016 兩欄結果清空（畫面全部重驗），保留舊版回報紀錄。
- [ ] **Step 2:** Commit `docs: reset stage 4a acceptance for the native window`
