import Foundation
import Darwin

struct CPUMetrics {
    let usagePercent: Double
    let userPercent: Double
    let systemPercent: Double
    let coreCount: Int
}

struct MemoryMetrics {
    let usagePercent: Double
    let usedBytes: UInt64
    let totalBytes: UInt64
    let freeBytes: UInt64
}

struct DiskMetrics {
    let usagePercent: Double
    let usedBytes: UInt64
    let totalBytes: UInt64
    let availableBytes: UInt64
    let mountPath: String
}

struct NetworkMetrics {
    let usagePercent: Double
    let downloadBytesPerSec: Double
    let uploadBytesPerSec: Double
    let totalBytesPerSec: Double
    let interfaceName: String
    let scaleMbps: Double
}

struct SystemSnapshot {
    let cpu: CPUMetrics
    let memory: MemoryMetrics
    let disk: DiskMetrics
    let network: NetworkMetrics
    let hostname: String
    let timestamp: Date

    static let initial = SystemSnapshot(
        cpu: CPUMetrics(usagePercent: 0, userPercent: 0, systemPercent: 0, coreCount: ProcessInfo.processInfo.processorCount),
        memory: MemoryMetrics(usagePercent: 0, usedBytes: 0, totalBytes: ProcessInfo.processInfo.physicalMemory, freeBytes: ProcessInfo.processInfo.physicalMemory),
        disk: DiskMetrics(usagePercent: 0, usedBytes: 0, totalBytes: 1, availableBytes: 1, mountPath: "/"),
        network: NetworkMetrics(usagePercent: 0, downloadBytesPerSec: 0, uploadBytesPerSec: 0, totalBytesPerSec: 0, interfaceName: "en0", scaleMbps: 100),
        hostname: Host.current().localizedName ?? ProcessInfo.processInfo.hostName,
        timestamp: Date()
    )
}

final class SystemMonitorService: ObservableObject {
    @Published private(set) var snapshot: SystemSnapshot = .initial
    @Published var refreshInterval: Double = 1.0 {
        didSet { restartTimer() }
    }
    @Published var networkScaleMbps: Double = 100.0 {
        didSet { sampleNow() }
    }

    private var timer: Timer?
    private var prevCPUInfo: (user: UInt64, system: UInt64, idle: UInt64, nice: UInt64)?
    private var prevNetSample: (rxBytes: UInt64, txBytes: UInt64, timestamp: Date)?
    private let hostname: String = Host.current().localizedName ?? ProcessInfo.processInfo.hostName

    init() {
        // Prime delta counters immediately
        _ = readCPUTicks()
        let initialNet = readNetworkBytes()
        prevNetSample = (initialNet.rx, initialNet.tx, Date())
        sampleNow()
        restartTimer()
    }

    deinit {
        timer?.invalidate()
    }

    func restartTimer() {
        timer?.invalidate()
        let interval = max(0.5, refreshInterval)
        timer = Timer.scheduledTimer(withTimeInterval: interval, repeats: true) { [weak self] _ in
            self?.sampleNow()
        }
        if let timer {
            RunLoop.main.add(timer, forMode: .common)
        }
    }

    func sampleNow() {
        let cpu = collectCPU()
        let memory = collectMemory()
        let disk = collectDisk()
        let network = collectNetwork()

        snapshot = SystemSnapshot(
            cpu: cpu,
            memory: memory,
            disk: disk,
            network: network,
            hostname: hostname,
            timestamp: Date()
        )
    }

    // MARK: - CPU via host_processor_info
    private func readCPUTicks() -> (user: UInt64, system: UInt64, idle: UInt64, nice: UInt64)? {
        var cpuInfo: processor_info_array_t?
        var numCPUInfo: mach_msg_type_number_t = 0
        var numCPUs: natural_t = 0

        let result = host_processor_info(
            mach_host_self(),
            PROCESSOR_CPU_LOAD_INFO,
            &numCPUs,
            &cpuInfo,
            &numCPUInfo
        )

        guard result == KERN_SUCCESS, let info = cpuInfo else {
            return nil
        }

        defer {
            let size = vm_size_t(numCPUInfo) * vm_size_t(MemoryLayout<integer_t>.stride)
            vm_deallocate(mach_task_self_, vm_address_t(bitPattern: info), size)
        }

        var totalUser: UInt64 = 0
        var totalSystem: UInt64 = 0
        var totalIdle: UInt64 = 0
        var totalNice: UInt64 = 0

        let stride = Int(CPU_STATE_MAX)
        for i in 0..<Int(numCPUs) {
            let base = i * stride
            totalUser += UInt64(bitPattern: Int64(info[base + Int(CPU_STATE_USER)]))
            totalSystem += UInt64(bitPattern: Int64(info[base + Int(CPU_STATE_SYSTEM)]))
            totalIdle += UInt64(bitPattern: Int64(info[base + Int(CPU_STATE_IDLE)]))
            totalNice += UInt64(bitPattern: Int64(info[base + Int(CPU_STATE_NICE)]))
        }

        return (totalUser, totalSystem, totalIdle, totalNice)
    }

    private func collectCPU() -> CPUMetrics {
        let cores = ProcessInfo.processInfo.processorCount
        guard let current = readCPUTicks() else {
            return CPUMetrics(usagePercent: 0, userPercent: 0, systemPercent: 0, coreCount: cores)
        }

        defer { prevCPUInfo = current }

        guard let prev = prevCPUInfo else {
            return CPUMetrics(usagePercent: 0, userPercent: 0, systemPercent: 0, coreCount: cores)
        }

        let userDiff = current.user >= prev.user ? current.user - prev.user : 0
        let sysDiff = current.system >= prev.system ? current.system - prev.system : 0
        let idleDiff = current.idle >= prev.idle ? current.idle - prev.idle : 0
        let niceDiff = current.nice >= prev.nice ? current.nice - prev.nice : 0

        let total = Double(userDiff + sysDiff + idleDiff + niceDiff)
        guard total > 0 else {
            return CPUMetrics(usagePercent: 0, userPercent: 0, systemPercent: 0, coreCount: cores)
        }

        let userPct = (Double(userDiff + niceDiff) / total) * 100.0
        let sysPct = (Double(sysDiff) / total) * 100.0
        let totalPct = min(100.0, max(0.0, userPct + sysPct))

        return CPUMetrics(
            usagePercent: totalPct,
            userPercent: userPct,
            systemPercent: sysPct,
            coreCount: cores
        )
    }

    // MARK: - Memory via host_statistics64
    private func collectMemory() -> MemoryMetrics {
        let totalBytes = ProcessInfo.processInfo.physicalMemory
        var vmStats = vm_statistics64()
        var count = mach_msg_type_number_t(MemoryLayout<vm_statistics64_data_t>.stride / MemoryLayout<integer_t>.stride)

        let result = withUnsafeMutablePointer(to: &vmStats) { ptr in
            ptr.withMemoryRebound(to: integer_t.self, capacity: Int(count)) { intPtr in
                host_statistics64(mach_host_self(), HOST_VM_INFO64, intPtr, &count)
            }
        }

        guard result == KERN_SUCCESS else {
            return MemoryMetrics(usagePercent: 0, usedBytes: 0, totalBytes: totalBytes, freeBytes: totalBytes)
        }

        var pageSize: vm_size_t = 0
        host_page_size(mach_host_self(), &pageSize)
        let page = UInt64(pageSize)

        // Activity Monitor-style used memory: active + wired + compressed - purgeable (clamped)
        let internalPages = UInt64(vmStats.internal_page_count)
        let purgeablePages = UInt64(vmStats.purgeable_count)
        let wiredPages = UInt64(vmStats.wire_count)
        let compressedPages = UInt64(vmStats.compressor_page_count)

        let appPages = internalPages >= purgeablePages ? (internalPages - purgeablePages) : internalPages
        let usedBytes = min(totalBytes, (appPages + wiredPages + compressedPages) * page)
        let freeBytes = totalBytes >= usedBytes ? totalBytes - usedBytes : 0
        let pct = totalBytes > 0 ? (Double(usedBytes) / Double(totalBytes)) * 100.0 : 0.0

        return MemoryMetrics(
            usagePercent: min(100.0, max(0.0, pct)),
            usedBytes: usedBytes,
            totalBytes: totalBytes,
            freeBytes: freeBytes
        )
    }

    // MARK: - Disk via URL resourceValues
    private func collectDisk() -> DiskMetrics {
        let rootURL = URL(fileURLWithPath: "/")
        do {
            let values = try rootURL.resourceValues(forKeys: [
                .volumeTotalCapacityKey,
                .volumeAvailableCapacityForImportantUsageKey,
                .volumeAvailableCapacityKey
            ])

            let total = UInt64(max(0, values.volumeTotalCapacity ?? 0))
            let avail: UInt64
            if let important = values.volumeAvailableCapacityForImportantUsage, important >= 0 {
                avail = UInt64(important)
            } else {
                avail = UInt64(max(0, values.volumeAvailableCapacity ?? 0))
            }

            let used = total >= avail ? total - avail : 0
            let pct = total > 0 ? (Double(used) / Double(total)) * 100.0 : 0.0

            return DiskMetrics(
                usagePercent: min(100.0, max(0.0, pct)),
                usedBytes: used,
                totalBytes: max(1, total),
                availableBytes: avail,
                mountPath: "/"
            )
        } catch {
            return DiskMetrics(usagePercent: 0, usedBytes: 0, totalBytes: 1, availableBytes: 1, mountPath: "/")
        }
    }

    // MARK: - Network via getifaddrs
    private func readNetworkBytes() -> (rx: UInt64, tx: UInt64, primaryInterface: String) {
        var ifaddrPtr: UnsafeMutablePointer<ifaddrs>?
        guard getifaddrs(&ifaddrPtr) == 0, let firstAddr = ifaddrPtr else {
            return (0, 0, "en0")
        }
        defer { freeifaddrs(ifaddrPtr) }

        var totalRx: UInt64 = 0
        var totalTx: UInt64 = 0
        var bestInterface = "en0"
        var bestTraffic: UInt64 = 0

        var cursor: UnsafeMutablePointer<ifaddrs>? = firstAddr
        while let addr = cursor {
            defer { cursor = addr.pointee.ifa_next }

            guard let sa = addr.pointee.ifa_addr, sa.pointee.sa_family == UInt8(AF_LINK) else {
                continue
            }

            let flags = Int32(addr.pointee.ifa_flags)
            let isUp = (flags & IFF_UP) != 0
            let isRunning = (flags & IFF_RUNNING) != 0
            let isLoopback = (flags & IFF_LOOPBACK) != 0

            guard isUp && isRunning && !isLoopback else {
                continue
            }

            let name = String(cString: addr.pointee.ifa_name)
            // Focus on physical/primary network interfaces (en*, bridge*, utun* excluded from double counting)
            guard name.hasPrefix("en") || name.hasPrefix("pdp_ip") else {
                continue
            }

            if let data = addr.pointee.ifa_data {
                let netData = data.assumingMemoryBound(to: if_data.self).pointee
                let rx = UInt64(netData.ifi_ibytes)
                let tx = UInt64(netData.ifi_obytes)
                totalRx &+= rx
                totalTx &+= tx
                let combined = rx &+ tx
                if combined > bestTraffic {
                    bestTraffic = combined
                    bestInterface = name
                }
            }
        }

        return (totalRx, totalTx, bestInterface)
    }

    private func collectNetwork() -> NetworkMetrics {
        let now = Date()
        let current = readNetworkBytes()

        defer {
            prevNetSample = (current.rx, current.tx, now)
        }

        guard let prev = prevNetSample else {
            return NetworkMetrics(
                usagePercent: 0,
                downloadBytesPerSec: 0,
                uploadBytesPerSec: 0,
                totalBytesPerSec: 0,
                interfaceName: current.primaryInterface,
                scaleMbps: networkScaleMbps
            )
        }

        let elapsed = max(0.1, now.timeIntervalSince(prev.timestamp))
        let rxDiff = current.rx >= prev.rxBytes ? current.rx - prev.rxBytes : 0
        let txDiff = current.tx >= prev.txBytes ? current.tx - prev.txBytes : 0

        let downBps = Double(rxDiff) / elapsed
        let upBps = Double(txDiff) / elapsed
        let totalBps = downBps + upBps

        // Convert scaleMbps (megabits/sec) to bytes/sec: Mbps * 1_000_000 / 8
        let maxBytesPerSec = max(1.0, (networkScaleMbps * 1_000_000.0) / 8.0)
        let pct = min(100.0, max(0.0, (totalBps / maxBytesPerSec) * 100.0))

        return NetworkMetrics(
            usagePercent: pct,
            downloadBytesPerSec: downBps,
            uploadBytesPerSec: upBps,
            totalBytesPerSec: totalBps,
            interfaceName: current.primaryInterface,
            scaleMbps: networkScaleMbps
        )
    }
}

enum ByteFormatting {
    static func gigabytes(_ bytes: UInt64) -> String {
        let gb = Double(bytes) / 1_073_741_824.0
        if gb >= 1000 {
            return String(format: "%.2f TB", gb / 1024.0)
        }
        return String(format: "%.1f GB", gb)
    }

    static func speed(_ bytesPerSec: Double) -> String {
        if bytesPerSec >= 1_048_576.0 {
            return String(format: "%.1f MB/s", bytesPerSec / 1_048_576.0)
        } else if bytesPerSec >= 1024.0 {
            return String(format: "%.0f KB/s", bytesPerSec / 1024.0)
        } else {
            return String(format: "%.0f B/s", bytesPerSec)
        }
    }

    static func speedValueAndUnit(_ bytesPerSec: Double) -> (String, String) {
        if bytesPerSec >= 1_048_576.0 {
            return (String(format: "%.1f", bytesPerSec / 1_048_576.0), "MB/s")
        } else if bytesPerSec >= 1024.0 {
            return (String(format: "%.0f", bytesPerSec / 1024.0), "KB/s")
        } else {
            return (String(format: "%.0f", bytesPerSec), "B/s")
        }
    }
}
