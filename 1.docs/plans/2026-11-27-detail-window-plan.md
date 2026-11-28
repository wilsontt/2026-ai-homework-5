# 明細視窗改版 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 把明細 `NSPopover` 換成可縮放、可置頂、依寬度分欄的獨立視窗。

**Architecture:** 判斷邏輯（欄數、點圖示、取樣、視窗位置、置頂設定）放 `SysMonitorCore` 並以測試固定；`SysMonitor` 新增視窗控制器，只做系統呼叫。

**Tech Stack:** Swift（Swift 5 模式）、AppKit、SwiftUI、Swift Testing。

**Spec:** `1.docs/analysis/2026-11-27-detail-window-design.md`

## Global Constraints

- macOS 13 以上、無第三方套件、不需管理者權限。
- 預設大小 360 × 620，最小 320 × 360（內容區）。
- 欄數 = `max(1, 向下取整(視窗寬度 ÷ 300))`。
- 置頂預設關閉並記住設定。
- 結束詢問行為不變。
- 分支 `feat/macos-stage1`，只做本機提交。

## Review Focus

- 上次位置在已拔除的螢幕上：視窗移回可見範圍。（任務 1 測試）
- 儲存的大小小於最小值或大於螢幕：夾回範圍。（任務 1 測試）
- 置頂設定被寫入非布林值：回到關閉。（任務 1 測試）
- 置頂中要求結束：詢問對話框不可被視窗蓋住。（任務 3 人工清單）
- 最窄欄寬下長字串（網路速率與介面名稱）：不截斷。（任務 2 離線繪圖檢查）

---

### Task 1: 視窗判斷邏輯

**Files:**
- Create: `macos/Sources/SysMonitorCore/DetailWindowPolicy.swift`
- Modify: `macos/Sources/SysMonitorCore/SamplingPolicy.swift`（`SettingsStore`）
- Test: `macos/Tests/SysMonitorCoreTests/DetailWindowPolicyTests.swift`

**Interfaces — Produces:**
- `GridLayout.columnCount(width: Double) -> Int`
- `enum IconClickAction { case show, close }`
- `DetailWindowPolicy.iconClick(isVisible: Bool, isMiniaturized: Bool, isActive: Bool) -> IconClickAction`
- `DetailWindowPolicy.samplesFully(isVisible: Bool, isMiniaturized: Bool) -> Bool`
- `WindowPlacement.initialFrame(anchor: CGRect, size: CGSize, screen: CGRect) -> CGRect`
- `WindowPlacement.restoredFrame(_ frame: CGRect, minimumSize: CGSize, screens: [CGRect]) -> CGRect`
- `SettingsStore.isPinned: Bool { get set }`（鍵 `detailWindowPinned`）

座標採 AppKit 慣例（原點左下）。`screens` 為各螢幕可見範圍，第一個是主螢幕。

- [ ] **Step 1: 寫失敗測試**

| 測試 | 斷言 |
| :--- | :--- |
| `columnCountFollowsWidth` | 寬 320、599 → 1；600 → 2；900 → 3；1500 → 5；0、-10、`.nan`、`.infinity` → 1 |
| `iconClickClosesOnlyActiveWindow` | (true,false,true) → close；(true,false,false)、(false,false,true)、(true,true,true) → show |
| `fullSamplingNeedsOnScreenWindow` | 僅 (visible: true, miniaturized: false) 為 true |
| `initialFrameSitsUnderAnchor` | screen (0,0,1440,875)、anchor (700,875,60,24)、size 360×620 → (550,255,360,620) |
| `initialFrameStaysOnScreen` | anchor x=1420 → 右緣 = 1440；anchor x=-20 → x = 0；screen 高 500 → 高 500 |
| `reachableFrameIsKept` | 完全在副螢幕內的 frame 原樣回傳 |
| `offScreenFrameMovesToMainScreen` | frame (3000,100,500,600)、僅主螢幕 → 置中 (470,137.5,500,600) |
| `titleBarAboveScreenIsMoved` | frame (100,600,500,600)（標題列超出上緣）→ 移回且完全在螢幕內 |
| `restoredSizeIsClamped` | 100×100 → 320×360；3000×3000 → 螢幕大小 |
| `noScreensKeepsFrame` | `screens: []` 原樣回傳 |
| `pinnedDefaultsOffAndPersists` | 預設 false；寫入字串 `"yes"` 仍 false；設 true 後新實例讀到 true |

- [ ] **Step 2: 確認失敗** — Run: `.superpowers/sdd/2026-11-26-sysmonitor-plan-macos-stage1/sandbox-test.sh`；Expected: 編譯錯誤 `cannot find 'GridLayout' in scope`。
- [ ] **Step 3: 實作。** 「可到達」定義：frame 頂端 28pt 的標題列與某螢幕交集寬 ≥ 80 且高 ≥ 14。可到達時只夾大小（保持左上角）；不可到達時夾大小後置中於主螢幕。
- [ ] **Step 4: 確認通過** — 同一指令；Expected: 57 tests passed。
- [ ] **Step 5: Commit** `feat(core): add detail window layout and placement policy`

### Task 2: 獨立視窗與格狀版面

**Files:**
- Create: `macos/Sources/SysMonitor/DetailWindowController.swift`
- Modify: `DetailView.swift`、`StatusItemController.swift`、`AppDelegate.swift`（主選單加「關閉視窗」`⌘W`）

**Interfaces:**
- Consumes: 任務 1 全部、`SamplingEngine.detailOpen`、`SamplingEngine.settings`
- Produces: `DetailWindowController(engine:onQuitRequest:)`，方法 `toggle(anchor: CGRect?)`、`show(anchor: CGRect?)`；`DetailWindowState: ObservableObject`（`@Published var isPinned`）；`DetailView(engine:windowState:onCloseDetail:onQuitRequest:)`

- [ ] **Step 1:** `DetailWindowController`（`NSWindowDelegate`）：`.titled/.closable/.miniaturizable/.resizable`、隱藏標題列文字、`isReleasedWhenClosed = false`、深色、`contentMinSize` 320×360、`NSHostingController.sizingOptions = []`；frame 以 `setFrameUsingName("DetailWindow")` 還原，無紀錄用 `initialFrame`，每次顯示套 `restoredFrame`。置頂：`.floating` + `[.canJoinAllSpaces, .fullScreenAuxiliary]`；否則 `.normal` + `[.moveToActiveSpace]`。關閉、最小化、還原時更新 `engine.detailOpen`。
- [ ] **Step 2:** `DetailView`：移除固定寬高；標題列右側 `Toggle("置頂")`；清單改 `GeometryReader` + `ScrollView` + `LazyVGrid`（`columnCount` 個等寬欄、間距 0）；列高 76；數值與細項加 `minimumScaleFactor(0.8)`。
- [ ] **Step 3:** `StatusItemController` 移除 popover，左鍵 `toggle`、選單「開啟明細」`show`。
- [ ] **Step 4:** Run: `.superpowers/sdd/2026-11-26-sysmonitor-plan-macos-stage1/sandbox-build.sh`；Expected: 0 錯誤 0 警告。`grep -rn -i popover macos/Sources` 無結果。
- [ ] **Step 5:** 以暫存目錄的繪圖腳本離線輸出 320、600、900 寬的 `DetailView` 圖檔並檢視；Expected: 1／2／3 欄、文字完整。
- [ ] **Step 6: Commit** `feat(app): replace popover with resizable pinnable window`

### Task 3: 驗證與文件

**Files:**
- Modify: `1.docs/analysis/2026-11-26-sysmonitor-design.md`（5.5、5.6、6 節）、`1.docs/acceptance/stage1-acceptance.md`、`1.docs/analysis/2026-11-27-detail-window-design.md`（狀態改「已核准」）

- [ ] **Step 1:** Run: `./macos/test.sh && ./macos/bundle.sh`（沙箱外）；Expected: 57 tests passed、封裝完成。
- [ ] **Step 2:** 更新文件；驗收清單第 2、3、6、7、15 項改為視窗行為，並加入設計文件第 8 節項目與「置頂中要求結束，對話框在最上層」。
- [ ] **Step 3:** `git diff` 自我審查：邊界條件、殘留 popover 敘述、取樣狀態同步。
- [ ] **Step 4: Commit** `docs: record detail window redesign`
