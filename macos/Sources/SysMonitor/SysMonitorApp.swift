import AppKit
import SwiftUI
import Combine

@main
struct SysMonitorMain {
    static func main() {
        let app = NSApplication.shared
        let delegate = AppDelegate()
        app.delegate = delegate
        app.setActivationPolicy(.regular)
        app.run()
    }
}

final class AppDelegate: NSObject, NSApplicationDelegate {
    private let monitor = SystemMonitorService()
    private var mainWindow: NSWindow?
    private var statusItem: NSStatusItem?
    private var cancellables = Set<AnyCancellable>()
    private var alwaysOnTop = false {
        didSet {
            mainWindow?.level = alwaysOnTop ? .floating : .normal
            updateWindowView()
        }
    }

    func applicationDidFinishLaunching(_ notification: Notification) {
        setupMainWindow()
        setupStatusBarItem()
        setupLiveMenuBarUpdates()
        NSApp.activate(ignoringOtherApps: true)
    }

    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool {
        // Keep running in menu bar when window is closed; user can reopen from menu bar or quit
        return false
    }

    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        if !flag {
            showWindow()
        }
        return true
    }

    private func setupMainWindow() {
        let window = NSWindow(
            contentRect: NSRect(x: 0, y: 0, width: 520, height: 310),
            styleMask: [.titled, .closable, .miniaturizable],
            backing: .buffered,
            defer: false
        )
        window.title = "系統資源監控 · SysMonitor"
        window.titlebarAppearsTransparent = true
        window.backgroundColor = NSColor(red: 0.09, green: 0.09, blue: 0.10, alpha: 1.0)
        window.isMovableByWindowBackground = true
        window.center()
        window.isReleasedWhenClosed = false
        mainWindow = window
        updateWindowView()
        window.makeKeyAndOrderFront(nil)
    }

    private func updateWindowView() {
        let binding = Binding<Bool>(
            get: { [weak self] in self?.alwaysOnTop ?? false },
            set: { [weak self] newValue in self?.alwaysOnTop = newValue }
        )
        let rootView = DashboardView(
            monitor: monitor,
            alwaysOnTop: binding,
            onQuit: { NSApp.terminate(nil) }
        )
        mainWindow?.contentView = NSHostingView(rootView: rootView)
    }

    private func setupStatusBarItem() {
        let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        item.button?.font = NSFont.monospacedDigitSystemFont(ofSize: 11, weight: .medium)
        item.button?.title = "CPU --%"

        let menu = NSMenu()
        menu.addItem(NSMenuItem(title: "顯示監控視窗", action: #selector(showWindow), keyEquivalent: "o"))
        menu.addItem(NSMenuItem(title: "切換視窗置頂", action: #selector(toggleAlwaysOnTop), keyEquivalent: "t"))
        menu.addItem(NSMenuItem.separator())
        menu.addItem(NSMenuItem(title: "結束 SysMonitor", action: #selector(quitApp), keyEquivalent: "q"))
        for menuItem in menu.items {
            menuItem.target = self
        }
        item.menu = menu
        statusItem = item
    }

    private func setupLiveMenuBarUpdates() {
        monitor.$snapshot
            .receive(on: DispatchQueue.main)
            .sink { [weak self] snap in
                guard let self, let button = self.statusItem?.button else { return }
                let cpuStr = String(format: "%.0f%%", snap.cpu.usagePercent)
                let ramStr = String(format: "%.0f%%", snap.memory.usagePercent)
                let netStr = ByteFormatting.speed(snap.network.totalBytesPerSec)
                button.title = " CPU \(cpuStr) · RAM \(ramStr) · \(netStr)"
                button.image = self.renderMiniHourglassIcon(percentage: snap.cpu.usagePercent)
                button.imagePosition = .imageLeading
            }
            .store(in: &cancellables)
    }

    private func renderMiniHourglassIcon(percentage: Double) -> NSImage {
        let size = NSSize(width: 14, height: 16)
        let image = NSImage(size: size)
        image.lockFocus()

        let ratios: [CGFloat] = [1.0, 0.67, 0.49, 0.34, 0.25, 0.34, 0.49, 0.67, 1.0]
        let colors: [NSColor] = [
            NSColor(red: 0.09, green: 0.72, blue: 0.32, alpha: 1),
            NSColor(red: 0.31, green: 0.77, blue: 0.34, alpha: 1),
            NSColor(red: 0.58, green: 0.79, blue: 0.35, alpha: 1),
            NSColor(red: 0.79, green: 0.78, blue: 0.29, alpha: 1),
            NSColor(red: 0.97, green: 0.73, blue: 0.23, alpha: 1),
            NSColor(red: 0.96, green: 0.55, blue: 0.20, alpha: 1),
            NSColor(red: 0.95, green: 0.42, blue: 0.20, alpha: 1),
            NSColor(red: 0.93, green: 0.34, blue: 0.21, alpha: 1),
            NSColor(red: 0.92, green: 0.27, blue: 0.22, alpha: 1)
        ]
        let inactive = NSColor(white: 0.45, alpha: 0.8)

        let clamped = min(100.0, max(0.0, percentage))
        let litCount = clamped < 0.5 ? 0 : min(9, max(1, Int((clamped / 100.0 * 9.0).rounded())))

        let barH: CGFloat = 1.2
        let spacing: CGFloat = (size.height - 2.0 - barH * 9.0) / 8.0
        for i in 0..<9 {
            let barW = (size.width - 2.0) * ratios[i]
            let x = (size.width - barW) / 2.0
            let y = 1.0 + CGFloat(i) * (barH + spacing)
            let rect = NSRect(x: x, y: y, width: barW, height: barH)
            let path = NSBezierPath(roundedRect: rect, xRadius: barH / 2, yRadius: barH / 2)
            (i < litCount ? colors[i] : inactive).setFill()
            path.fill()
        }

        image.unlockFocus()
        image.isTemplate = false
        return image
    }

    @objc private func showWindow() {
        mainWindow?.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)
    }

    @objc private func toggleAlwaysOnTop() {
        alwaysOnTop.toggle()
    }

    @objc private func quitApp() {
        NSApp.terminate(nil)
    }
}
