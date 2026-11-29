import AppKit
import SysMonitorCore

final class AppDelegate: NSObject, NSApplicationDelegate {
    private let engine = SamplingEngine()
    private var statusController: StatusItemController?
    private var powerOff = PowerOffMarker()
    private var askingToQuit = false

    func applicationDidFinishLaunching(_ notification: Notification) {
        if isDuplicateInstance() {
            exit(0)
        }
        setupMainMenu()
        NSWorkspace.shared.notificationCenter.addObserver(
            self, selector: #selector(systemWillPowerOff),
            name: NSWorkspace.willPowerOffNotification, object: nil)
        statusController = StatusItemController(engine: engine) { NSApp.terminate(nil) }
        engine.start()
    }

    /// 所有結束要求都經過這裡（右鍵選單、視窗按鈕、⌘Q、系統登出）。
    func applicationShouldTerminate(_ sender: NSApplication) -> NSApplication.TerminateReply {
        switch QuitPolicy.decide(isSystemInitiated: isSystemQuit(), dialogOpen: askingToQuit) {
        case .terminate:
            return .terminateNow
        case .ignore:
            return .terminateCancel
        case .ask:
            askingToQuit = true
            defer { askingToQuit = false }
            return QuitConfirmation.run() == .quit ? .terminateNow : .terminateCancel
        }
    }

    @objc private func systemWillPowerOff() {
        powerOff.mark(at: Date())
    }

    private func isSystemQuit() -> Bool {
        // 登出、重開機、關機送來的 quit 事件帶有原因屬性
        let reason = NSAppleEventManager.shared().currentAppleEvent?
            .attributeDescriptor(forKeyword: AEKeyword(kAEQuitReason))
        return reason != nil || powerOff.isActive(at: Date())
    }

    private func isDuplicateInstance() -> Bool {
        guard let bundleID = Bundle.main.bundleIdentifier else { return false }
        func instance(_ app: NSRunningApplication) -> AppInstance {
            AppInstance(pid: app.processIdentifier, launchDate: app.launchDate)
        }
        let running = NSRunningApplication.runningApplications(withBundleIdentifier: bundleID).map(instance)
        return InstancePolicy.shouldExit(own: instance(.current), running: running)
    }

    /// 無 Dock 圖示的程式仍需主選單，⌘Q、⌘W 才會在視窗取得焦點時生效。
    private func setupMainMenu() {
        let appMenu = NSMenu()
        appMenu.addItem(NSMenuItem(title: "關閉視窗",
                                   action: #selector(NSWindow.performClose(_:)), keyEquivalent: "w"))
        appMenu.addItem(NSMenuItem(title: "結束 SysMonitor…",
                                   action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q"))
        let appItem = NSMenuItem()
        appItem.submenu = appMenu
        let mainMenu = NSMenu()
        mainMenu.addItem(appItem)
        NSApp.mainMenu = mainMenu
    }
}
