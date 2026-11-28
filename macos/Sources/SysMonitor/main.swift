import AppKit
import SysMonitorCore

if CommandLine.arguments.contains("--dump-json") {
    // 取樣兩次，才能得到 CPU 與網路速率
    let sampler = Sampler(source: DarwinMetricsSource())
    _ = sampler.sample(scope: .full, scaleMbps: 100)
    // 排行每一類各自保留前次樣本
    let processSource = DarwinProcessSource()
    let topSamplers = TopCategory.allCases.map { (category: $0, sampler: TopSampler(source: processSource)) }
    topSamplers.forEach { _ = $0.sampler.sample($0.category) }
    let estimator = DownloadEstimator(read: processSource.networkFlows)
    _ = estimator.refresh()
    Thread.sleep(forTimeInterval: 1)
    var snapshot = sampler.sample(scope: .full, scaleMbps: 100)
    if snapshot.network.needsDownloadEstimate {
        snapshot.network = snapshot.network.fillingDownload(estimator.refresh())
    }
    // 讀不到的類別不列入
    let topApps = topSamplers.compactMap { $0.sampler.sample($0.category) }
    let report = DumpReport(snapshot: snapshot, topApps: topApps)
    do {
        print(try report.jsonString())
        exit(0)
    } catch {
        FileHandle.standardError.write(Data("無法輸出 JSON：\(error)\n".utf8))
        exit(1)
    }
}
let app = NSApplication.shared
// NSApplication.delegate 是弱參照，需在此持有
let delegate = AppDelegate()
app.delegate = delegate
app.setActivationPolicy(.accessory)
app.run()
