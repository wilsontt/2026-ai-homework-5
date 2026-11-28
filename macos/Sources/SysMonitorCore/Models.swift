import Foundation

// 兩平台共用的資料模型（規格 5.3）。讀不到的欄位為 nil，JSON 固定輸出 null。

/// 讓 Optional 欄位在 JSON 中固定保留鍵名（合成的編碼會省略 nil）。
@propertyWrapper
public struct NullEncoded<Value: Codable & Equatable>: Codable, Equatable {
    public var wrappedValue: Value?
    public init(wrappedValue: Value?) { self.wrappedValue = wrappedValue }
    public init(from decoder: Decoder) throws {
        let c = try decoder.singleValueContainer()
        wrappedValue = c.decodeNil() ? nil : try c.decode(Value.self)
    }
    public func encode(to encoder: Encoder) throws {
        var c = encoder.singleValueContainer()
        if let wrappedValue { try c.encode(wrappedValue) } else { try c.encodeNil() }
    }
}

public struct Snapshot: Codable, Equatable {
    public var timestamp: Date
    public var cpu: CPUInfo
    public var gpu: GPUInfo
    public var memory: MemoryInfo
    public var volumes: [VolumeInfo]
    public var network: NetworkInfo
    public var battery: BatteryInfo
    public var thermal: ThermalInfo

    public init(timestamp: Date, cpu: CPUInfo, gpu: GPUInfo, memory: MemoryInfo, volumes: [VolumeInfo], network: NetworkInfo, battery: BatteryInfo, thermal: ThermalInfo) {
        self.timestamp = timestamp
        self.cpu = cpu
        self.gpu = gpu
        self.memory = memory
        self.volumes = volumes
        self.network = network
        self.battery = battery
        self.thermal = thermal
    }
}

public struct CPUInfo: Codable, Equatable {
    @NullEncoded public var usagePercent: Double?
    @NullEncoded public var userPercent: Double?
    @NullEncoded public var systemPercent: Double?
    public var coreCount: Int
    /// 依邏輯核心編號排列；明細關閉時為空
    public var cores: [CoreInfo]

    public init(usagePercent: Double?, userPercent: Double?, systemPercent: Double?, coreCount: Int,
                cores: [CoreInfo] = []) {
        _usagePercent = NullEncoded(wrappedValue: usagePercent)
        _userPercent = NullEncoded(wrappedValue: userPercent)
        _systemPercent = NullEncoded(wrappedValue: systemPercent)
        self.coreCount = coreCount
        self.cores = cores
    }
}

public struct CoreInfo: Codable, Equatable {
    @NullEncoded public var usagePercent: Double?
    /// "performance"、"efficiency"；不明為 nil
    @NullEncoded public var kind: String?

    public init(usagePercent: Double?, kind: String?) {
        _usagePercent = NullEncoded(wrappedValue: usagePercent)
        _kind = NullEncoded(wrappedValue: kind)
    }
}

public struct GPUInfo: Codable, Equatable {
    @NullEncoded public var name: String?
    @NullEncoded public var usagePercent: Double?

    @NullEncoded public var coreCount: Int?

    public init(name: String?, usagePercent: Double?, coreCount: Int? = nil) {
        _name = NullEncoded(wrappedValue: name)
        _usagePercent = NullEncoded(wrappedValue: usagePercent)
        _coreCount = NullEncoded(wrappedValue: coreCount)
    }
}

public struct MemoryInfo: Codable, Equatable {
    @NullEncoded public var usagePercent: Double?
    @NullEncoded public var usedBytes: UInt64?
    public var totalBytes: UInt64

    public init(usagePercent: Double?, usedBytes: UInt64?, totalBytes: UInt64) {
        _usagePercent = NullEncoded(wrappedValue: usagePercent)
        _usedBytes = NullEncoded(wrappedValue: usedBytes)
        self.totalBytes = totalBytes
    }
}

public struct VolumeInfo: Codable, Equatable {
    public var name: String
    public var mountPath: String
    public var usagePercent: Double
    public var usedBytes: UInt64
    public var freeBytes: UInt64
    public var totalBytes: UInt64

    public init(name: String, mountPath: String, usagePercent: Double, usedBytes: UInt64, freeBytes: UInt64, totalBytes: UInt64) {
        self.name = name
        self.mountPath = mountPath
        self.usagePercent = usagePercent
        self.usedBytes = usedBytes
        self.freeBytes = freeBytes
        self.totalBytes = totalBytes
    }
}

public struct NetworkInfo: Codable, Equatable {
    @NullEncoded public var interfaceName: String?
    @NullEncoded public var downloadBytesPerSec: Double?
    @NullEncoded public var uploadBytesPerSec: Double?
    @NullEncoded public var usagePercent: Double?
    public var scaleMbps: Double
    /// 下載值由各行程流量加總推估（介面接收計數失效時）
    public var isDownloadEstimated = false

    public init(interfaceName: String?, downloadBytesPerSec: Double?, uploadBytesPerSec: Double?, usagePercent: Double?, scaleMbps: Double) {
        _interfaceName = NullEncoded(wrappedValue: interfaceName)
        _downloadBytesPerSec = NullEncoded(wrappedValue: downloadBytesPerSec)
        _uploadBytesPerSec = NullEncoded(wrappedValue: uploadBytesPerSec)
        _usagePercent = NullEncoded(wrappedValue: usagePercent)
        self.scaleMbps = scaleMbps
    }
}

public struct BatteryInfo: Codable, Equatable {
    @NullEncoded public var present: Bool?
    @NullEncoded public var chargePercent: Double?
    @NullEncoded public var healthPercent: Double?
    @NullEncoded public var cycleCount: Int?
    @NullEncoded public var powerMode: String?
    @NullEncoded public var powerSource: String?

    public init(present: Bool?, chargePercent: Double?, healthPercent: Double?, cycleCount: Int?, powerMode: String?, powerSource: String?) {
        _present = NullEncoded(wrappedValue: present)
        _chargePercent = NullEncoded(wrappedValue: chargePercent)
        _healthPercent = NullEncoded(wrappedValue: healthPercent)
        _cycleCount = NullEncoded(wrappedValue: cycleCount)
        _powerMode = NullEncoded(wrappedValue: powerMode)
        _powerSource = NullEncoded(wrappedValue: powerSource)
    }
}

public struct ThermalInfo: Codable, Equatable {
    @NullEncoded public var cpuCelsius: Double?
    @NullEncoded public var gpuCelsius: Double?
    @NullEncoded public var diskCelsius: Double?
    @NullEncoded public var fans: [FanInfo]?
    @NullEncoded public var hasFan: Bool?

    public init(cpuCelsius: Double?, gpuCelsius: Double?, diskCelsius: Double?, fans: [FanInfo]?, hasFan: Bool?) {
        _cpuCelsius = NullEncoded(wrappedValue: cpuCelsius)
        _gpuCelsius = NullEncoded(wrappedValue: gpuCelsius)
        _diskCelsius = NullEncoded(wrappedValue: diskCelsius)
        _fans = NullEncoded(wrappedValue: fans)
        _hasFan = NullEncoded(wrappedValue: hasFan)
    }
}

public struct FanInfo: Codable, Equatable {
    public var rpm: Double

    public init(rpm: Double) {
        self.rpm = rpm
    }
}

public struct TopAppsResult: Codable, Equatable {
    public var category: String
    public var isEstimate: Bool
    @NullEncoded public var note: String?
    public var apps: [TopApp]

    public init(category: String, isEstimate: Bool, note: String?, apps: [TopApp]) {
        self.category = category
        self.isEstimate = isEstimate
        _note = NullEncoded(wrappedValue: note)
        self.apps = apps
    }
}

public struct TopApp: Codable, Equatable {
    public var name: String
    public var pid: Int32
    public var value: Double
    public var unit: String
    public var share: Double

    public init(name: String, pid: Int32, value: Double, unit: String, share: Double) {
        self.name = name
        self.pid = pid
        self.value = value
        self.unit = unit
        self.share = share
    }
}

public struct DumpReport: Codable, Equatable {
    public var snapshot: Snapshot
    public var topApps: [TopAppsResult]

    public init(snapshot: Snapshot, topApps: [TopAppsResult]) {
        self.snapshot = snapshot
        self.topApps = topApps
    }
}

extension GPUInfo {
    public static let unavailable = GPUInfo(name: nil, usagePercent: nil)
}

extension BatteryInfo {
    public static let unavailable = BatteryInfo(
        present: nil, chargePercent: nil, healthPercent: nil, cycleCount: nil, powerMode: nil, powerSource: nil)
}

extension ThermalInfo {
    public static let unavailable = ThermalInfo(
        cpuCelsius: nil, gpuCelsius: nil, diskCelsius: nil, fans: nil, hasFan: nil)
}

extension DumpReport {
    public func jsonString() throws -> String {
        let encoder = JSONEncoder()
        encoder.dateEncodingStrategy = .iso8601
        encoder.outputFormatting = [.prettyPrinted, .sortedKeys]
        return String(decoding: try encoder.encode(self), as: UTF8.self)
    }
}
