import AppKit
import SysMonitorCore

if CommandLine.arguments.contains("--dump-json") {
    // 取樣兩次，才能得到 CPU 與網路速率
    let sampler = Sampler(source: DarwinMetricsSource())
    _ = sampler.sample(scope: .full, scaleMbps: 100)
    Thread.sleep(forTimeInterval: 1)
    let report = DumpReport(snapshot: sampler.sample(scope: .full, scaleMbps: 100), topApps: [])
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
