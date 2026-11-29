import Foundation
import Testing
@testable import SysMonitorCore

@Test func userRequestAsks() {
    #expect(QuitPolicy.decide(isSystemInitiated: false, dialogOpen: false) == .ask)
}

@Test func secondUserRequestIsIgnoredWhileAsking() {
    #expect(QuitPolicy.decide(isSystemInitiated: false, dialogOpen: true) == .ignore)
}

@Test func systemQuitNeverBlocks() {
    #expect(QuitPolicy.decide(isSystemInitiated: true, dialogOpen: false) == .terminate)
    #expect(QuitPolicy.decide(isSystemInitiated: true, dialogOpen: true) == .terminate)
}

@Test func powerOffMarkExpires() {
    // 關機若被其他程式取消，之後的結束仍要詢問
    let start = Date(timeIntervalSince1970: 100)
    var marker = PowerOffMarker()
    #expect(!marker.isActive(at: start))
    marker.mark(at: start)
    #expect(marker.isActive(at: start + 59))
    #expect(!marker.isActive(at: start + 61))
}

@Test func onlyLaterInstanceExits() {
    func app(_ pid: Int32, _ launched: TimeInterval?) -> AppInstance {
        AppInstance(pid: pid, launchDate: launched.map { Date(timeIntervalSince1970: $0) })
    }
    func exits(_ own: AppInstance, _ running: [AppInstance]) -> Bool {
        InstancePolicy.shouldExit(own: own, running: running)
    }
    #expect(!exits(app(10, 1), [app(10, 1)]))
    #expect(!exits(app(10, 1), []))
    // PID 繞回：後啟動者 PID 較小，仍由後啟動者退出
    #expect(exits(app(500, 200), [app(98_000, 100), app(500, 200)]))
    #expect(!exits(app(98_000, 100), [app(98_000, 100), app(500, 200)]))
    // 時間相同或缺少時以 PID 分勝負
    #expect(exits(app(20, 5), [app(10, 5)]))
    #expect(!exits(app(10, 5), [app(20, 5)]))
    #expect(exits(app(20, nil), [app(10, 1)]))
    #expect(!exits(app(10, 1), [app(20, nil)]))
}
