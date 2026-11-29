import Foundation
import Testing
@testable import SysMonitorCore

private final class FakeSource: MetricsSource {
    var ticks: [CPUTicks]? = [.init(user: 0, system: 0, idle: 0, nice: 0)]
    var pages: MemoryPages? = .init(internalPages: 50, purgeable: 0, wired: 0, compressed: 0, pageSize: 1, totalBytes: 100)
    var counters: [InterfaceCounter]? = [.init(name: "en0", received: 0, sent: 0)]
    var rawVolumes = [FakeSource.volume("/"), FakeSource.volume("/Volumes/USB")]
    private(set) var volumeCalls = 0
    private(set) var networkCalls = 0
    private(set) var memoryCalls = 0
    var rawGPUs = [RawGPU(name: "GPU0", utilization: 25)]
    var rawBattery: RawBattery? = .absent
    var rawThermal: RawThermal? = RawThermal(temperatures: ["Tp01": 50], fanCount: 0, fanRPMs: [])
    var pmset: String? = " powermode 0"
    private(set) var gpuCalls = 0
    private(set) var batteryCalls = 0
    private(set) var thermalCalls = 0
    private(set) var pmsetCalls = 0

    func gpus() -> [RawGPU] { gpuCalls += 1; return rawGPUs }
    var gpuClients: [GPUClientTime]?
    /// 每個行程一個連線的簡寫
    var gpuNanos: [Int32: UInt64]? {
        get { nil }
        set { gpuClients = newValue?.map { GPUClientTime(id: UInt64($0.key), pid: $0.key, nanos: $0.value) } }
    }
    var lowPower = false
    var kinds: [String?] = ["performance"]
    private(set) var kindCalls = 0
    func coreKinds() -> [String?] { kindCalls += 1; return kinds }
    func gpuTimes() -> [GPUClientTime]? { gpuClients }
    func battery() -> RawBattery? { batteryCalls += 1; return rawBattery }
    func thermal() -> RawThermal? { thermalCalls += 1; return rawThermal }
    func pmsetOutput() -> String? { pmsetCalls += 1; return pmset }
    func lowPowerModeEnabled() -> Bool { lowPower }

    static func volume(_ path: String) -> RawVolume {
        .init(name: path, mountPath: path, isLocal: true, totalBytes: 100,
              importantAvailableBytes: nil, basicAvailableBytes: 40)
    }

    func cpuTicks() -> [CPUTicks]? { ticks }
    func memoryPages() -> MemoryPages? { memoryCalls += 1; return pages }
    func interfaceCounters() -> [InterfaceCounter]? { networkCalls += 1; return counters }
    func volumes() -> [RawVolume] { volumeCalls += 1; return rawVolumes }

    func advance() {
        ticks = ticks?.map { .init(user: $0.user &+ 30, system: $0.system &+ 20, idle: $0.idle &+ 50, nice: 0) }
        counters = counters?.map { .init(name: $0.name, received: $0.received + 1000, sent: $0.sent + 500) }
    }
}

private final class Clock {
    var time = Date(timeIntervalSince1970: 0)
}

private func makeSampler() -> (Sampler, FakeSource, Clock) {
    let source = FakeSource()
    let clock = Clock()
    return (Sampler(source: source, now: { clock.time }), source, clock)
}

@Test func firstSampleHasNoRates() {
    let (sampler, _, _) = makeSampler()
    let s = sampler.sample(scope: .full, scaleMbps: 100)
    #expect(s.cpu.usagePercent == nil)
    #expect(s.network.downloadBytesPerSec == nil)
    #expect(s.network.uploadBytesPerSec == nil)
    #expect(s.network.usagePercent == nil)
    #expect(s.memory.usedBytes == 50)
    #expect(s.volumes.count == 2)
}

@Test func secondSampleHasRates() {
    let (sampler, source, clock) = makeSampler()
    _ = sampler.sample(scope: .full, scaleMbps: 100)
    source.advance()
    clock.time += 1
    let s = sampler.sample(scope: .full, scaleMbps: 100)
    #expect(s.cpu.usagePercent == 50)
    #expect(s.cpu.userPercent == 30)
    #expect(s.cpu.systemPercent == 20)
    #expect(s.network.downloadBytesPerSec == 1000)
    #expect(s.network.uploadBytesPerSec == 500)
    #expect(s.network.interfaceName == "en0")
    let expected12500000: Double = 1500.0 / 12_500_000.0 * 100
    #expect(abs((s.network.usagePercent ?? -1) - expected12500000) < 1e-9)
}

@Test func staleNetworkSampleIsDiscarded() {
    let (sampler, source, clock) = makeSampler()
    _ = sampler.sample(scope: .full, scaleMbps: 100)
    source.advance()
    clock.time += 11
    #expect(sampler.sample(scope: .full, scaleMbps: 100).network.downloadBytesPerSec == nil)
    source.advance()
    clock.time += 1
    #expect(sampler.sample(scope: .full, scaleMbps: 100).network.downloadBytesPerSec == 1000)
}

@Test func iconOnlySkipsOtherSources() {
    let (sampler, source, _) = makeSampler()
    let s = sampler.sample(scope: .iconOnly, scaleMbps: 100)
    #expect(source.volumeCalls == 0)
    #expect(source.networkCalls == 0)
    #expect(source.memoryCalls == 0)
    #expect(s.volumes.isEmpty)
    #expect(s.memory.usedBytes == nil)
    #expect(source.gpuCalls + source.batteryCalls + source.thermalCalls + source.pmsetCalls == 0)
    #expect(s.gpu == .unavailable)
    #expect(s.battery == .unavailable)
    #expect(s.thermal == .unavailable)
}

@Test func sensorsAreSampled() {
    let (sampler, _, _) = makeSampler()
    let s = sampler.sample(scope: .full, scaleMbps: 100)
    #expect(s.gpu.usagePercent == 25)
    #expect(s.battery.present == false)
    #expect(s.thermal.cpuCelsius == 50)
}

@Test func slowSensorsAreCached() {
    let (sampler, source, clock) = makeSampler()
    source.rawBattery = .present(BatteryValues(
        currentCapacity: 50, maxCapacity: 100, nominalCapacity: nil, rawMaxCapacity: nil,
        designCapacity: nil, cycleCount: nil, externalConnected: nil, isCharging: nil))
    _ = sampler.sample(scope: .full, scaleMbps: 100)
    clock.time += 4.9
    let cached = sampler.sample(scope: .full, scaleMbps: 100)
    #expect(source.batteryCalls == 1)
    #expect(source.thermalCalls == 1)
    #expect(source.gpuCalls == 2)
    #expect(cached.battery.powerMode == "automatic")
    clock.time += 0.1
    _ = sampler.sample(scope: .full, scaleMbps: 100)
    #expect(source.batteryCalls == 2)
    #expect(source.thermalCalls == 2)
    #expect(source.pmsetCalls == 1)
    clock.time += 25
    _ = sampler.sample(scope: .full, scaleMbps: 100)
    #expect(source.pmsetCalls == 2)
}

@Test func volumesCachedForFiveSeconds() {
    let (sampler, source, clock) = makeSampler()
    _ = sampler.sample(scope: .full, scaleMbps: 100)
    source.rawVolumes.removeLast()
    clock.time += 4.9
    #expect(sampler.sample(scope: .full, scaleMbps: 100).volumes.count == 2)
    #expect(source.volumeCalls == 1)
    clock.time += 0.1
    #expect(sampler.sample(scope: .full, scaleMbps: 100).volumes.count == 1)
    #expect(source.volumeCalls == 2)
}

@Test func clockMovingBackwardsRefreshesVolumes() {
    let (sampler, source, clock) = makeSampler()
    clock.time += 1000
    _ = sampler.sample(scope: .full, scaleMbps: 100)
    clock.time -= 600
    _ = sampler.sample(scope: .full, scaleMbps: 100)
    #expect(source.volumeCalls == 2)
}

@Test func failedSourceYieldsNil() {
    let (sampler, source, clock) = makeSampler()
    _ = sampler.sample(scope: .full, scaleMbps: 100)
    source.ticks = nil
    source.pages = nil
    source.counters = nil
    clock.time += 1
    let s = sampler.sample(scope: .full, scaleMbps: 100)
    #expect(s.cpu.usagePercent == nil)
    #expect(s.memory.usedBytes == nil)
    #expect(s.memory.totalBytes == ProcessInfo.processInfo.physicalMemory)
    #expect(s.network.interfaceName == nil)
    #expect(s.network.downloadBytesPerSec == nil)
}

@Test func noInterfacesYieldsNil() {
    let (sampler, source, _) = makeSampler()
    source.counters = []
    #expect(sampler.sample(scope: .full, scaleMbps: 100).network.interfaceName == nil)
}

@Test func unreadableSensorsAreUnavailable() {
    let (sampler, source, _) = makeSampler()
    source.rawGPUs = []
    source.rawBattery = nil
    source.rawThermal = nil
    let s = sampler.sample(scope: .full, scaleMbps: 1000)
    #expect(s.gpu == .unavailable)
    #expect(s.battery == .unavailable)
    #expect(s.thermal == .unavailable)
    #expect(s.network.scaleMbps == 1000)
}

@Test func backToBackSampleReusesRates() {
    // 使用者切換設定會立刻重新取樣；間隔過短時沿用上次速率，不可變成無法讀取或暴衝
    let (sampler, source, clock) = makeSampler()
    _ = sampler.sample(scope: .full, scaleMbps: 100)
    source.advance()
    clock.time += 1
    _ = sampler.sample(scope: .full, scaleMbps: 100)
    clock.time += 0.01
    let s = sampler.sample(scope: .full, scaleMbps: 1000)
    #expect(s.cpu.usagePercent == 50)
    #expect(s.network.downloadBytesPerSec == 1000)
    let expected125000000: Double = 1500.0 / 125_000_000.0 * 100
    #expect(abs((s.network.usagePercent ?? -1) - expected125000000) < 1e-9)
    source.advance()
    clock.time += 0.99
    #expect(sampler.sample(scope: .full, scaleMbps: 100).network.downloadBytesPerSec == 1000)
}

@Test func deadReceiveCounterLeavesUsageUnknown() {
    let (sampler, source, clock) = makeSampler()
    source.counters = [.init(name: "en0", received: 0, sent: 2_000_000)]
    _ = sampler.sample(scope: .full, scaleMbps: 100)
    source.counters = [.init(name: "en0", received: 0, sent: 2_000_500)]
    clock.time += 1
    let s = sampler.sample(scope: .full, scaleMbps: 100)
    #expect(s.network.downloadBytesPerSec == nil)
    #expect(s.network.uploadBytesPerSec == 500)
    #expect(s.network.usagePercent == nil)
}

// Device Utilization % 在有負載時常回報 0，改以累計 GPU 時間的差值計算
@Test func gpuUsageComesFromAccumulatedTime() {
    let (sampler, source, clock) = makeSampler()
    source.rawGPUs = [RawGPU(name: "GPU0", utilization: 0)]
    source.gpuNanos = [1: 0, 2: 500_000_000]
    #expect(sampler.sample(scope: .full, scaleMbps: 100).gpu.usagePercent == nil)
    source.gpuNanos = [1: 100_000_000, 2: 530_000_000, 3: 900_000_000] // pid 3 沒有前次值
    clock.time += 1
    let gpu = sampler.sample(scope: .full, scaleMbps: 100).gpu
    #expect(gpu.name == "GPU0")
    #expect(gpu.usagePercent == 13)
}

@Test func gpuAccumulatedTimeIsClampedAndIgnoresDecrease() {
    let (sampler, source, clock) = makeSampler()
    source.gpuNanos = [1: 0, 2: 900]
    _ = sampler.sample(scope: .full, scaleMbps: 100)
    source.gpuNanos = [1: 3_000_000_000, 2: 100]
    clock.time += 1
    #expect(sampler.sample(scope: .full, scaleMbps: 100).gpu.usagePercent == 100)
}

@Test func staleGPUSampleIsDiscarded() {
    let (sampler, source, clock) = makeSampler()
    source.gpuNanos = [1: 0]
    _ = sampler.sample(scope: .full, scaleMbps: 100)
    clock.time += 11
    #expect(sampler.sample(scope: .full, scaleMbps: 100).gpu.usagePercent == nil)
}

@Test func gpuFallsBackToDeviceUtilizationWithoutAccumulatedTime() {
    let (sampler, _, _) = makeSampler()
    #expect(sampler.sample(scope: .full, scaleMbps: 100).gpu.usagePercent == 25)
}

@Test func coresCarryUsageAndKind() {
    let (sampler, source, clock) = makeSampler()
    #expect(sampler.sample(scope: .full, scaleMbps: 100).cpu.cores
            == [CoreInfo(usagePercent: nil, kind: "performance")])
    source.advance()
    clock.time += 1
    #expect(sampler.sample(scope: .full, scaleMbps: 100).cpu.cores
            == [CoreInfo(usagePercent: 50, kind: "performance")])
    #expect(source.kindCalls == 1)
}

@Test func shortIntervalKeepsCoreUsage() {
    let (sampler, source, clock) = makeSampler()
    _ = sampler.sample(scope: .full, scaleMbps: 100)
    source.advance()
    clock.time += 1
    _ = sampler.sample(scope: .full, scaleMbps: 100)
    clock.time += 0.1
    #expect(sampler.sample(scope: .full, scaleMbps: 100).cpu.cores.first?.usagePercent == 50)
}

@Test func iconOnlySkipsCores() {
    let (sampler, source, _) = makeSampler()
    #expect(sampler.sample(scope: .iconOnly, scaleMbps: 100).cpu.cores.isEmpty)
    #expect(source.kindCalls == 0)
}

@Test func unreadableTicksKeepGrayCores() {
    let (sampler, source, _) = makeSampler()
    source.ticks = nil
    let cores = sampler.sample(scope: .full, scaleMbps: 100).cpu.cores
    #expect(cores.count == ProcessInfo.processInfo.processorCount)
    #expect(cores.allSatisfy { $0.usagePercent == nil })
}

@Test func missingKindsAreRetriedAndLeftUnknown() {
    let (sampler, source, _) = makeSampler()
    source.kinds = []
    #expect(sampler.sample(scope: .full, scaleMbps: 100).cpu.cores.first?.kind == nil)
    _ = sampler.sample(scope: .full, scaleMbps: 100)
    #expect(source.kindCalls == 2)
}

@Test func closingOneGPUClientKeepsTheOthersUsage() {
    let (sampler, source, clock) = makeSampler()
    source.gpuClients = [GPUClientTime(id: 1, pid: 7, nanos: 50_000_000_000),
                         GPUClientTime(id: 2, pid: 7, nanos: 1_000_000_000)]
    _ = sampler.sample(scope: .full, scaleMbps: 100)
    // 連線 2 關閉；連線 1 跑了 0.2 秒；同一行程的新連線 3 跑了 0.1 秒；新行程 8 不計
    source.gpuClients = [GPUClientTime(id: 1, pid: 7, nanos: 50_200_000_000),
                         GPUClientTime(id: 3, pid: 7, nanos: 100_000_000),
                         GPUClientTime(id: 4, pid: 8, nanos: 900_000_000)]
    clock.time += 1
    #expect(sampler.sample(scope: .full, scaleMbps: 100).gpu.usagePercent == 30)
}

@Test func lowPowerModeUpdatesWhilePmsetIsCached() {
    let (sampler, source, clock) = makeSampler()
    source.rawBattery = .present(BatteryValues(
        currentCapacity: 50, maxCapacity: 100, nominalCapacity: nil, rawMaxCapacity: nil,
        designCapacity: nil, cycleCount: nil, externalConnected: nil, isCharging: nil))
    #expect(sampler.sample(scope: .full, scaleMbps: 100).battery.powerMode == "automatic")
    source.lowPower = true
    clock.time += 6 // 超過電池快取、仍在 pmset 快取內
    #expect(sampler.sample(scope: .full, scaleMbps: 100).battery.powerMode == "low")
    #expect(source.pmsetCalls == 2) // 低耗電狀態改變，pmset 快取作廢
    clock.time += 6
    _ = sampler.sample(scope: .full, scaleMbps: 100)
    #expect(source.pmsetCalls == 2) // 狀態沒變就沿用快取
}

@Test func turningLowPowerOffDropsTheCachedPmsetOutput() {
    let (sampler, source, clock) = makeSampler()
    source.rawBattery = .present(BatteryValues(
        currentCapacity: 50, maxCapacity: 100, nominalCapacity: nil, rawMaxCapacity: nil,
        designCapacity: nil, cycleCount: nil, externalConnected: nil, isCharging: nil))
    source.lowPower = true
    source.pmset = " powermode 1"
    #expect(sampler.sample(scope: .full, scaleMbps: 100).battery.powerMode == "low")
    source.lowPower = false
    source.pmset = " powermode 0"
    clock.time += 6
    #expect(sampler.sample(scope: .full, scaleMbps: 100).battery.powerMode == "automatic")
}
