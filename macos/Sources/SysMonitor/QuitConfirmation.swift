import AppKit

enum QuitChoice {
    case stay, quit
}

enum QuitConfirmation {
    private static let escapeKeyCode: UInt16 = 53

    /// 模態詢問；Return 與 Esc 都是「留在選單列」。僅限主執行緒。
    static func run() -> QuitChoice {
        let alert = NSAlert()
        alert.messageText = "要結束 SysMonitor，還是留在選單列？"
        alert.addButton(withTitle: "留在選單列")
        alert.addButton(withTitle: "結束程式")
        let monitor = NSEvent.addLocalMonitorForEvents(matching: .keyDown) { event in
            guard event.keyCode == escapeKeyCode, NSApp.modalWindow === alert.window else { return event }
            NSApp.stopModal(withCode: .alertFirstButtonReturn)
            return nil
        }
        defer {
            if let monitor { NSEvent.removeMonitor(monitor) }
        }
        NSApp.activate(ignoringOtherApps: true)
        return alert.runModal() == .alertSecondButtonReturn ? .quit : .stay
    }
}
