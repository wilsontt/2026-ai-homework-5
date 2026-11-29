import Foundation
import SysMonitorCore

/// 排行清單開啟期間定時取樣；用自己的佇列，nettop 變慢也不會拖住主面板。屬性僅限主執行緒存取。
final class TopAppsEngine: ObservableObject {
    private static let interval: TimeInterval = 3
    /// 速率類需要兩次樣本，第一次之後很快再取一次
    private static let followUpDelay: TimeInterval = 1

    /// 目前開啟的類別；nil 表示清單未開啟
    @Published private(set) var category: TopCategory?
    /// 所點明細列的名稱（磁碟區為各自名稱）
    @Published private(set) var itemName: String?
    @Published private(set) var result: TopAppsResult?
    /// 該取得結果卻拿不到
    @Published private(set) var failed = false

    private let queue = DispatchQueue(label: "com.local.sysmonitor.topapps", qos: .utility)
    private let sampler = TopSampler(source: DarwinProcessSource()) // 只在 queue 上使用
    /// 開關清單時遞增；舊清單晚到的結果直接丟棄
    private var generation = 0

    func open(_ category: TopCategory, itemName: String) {
        generation += 1
        self.category = category
        self.itemName = itemName
        result = nil
        failed = false
        queue.async { [sampler] in sampler.reset() }
        sample(category, generation: generation)
    }

    func close() {
        generation += 1
        category = nil
        itemName = nil
        result = nil
        failed = false
    }

    /// 上一次完成後才排下一次，取樣再慢也不會堆積。
    private func sample(_ category: TopCategory, generation current: Int) {
        queue.async { [weak self, sampler] in
            let result = sampler.sample(category)
            let warmingUp = sampler.isWarmingUp
            DispatchQueue.main.async {
                guard let self, current == self.generation else { return }
                // 速率類暖機中沒有結果是正常的：保留畫面（舊清單或「讀取中…」），很快補取
                if result != nil || !warmingUp {
                    self.result = result
                    self.failed = result == nil
                }
                let delay = warmingUp ? Self.followUpDelay : Self.interval
                DispatchQueue.main.asyncAfter(deadline: .now() + delay) { [weak self] in
                    guard let self, current == self.generation else { return }
                    self.sample(category, generation: current)
                }
            }
        }
    }
}
