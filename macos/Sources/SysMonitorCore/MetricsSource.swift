/// 單一邏輯核心的累計 tick（32 位元，會溢位繞回）。
public struct CPUTicks: Equatable {
    public var user, system, idle, nice: UInt32
    public init(user: UInt32, system: UInt32, idle: UInt32, nice: UInt32) {
        (self.user, self.system, self.idle, self.nice) = (user, system, idle, nice)
    }
}

public struct MemoryPages: Equatable {
    public var internalPages, purgeable, wired, compressed, pageSize, totalBytes: UInt64
    public init(internalPages: UInt64, purgeable: UInt64, wired: UInt64, compressed: UInt64,
                pageSize: UInt64, totalBytes: UInt64) {
        (self.internalPages, self.purgeable, self.wired) = (internalPages, purgeable, wired)
        (self.compressed, self.pageSize, self.totalBytes) = (compressed, pageSize, totalBytes)
    }
}

/// 單一網路介面的累計位元組數。
public struct InterfaceCounter: Equatable {
    public var name: String
    public var received, sent: UInt64
    public init(name: String, received: UInt64, sent: UInt64) {
        (self.name, self.received, self.sent) = (name, received, sent)
    }
}

public struct RawVolume: Equatable {
    public var name, mountPath: String
    public var isLocal: Bool
    public var totalBytes, importantAvailableBytes, basicAvailableBytes: Int64?
    public init(name: String, mountPath: String, isLocal: Bool, totalBytes: Int64?,
                importantAvailableBytes: Int64?, basicAvailableBytes: Int64?) {
        (self.name, self.mountPath, self.isLocal, self.totalBytes) = (name, mountPath, isLocal, totalBytes)
        (self.importantAvailableBytes, self.basicAvailableBytes) = (importantAvailableBytes, basicAvailableBytes)
    }
}

/// 系統原始資料來源；讀取失敗回傳 nil（磁碟區回傳空陣列）。
public protocol MetricsSource {
    func cpuTicks() -> [CPUTicks]?
    func memoryPages() -> MemoryPages?
    /// 依邏輯核心編號的類型（"performance"、"efficiency"、不明為 nil）；讀不到回傳空陣列
    func coreKinds() -> [String?]
    func interfaceCounters() -> [InterfaceCounter]?
    func volumes() -> [RawVolume]
    func gpus() -> [RawGPU]
    /// 各行程累計 GPU 時間（奈秒）；硬體不提供時回傳 nil
    func gpuTimes() -> [Int32: UInt64]?
    func battery() -> RawBattery?
    func thermal() -> RawThermal?
    /// `pmset -g` 的輸出
    func pmsetOutput() -> String?
    func lowPowerModeEnabled() -> Bool
}
