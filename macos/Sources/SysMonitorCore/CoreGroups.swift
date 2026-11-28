/// 各核心環形圖的分組（每核心設計 §2）。
public struct CoreGroup: Identifiable, Equatable {
    public struct Core: Identifiable, Equatable {
        /// 從 1 起的核心編號
        public let number: Int
        public let percent: Double?
        public var id: Int { number }
    }

    public let title: String
    public let averagePercent: Double?
    public let cores: [Core]
    public var id: String { title }
}

public enum CoreGroups {
    private static let kinds = [("performance", "效能核心（P）"), ("efficiency", "節能核心（E）")]

    /// 每個核心的類型都認得時依類型分組，否則全部放在一組。
    public static func build(_ cores: [CoreInfo]) -> [CoreGroup] {
        let numbered = cores.enumerated().map { (number: $0.offset + 1, info: $0.element) }
        let allKnown = numbered.allSatisfy { core in kinds.contains { $0.0 == core.info.kind } }
        guard allKnown else { return [group("核心", numbered)] }
        return kinds.compactMap { kind, title in
            let members = numbered.filter { $0.info.kind == kind }
            return members.isEmpty ? nil : group(title, members)
        }
    }

    public static func label(number: Int, percent: Double?) -> String {
        "核心 \(number)：\(text(percent))"
    }

    public static func text(_ percent: Double?) -> String {
        percent.map { "\(Int($0.rounded()))%" } ?? DetailRows.unavailableText
    }

    private static func group(_ title: String, _ members: [(number: Int, info: CoreInfo)]) -> CoreGroup {
        let readings = members.compactMap(\.info.usagePercent)
        return CoreGroup(
            title: title,
            averagePercent: readings.isEmpty ? nil : readings.reduce(0, +) / Double(readings.count),
            cores: members.map { CoreGroup.Core(number: $0.number, percent: $0.info.usagePercent) })
    }
}
