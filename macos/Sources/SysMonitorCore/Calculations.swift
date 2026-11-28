import Foundation

/// 由原始計數推導指標的純函式。
public enum Calculations {
    /// 傳送超過此量卻從未收到任何位元組，視為接收計數失效
    private static let deadReceiveThreshold: UInt64 = 1_000_000

    /// 兩次取樣的 CPU 使用率；核心數不同或沒有任何差值時回傳 nil。
    public static func cpuUsage(previous: [CPUTicks], current: [CPUTicks])
        -> (usage: Double, user: Double, system: Double)? {
        guard !current.isEmpty, previous.count == current.count else { return nil }
        var user: UInt64 = 0, system: UInt64 = 0, idle: UInt64 = 0
        for (old, new) in zip(previous, current) {
            // &- 讓 32 位元計數器繞回時仍得到正確差值
            user += UInt64(new.user &- old.user) + UInt64(new.nice &- old.nice)
            system += UInt64(new.system &- old.system)
            idle += UInt64(new.idle &- old.idle)
        }
        let total = Double(user + system + idle)
        guard total > 0 else { return nil }
        let userPercent = Double(user) / total * 100
        let systemPercent = Double(system) / total * 100
        return (min(100, userPercent + systemPercent), userPercent, systemPercent)
    }

    /// 各邏輯核心的使用率；長度同 current，核心數不同或該核心沒有差值為 nil。
    public static func coreUsages(previous: [CPUTicks], current: [CPUTicks]) -> [Double?] {
        guard previous.count == current.count else { return current.map { _ in nil } }
        return zip(previous, current).map { old, new in cpuUsage(previous: [old], current: [new])?.usage }
    }

    /// 與「活動監視器」相近的已用記憶體：App 記憶體 + wired + 壓縮。
    public static func memory(_ pages: MemoryPages) -> MemoryInfo {
        guard pages.totalBytes > 0 else {
            return MemoryInfo(usagePercent: nil, usedBytes: nil, totalBytes: 0)
        }
        let app = pages.internalPages >= pages.purgeable ? pages.internalPages - pages.purgeable : 0
        let used = min(pages.totalBytes, (app + pages.wired + pages.compressed) * pages.pageSize)
        return MemoryInfo(usagePercent: Double(used) / Double(pages.totalBytes) * 100,
                          usedBytes: used, totalBytes: pages.totalBytes)
    }

    /// 只比對前後都存在的介面（完全沒有則回傳 nil）；計數器倒退的方向記 0。interfaceName 為流量差值最大者。
    /// 任一介面的接收計數失效時 down 為 nil（合計不完整，不以 0 代替）。
    public static func networkRate(previous: [InterfaceCounter], current: [InterfaceCounter], elapsed: TimeInterval)
        -> (down: Double?, up: Double, interfaceName: String)? {
        guard elapsed > 0 else { return nil }
        let old = Dictionary(previous.map { ($0.name, $0) }, uniquingKeysWith: { a, _ in a })
        var down: UInt64 = 0, up: UInt64 = 0
        let comparable = current.filter { old[$0.name] != nil }
        guard let first = comparable.first else { return nil }
        var busiest = (name: first.name, bytes: UInt64(0))
        for now in comparable {
            guard let before = old[now.name] else { continue }
            let received = now.received >= before.received ? now.received - before.received : 0
            let sent = now.sent >= before.sent ? now.sent - before.sent : 0
            down += received
            up += sent
            if received + sent > busiest.bytes { busiest = (now.name, received + sent) }
        }
        let receiveDead = comparable.contains { $0.received == 0 && $0.sent >= deadReceiveThreshold }
        return (receiveDead ? nil : Double(down) / elapsed, Double(up) / elapsed, busiest.name)
    }

    public static func bandwidthPercent(bytesPerSec: Double, scaleMbps: Double) -> Double {
        let capacity = scaleMbps * 1_000_000 / 8
        guard capacity > 0 else { return 0 }
        return min(100, max(0, bytesPerSec / capacity * 100))
    }

    /// 不列出的磁碟區（網路磁碟、系統卷宗、容量不明）回傳 nil。
    public static func volume(_ raw: RawVolume) -> VolumeInfo? {
        guard raw.isLocal, !raw.mountPath.hasPrefix("/System/Volumes"),
              let total = raw.totalBytes, total > 0 else { return nil }
        // 外接非 APFS 磁碟的「重要用途可用容量」會回報 0，需退回一般可用容量
        let available: Int64
        if let important = raw.importantAvailableBytes, important > 0 {
            available = important
        } else if let basic = raw.basicAvailableBytes, basic >= 0 {
            available = basic
        } else {
            return nil
        }
        let free = min(available, total)
        let used = total - free
        return VolumeInfo(name: raw.name, mountPath: raw.mountPath,
                          usagePercent: Double(used) / Double(total) * 100,
                          usedBytes: UInt64(used), freeBytes: UInt64(free), totalBytes: UInt64(total))
    }
}
