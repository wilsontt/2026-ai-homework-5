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

/// 同一支程式的一個執行個體。
public struct AppInstance: Equatable {
    public var pid: Int32
    public var launchDate: Date?
    public init(pid: Int32, launchDate: Date?) {
        (self.pid, self.launchDate) = (pid, launchDate)
    }
}

public enum InstancePolicy {
    /// 只有較晚啟動者退出，避免同時啟動時兩個都結束。
    /// 啟動時間相同或缺少時以 PID 較大者退出（PID 會繞回，不能單獨用來判斷先後）。
    public static func shouldExit(own: AppInstance, running: [AppInstance]) -> Bool {
        running.contains { other in
            guard other.pid != own.pid else { return false }
            if let mine = own.launchDate, let theirs = other.launchDate, mine != theirs { return theirs < mine }
            return other.pid < own.pid
        }
    }
}
