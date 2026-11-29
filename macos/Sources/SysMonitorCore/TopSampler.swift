import Foundation

/// 排行用的系統原始資料；讀取失敗回傳 nil。
public protocol ProcessSource {
    func processes() -> ProcessList?
    /// 各 GPU 連線的累計時間
    func gpuTimes() -> [GPUClientTime]?
    func networkTraffic() -> [Int32: RawTraffic]?
}

/// 保存前次樣本以計算速率。非執行緒安全，由呼叫端序列化。
public final class TopSampler {
    /// 前次樣本超過此時間即作廢，避免顯示長區間平均值
    private static let staleAge: TimeInterval = 15

    private let source: ProcessSource
    private let now: () -> Date
    private var previous: (category: TopCategory, sample: TopSample)?

    public init(source: ProcessSource, now: @escaping () -> Date = Date.init) {
        self.source = source
        self.now = now
    }

    /// 上一次取樣沒有可用的前次樣本（第一次、換類別或已過期）；此時沒有結果不算讀取失敗。
    public private(set) var isWarmingUp = false

    /// - Returns: 缺資料時回傳 nil（速率類暖機中也是）。
    public func sample(_ category: TopCategory) -> TopAppsResult? {
        let network = category == .network ? source.networkTraffic() : nil
        let gpu = category == .gpu ? source.gpuTimes() : nil
        // nettop 要跑一兩秒，時間取在讀完計數之後
        let time = now()
        let current = TopSample(time: time, list: source.processes(), gpuClients: gpu, traffic: network)
        var before: TopSample?
        if let previous, previous.category == category {
            let age = time.timeIntervalSince(previous.sample.time)
            if age >= 0, age <= Self.staleAge { before = previous.sample }
        }
        isWarmingUp = before == nil
        previous = (category, current)
        return TopRanking.rank(category, previous: before, current: current,
                               coreCount: ProcessInfo.processInfo.processorCount,
                               totalMemory: ProcessInfo.processInfo.physicalMemory)
    }

    public func reset() {
        previous = nil
    }
}
