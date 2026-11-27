import Foundation
import SysMonitorCore

/// 在背景序列佇列定時取樣，結果回到主執行緒發布。屬性僅限主執行緒存取。
final class SamplingEngine: ObservableObject {
    /// 最新樣本（選單列用；明細關閉時只含 CPU）
    @Published private(set) var snapshot: Snapshot?
    /// 完整樣本（明細面板用）；開啟明細後第一筆到達前為 nil
    @Published private(set) var detailSnapshot: Snapshot?
    @Published var refreshInterval: Double {
        didSet { settings.refreshInterval = refreshInterval; reschedule() }
    }
    @Published var networkScaleMbps: Double {
        didSet { settings.networkScaleMbps = networkScaleMbps; reschedule() }
    }
    var detailOpen = false {
        didSet {
            guard detailOpen != oldValue else { return }
            detailSnapshot = nil
            reschedule()
        }
    }

    let settings: SettingsStore
    private let queue = DispatchQueue(label: "com.local.sysmonitor.sampling", qos: .utility)
    private let sampler = Sampler(source: DarwinMetricsSource()) // 只在 queue 上使用
    private var timer: DispatchSourceTimer?
    /// 排程世代；舊排程晚到的結果直接丟棄
    private var generation = 0

    init(settings: SettingsStore = SettingsStore()) {
        self.settings = settings
        refreshInterval = settings.refreshInterval
        networkScaleMbps = settings.networkScaleMbps
    }

    func start() { reschedule() }

    private func reschedule() {
        timer?.cancel()
        generation += 1
        let current = generation
        let plan = SamplingPolicy.plan(detailOpen: detailOpen, userInterval: refreshInterval)
        let scale = networkScaleMbps

        let sample: () -> Void = { [weak self] in
            guard let self else { return }
            let result = self.sampler.sample(scope: plan.scope, scaleMbps: scale)
            DispatchQueue.main.async {
                guard current == self.generation else { return }
                self.snapshot = result
                if plan.scope == .full { self.detailSnapshot = result }
            }
        }
        let timer = DispatchSource.makeTimerSource(queue: queue)
        timer.schedule(deadline: .now(), repeating: plan.interval, leeway: .milliseconds(100))
        timer.setEventHandler(handler: sample)
        timer.resume()
        self.timer = timer
        // 剛開啟明細時速率需要兩次樣本，不必等滿一個更新週期
        if plan.scope == .full, plan.interval > 0.5 {
            queue.asyncAfter(deadline: .now() + 0.5) { [weak self] in
                DispatchQueue.main.async {
                    guard let self, current == self.generation else { return }
                    self.queue.async(execute: sample)
                }
            }
        }
    }
}
