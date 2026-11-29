import Foundation

// 前 10 名 APP（規格 5.4）：原始樣本與合併、排序的純函式。

public enum TopCategory: String, CaseIterable {
    case cpu, gpu, ram, disk, network, battery, thermal

    /// 明細列的 id；任何磁碟區列都對應全機磁碟排行。
    public init?(rowID: String) {
        if rowID.hasPrefix("volume:") {
            self = .disk
        } else {
            self.init(rawValue: rowID)
        }
    }

    var isEstimate: Bool { self == .battery || self == .thermal }
}

public struct AppIdentity: Equatable {
    public var key, name: String
    public init(key: String, name: String) {
        (self.key, self.name) = (key, name)
    }
}

/// 單一行程的累計值；startTime 用來分辨重複使用的 PID。
public struct RawProcess: Equatable {
    public var pid: Int32
    public var startTime: UInt64
    public var app: AppIdentity
    public var cpuNanos, footprintBytes, diskBytes: UInt64
    public init(pid: Int32, startTime: UInt64, app: AppIdentity,
                cpuNanos: UInt64, footprintBytes: UInt64, diskBytes: UInt64) {
        (self.pid, self.startTime, self.app) = (pid, startTime, app)
        (self.cpuNanos, self.footprintBytes, self.diskBytes) = (cpuNanos, footprintBytes, diskBytes)
    }
}

public struct ProcessList: Equatable {
    public var processes: [RawProcess]
    /// 因權限讀不到用量的行程數
    public var hiddenCount: Int
    /// 讀不到用量但查得到名稱的行程，供 GPU 與網路排行顯示名稱
    public var hiddenApps: [Int32: AppIdentity]
    public init(processes: [RawProcess], hiddenCount: Int, hiddenApps: [Int32: AppIdentity] = [:]) {
        (self.processes, self.hiddenCount, self.hiddenApps) = (processes, hiddenCount, hiddenApps)
    }
}

public struct RawTraffic: Equatable {
    public var name: String
    /// 接收加傳送的累計位元組
    public var bytes: UInt64
    public init(name: String, bytes: UInt64) {
        (self.name, self.bytes) = (name, bytes)
    }
}

/// 一次取樣；沒讀或讀不到的來源為 nil。
public struct TopSample {
    public var time: Date
    public var list: ProcessList?
    public var gpuNanos: [Int32: UInt64]?
    public var traffic: [Int32: RawTraffic]?
    public init(time: Date, list: ProcessList?, gpuNanos: [Int32: UInt64]?, traffic: [Int32: RawTraffic]?) {
        (self.time, self.list, self.gpuNanos, self.traffic) = (time, list, gpuNanos, traffic)
    }
}

public enum TopRanking {
    private static let limit = 10
    private static let cpuWeight = 0.8, diskWeight = 0.2
    /// 推估分數中，磁碟活動達此速率算滿分
    private static let fullDiskRate = 100_000_000.0

    private struct Entry {
        let pid: Int32
        let app: AppIdentity
        let value: Double
        /// CPU 百分比與每秒磁碟位元組，供推估分數在合併後重算
        var cpu = 0.0, disk = 0.0
    }

    /// 電池與發熱的推估分數，0–100。
    private static func score(cpu: Double, disk: Double) -> Double {
        cpuWeight * min(100, cpu) + diskWeight * min(100, disk / fullDiskRate * 100)
    }

    /// - Returns: 缺少需要的資料（來源讀不到，或速率類沒有前次樣本）時回傳 nil。
    public static func rank(_ category: TopCategory, previous: TopSample?, current: TopSample,
                            coreCount: Int, totalMemory: UInt64) -> TopAppsResult? {
        let elapsed = previous.map { current.time.timeIntervalSince($0.time) } ?? 0
        let entries: [Entry]
        switch category {
        case .ram:
            guard let list = current.list else { return nil }
            entries = list.processes.map { Entry(pid: $0.pid, app: $0.app, value: Double($0.footprintBytes)) }
        case .cpu, .disk, .battery, .thermal:
            guard elapsed > 0, let before = previous?.list, let list = current.list else { return nil }
            let old = Dictionary(before.processes.map { ($0.pid, $0) }, uniquingKeysWith: { a, _ in a })
            let capacity = elapsed * 1_000_000_000 * Double(max(1, coreCount))
            entries = list.processes.compactMap { now in
                guard let then = old[now.pid], then.startTime == now.startTime else { return nil }
                let cpu = delta(then.cpuNanos, now.cpuNanos) / capacity * 100
                let disk = delta(then.diskBytes, now.diskBytes) / elapsed
                let value: Double
                switch category {
                case .cpu: value = cpu
                case .disk: value = disk
                default: value = score(cpu: cpu, disk: disk)
                }
                return Entry(pid: now.pid, app: now.app, value: value, cpu: cpu, disk: disk)
            }
        case .gpu:
            guard elapsed > 0, let before = previous?.gpuNanos, let now = current.gpuNanos else { return nil }
            let apps = identities(current.list)
            entries = now.compactMap { pid, nanos in
                guard let then = before[pid] else { return nil }
                let name = "PID \(pid)"
                return Entry(pid: pid, app: apps[pid] ?? AppIdentity(key: name, name: name),
                             value: delta(then, nanos) / (elapsed * 1_000_000_000) * 100)
            }
        case .network:
            guard elapsed > 0, let before = previous?.traffic, let now = current.traffic else { return nil }
            let apps = identities(current.list)
            entries = now.compactMap { pid, traffic in
                guard let then = before[pid], then.name == traffic.name else { return nil }
                return Entry(pid: pid, app: apps[pid] ?? AppIdentity(key: traffic.name, name: traffic.name),
                             value: delta(then.bytes, traffic.bytes) / elapsed)
            }
        }
        return TopAppsResult(category: category.rawValue, isEstimate: category.isEstimate,
                             note: note(category, hidden: current.list?.hiddenCount ?? 0),
                             apps: top(entries, category: category, totalMemory: totalMemory))
    }

    private static func delta(_ before: UInt64, _ after: UInt64) -> Double {
        after >= before ? Double(after - before) : 0
    }

    private static func identities(_ list: ProcessList?) -> [Int32: AppIdentity] {
        Dictionary((list?.processes ?? []).map { ($0.pid, $0.app) }, uniquingKeysWith: { a, _ in a })
            .merging(list?.hiddenApps ?? [:]) { a, _ in a }
    }

    private static func top(_ entries: [Entry], category: TopCategory, totalMemory: UInt64) -> [TopApp] {
        let total = entries.reduce(0) { $0 + $1.value }
        return Dictionary(grouping: entries, by: \.app.key).values
            .compactMap { group -> TopApp? in
                // 推估分數有上限，必須先加總 CPU 與磁碟再套公式
                let value = category == .battery || category == .thermal
                    ? score(cpu: group.reduce(0) { $0 + $1.cpu }, disk: group.reduce(0) { $0 + $1.disk })
                    : group.reduce(0) { $0 + $1.value }
                guard value > 0, let main = group.max(by: { $0.value < $1.value }) else { return nil }
                let unit: String
                let whole: Double
                switch category {
                case .cpu, .gpu: (unit, whole) = ("%", 100)
                case .ram: (unit, whole) = ("bytes", Double(totalMemory))
                case .disk, .network: (unit, whole) = ("B/s", total)
                case .battery, .thermal: (unit, whole) = ("score", 100)
                }
                return TopApp(name: main.app.name, pid: main.pid, value: value, unit: unit,
                              share: whole > 0 ? min(1, value / whole) : 0)
            }
            .sorted { $0.value != $1.value ? $0.value > $1.value : $0.name < $1.name }
            .prefix(limit)
            .map { $0 }
    }

    private static func note(_ category: TopCategory, hidden: Int) -> String? {
        var parts: [String] = []
        if category == .cpu { parts.append("占整台電腦的百分比") }
        if category == .disk { parts.append("全機磁碟讀寫，不分磁碟區") }
        if category.isEstimate { parts.append("依 CPU 與磁碟活躍度推估") }
        // GPU 與網路的來源看得到所有行程
        if hidden > 0, category != .gpu, category != .network { parts.append("\(hidden) 個行程因權限無法讀取") }
        return parts.isEmpty ? nil : parts.joined(separator: "；")
    }
}
