import Foundation

public enum SamplingPolicy {
    private static let closedInterval: TimeInterval = 2

    /// 明細關閉時固定每 2 秒、只取圖示資料；開啟時依使用者設定。
    public static func plan(detailOpen: Bool, userInterval: Double) -> (interval: TimeInterval, scope: SamplingScope) {
        guard detailOpen else { return (closedInterval, .iconOnly) }
        let valid = SettingsStore.intervals.contains(userInterval)
        return (valid ? userInterval : SettingsStore.defaultInterval, .full)
    }
}

/// 使用者偏好；讀到不在選項內的值一律回到預設。
public final class SettingsStore {
    public static let intervals: [Double] = [0.5, 1, 2, 5]
    public static let scales: [Double] = [100, 1000]
    static let defaultInterval: Double = 1
    static let defaultScale: Double = 100

    private let defaults: UserDefaults

    public init(defaults: UserDefaults = .standard) {
        self.defaults = defaults
    }

    public var refreshInterval: Double {
        get { value("refreshInterval", allowed: Self.intervals, fallback: Self.defaultInterval) }
        set { defaults.set(newValue, forKey: "refreshInterval") }
    }

    public var networkScaleMbps: Double {
        get { value("networkScaleMbps", allowed: Self.scales, fallback: Self.defaultScale) }
        set { defaults.set(newValue, forKey: "networkScaleMbps") }
    }

    /// 明細視窗是否置頂，預設否。
    public var isPinned: Bool {
        get { defaults.object(forKey: "detailWindowPinned") as? Bool ?? false }
        set { defaults.set(newValue, forKey: "detailWindowPinned") }
    }

    private func value(_ key: String, allowed: [Double], fallback: Double) -> Double {
        guard let stored = defaults.object(forKey: key) as? Double, allowed.contains(stored) else { return fallback }
        return stored
    }
}
