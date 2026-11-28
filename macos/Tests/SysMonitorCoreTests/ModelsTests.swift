import Foundation
import Testing
@testable import SysMonitorCore

private func emptySnapshot() -> Snapshot {
    Snapshot(
        timestamp: Date(timeIntervalSince1970: 1_000),
        cpu: CPUInfo(usagePercent: nil, userPercent: nil, systemPercent: nil, coreCount: 8),
        gpu: .unavailable,
        memory: MemoryInfo(usagePercent: nil, usedBytes: nil, totalBytes: 16),
        volumes: [],
        network: NetworkInfo(interfaceName: nil, downloadBytesPerSec: nil, uploadBytesPerSec: nil, usagePercent: nil, scaleMbps: 100),
        battery: .unavailable,
        thermal: .unavailable
    )
}

@Test func unavailableFieldsEncodeAsNull() throws {
    let json = try DumpReport(snapshot: emptySnapshot(), topApps: []).jsonString()
    #expect(json.contains("\"usagePercent\" : null"))
    #expect(json.contains("\"chargePercent\" : null"))
    #expect(json.contains("\"fans\" : null"))
}

@Test func reportRoundTrips() throws {
    var snapshot = emptySnapshot()
    snapshot.cpu.usagePercent = 12.5
    snapshot.thermal.fans = [FanInfo(rpm: 1200)]
    snapshot.volumes = [VolumeInfo(name: "A", mountPath: "/", usagePercent: 50, usedBytes: 1, freeBytes: 1, totalBytes: 2)]
    let app = TopApp(name: "x", pid: 1, value: 2, unit: "%", share: 3)
    let report = DumpReport(snapshot: snapshot, topApps: [TopAppsResult(category: "cpu", isEstimate: false, note: nil, apps: [app])])
    let decoder = JSONDecoder()
    decoder.dateDecodingStrategy = .iso8601
    let decoded = try decoder.decode(DumpReport.self, from: Data(report.jsonString().utf8))
    #expect(decoded == report)
}

@Test func topLevelKeys() throws {
    let json = try DumpReport(snapshot: emptySnapshot(), topApps: []).jsonString()
    let object = try #require(try JSONSerialization.jsonObject(with: Data(json.utf8)) as? [String: Any])
    #expect(Set(object.keys) == ["snapshot", "topApps"])
    let snapshot = try #require(object["snapshot"] as? [String: Any])
    #expect(Set(snapshot.keys) == ["timestamp", "cpu", "gpu", "memory", "volumes", "network", "battery", "thermal"])
    let gpu = try #require(snapshot["gpu"] as? [String: Any])
    #expect(Set(gpu.keys) == ["name", "usagePercent", "coreCount"])
    let cpu = try #require(snapshot["cpu"] as? [String: Any])
    #expect(Set(cpu.keys) == ["usagePercent", "userPercent", "systemPercent", "coreCount", "cores"])
}
