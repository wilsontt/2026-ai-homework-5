import Foundation

// GPU、電池、溫度與風扇的原始值，以及換算成顯示模型的純函式。

public struct RawGPU: Equatable {
    public var name: String?
    public var utilization: Double?
    public var coreCount: Int?
    public init(name: String?, utilization: Double?, coreCount: Int? = nil) {
        (self.name, self.utilization, self.coreCount) = (name, utilization, coreCount)
    }
}

/// 單一 GPU user client 的累計 GPU 時間；id 為 IORegistry entry ID。
public struct GPUClientTime: Equatable {
    public var id: UInt64
    public var pid: Int32
    public var nanos: UInt64
    public init(id: UInt64, pid: Int32, nanos: UInt64) {
        (self.id, self.pid, self.nanos) = (id, pid, nanos)
    }
}

public struct BatteryValues: Equatable {
    /// 目前電量與滿電量；兩者單位相同即可（百分比或 mAh）
    public var currentCapacity, maxCapacity: Int?
    /// 健康度用的容量（mAh）
    public var nominalCapacity, rawMaxCapacity, designCapacity: Int?
    public var cycleCount: Int?
    public var externalConnected, isCharging: Bool?

    public init(currentCapacity: Int?, maxCapacity: Int?, nominalCapacity: Int?, rawMaxCapacity: Int?,
                designCapacity: Int?, cycleCount: Int?, externalConnected: Bool?, isCharging: Bool?) {
        (self.currentCapacity, self.maxCapacity) = (currentCapacity, maxCapacity)
        (self.nominalCapacity, self.rawMaxCapacity, self.designCapacity) = (nominalCapacity, rawMaxCapacity, designCapacity)
        self.cycleCount = cycleCount
        (self.externalConnected, self.isCharging) = (externalConnected, isCharging)
    }
}

public enum RawBattery: Equatable {
    /// 此裝置沒有電池
    case absent
    case present(BatteryValues)
}

public struct RawThermal: Equatable {
    /// SMC 鍵名 → 攝氏溫度
    public var temperatures: [String: Double]
    public var fanCount: Int?
    /// 讀得到的風扇轉速
    public var fanRPMs: [Double]
    public init(temperatures: [String: Double], fanCount: Int?, fanRPMs: [Double]) {
        (self.temperatures, self.fanCount, self.fanRPMs) = (temperatures, fanCount, fanRPMs)
    }
}

/// SMC 回傳值解碼。
public enum SMCValue {
    public static func decode(type: String, bytes: [UInt8]) -> Double? {
        switch type {
        case "flt " where bytes.count == 4:
            let bits = bytes.reversed().reduce(UInt32(0)) { $0 << 8 | UInt32($1) }
            return Double(Float(bitPattern: bits))
        case "ui8 " where bytes.count == 1:
            return Double(bytes[0])
        case "ui32" where bytes.count == 4:
            return Double(bytes.reduce(UInt32(0)) { $0 << 8 | UInt32($1) })
        default:
            return nil
        }
    }
}

extension Calculations {
    /// 低於此值的讀數多半是停用的感測器或偏移量
    private static let validCelsius: Range<Double> = 10..<130
    private static let maximumRPM: Double = 20_000

    /// 多張顯示卡時取最忙的一張。
    public static func gpu(_ gpus: [RawGPU]) -> GPUInfo {
        let readings = gpus.map { gpu -> GPUInfo in
            let usage = gpu.utilization.flatMap { $0.isFinite && $0 >= 0 ? min($0, 100) : nil }
            return GPUInfo(name: gpu.name, usagePercent: usage,
                           coreCount: gpu.coreCount.flatMap { $0 > 0 ? $0 : nil })
        }
        return readings.max { ($0.usagePercent ?? -1) < ($1.usagePercent ?? -1) } ?? .unavailable
    }

    /// 各行程在兩次取樣間增加的 GPU 時間。逐連線相減，連線關閉不影響同行程的其他連線。
    /// 只計前次就存在的行程；其新連線整筆計入；累計值倒退記 0。
    public static func gpuDeltas(previous: [GPUClientTime], current: [GPUClientTime]) -> [Int32: UInt64] {
        let before = Dictionary(previous.map { ($0.id, $0) }, uniquingKeysWith: { a, _ in a })
        let knownPIDs = Set(previous.map(\.pid))
        var result: [Int32: UInt64] = [:]
        for client in current where knownPIDs.contains(client.pid) {
            let old = before[client.id].flatMap { $0.pid == client.pid ? $0.nanos : nil } ?? 0
            result[client.pid, default: 0] &+= client.nanos >= old ? client.nanos - old : 0
        }
        return result
    }

    /// 這段時間內 GPU 忙碌的百分比。
    public static func gpuBusyPercent(previous: [GPUClientTime], current: [GPUClientTime],
                                      elapsed: TimeInterval) -> Double? {
        guard elapsed > 0 else { return nil }
        let nanos = gpuDeltas(previous: previous, current: current).values.reduce(0.0) { $0 + Double($1) }
        return min(100, nanos / (elapsed * 1_000_000_000) * 100)
    }

    public static func battery(_ raw: RawBattery?, powerMode: String?) -> BatteryInfo {
        switch raw {
        case nil:
            return .unavailable
        case .absent:
            return BatteryInfo(present: false, chargePercent: nil, healthPercent: nil, cycleCount: nil,
                               powerMode: nil, powerSource: nil)
        case .present(let v):
            let source = v.externalConnected.map { connected in
                guard connected else { return "battery" }
                return v.isCharging == true ? "acCharging" : "ac"
            }
            return BatteryInfo(
                present: true,
                chargePercent: percent(v.currentCapacity, of: v.maxCapacity, allowZero: true),
                healthPercent: percent(v.nominalCapacity ?? v.rawMaxCapacity, of: v.designCapacity, allowZero: false),
                cycleCount: v.cycleCount.flatMap { $0 >= 0 ? $0 : nil },
                powerMode: powerMode,
                powerSource: source)
        }
    }

    private static func percent(_ part: Int?, of total: Int?, allowZero: Bool) -> Double? {
        guard let part, let total, total > 0, allowZero ? part >= 0 : part > 0 else { return nil }
        return min(100, Double(part) / Double(total) * 100)
    }

    /// 由 `pmset -g` 輸出判斷電力模式：automatic、low、high。
    public static func powerMode(pmsetOutput: String?, lowPowerEnabled: Bool) -> String? {
        if lowPowerEnabled { return "low" }
        for line in (pmsetOutput ?? "").split(separator: "\n") {
            let fields = line.split(whereSeparator: \.isWhitespace)
            guard fields.count >= 2 else { continue }
            switch (fields[0], fields[1]) {
            case ("powermode", "0"), ("lowpowermode", "0"): return "automatic"
            case ("powermode", "1"), ("lowpowermode", "1"): return "low"
            case ("powermode", "2"): return "high"
            default: continue
            }
        }
        return nil
    }

    public static func thermal(_ raw: RawThermal?) -> ThermalInfo {
        guard let raw else { return .unavailable }
        func average(_ prefixes: [String]) -> Double? {
            let values = raw.temperatures
                .filter { key, value in prefixes.contains { key.hasPrefix($0) } && validCelsius.contains(value) }
                .values
            return values.isEmpty ? nil : values.reduce(0, +) / Double(values.count)
        }
        let rpms = raw.fanRPMs.filter { $0 >= 0 && $0 < maximumRPM }.map(FanInfo.init(rpm:))
        let fans: [FanInfo]?
        switch raw.fanCount {
        case nil: fans = nil
        case 0?: fans = []
        default: fans = rpms.isEmpty ? nil : rpms
        }
        return ThermalInfo(cpuCelsius: average(["Tp", "Te"]), gpuCelsius: average(["Tg"]),
                           diskCelsius: average(["TH0"]), fans: fans, hasFan: raw.fanCount.map { $0 > 0 })
    }
}
