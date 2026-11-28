import Testing
@testable import SysMonitorCore

@Test func cpuDelta() throws {
    let r = try #require(Calculations.cpuUsage(
        previous: [.init(user: 100, system: 50, idle: 850, nice: 0)],
        current: [.init(user: 160, system: 70, idle: 920, nice: 0)]))
    #expect(abs(r.user - 40) < 0.01)
    #expect(abs(r.system - 13.33) < 0.01)
    #expect(abs(r.usage - 53.33) < 0.01)
}

@Test func cpuCounterWraps() throws {
    let r = try #require(Calculations.cpuUsage(
        previous: [.init(user: .max - 9, system: 0, idle: 0, nice: 0)],
        current: [.init(user: 10, system: 0, idle: 20, nice: 0)]))
    #expect(abs(r.usage - 50) < 0.01)
}

@Test func cpuUnusableInput() {
    let a = CPUTicks(user: 1, system: 1, idle: 1, nice: 0)
    #expect(Calculations.cpuUsage(previous: [], current: [a]) == nil)
    #expect(Calculations.cpuUsage(previous: [], current: []) == nil)
    #expect(Calculations.cpuUsage(previous: [a], current: [a]) == nil)
}

@Test func memoryUsed() {
    let m = Calculations.memory(.init(internalPages: 300, purgeable: 100, wired: 200, compressed: 100,
                                      pageSize: 16384, totalBytes: 16384 * 1000))
    #expect(m.usedBytes == 16384 * 500)
    #expect(m.usagePercent == 50)
}

@Test func memoryEdges() {
    // purgeable 大於 internal 不可下溢；超過總量要夾住；總量 0 無百分比
    let under = Calculations.memory(.init(internalPages: 1, purgeable: 5, wired: 2, compressed: 0, pageSize: 10, totalBytes: 100))
    #expect(under.usedBytes == 20)
    let over = Calculations.memory(.init(internalPages: 100, purgeable: 0, wired: 0, compressed: 0, pageSize: 10, totalBytes: 100))
    #expect(over.usedBytes == 100)
    #expect(over.usagePercent == 100)
    let zero = Calculations.memory(.init(internalPages: 1, purgeable: 0, wired: 0, compressed: 0, pageSize: 10, totalBytes: 0))
    #expect(zero.usagePercent == nil)
    #expect(zero.usedBytes == nil)
}

@Test func networkDelta() throws {
    let r = try #require(Calculations.networkRate(
        previous: [.init(name: "en0", received: 1000, sent: 500)],
        current: [.init(name: "en0", received: 5_001_000, sent: 1_250_500),
                  .init(name: "en5", received: 9_000_000_000, sent: 0)],
        elapsed: 2))
    #expect(r.down == 2_500_000)
    #expect(r.up == 625_000)
    #expect(r.interfaceName == "en0")
    #expect(Calculations.bandwidthPercent(bytesPerSec: (r.down ?? 0) + r.up, scaleMbps: 100) == 25)
    #expect(Calculations.bandwidthPercent(bytesPerSec: 99_000_000, scaleMbps: 100) == 100)
    #expect(Calculations.bandwidthPercent(bytesPerSec: 5, scaleMbps: 0) == 0)
}

@Test func networkResetAndRemoval() throws {
    let r = try #require(Calculations.networkRate(
        previous: [.init(name: "en0", received: 900, sent: 900), .init(name: "en1", received: 5, sent: 5)],
        current: [.init(name: "en0", received: 10, sent: 10)], elapsed: 1))
    #expect(r.down == 0)
    #expect(r.up == 0)
    #expect(Calculations.networkRate(previous: [], current: [], elapsed: 1) == nil)
}

@Test func networkNeedsPositiveElapsed() {
    let c = [InterfaceCounter(name: "en0", received: 1, sent: 1)]
    #expect(Calculations.networkRate(previous: c, current: c, elapsed: 0) == nil)
    #expect(Calculations.networkRate(previous: c, current: c, elapsed: -3) == nil)
}

private func rawVolume(_ path: String, local: Bool = true, total: Int64? = 10,
                       important: Int64? = nil, basic: Int64? = 5) -> RawVolume {
    .init(name: "x", mountPath: path, isLocal: local, totalBytes: total,
          importantAvailableBytes: important, basicAvailableBytes: basic)
}

@Test func externalVolumeFallsBackToBasicCapacity() throws {
    let v = try #require(Calculations.volume(rawVolume("/Volumes/USB", total: 1000, important: 0, basic: 400)))
    #expect(v.freeBytes == 400)
    #expect(v.usedBytes == 600)
    #expect(v.usagePercent == 60)
}

@Test func importantCapacityPreferredAndClamped() throws {
    let v = try #require(Calculations.volume(rawVolume("/", total: 100, important: 70, basic: 10)))
    #expect(v.freeBytes == 70)
    let over = try #require(Calculations.volume(rawVolume("/", total: 100, important: 500, basic: nil)))
    #expect(over.freeBytes == 100)
    #expect(over.usedBytes == 0)
}

@Test func fullVolumeIsKept() throws {
    let v = try #require(Calculations.volume(rawVolume("/Volumes/full", important: 0, basic: 0)))
    #expect(v.usagePercent == 100)
}

@Test func excludedVolumes() {
    #expect(Calculations.volume(rawVolume("/Volumes/nas", local: false)) == nil)
    #expect(Calculations.volume(rawVolume("/System/Volumes/Data")) == nil)
    #expect(Calculations.volume(rawVolume("/Volumes/a", total: 0)) == nil)
    #expect(Calculations.volume(rawVolume("/Volumes/b", basic: nil)) == nil)
    #expect(Calculations.volume(rawVolume("/Volumes/c", basic: -1)) == nil)
    #expect(Calculations.volume(rawVolume("/")) != nil)
}

@Test func networkWithNoCommonInterfaceIsUnknown() {
    // 介面整組更換時沒有可比較的基準，不可回報 0
    #expect(Calculations.networkRate(
        previous: [.init(name: "en0", received: 10, sent: 10)],
        current: [.init(name: "en5", received: 99, sent: 99)], elapsed: 1) == nil)
    #expect(Calculations.networkRate(
        previous: [], current: [.init(name: "en0", received: 1, sent: 1)], elapsed: 1) == nil)
}

@Test func deadReceiveCounterMakesDownloadUnknown() {
    let before = [InterfaceCounter(name: "en0", received: 0, sent: 2_000_000)]
    let after = [InterfaceCounter(name: "en0", received: 0, sent: 2_001_000)]
    let rate = Calculations.networkRate(previous: before, current: after, elapsed: 1)
    #expect(rate != nil)
    #expect(rate?.down == nil)
    #expect(rate?.up == 1000)
}

@Test func idleInterfaceWithLittleTrafficStaysZero() {
    let counters = [InterfaceCounter(name: "en7", received: 0, sent: 220)]
    #expect(Calculations.networkRate(previous: counters, current: counters, elapsed: 1)?.down == 0)
}
