import Foundation

/// 排行畫面的文字。
public enum TopAppsText {
    public static func title(_ category: TopCategory) -> String {
        switch category {
        case .cpu: return "CPU 前 10 名"
        case .gpu: return "GPU 前 10 名"
        case .ram: return "RAM 前 10 名"
        case .disk: return "磁碟讀寫前 10 名"
        case .network: return "網路前 10 名"
        case .battery: return "耗電前 10 名"
        case .thermal: return "發熱前 10 名"
        }
    }

    public static func value(_ value: Double, unit: String) -> String {
        guard value.isFinite else { return DetailRows.unavailableText }
        switch unit {
        case "bytes": return Formatting.memory(UInt64(max(0, min(value, 1e18))))
        case "B/s": return Formatting.speed(value)
        case "score": return String(format: "%.0f 分", value)
        default: return String(format: "%.1f%%", value)
        }
    }
}
