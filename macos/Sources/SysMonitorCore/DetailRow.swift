import Foundation

/// 明細視窗的一列（規格 5.2）。
public struct DetailRow: Identifiable, Equatable {
    public let id: String
    public let title: String
    /// 色條用；nil 表示讀不到
    public let percent: Double?
    public let value: String
    public let details: [String]
    /// 數值含推估成分，畫面需標示
    public var isEstimate = false
}

public enum DetailRows {
    public static let unavailableText = "無法讀取"

    public static func build(from snapshot: Snapshot) -> [DetailRow] {
        [cpu(snapshot.cpu), gpu(snapshot.gpu), memory(snapshot.memory)]
            + snapshot.volumes.map(volume)
            + [network(snapshot.network), battery(snapshot.battery), thermal(snapshot.thermal)]
    }

    private static func gpu(_ info: GPUInfo) -> DetailRow {
        DetailRow(id: "gpu", title: "GPU", percent: info.usagePercent,
                  value: percentText(info.usagePercent),
                  details: [info.name ?? unavailableText] + (info.coreCount.map { ["\($0) 核心"] } ?? []))
    }

    /// 色條代表已消耗電量，電量越低越紅；大字仍顯示剩餘電量。
    private static func battery(_ info: BatteryInfo) -> DetailRow {
        func row(_ percent: Double?, _ value: String, _ details: [String]) -> DetailRow {
            DetailRow(id: "battery", title: "電池", percent: percent, value: value, details: details)
        }
        guard let present = info.present else { return row(nil, unavailableText, []) }
        guard present else { return row(nil, "此裝置無電池", []) }
        let mode = ["automatic": "自動", "low": "低耗電", "high": "高耗電"][info.powerMode ?? ""]
        let source = ["battery": "使用電池", "ac": "電源供應器", "acCharging": "充電中"][info.powerSource ?? ""]
        return row(info.chargePercent.map { 100 - $0 }, percentText(info.chargePercent), [
            "健康度 \(percentText(info.healthPercent))",
            info.cycleCount.map { "循環 \($0) 次" } ?? "循環 \(unavailableText)",
            "\(mode ?? "模式\(unavailableText)") · \(source ?? "供電\(unavailableText)")",
        ])
    }

    /// 大字與色條取三個溫度中最高者；30°C 為 0、100°C 為 100。
    private static func thermal(_ info: ThermalInfo) -> DetailRow {
        let highest = [info.cpuCelsius, info.gpuCelsius, info.diskCelsius].compactMap { $0 }.max()
        func short(_ celsius: Double?) -> String { celsius.map(temperatureText) ?? "--" }
        let fan: String
        if info.hasFan == false {
            fan = "無風扇"
        } else if let fans = info.fans, !fans.isEmpty {
            fan = "風扇 " + fans.map { String(format: "%.0f", $0.rpm) }.joined(separator: "／") + " RPM"
        } else {
            fan = "風扇 \(unavailableText)"
        }
        return DetailRow(id: "thermal", title: "溫度與風扇",
                         percent: highest.map { min(100, max(0, ($0 - 30) / 70 * 100)) },
                         value: highest.map(temperatureText) ?? unavailableText,
                         details: [
                             "CPU \(info.cpuCelsius.map(temperatureText) ?? unavailableText)",
                             "GPU \(short(info.gpuCelsius)) · 硬碟 \(short(info.diskCelsius))",
                             fan,
                         ])
    }

    private static func temperatureText(_ celsius: Double) -> String {
        String(format: "%.0f°C", celsius)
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
        let estimated = info.isDownloadEstimated
        return DetailRow(id: "network", title: "網路", percent: info.usagePercent,
                         value: total.map(Formatting.speed) ?? unavailableText,
                         details: [
                             info.downloadBytesPerSec.map { "↓ \(Formatting.speed($0))" + (estimated ? "（推估）" : "") }
                                 // 只有下載讀不到時要看得出是哪一個方向
                                 ?? (info.uploadBytesPerSec == nil ? unavailableText : "↓ \(unavailableText)"),
                             info.uploadBytesPerSec.map { "↑ \(Formatting.speed($0))" } ?? unavailableText,
                             "\(info.interfaceName ?? unavailableText) · 基準 \(scale)",
                         ],
                         isEstimate: estimated)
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
