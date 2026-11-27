import Foundation

public enum SamplingScope {
    /// 只取常駐圖示需要的資料（CPU）。
    case iconOnly
    case full
}

/// 保存差值計算所需的前次樣本與快取。非執行緒安全，由呼叫端序列化。
public final class Sampler {
    private typealias CPUUsage = (usage: Double, user: Double, system: Double)
    private typealias NetworkRate = (down: Double, up: Double, interfaceName: String)

    /// 間隔短於此值時沿用上次結果，避免極短區間造成跳動
    private static let minimumInterval: TimeInterval = 0.2
    /// 網路前次樣本超過此時間即作廢，避免顯示長區間平均值
    private static let staleNetworkAge: TimeInterval = 10
    private static let volumeCacheAge: TimeInterval = 5

    private let source: MetricsSource
    private let now: () -> Date
    private var previousCPU: (ticks: [CPUTicks], time: Date)?
    private var lastCPUUsage: CPUUsage?
    private var previousNetwork: (counters: [InterfaceCounter], time: Date)?
    private var lastNetworkRate: NetworkRate?
    private var volumeCache: (volumes: [VolumeInfo], time: Date)?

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
            gpu: .unavailable,
            memory: memory,
            volumes: full ? sampleVolumes(at: time) : [],
            network: NetworkInfo(
                interfaceName: rate?.interfaceName,
                downloadBytesPerSec: rate?.down,
                uploadBytesPerSec: rate?.up,
                usagePercent: rate.map { Calculations.bandwidthPercent(bytesPerSec: $0.down + $0.up, scaleMbps: scaleMbps) },
                scaleMbps: scaleMbps),
            battery: .unavailable,
            thermal: .unavailable)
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
        if let cache = volumeCache {
            let age = time.timeIntervalSince(cache.time)
            if age >= 0, age < Self.volumeCacheAge { return cache.volumes }
        }
        let volumes = source.volumes()
            .compactMap(Calculations.volume)
            // 根磁碟區排第一，其餘依掛載路徑，順序固定避免列表跳動
            .sorted { a, b in
                if a.mountPath == "/" || b.mountPath == "/" { return a.mountPath == "/" && b.mountPath != "/" }
                return a.mountPath < b.mountPath
            }
        volumeCache = (volumes, time)
        return volumes
    }
}
