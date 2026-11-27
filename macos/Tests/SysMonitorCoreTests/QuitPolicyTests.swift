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
    #expect(!InstancePolicy.shouldExit(ownPID: 10, runningPIDs: [10]))
    #expect(!InstancePolicy.shouldExit(ownPID: 10, runningPIDs: []))
    #expect(InstancePolicy.shouldExit(ownPID: 20, runningPIDs: [10, 20]))
    #expect(!InstancePolicy.shouldExit(ownPID: 10, runningPIDs: [10, 20]))
}
