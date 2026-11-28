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
            == ["cpu", "gpu", "ram", "volume:/", "volume:/Volumes/USB", "network", "battery", "thermal"])
}

private func row(_ id: String, gpu: GPUInfo = .unavailable, battery: BatteryInfo = .unavailable,
                 thermal: ThermalInfo = .unavailable) -> DetailRow {
    var s = snapshot(available: true)
    (s.gpu, s.battery, s.thermal) = (gpu, battery, thermal)
    return DetailRows.build(from: s).first { $0.id == id }!
}

@Test func gpuRow() {
    let gpu = row("gpu", gpu: GPUInfo(name: "Apple M4 Max", usagePercent: 12.4))
    #expect(gpu.value == "12%")
    #expect(gpu.details == ["Apple M4 Max"])
    #expect(row("gpu").value == "無法讀取")
    #expect(row("gpu").details == ["無法讀取"])
}

@Test func batteryRowShowsConsumedBar() {
    let battery = row("battery", battery: BatteryInfo(
        present: true, chargePercent: 83, healthPercent: 99.6, cycleCount: 60,
        powerMode: "automatic", powerSource: "ac"))
    #expect(battery.title == "電池")
    #expect(battery.percent == 17)
    #expect(battery.value == "83%")
    #expect(battery.details == ["健康度 100%", "循環 60 次", "自動 · 電源供應器"])
    for (mode, source, text) in [("low", "battery", "低耗電 · 使用電池"), ("high", "acCharging", "高耗電 · 充電中")] {
        let info = BatteryInfo(present: true, chargePercent: 1, healthPercent: 1, cycleCount: 1,
                               powerMode: mode, powerSource: source)
        #expect(row("battery", battery: info).details[2] == text)
    }
}

@Test func batteryRowUnreadableAndAbsent() {
    let partial = row("battery", battery: BatteryInfo(
        present: true, chargePercent: nil, healthPercent: nil, cycleCount: nil, powerMode: nil, powerSource: nil))
    #expect(partial.percent == nil)
    #expect(partial.value == "無法讀取")
    #expect(partial.details == ["健康度 無法讀取", "循環 無法讀取", "模式無法讀取 · 供電無法讀取"])
    let absent = row("battery", battery: BatteryInfo(
        present: false, chargePercent: nil, healthPercent: nil, cycleCount: nil, powerMode: nil, powerSource: nil))
    #expect(absent.value == "此裝置無電池")
    #expect(absent.details == [])
    #expect(row("battery").value == "無法讀取")
    #expect(row("battery").details == [])
}

@Test func thermalRow() {
    let thermal = row("thermal", thermal: ThermalInfo(
        cpuCelsius: 65.4, gpuCelsius: 47, diskCelsius: 34,
        fans: [FanInfo(rpm: 1357.4), FanInfo(rpm: 0)], hasFan: true))
    #expect(thermal.title == "溫度與風扇")
    #expect(thermal.value == "65°C")
    #expect(abs((thermal.percent ?? -1) - (65.4 - 30) / 70 * 100) < 1e-9)
    #expect(thermal.details == ["CPU 65°C", "GPU 47°C · 硬碟 34°C", "風扇 1357／0 RPM"])
}

@Test func thermalRowLimitsAndMissingValues() {
    func percent(_ celsius: Double) -> Double? {
        row("thermal", thermal: ThermalInfo(cpuCelsius: celsius, gpuCelsius: nil, diskCelsius: nil,
                                            fans: [], hasFan: false)).percent
    }
    #expect(percent(20) == 0)
    #expect(percent(120) == 100)
    let fanless = row("thermal", thermal: ThermalInfo(
        cpuCelsius: nil, gpuCelsius: 41, diskCelsius: nil, fans: [], hasFan: false))
    #expect(fanless.value == "41°C")
    #expect(fanless.details == ["CPU 無法讀取", "GPU 41°C · 硬碟 --", "無風扇"])
    let nothing = row("thermal")
    #expect(nothing.value == "無法讀取")
    #expect(nothing.percent == nil)
    #expect(nothing.details == ["CPU 無法讀取", "GPU -- · 硬碟 --", "風扇 無法讀取"])
}

@Test func rowTexts() {
    let rows = DetailRows.build(from: snapshot(available: true)).filter { $0.id != "gpu" }
    #expect(rows[0].value == "53%")
    #expect(rows[0].percent == 53.4)
    #expect(rows[0].details == ["User 40.0%", "System 13.4%", "8 核心"])
    #expect(rows[1].details == ["已用 8.0 GB", "總量 16.0 GB"])
    #expect(rows[2].title == "Macintosh HD")
    #expect(rows[2].details == ["已用 600.0 GB", "可用 400.0 GB", "總量 1.00 TB"])
    #expect(rows[4].value == "3 KB/s")
    #expect(rows[4].details == ["↓ 2 KB/s", "↑ 1 KB/s", "en0 · 基準 100 Mbps"])
    #expect(DetailRows.build(from: snapshot(available: true, scale: 1000))[5].details[2] == "en0 · 基準 1 Gbps")
}

@Test func unavailableRows() {
    let rows = DetailRows.build(from: snapshot(available: false)).filter { $0.id != "gpu" }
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

@Test func networkRowWithUnknownDownloadKeepsUpload() {
    var s = snapshot(available: true)
    s.network = NetworkInfo(interfaceName: "en0", downloadBytesPerSec: nil, uploadBytesPerSec: 1024,
                            usagePercent: nil, scaleMbps: 100)
    let network = DetailRows.build(from: s).first { $0.id == "network" }!
    #expect(network.value == "無法讀取")
    #expect(network.percent == nil)
    #expect(network.details == ["↓ 無法讀取", "↑ 1 KB/s", "en0 · 基準 100 Mbps"])
}

@Test func gpuRowShowsCoreCount() {
    let gpu = row("gpu", gpu: GPUInfo(name: "Apple M4 Max", usagePercent: 1, coreCount: 40))
    #expect(gpu.details == ["Apple M4 Max", "40 核心"])
}

@Test func estimatedDownloadIsLabelled() {
    var s = snapshot(available: true)
    s.network = NetworkInfo(interfaceName: "en0", downloadBytesPerSec: nil, uploadBytesPerSec: 1024,
                            usagePercent: nil, scaleMbps: 100).fillingDownload(2048)
    let network = DetailRows.build(from: s).first { $0.id == "network" }!
    #expect(network.isEstimate)
    #expect(network.value == "3 KB/s")
    #expect(network.details.first == "↓ 2 KB/s（推估）")
    #expect(DetailRows.build(from: snapshot(available: true)).allSatisfy { !$0.isEstimate })
}
