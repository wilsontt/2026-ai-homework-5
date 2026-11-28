import Foundation
import IOKit

/// GPU、電池、溫度與風扇的系統讀取；只取原始值，換算在 Sensors.swift。
extension DarwinMetricsSource {
    private static let pmsetTimeout: DispatchTimeInterval = .seconds(1)
    private static let maximumFans = 16
    private static let maximumCores = 1024

    public func gpus() -> [RawGPU] {
        var iterator: io_iterator_t = 0
        guard IOServiceGetMatchingServices(kIOMainPortDefault, IOServiceMatching("IOAccelerator"),
                                           &iterator) == KERN_SUCCESS else { return [] }
        defer { IOObjectRelease(iterator) }
        var result: [RawGPU] = []
        while case let service = IOIteratorNext(iterator), service != 0 {
            defer { IOObjectRelease(service) }
            let statistics = property(service, "PerformanceStatistics") as? [String: Any]
            let model = property(service, "model")
            // 有些顯示卡把名稱存成位元組資料
            let name = model as? String ?? (model as? Data).map {
                String(decoding: $0.prefix { $0 != 0 }, as: UTF8.self)
            }
            result.append(RawGPU(name: name,
                                 utilization: (statistics?["Device Utilization %"] as? NSNumber)?.doubleValue,
                                 coreCount: (property(service, "gpu-core-count") as? NSNumber)?.intValue))
        }
        return result
    }

    /// 由裝置樹的 CPU 節點讀 `cluster-type`（E／P）與 `logical-cpu-id`。
    public func coreKinds() -> [String?] {
        let cpus = IORegistryEntryFromPath(kIOMainPortDefault, "IODeviceTree:/cpus")
        guard cpus != 0 else { return [] }
        defer { IOObjectRelease(cpus) }
        var iterator: io_iterator_t = 0
        guard IORegistryEntryGetChildIterator(cpus, "IODeviceTree", &iterator) == KERN_SUCCESS else { return [] }
        defer { IOObjectRelease(iterator) }
        var kinds: [Int: String] = [:]
        while case let cpu = IOIteratorNext(iterator), cpu != 0 {
            defer { IOObjectRelease(cpu) }
            guard let id = (property(cpu, "logical-cpu-id") as? NSNumber)?.intValue,
                  (0..<Self.maximumCores).contains(id),
                  let type = (property(cpu, "cluster-type") as? Data)?.first else { continue }
            switch type {
            case UInt8(ascii: "P"): kinds[id] = "performance"
            case UInt8(ascii: "E"): kinds[id] = "efficiency"
            default: continue
            }
        }
        guard let last = kinds.keys.max() else { return [] }
        return (0...last).map { kinds[$0] }
    }

    public func gpuTimes() -> [Int32: UInt64]? {
        DarwinGPUTimes.read()
    }

    public func battery() -> RawBattery? {
        let service = IOServiceGetMatchingService(kIOMainPortDefault, IOServiceMatching("AppleSmartBattery"))
        guard service != 0 else { return .absent }
        defer { IOObjectRelease(service) }
        var unmanaged: Unmanaged<CFMutableDictionary>?
        guard IORegistryEntryCreateCFProperties(service, &unmanaged, kCFAllocatorDefault, 0) == KERN_SUCCESS,
              let info = unmanaged?.takeRetainedValue() as? [String: Any] else { return nil }
        if info["BatteryInstalled"] as? Bool == false { return .absent }
        let nested = info["BatteryData"] as? [String: Any]
        func number(_ key: String) -> Int? { (info[key] as? NSNumber)?.intValue }
        // 新版系統把容量放在 BatteryData 子字典，舊版在最上層
        func capacity(_ key: String) -> Int? { (nested?[key] as? NSNumber)?.intValue ?? number(key) }
        return .present(BatteryValues(
            currentCapacity: number("CurrentCapacity"),
            maxCapacity: number("MaxCapacity"),
            nominalCapacity: capacity("NominalChargeCapacity"),
            rawMaxCapacity: capacity("AppleRawMaxCapacity"),
            designCapacity: capacity("DesignCapacity"),
            cycleCount: number("CycleCount"),
            externalConnected: info["ExternalConnected"] as? Bool,
            isCharging: info["IsCharging"] as? Bool))
    }

    public func thermal() -> RawThermal? {
        guard let smc else { return nil }
        var temperatures: [String: Double] = [:]
        for key in smc.temperatureKeys() {
            temperatures[key] = smc.read(key)
        }
        let fanCount = smc.read("FNum").flatMap { (0...Double(Self.maximumFans)).contains($0) ? Int($0) : nil }
        let rpms = (0..<(fanCount ?? 0)).compactMap { smc.read("F\($0)Ac") }
        return RawThermal(temperatures: temperatures, fanCount: fanCount, fanRPMs: rpms)
    }

    public func pmsetOutput() -> String? {
        let process = Process()
        process.executableURL = URL(fileURLWithPath: "/usr/bin/pmset")
        process.arguments = ["-g"]
        let output = Pipe()
        process.standardOutput = output
        process.standardError = FileHandle.nullDevice
        let finished = DispatchSemaphore(value: 0)
        process.terminationHandler = { _ in finished.signal() }
        guard (try? process.run()) != nil else { return nil }
        // 輸出很短，不會塞滿管線；逾時就放棄，避免卡住取樣
        guard finished.wait(timeout: .now() + Self.pmsetTimeout) == .success else {
            process.terminate()
            return nil
        }
        guard process.terminationStatus == 0,
              let data = try? output.fileHandleForReading.readToEnd() else { return nil }
        return String(decoding: data, as: UTF8.self)
    }

    public func lowPowerModeEnabled() -> Bool {
        ProcessInfo.processInfo.isLowPowerModeEnabled
    }

    private func property(_ service: io_service_t, _ key: String) -> Any? {
        IORegistryEntryCreateCFProperty(service, key as CFString, kCFAllocatorDefault, 0)?.takeRetainedValue()
    }
}
