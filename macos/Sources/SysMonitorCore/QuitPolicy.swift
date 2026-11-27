public enum QuitPolicy {
    /// 登出、關機等系統發起的結束不詢問（規格 5.5）。
    public static func shouldAsk(isSystemInitiated: Bool) -> Bool {
        !isSystemInitiated
    }
}
