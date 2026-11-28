import Testing
@testable import SysMonitorCore

@Test func topAppsTitles() {
    #expect(TopCategory.allCases.map(TopAppsText.title) == [
        "CPU 前 10 名", "GPU 前 10 名", "RAM 前 10 名", "磁碟讀寫前 10 名", "網路前 10 名",
        "耗電前 10 名", "發熱前 10 名",
    ])
}

@Test func topAppsValues() {
    #expect(TopAppsText.value(12.34, unit: "%") == "12.3%")
    #expect(TopAppsText.value(1_073_741_824, unit: "bytes") == "1.0 GB")
    #expect(TopAppsText.value(2048, unit: "B/s") == "2 KB/s")
    #expect(TopAppsText.value(42.4, unit: "score") == "42 分")
}

@Test func topAppsValuesTolerateBadNumbers() {
    #expect(TopAppsText.value(-1, unit: "bytes") == "0 MB")
    #expect(TopAppsText.value(.infinity, unit: "bytes") == "無法讀取")
    #expect(TopAppsText.value(.nan, unit: "%") == "無法讀取")
}

@Test func windowTitleNamesOpenedItem() {
    #expect(TopAppsText.windowTitle(item: nil) == "系統資源監控")
    #expect(TopAppsText.windowTitle(item: "MasVidia") == "系統資源監控 · MasVidia")
}

@Test func gpuSummaryStatesNoPerCoreData() {
    let full = GPUInfo(name: "Apple M4 Max", usagePercent: 12.4, coreCount: 40)
    #expect(TopAppsText.gpuSummary(full) == "整體 12% · 40 核心")
    #expect(TopAppsText.gpuSummary(.unavailable) == "整體 無法讀取")
    #expect(TopAppsText.gpuPerCoreNote == "系統不提供 GPU 逐核使用量")
}
