import AppKit
import Combine
import SwiftUI
import SysMonitorCore

/// 選單列圖示：左鍵切換明細，右鍵（或 Control+點擊）開選單。
final class StatusItemController: NSObject, NSPopoverDelegate {
    private let engine: SamplingEngine
    private let onQuitRequest: () -> Void
    private let statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
    private let popover = NSPopover()
    private var subscription: AnyCancellable?

    init(engine: SamplingEngine, onQuitRequest: @escaping () -> Void) {
        self.engine = engine
        self.onQuitRequest = onQuitRequest
        super.init()
        configureButton()
        configurePopover()
        subscription = engine.$snapshot
            .map { $0?.cpu.usagePercent }
            // 畫面沒有變化就不重繪
            .removeDuplicates { StatusAppearance(cpuPercent: $0) == StatusAppearance(cpuPercent: $1) }
            .sink { [weak self] percent in self?.update(cpuPercent: percent) }
    }

    private func configureButton() {
        guard let button = statusItem.button else { return }
        button.font = .monospacedDigitSystemFont(ofSize: 11, weight: .medium)
        button.imagePosition = .imageLeading
        button.target = self
        button.action = #selector(handleClick)
        button.sendAction(on: [.leftMouseUp, .rightMouseUp])
    }

    private func configurePopover() {
        let view = DetailView(
            engine: engine,
            onCloseDetail: { [weak self] in self?.popover.performClose(nil) },
            onQuitRequest: { [weak self] in
                self?.popover.performClose(nil)
                self?.onQuitRequest()
            })
        let host = NSHostingController(rootView: view)
        host.sizingOptions = .preferredContentSize
        popover.contentViewController = host
        popover.behavior = .transient
        popover.appearance = NSAppearance(named: .darkAqua)
        popover.delegate = self
    }

    private func update(cpuPercent: Double?) {
        statusItem.button?.image = HourglassMeter.statusImage(percent: cpuPercent)
        statusItem.button?.title = StatusText.title(cpuPercent: cpuPercent)
    }

    @objc private func handleClick() {
        let event = NSApp.currentEvent
        if event?.type == .rightMouseUp || event?.modifierFlags.contains(.control) == true {
            showMenu()
        } else if popover.isShown {
            popover.performClose(nil)
        } else {
            showDetail()
        }
    }

    @objc private func showDetail() {
        guard let button = statusItem.button, !popover.isShown else { return }
        engine.detailOpen = true
        NSApp.activate(ignoringOtherApps: true)
        popover.show(relativeTo: button.bounds, of: button, preferredEdge: .minY)
        popover.contentViewController?.view.window?.makeKey()
    }

    private func showMenu() {
        // 立即關閉（不跑動畫），隨後選「開啟明細」才不會被當成仍在顯示
        popover.close()
        let menu = NSMenu()
        let open = NSMenuItem(title: "開啟明細", action: #selector(showDetail), keyEquivalent: "")
        let quit = NSMenuItem(title: "關閉常駐圖示／結束…", action: #selector(requestQuit), keyEquivalent: "")
        for item in [open, quit] {
            item.target = self
            menu.addItem(item)
        }
        // 暫時掛上選單讓系統定位，之後移除以保留左鍵行為
        statusItem.menu = menu
        statusItem.button?.performClick(nil)
        statusItem.menu = nil
    }

    @objc private func requestQuit() { onQuitRequest() }

    func popoverDidClose(_ notification: Notification) {
        // 下一輪再讀顯示狀態：通知當下可能尚未更新，也可能已重新開啟
        DispatchQueue.main.async { [weak self] in
            guard let self else { return }
            self.engine.detailOpen = self.popover.isShown
        }
    }
}
