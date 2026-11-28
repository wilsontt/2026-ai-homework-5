import Foundation

/// 排行畫面的文字。
public enum TopAppsText {
    public static let gpuPerCoreNote = "系統不提供 GPU 逐核使用量"

    /// 視窗上方標題；開啟排行時附上所點項目的名稱。
    public static func windowTitle(item: String?) -> String {
        item.map { "系統資源監控 · \($0)" } ?? "系統資源監控"
    }

    public static func gpuSummary(_ info: GPUInfo) -> String {
        let usage = "整體 \(CoreGroups.text(info.usagePercent))"
        return info.coreCount.map { "\(usage) · \($0) 核心" } ?? usage
    }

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
