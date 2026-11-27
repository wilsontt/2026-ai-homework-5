import Testing
@testable import SysMonitorCore

@Test func quitAsksOnlyForUserRequests() {
    #expect(QuitPolicy.shouldAsk(isSystemInitiated: false))
    #expect(!QuitPolicy.shouldAsk(isSystemInitiated: true))
}
