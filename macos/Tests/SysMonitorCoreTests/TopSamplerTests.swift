import Foundation
import Testing
@testable import SysMonitorCore

private final class FakeProcessSource: ProcessSource {
    private(set) var processCalls = 0, gpuCalls = 0, networkCalls = 0
    var cpuNanos: UInt64 = 0

    func processes() -> ProcessList? {
        processCalls += 1
        cpuNanos += 1_000_000_000
        return ProcessList(processes: [RawProcess(
            pid: 1, startTime: 1, app: AppIdentity(key: "A", name: "A"),
            cpuNanos: cpuNanos, footprintBytes: 10, diskBytes: 0)], hiddenCount: 0)
    }
    func gpuTimes() -> [GPUClientTime]? { gpuCalls += 1; return [] }
    func networkTraffic() -> [Int32: RawTraffic]? { networkCalls += 1; return nil }
}

private final class Clock { var time = Date(timeIntervalSince1970: 0) }

private func make() -> (TopSampler, FakeProcessSource, Clock) {
    let source = FakeProcessSource()
    let clock = Clock()
    return (TopSampler(source: source, now: { clock.time }), source, clock)
}

@Test func readsOnlyNeededSources() {
    let (sampler, source, _) = make()
    _ = sampler.sample(.cpu)
    #expect((source.processCalls, source.gpuCalls, source.networkCalls) == (1, 0, 0))
    _ = sampler.sample(.gpu)
    #expect((source.processCalls, source.gpuCalls, source.networkCalls) == (2, 1, 0))
    _ = sampler.sample(.network)
    #expect((source.processCalls, source.gpuCalls, source.networkCalls) == (3, 1, 1))
}

@Test func secondSampleGivesRanking() {
    let (sampler, _, clock) = make()
    #expect(sampler.sample(.cpu) == nil)
    clock.time += 1
    #expect(sampler.sample(.cpu)?.apps.first?.name == "A")
}

@Test func changingCategoryDropsPreviousSample() {
    let (sampler, _, clock) = make()
    _ = sampler.sample(.cpu)
    clock.time += 1
    #expect(sampler.sample(.disk) == nil)
}

@Test func stalePreviousSampleIsDropped() {
    let (sampler, _, clock) = make()
    _ = sampler.sample(.cpu)
    clock.time += 16
    #expect(sampler.sample(.cpu) == nil)
}

@Test func resetDropsPreviousSample() {
    let (sampler, _, clock) = make()
    _ = sampler.sample(.cpu)
    sampler.reset()
    clock.time += 1
    #expect(sampler.sample(.cpu) == nil)
}

@Test func warmingUpUntilThereIsAUsablePreviousSample() {
    let (sampler, _, clock) = make()
    _ = sampler.sample(.cpu)
    #expect(sampler.isWarmingUp)
    clock.time += 1
    _ = sampler.sample(.cpu)
    #expect(!sampler.isWarmingUp)
    // 睡眠喚醒後重新暖機，不算讀取失敗
    clock.time += 30
    #expect(sampler.sample(.cpu) == nil)
    #expect(sampler.isWarmingUp)
    _ = sampler.sample(.disk)
    #expect(sampler.isWarmingUp)
}

@Test func secondFailedReadIsNotWarmingUp() {
    let (sampler, _, clock) = make()
    _ = sampler.sample(.network)
    clock.time += 1
    #expect(sampler.sample(.network) == nil) // 假來源讀不到網路流量
    #expect(!sampler.isWarmingUp)
}

// 不做位址轉名稱，避免 nettop 發出 DNS 查詢
@Test func nettopNeverResolvesNames() {
    for extra in [DarwinProcessSource.trafficArguments, DarwinProcessSource.flowArguments] {
        let arguments = DarwinProcessSource.nettopArguments(extra)
        #expect(arguments.filter { $0 == "-n" }.count == 1)
    }
    #expect(DarwinProcessSource.nettopArguments(DarwinProcessSource.trafficArguments).contains("-P"))
}
