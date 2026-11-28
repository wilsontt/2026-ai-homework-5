import Foundation

public enum SamplingScope {
    /// 只取常駐圖示需要的資料（CPU）。
    case iconOnly
    case full
}

/// 保存差值計算所需的前次樣本與快取。非執行緒安全，由呼叫端序列化。
public final class Sampler {
    private typealias CPUUsage = (usage: Double, user: Double, system: Double)
    private typealias NetworkRate = (down: Double?, up: Double, interfaceName: String)

    /// 間隔短於此值時沿用上次結果，避免極短區間造成跳動
    private static let minimumInterval: TimeInterval = 0.2
    /// 網路前次樣本超過此時間即作廢，避免顯示長區間平均值
    private static let staleNetworkAge: TimeInterval = 10
    private static let volumeCacheAge: TimeInterval = 5
    private static let sensorCacheAge: TimeInterval = 5
    /// 查電力模式要啟動外部程式，間隔拉長
    private static let powerModeCacheAge: TimeInterval = 30

    private let source: MetricsSource
    private let now: () -> Date
    private var previousCPU: (ticks: [CPUTicks], time: Date)?
    private var lastCPUUsage: CPUUsage?
    private var previousNetwork: (counters: [InterfaceCounter], time: Date)?
    private var lastNetworkRate: NetworkRate?
    private var volumeCache: (value: [VolumeInfo], time: Date)?
    private var batteryCache: (value: BatteryInfo, time: Date)?
    private var thermalCache: (value: ThermalInfo, time: Date)?
    private var powerModeCache: (value: String?, time: Date)?

    public init(source: MetricsSource, now: @escaping () -> Date = Date.init) {
        self.source = source
        self.now = now
    }

    public func sample(scope: SamplingScope, scaleMbps: Double) -> Snapshot {
        let time = now()
        let full = scope == .full
        let cpu = sampleCPU(at: time)
        let physicalMemory = ProcessInfo.processInfo.physicalMemory
        let memory = (full ? source.memoryPages().map(Calculations.memory) : nil)
            ?? MemoryInfo(usagePercent: nil, usedBytes: nil, totalBytes: physicalMemory)
        let rate = full ? sampleNetwork(at: time) : nil

        return Snapshot(
            timestamp: time,
            cpu: CPUInfo(usagePercent: cpu?.usage, userPercent: cpu?.user, systemPercent: cpu?.system,
                         coreCount: ProcessInfo.processInfo.processorCount),
            gpu: full ? Calculations.gpu(source.gpus()) : .unavailable,
            memory: memory,
            volumes: full ? sampleVolumes(at: time) : [],
            network: NetworkInfo(
                interfaceName: rate?.interfaceName,
                downloadBytesPerSec: rate?.down,
                uploadBytesPerSec: rate?.up,
                usagePercent: rate.flatMap { rate in
                    rate.down.map { Calculations.bandwidthPercent(bytesPerSec: $0 + rate.up, scaleMbps: scaleMbps) }
                },
                scaleMbps: scaleMbps),
            battery: full ? sampleBattery(at: time) : .unavailable,
            thermal: full ? sampleThermal(at: time) : .unavailable)
    }

    private func sampleCPU(at time: Date) -> CPUUsage? {
        guard let ticks = source.cpuTicks() else {
            previousCPU = nil
            lastCPUUsage = nil
            return nil
        }
        if let previous = previousCPU {
            let elapsed = time.timeIntervalSince(previous.time)
            if elapsed >= 0, elapsed < Self.minimumInterval { return lastCPUUsage }
            lastCPUUsage = Calculations.cpuUsage(previous: previous.ticks, current: ticks)
        }
        previousCPU = (ticks, time)
        return lastCPUUsage
    }

    private func sampleNetwork(at time: Date) -> NetworkRate? {
        guard let counters = source.interfaceCounters() else {
            previousNetwork = nil
            lastNetworkRate = nil
            return nil
        }
        var rate: NetworkRate?
        if let previous = previousNetwork {
            let elapsed = time.timeIntervalSince(previous.time)
            if elapsed >= 0, elapsed < Self.minimumInterval { return lastNetworkRate }
            if elapsed <= Self.staleNetworkAge {
                rate = Calculations.networkRate(previous: previous.counters, current: counters, elapsed: elapsed)
            }
        }
        previousNetwork = (counters, time)
        lastNetworkRate = rate
        return rate
    }

    private func sampleVolumes(at time: Date) -> [VolumeInfo] {
        cached(&volumeCache, age: Self.volumeCacheAge, at: time) {
            source.volumes()
                .compactMap(Calculations.volume)
                // 根磁碟區排第一，其餘依掛載路徑，順序固定避免列表跳動
                .sorted { a, b in
                    if a.mountPath == "/" || b.mountPath == "/" { return a.mountPath == "/" && b.mountPath != "/" }
                    return a.mountPath < b.mountPath
                }
        }
    }

    private func sampleBattery(at time: Date) -> BatteryInfo {
        cached(&batteryCache, age: Self.sensorCacheAge, at: time) {
            let mode = cached(&powerModeCache, age: Self.powerModeCacheAge, at: time) {
                Calculations.powerMode(pmsetOutput: source.pmsetOutput(),
                                       lowPowerEnabled: source.lowPowerModeEnabled())
            }
            return Calculations.battery(source.battery(), powerMode: mode)
        }
    }

    private func sampleThermal(at time: Date) -> ThermalInfo {
        cached(&thermalCache, age: Self.sensorCacheAge, at: time) {
            Calculations.thermal(source.thermal())
        }
    }

    /// 快取未過期就沿用；時鐘倒退視為過期。
    private func cached<Value>(_ cache: inout (value: Value, time: Date)?, age: TimeInterval, at time: Date,
                               read: () -> Value) -> Value {
        if let cache {
            let elapsed = time.timeIntervalSince(cache.time)
            if elapsed >= 0, elapsed < age { return cache.value }
        }
        let value = read()
        cache = (value, time)
        return value
    }
}
