import AppKit
import Combine
import SwiftUI
import SysMonitorCore

/// 選單列圖示：左鍵切換明細，右鍵（或 Control+點擊）開選單。
final class StatusItemController: NSObject {
    private let onQuitRequest: () -> Void
    private let statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
    private let detailWindow: DetailWindowController
    private var subscription: AnyCancellable?

    init(engine: SamplingEngine, onQuitRequest: @escaping () -> Void) {
        self.onQuitRequest = onQuitRequest
        detailWindow = DetailWindowController(engine: engine, onQuitRequest: onQuitRequest)
        super.init()
        configureButton()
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

    private func update(cpuPercent: Double?) {
        statusItem.button?.image = HourglassMeter.statusImage(percent: cpuPercent)
        statusItem.button?.title = StatusText.title(cpuPercent: cpuPercent)
    }

    @objc private func handleClick() {
        let event = NSApp.currentEvent
        if event?.type == .rightMouseUp || event?.modifierFlags.contains(.control) == true {
            showMenu()
        } else {
            detailWindow.toggle(anchor: buttonFrame)
        }
    }

    @objc private func showDetail() {
        detailWindow.show(anchor: buttonFrame)
    }

    /// 圖示在螢幕上的位置
    private var buttonFrame: NSRect? {
        guard let button = statusItem.button, let window = button.window else { return nil }
        return window.convertToScreen(button.convert(button.bounds, to: nil))
    }

    private func showMenu() {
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
}
