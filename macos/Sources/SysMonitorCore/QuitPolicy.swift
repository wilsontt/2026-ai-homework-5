import Foundation

public enum QuitDecision: Equatable {
    case terminate, ask, ignore
}

public enum QuitPolicy {
    /// 系統發起（登出、關機）一律放行；使用者發起則詢問，對話框已開啟時忽略重複要求（規格 5.5）。
    public static func decide(isSystemInitiated: Bool, dialogOpen: Bool) -> QuitDecision {
        if isSystemInitiated { return .terminate }
        return dialogOpen ? .ignore : .ask
    }
}

/// 記錄系統關機通知；逾時失效，避免取消關機後永遠不再詢問。
public struct PowerOffMarker {
    private static let lifetime: TimeInterval = 60
    private var markedAt: Date?

    public init() {}

    public mutating func mark(at time: Date) { markedAt = time }

    public func isActive(at time: Date) -> Bool {
        markedAt.map { time.timeIntervalSince($0) < Self.lifetime } ?? false
    }
}

public enum InstancePolicy {
    /// 只有較晚啟動（PID 較大）者退出，避免同時啟動時兩個都結束。
    public static func shouldExit(ownPID: Int32, runningPIDs: [Int32]) -> Bool {
        runningPIDs.contains { $0 < ownPID }
    }
}
