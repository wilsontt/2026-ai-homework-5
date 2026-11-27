import Foundation

/// 明細視窗的一列（規格 5.2）。
public struct DetailRow: Identifiable, Equatable {
    public let id: String
    public let title: String
    /// 色條用；nil 表示讀不到
    public let percent: Double?
    public let value: String
    public let details: [String]
}

public enum DetailRows {
    public static let unavailableText = "無法讀取"

    public static func build(from snapshot: Snapshot) -> [DetailRow] {
        [cpu(snapshot.cpu), memory(snapshot.memory)]
            + snapshot.volumes.map(volume)
            + [network(snapshot.network)]
    }

    private static func cpu(_ info: CPUInfo) -> DetailRow {
        DetailRow(id: "cpu", title: "CPU", percent: info.usagePercent,
                  value: percentText(info.usagePercent),
                  details: [
                      info.userPercent.map { String(format: "User %.1f%%", $0) } ?? unavailableText,
                      info.systemPercent.map { String(format: "System %.1f%%", $0) } ?? unavailableText,
                      "\(info.coreCount) 核心",
                  ])
    }

    private static func memory(_ info: MemoryInfo) -> DetailRow {
        DetailRow(id: "ram", title: "RAM", percent: info.usagePercent,
                  value: percentText(info.usagePercent),
                  details: [
                      info.usedBytes.map { "已用 \(Formatting.memory($0))" } ?? unavailableText,
                      "總量 \(Formatting.memory(info.totalBytes))",
                  ])
    }

    private static func volume(_ info: VolumeInfo) -> DetailRow {
        DetailRow(id: "volume:\(info.mountPath)", title: info.name, percent: info.usagePercent,
                  value: percentText(info.usagePercent),
                  details: [
                      "已用 \(Formatting.storage(info.usedBytes))",
                      "可用 \(Formatting.storage(info.freeBytes))",
                      "總量 \(Formatting.storage(info.totalBytes))",
                  ])
    }

    private static func network(_ info: NetworkInfo) -> DetailRow {
        var total: Double?
        if let down = info.downloadBytesPerSec, let up = info.uploadBytesPerSec { total = down + up }
        let scale = info.scaleMbps >= 1000
            ? String(format: "%.0f Gbps", info.scaleMbps / 1000)
            : String(format: "%.0f Mbps", info.scaleMbps)
        return DetailRow(id: "network", title: "網路", percent: info.usagePercent,
                         value: total.map(Formatting.speed) ?? unavailableText,
                         details: [
                             info.downloadBytesPerSec.map { "↓ \(Formatting.speed($0))" } ?? unavailableText,
                             info.uploadBytesPerSec.map { "↑ \(Formatting.speed($0))" } ?? unavailableText,
                             "\(info.interfaceName ?? unavailableText) · 基準 \(scale)",
                         ])
    }

    private static func percentText(_ percent: Double?) -> String {
        percent.map { String(format: "%.0f%%", $0) } ?? unavailableText
    }
}

public enum StatusText {
    /// 選單列文字（只放 CPU，避免佔寬）。
    public static func title(cpuPercent: Double?) -> String {
        cpuPercent.map { String(format: "CPU %.0f%%", $0) } ?? "CPU --"
    }
}

/// 選單列外觀；相等代表不需重繪。
public struct StatusAppearance: Equatable {
    public let title: String
    public let litCount: Int

    public init(cpuPercent: Double?) {
        title = StatusText.title(cpuPercent: cpuPercent)
        litCount = Hourglass.litCount(cpuPercent)
    }
}
