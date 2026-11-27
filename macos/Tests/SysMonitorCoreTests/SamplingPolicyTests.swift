import Foundation
import Testing
@testable import SysMonitorCore

@Test func closedDetailSlowsDown() {
    #expect(SamplingPolicy.plan(detailOpen: false, userInterval: 0.5) == (2, .iconOnly))
    #expect(SamplingPolicy.plan(detailOpen: true, userInterval: 0.5) == (0.5, .full))
}

@Test func invalidIntervalNeverReachesTimer() {
    #expect(SamplingPolicy.plan(detailOpen: true, userInterval: 0).interval == 1)
    #expect(SamplingPolicy.plan(detailOpen: true, userInterval: .nan).interval == 1)
}

private func freshDefaults() -> (UserDefaults, String) {
    let name = "sysmonitor.test.\(UUID().uuidString)"
    return (UserDefaults(suiteName: name)!, name)
}

@Test func defaultsAndInvalidValues() {
    let (defaults, name) = freshDefaults()
    defer { defaults.removePersistentDomain(forName: name) }
    let store = SettingsStore(defaults: defaults)
    #expect(store.refreshInterval == 1)
    #expect(store.networkScaleMbps == 100)
    for bad: Any in [0, -1, 3, "abc"] {
        defaults.set(bad, forKey: "refreshInterval")
        defaults.set(bad, forKey: "networkScaleMbps")
        #expect(store.refreshInterval == 1)
        #expect(store.networkScaleMbps == 100)
    }
    store.refreshInterval = 5
    store.networkScaleMbps = 1000
    #expect(SettingsStore(defaults: defaults).refreshInterval == 5)
    #expect(SettingsStore(defaults: defaults).networkScaleMbps == 1000)
}
