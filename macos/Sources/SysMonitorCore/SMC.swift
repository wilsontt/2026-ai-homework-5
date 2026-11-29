import Foundation
import IOKit

/// Apple SMC 讀取（非公開介面，可能隨 macOS 版本失效，讀不到一律回傳 nil）。
/// 只做讀取。非執行緒安全，由呼叫端序列化。
final class SMCReader {
    // 呼叫結構固定 80 位元組，以位移存取，避免依賴 Swift 的結構排列
    private static let structSize = 80
    private static let keyOffset = 0, sizeOffset = 28, typeOffset = 32
    private static let resultOffset = 40, commandOffset = 42, indexOffset = 44, dataOffset = 48
    private static let kernelSelector: UInt32 = 2
    private enum Command: UInt8 {
        case readBytes = 5, keyAtIndex = 8, keyInfo = 9
    }
    private static let temperaturePrefixes = ["Tp", "Te", "Tg", "TH0"]

    private let connection: io_connect_t
    private var cachedTemperatureKeys: [String]?

    init?() {
        let service = IOServiceGetMatchingService(kIOMainPortDefault, IOServiceMatching("AppleSMC"))
        guard service != 0 else { return nil }
        defer { IOObjectRelease(service) }
        var connection: io_connect_t = 0
        guard IOServiceOpen(service, mach_task_self_, 0, &connection) == KERN_SUCCESS else { return nil }
        self.connection = connection
    }

    deinit { IOServiceClose(connection) }

    func read(_ key: String) -> Double? {
        var request = [UInt8](repeating: 0, count: Self.structSize)
        put(&request, Self.keyOffset, Self.fourCC(key))
        request[Self.commandOffset] = Command.keyInfo.rawValue
        guard let info = call(request) else { return nil }
        let size = get(info, Self.sizeOffset)
        guard size > 0, size <= 32 else { return nil }
        put(&request, Self.sizeOffset, size)
        request[Self.commandOffset] = Command.readBytes.rawValue
        guard let reply = call(request) else { return nil }
        let bytes = Array(reply[Self.dataOffset..<Self.dataOffset + Int(size)])
        return SMCValue.decode(type: Self.text(get(info, Self.typeOffset)), bytes: bytes)
    }

    /// CPU、GPU、硬碟溫度的鍵名；列舉全部鍵很花時間，只做一次。
    func temperatureKeys() -> [String] {
        if let cachedTemperatureKeys { return cachedTemperatureKeys }
        guard let count = read("#KEY"), count > 0, count < 100_000 else { return [] }
        let scan = Self.scanTemperatureKeys(count: UInt32(count)) { index in
            var request = [UInt8](repeating: 0, count: Self.structSize)
            request[Self.commandOffset] = Command.keyAtIndex.rawValue
            put(&request, Self.indexOffset, index)
            return call(request).map { Self.text(get($0, Self.keyOffset)) }
        }
        if scan.cacheable { cachedTemperatureKeys = scan.keys }
        return scan.keys
    }

    /// 掃描全部鍵名；`name` 回傳 nil 代表該次呼叫失敗。
    /// 沒有掃到任何溫度鍵且有呼叫失敗時結果不可信，不快取、下次重試。
    static func scanTemperatureKeys(count: UInt32, name: (UInt32) -> String?)
        -> (keys: [String], cacheable: Bool) {
        var keys: [String] = []
        var failed = false
        for index in 0..<count {
            guard let key = name(index) else {
                failed = true
                continue
            }
            if temperaturePrefixes.contains(where: { key.hasPrefix($0) }) { keys.append(key) }
        }
        return (keys, !keys.isEmpty || !failed)
    }

    private func call(_ request: [UInt8]) -> [UInt8]? {
        var reply = [UInt8](repeating: 0, count: Self.structSize)
        var replySize = Self.structSize
        let status = IOConnectCallStructMethod(connection, Self.kernelSelector, request, Self.structSize,
                                               &reply, &replySize)
        return status == KERN_SUCCESS && reply[Self.resultOffset] == 0 ? reply : nil
    }

    private func put(_ buffer: inout [UInt8], _ offset: Int, _ value: UInt32) {
        withUnsafeBytes(of: value) { bytes in
            for i in 0..<4 { buffer[offset + i] = bytes[i] }
        }
    }

    private func get(_ buffer: [UInt8], _ offset: Int) -> UInt32 {
        buffer.withUnsafeBytes { $0.loadUnaligned(fromByteOffset: offset, as: UInt32.self) }
    }

    private static func fourCC(_ key: String) -> UInt32 {
        key.utf8.reduce(0) { $0 << 8 | UInt32($1) }
    }

    private static func text(_ code: UInt32) -> String {
        String(decoding: [24, 16, 8, 0].map { UInt8(truncatingIfNeeded: code >> $0) }, as: UTF8.self)
    }
}
