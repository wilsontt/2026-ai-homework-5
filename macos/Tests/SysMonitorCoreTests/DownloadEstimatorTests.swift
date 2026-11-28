import Foundation
import Testing
@testable import SysMonitorCore

private final class Fake {
    var flows: [String: UInt64]?
    var time = Date(timeIntervalSince1970: 0)
    private(set) lazy var estimator = DownloadEstimator(read: { [unowned self] in flows },
                                                        now: { [unowned self] in time })
}

@Test func estimateSumsReceivedBytesOfAllConnections() {
    let fake = Fake()
    fake.flows = ["a": 100, "b": 1000]
    #expect(fake.estimator.refresh() == nil)
    fake.flows = ["a": 600, "b": 2500]
    fake.time += 2
    #expect(fake.estimator.refresh() == 1000)
}

// 兩次取樣之間新建立的連線從 0 起算
@Test func estimateCountsNewConnectionsInFull() {
    let fake = Fake()
    fake.flows = ["a": 100]
    _ = fake.estimator.refresh()
    fake.flows = ["a": 100, "new": 3000]
    fake.time += 1
    #expect(fake.estimator.refresh() == 3000)
}

@Test func estimateIgnoresCounterResetsAndClosedConnections() {
    let fake = Fake()
    fake.flows = ["a": 500, "gone": 900]
    _ = fake.estimator.refresh()
    fake.flows = ["a": 100]
    fake.time += 1
    #expect(fake.estimator.refresh() == 0)
}

@Test func estimateDropsStaleOrFailedSamples() {
    let fake = Fake()
    fake.flows = ["a": 0]
    _ = fake.estimator.refresh()
    fake.time += 16
    #expect(fake.estimator.refresh() == nil)
    fake.flows = nil
    fake.time += 1
    #expect(fake.estimator.refresh() == nil)
    fake.flows = ["a": 50]
    fake.time += 1
    #expect(fake.estimator.refresh() == nil) // 失敗後重新累積
}

// 每行程總數會把代收的流量算兩次，只能加總連線列
@Test func parsesOnlyPhysicalConnectionRows() {
    let output = """
    ,interface,bytes_in,bytes_out,
    com.kaspersky.k.577,,900,10,
    tcp4 192.168.1.2:61986<->162.159.140.220:443,en0,900,10,
    proxied.8331,,900,10,
    apsd.405,,117,58,
    tcp4 192.168.1.2:61150<->17.57.145.137:5223,en0,100,50,
    tcp4 192.168.1.2:61150<->17.57.145.137:5223,en0,17,8,
    udp4 *:5353<->*:*,lo0,44,0,
    tcp4 1.1.1.1:1<->2.2.2.2:2,en0,,,
    broken
    """
    #expect(TopParsing.nettopFlows(output) == [
        "com.kaspersky.k.577|tcp4 192.168.1.2:61986<->162.159.140.220:443": 900,
        "apsd.405|tcp4 192.168.1.2:61150<->17.57.145.137:5223": 117,
    ])
    #expect(TopParsing.nettopFlows("") == [:])
}

private func network(down: Double?, up: Double?) -> NetworkInfo {
    NetworkInfo(interfaceName: "en0", downloadBytesPerSec: down, uploadBytesPerSec: up,
                usagePercent: nil, scaleMbps: 100)
}

@Test func estimateFillsOnlyDeadDownload() {
    let dead = network(down: nil, up: 250_000)
    #expect(dead.needsDownloadEstimate)
    let filled = dead.fillingDownload(1_000_000)
    #expect(filled.downloadBytesPerSec == 1_000_000)
    #expect(filled.isDownloadEstimated)
    #expect(filled.usagePercent == 10)
    #expect(dead.fillingDownload(nil) == dead)
    let measured = network(down: 5, up: 5)
    #expect(!measured.needsDownloadEstimate)
    #expect(measured.fillingDownload(1_000_000) == measured)
    #expect(!network(down: nil, up: nil).needsDownloadEstimate)
}
