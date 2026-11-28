import Foundation
import Testing
@testable import SysMonitorCore

private func ticks(_ user: UInt32, _ idle: UInt32) -> CPUTicks {
    CPUTicks(user: user, system: 0, idle: idle, nice: 0)
}

@Test func coreUsagePerCore() {
    let usage = Calculations.coreUsages(previous: [ticks(0, 0), ticks(0, 0), ticks(5, 5)],
                                        current: [ticks(75, 25), ticks(0, 100), ticks(5, 5)])
    #expect(usage == [75, 0, nil])
}

@Test func coreUsageNeedsMatchingCoreCount() {
    #expect(Calculations.coreUsages(previous: [ticks(0, 0)], current: [ticks(1, 1), ticks(1, 1)]) == [nil, nil])
}

@Test func coreUsageSurvivesCounterWrap() {
    let usage = Calculations.coreUsages(previous: [ticks(UInt32.max, 0)], current: [ticks(49, 50)])
    #expect(usage == [50])
}

private func core(_ percent: Double?, _ kind: String?) -> CoreInfo {
    CoreInfo(usagePercent: percent, kind: kind)
}

@Test func coresGroupByKindPerformanceFirst() {
    let groups = CoreGroups.build([core(10, "efficiency"), core(nil, "performance"), core(40, "performance"),
                                   core(30, "efficiency")])
    #expect(groups.map(\.title) == ["效能核心（P）", "節能核心（E）"])
    #expect(groups.map(\.averagePercent) == [40, 20])
    #expect(groups[0].cores.map(\.number) == [2, 3])
    #expect(groups[1].cores.map(\.number) == [1, 4])
}

@Test func unknownKindGivesSingleGroup() {
    let groups = CoreGroups.build([core(10, "performance"), core(30, nil)])
    #expect(groups.map(\.title) == ["核心"])
    #expect(groups[0].averagePercent == 20)
    #expect(groups[0].cores.map(\.number) == [1, 2])
}

@Test func emptyAndUnreadableCores() {
    #expect(CoreGroups.build([]).isEmpty)
    let groups = CoreGroups.build([core(nil, "performance")])
    #expect(groups.map(\.title) == ["效能核心（P）"])
    #expect(groups[0].averagePercent == nil)
}

@Test func coreTooltipText() {
    #expect(CoreGroups.label(number: 3, percent: 41.6) == "核心 3：42%")
    #expect(CoreGroups.label(number: 1, percent: nil) == "核心 1：無法讀取")
}
