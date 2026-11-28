import Foundation

/// 介面接收計數失效時，以各連線接收量的差值加總推估下載速率。非執行緒安全，由呼叫端序列化。
/// 兩次取樣之間就結束的連線算不到，結果可能偏低。
public final class DownloadEstimator {
    /// 前次樣本超過此時間即作廢
    private static let staleAge: TimeInterval = 15

    private let read: () -> [String: UInt64]?
    private let now: () -> Date
    private var previous: (flows: [String: UInt64], time: Date)?

    public init(read: @escaping () -> [String: UInt64]?, now: @escaping () -> Date = Date.init) {
        self.read = read
        self.now = now
    }

    /// - Returns: 每秒接收位元組；讀不到或還沒有可比較的前次樣本時為 nil。
    public func refresh() -> Double? {
        guard let flows = read() else {
            previous = nil
            return nil
        }
        let time = now() // 讀取可能花上一些時間，取讀完當下
        defer { previous = (flows, time) }
        guard let previous else { return nil }
        let elapsed = time.timeIntervalSince(previous.time)
        guard elapsed > 0, elapsed <= Self.staleAge else { return nil }
        let bytes = flows.reduce(0.0) { total, flow in
            // 前次沒有的是新連線，從 0 起算
            let before = previous.flows[flow.key] ?? 0
            return flow.value >= before ? total + Double(flow.value - before) : total
        }
        return bytes / elapsed
    }
}

extension NetworkInfo {
    /// 上傳讀得到、下載讀不到，代表接收計數失效。
    public var needsDownloadEstimate: Bool {
        downloadBytesPerSec == nil && uploadBytesPerSec != nil
    }

    /// 需要推估且有推估值時填入下載速率與使用率，否則原樣回傳。
    public func fillingDownload(_ estimate: Double?) -> NetworkInfo {
        guard needsDownloadEstimate, let estimate, let upload = uploadBytesPerSec else { return self }
        var filled = self
        filled.downloadBytesPerSec = estimate
        filled.usagePercent = Calculations.bandwidthPercent(bytesPerSec: estimate + upload, scaleMbps: scaleMbps)
        filled.isDownloadEstimated = true
        return filled
    }
}
