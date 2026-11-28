import Foundation
import Testing
@testable import SysMonitorCore

private struct Vectors: Decodable {
    struct Case: Decodable { let percent: Double?; let lit: Int }
    let cases: [Case]
}

@Test func litCountMatchesSharedVectors() throws {
    // macos/Tests/SysMonitorCoreTests/<本檔> → 專案根目錄
    var root = URL(fileURLWithPath: #filePath)
    for _ in 0..<4 { root.deleteLastPathComponent() }
    let data = try Data(contentsOf: root.appendingPathComponent("spec/hourglass.json"))
    let vectors = try JSONDecoder().decode(Vectors.self, from: data)
    #expect(!vectors.cases.isEmpty)
    for c in vectors.cases {
        #expect(Hourglass.litCount(c.percent) == c.lit, "percent: \(String(describing: c.percent))")
    }
}

@Test func nonFiniteIsUnlit() {
    #expect(Hourglass.litCount(.nan) == 0)
    #expect(Hourglass.litCount(.infinity) == 0)
}

@Test func paletteHasNineEntries() {
    #expect(Hourglass.widthRatios.count == 9)
    #expect(Hourglass.litColors.count == 9)
    #expect(Hourglass.litColors.first == 0x18B852)
    #expect(Hourglass.litColors.last == 0xEB4D3D)
    #expect(Hourglass.widthRatios[4] == 0.25)
}

@Test func accentFollowsLitLevelButKeepsColorAtZero() {
    // 充滿電時色條為 0，數值仍要有顏色；只有讀不到才回傳 nil
    #expect(Hourglass.accentIndex(nil) == nil)
    #expect(Hourglass.accentIndex(0) == 0)
    #expect(Hourglass.accentIndex(100) == 8)
}
