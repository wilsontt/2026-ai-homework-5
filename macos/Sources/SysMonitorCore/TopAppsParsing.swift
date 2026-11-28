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

    /// `IOUserClientCreator`：「pid 442, WindowServer」。
    public static func gpuCreator(_ text: String) -> Int32? {
        guard text.hasPrefix("pid ") else { return nil }
        return Int32(text.dropFirst(4).prefix { $0 != "," })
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
