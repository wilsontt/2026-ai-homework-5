import Foundation

/// 排行榜用的文字解析（外部輸出一律視為不可信，解析不了就略過）。
public enum TopParsing {
    /// `nettop -P -x -L 1 -J bytes_in,bytes_out` 的 CSV：「名稱.pid,接收,傳送,」。
    public static func nettop(_ output: String) -> [Int32: RawTraffic] {
        var result: [Int32: RawTraffic] = [:]
        for line in output.split(whereSeparator: \.isNewline) {
            var fields = line.split(separator: ",", omittingEmptySubsequences: false)
            if fields.last?.isEmpty == true { fields.removeLast() }
            // 名稱可能含逗號，數值固定取最後兩欄
            guard fields.count >= 3,
                  let received = UInt64(fields[fields.count - 2]),
                  let sent = UInt64(fields[fields.count - 1]) else { continue }
            let label = fields.dropLast(2).joined(separator: ",")
            guard let dot = label.lastIndex(of: "."),
                  let pid = Int32(label[label.index(after: dot)...]) else { continue }
            let (bytes, overflow) = received.addingReportingOverflow(sent)
            guard !overflow else { continue }
            result[pid] = RawTraffic(name: String(label[..<dot]), bytes: bytes)
        }
        return result
    }

    /// `nettop -x -L 1 -J interface,bytes_in,bytes_out` 的連線列：「協定 本端<->遠端,介面,接收,傳送,」。
    /// - Returns: 實體介面（en*）各連線的累計接收位元組，鍵為「行程|連線」。行程總數列不計。
    public static func nettopFlows(_ output: String) -> [String: UInt64] {
        var result: [String: UInt64] = [:]
        var process = Substring()
        for line in output.split(whereSeparator: \.isNewline) {
            var fields = line.split(separator: ",", omittingEmptySubsequences: false)
            if fields.last?.isEmpty == true { fields.removeLast() }
            guard fields.count >= 4 else { continue }
            let label = fields.dropLast(3).joined(separator: ",")
            guard label.contains("<->") else {
                process = Substring(label)
                continue
            }
            guard fields[fields.count - 3].hasPrefix("en"),
                  let received = UInt64(fields[fields.count - 2]) else { continue }
            let key = "\(process)|\(label)"
            result[key] = result[key, default: 0] &+ received
        }
        return result
    }

    /// `IOUserClientCreator`：「pid 442, WindowServer」。
    public static func gpuCreator(_ text: String) -> Int32? {
        guard text.hasPrefix("pid ") else { return nil }
        return Int32(text.dropFirst(4).prefix { $0 != "," })
    }

    /// `AppUsage` 內各項 `accumulatedGPUTime` 的合計；一項都讀不到回傳 nil。
    public static func gpuClientNanos(_ usage: [[String: Any]]) -> UInt64? {
        let values = usage.compactMap { ($0["accumulatedGPUTime"] as? NSNumber)?.uint64Value }
        return values.isEmpty ? nil : values.reduce(0, &+)
    }

    /// 歸屬到執行檔路徑中最外層的 `.app`；沒有就用行程名稱。
    public static func appIdentity(path: String?, fallback: String) -> AppIdentity {
        let components = (path ?? "").split(separator: "/")
        guard let index = components.firstIndex(where: { $0.hasSuffix(".app") && $0.count > 4 }) else {
            return AppIdentity(key: fallback, name: fallback)
        }
        return AppIdentity(key: "/" + components[...index].joined(separator: "/"),
                           name: String(components[index].dropLast(4)))
    }
}
