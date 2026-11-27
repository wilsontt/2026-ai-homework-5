import Foundation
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
print("SysMonitor")
