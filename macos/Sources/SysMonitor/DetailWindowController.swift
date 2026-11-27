import AppKit
import Combine
import SwiftUI
import SysMonitorCore

/// 明細視窗自身的偏好（目前只有置頂）。
final class DetailWindowState: ObservableObject {
    @Published var isPinned: Bool {
        didSet { settings.isPinned = isPinned }
    }
    private let settings: SettingsStore

    init(settings: SettingsStore) {
        self.settings = settings
        isPinned = settings.isPinned
    }
}

/// 可縮放、可置頂的明細視窗；開關與取樣頻率在此同步。僅限主執行緒。
final class DetailWindowController: NSObject, NSWindowDelegate {
    private static let defaultSize = NSSize(width: 360, height: 620)
    private static let minimumContentSize = NSSize(width: 320, height: 360)
    private static let frameName = "DetailWindow"

    private let engine: SamplingEngine
    private let windowState: DetailWindowState
    private let window: NSWindow
    private var subscription: AnyCancellable?
    /// 本次執行是否已決定過視窗位置
    private var isPlaced = false

    init(engine: SamplingEngine, onQuitRequest: @escaping () -> Void) {
        self.engine = engine
        windowState = DetailWindowState(settings: engine.settings)
        window = NSWindow(contentRect: NSRect(origin: .zero, size: Self.defaultSize),
                          styleMask: [.titled, .closable, .miniaturizable, .resizable],
                          backing: .buffered, defer: true)
        super.init()
        let view = DetailView(
            engine: engine,
            windowState: windowState,
            onCloseDetail: { [weak self] in self?.window.performClose(nil) },
            onQuitRequest: onQuitRequest)
        let host = NSHostingController(rootView: view)
        host.sizingOptions = [] // 大小交給使用者，不隨內容改變
        window.contentViewController = host
        window.title = "系統資源監控"
        window.titleVisibility = .hidden // 標題由內容區顯示
        window.appearance = NSAppearance(named: .darkAqua)
        window.isReleasedWhenClosed = false
        window.contentMinSize = Self.minimumContentSize
        window.delegate = self
        // 訂閱時會先收到目前值，一併完成初始套用
        subscription = windowState.$isPinned.sink { [weak self] pinned in self?.apply(pinned: pinned) }
    }

    /// 左鍵點圖示。
    func toggle(anchor: NSRect?) {
        let action = DetailWindowPolicy.iconClick(
            isVisible: window.isVisible, isMiniaturized: window.isMiniaturized,
            isActive: NSApp.isActive && window.isKeyWindow)
        switch action {
        case .close: window.performClose(nil)
        case .show: show(anchor: anchor)
        }
    }

    /// 開啟（或還原）並帶到最前面。
    /// - Parameter anchor: 選單列圖示的螢幕座標，第一次開啟時用來定位。
    func show(anchor: NSRect?) {
        place(anchor: anchor)
        NSApp.activate(ignoringOtherApps: true)
        if window.isMiniaturized {
            window.deminiaturize(nil)
        }
        window.makeKeyAndOrderFront(nil)
        updateSampling(isVisible: true, isMiniaturized: false)
    }

    private func place(anchor: NSRect?) {
        // 顯示中或最小化的視窗維持原樣，避免改掉使用者剛拉好的大小（例如橫跨兩個螢幕）
        guard !window.isVisible, !window.isMiniaturized else { return }
        if !isPlaced {
            isPlaced = true
            if !window.setFrameUsingName(Self.frameName) {
                placeInitially(anchor: anchor)
            }
            window.setFrameAutosaveName(Self.frameName)
        }
        let restored = WindowPlacement.restoredFrame(
            window.frame,
            minimumSize: window.frameRect(forContentRect: NSRect(origin: .zero, size: Self.minimumContentSize)).size,
            screens: NSScreen.screens.map(\.visibleFrame))
        if restored != window.frame {
            window.setFrame(restored, display: false)
        }
    }

    private func placeInitially(anchor: NSRect?) {
        let screen = NSScreen.screens.first { anchor.map($0.frame.intersects) ?? false } ?? NSScreen.main
        let size = window.frameRect(forContentRect: NSRect(origin: .zero, size: Self.defaultSize)).size
        guard let anchor, let visible = screen?.visibleFrame else {
            window.setContentSize(Self.defaultSize)
            window.center()
            return
        }
        window.setFrame(WindowPlacement.initialFrame(anchor: anchor, size: size, screen: visible), display: false)
    }

    private func apply(pinned: Bool) {
        window.level = pinned ? .floating : .normal
        // 置頂時每個桌面都出現；否則開啟時移到目前桌面
        window.collectionBehavior = pinned ? [.canJoinAllSpaces, .fullScreenAuxiliary] : [.moveToActiveSpace]
    }

    private func updateSampling(isVisible: Bool, isMiniaturized: Bool) {
        engine.detailOpen = DetailWindowPolicy.samplesFully(isVisible: isVisible, isMiniaturized: isMiniaturized)
    }

    // MARK: NSWindowDelegate

    func windowWillClose(_ notification: Notification) {
        // 通知當下視窗仍回報可見，因此直接指定關閉後的狀態
        updateSampling(isVisible: false, isMiniaturized: false)
    }

    func windowDidMiniaturize(_ notification: Notification) {
        updateSampling(isVisible: window.isVisible, isMiniaturized: true)
    }

    func windowDidDeminiaturize(_ notification: Notification) {
        updateSampling(isVisible: true, isMiniaturized: false)
    }
}
