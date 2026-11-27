import Foundation
import Testing
@testable import SysMonitorCore

private func snapshot(available: Bool, scale: Double = 100) -> Snapshot {
    func v<T>(_ value: T) -> T? { available ? value : nil }
    func volume(_ name: String, _ path: String) -> VolumeInfo {
        .init(name: name, mountPath: path, usagePercent: 60, usedBytes: 600_000_000_000,
              freeBytes: 400_000_000_000, totalBytes: 1_000_000_000_000)
    }
    return Snapshot(
        timestamp: Date(),
        cpu: CPUInfo(usagePercent: v(53.4), userPercent: v(40), systemPercent: v(13.4), coreCount: 8),
        gpu: .unavailable,
        memory: MemoryInfo(usagePercent: v(50), usedBytes: v(8_589_934_592), totalBytes: 17_179_869_184),
        volumes: [volume("Macintosh HD", "/"), volume("USB", "/Volumes/USB")],
        network: NetworkInfo(interfaceName: v("en0"), downloadBytesPerSec: v(2048), uploadBytesPerSec: v(1024),
                             usagePercent: v(1), scaleMbps: scale),
        battery: .unavailable,
        thermal: .unavailable)
}

@Test func rowOrder() {
    #expect(DetailRows.build(from: snapshot(available: true)).map(\.id)
            == ["cpu", "ram", "volume:/", "volume:/Volumes/USB", "network"])
}

@Test func rowTexts() {
    let rows = DetailRows.build(from: snapshot(available: true))
    #expect(rows[0].value == "53%")
    #expect(rows[0].percent == 53.4)
    #expect(rows[0].details == ["User 40.0%", "System 13.4%", "8 核心"])
    #expect(rows[1].details == ["已用 8.0 GB", "總量 16.0 GB"])
    #expect(rows[2].title == "Macintosh HD")
    #expect(rows[2].details == ["已用 600.0 GB", "可用 400.0 GB", "總量 1.00 TB"])
    #expect(rows[4].value == "3 KB/s")
    #expect(rows[4].details == ["↓ 2 KB/s", "↑ 1 KB/s", "en0 · 基準 100 Mbps"])
    #expect(DetailRows.build(from: snapshot(available: true, scale: 1000))[4].details[2] == "en0 · 基準 1 Gbps")
}

@Test func unavailableRows() {
    let rows = DetailRows.build(from: snapshot(available: false))
    for row in [rows[0], rows[1], rows[4]] {
        #expect(row.percent == nil)
        #expect(row.value == "無法讀取")
    }
    #expect(rows[0].details == ["無法讀取", "無法讀取", "8 核心"])
    #expect(rows[1].details == ["無法讀取", "總量 16.0 GB"])
    #expect(rows[4].details == ["無法讀取", "無法讀取", "無法讀取 · 基準 100 Mbps"])
}

@Test func statusTitle() {
    #expect(StatusText.title(cpuPercent: 7.4) == "CPU 7%")
    #expect(StatusText.title(cpuPercent: 100) == "CPU 100%")
    #expect(StatusText.title(cpuPercent: nil) == "CPU --")
}

@Test func statusRedrawsWhenOnlyBarLevelChanges() {
    // 16.6% 與 16.7% 文字相同（17%）但色階不同（1 與 2），圖示必須更新
    let a = StatusAppearance(cpuPercent: 16.6)
    let b = StatusAppearance(cpuPercent: 16.7)
    #expect(a.title == b.title)
    #expect(a != b)
    #expect(StatusAppearance(cpuPercent: 20.1) == StatusAppearance(cpuPercent: 20.2))
}
