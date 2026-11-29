import Foundation
import Testing
@testable import SysMonitorCore

private func process(_ pid: Int32, _ app: String, start: UInt64 = 1, cpu: UInt64 = 0, ram: UInt64 = 0,
                     disk: UInt64 = 0) -> RawProcess {
    RawProcess(pid: pid, startTime: start, app: AppIdentity(key: app, name: app),
               cpuNanos: cpu, footprintBytes: ram, diskBytes: disk)
}

private func sample(_ seconds: TimeInterval, _ processes: [RawProcess]? = [], hidden: Int = 0,
                    gpu: [Int32: UInt64]? = nil, traffic: [Int32: RawTraffic]? = nil) -> TopSample {
    TopSample(time: Date(timeIntervalSince1970: seconds),
              list: processes.map { ProcessList(processes: $0, hiddenCount: hidden) },
              gpuClients: gpu?.map { GPUClientTime(id: UInt64($0.key), pid: $0.key, nanos: $0.value) },
              traffic: traffic)
}

private func rank(_ category: TopCategory, _ previous: TopSample?, _ current: TopSample) -> TopAppsResult? {
    TopRanking.rank(category, previous: previous, current: current, coreCount: 8, totalMemory: 1000)
}

@Test func categoryFromRowID() {
    #expect(TopCategory(rowID: "cpu") == .cpu)
    #expect(TopCategory(rowID: "volume:/Volumes/USB") == .disk)
    #expect(TopCategory(rowID: "thermal") == .thermal)
    #expect(TopCategory(rowID: "nothing") == nil)
}

@Test func mergesProcessesOfOneApp() {
    let result = rank(.ram, nil, sample(0, [process(1, "A", ram: 100), process(2, "A", ram: 300)]))
    #expect(result?.apps == [TopApp(name: "A", pid: 2, value: 400, unit: "bytes", share: 0.4)])
    #expect(result?.category == "ram")
    #expect(result?.isEstimate == false)
    #expect(result?.note == nil)
}

@Test func keepsTopTen() {
    let processes = (1...12).map { process(Int32($0), "app\($0)", ram: UInt64($0)) }
    let apps = rank(.ram, nil, sample(0, processes))?.apps
    #expect(apps?.count == 10)
    #expect(apps?.first?.name == "app12")
    #expect(apps?.last?.name == "app3")
}

@Test func tiesSortByNameAndZeroIsDropped() {
    let apps = rank(.ram, nil, sample(0, [process(1, "B", ram: 5), process(2, "A", ram: 5), process(3, "C")]))?.apps
    #expect(apps?.map(\.name) == ["A", "B"])
}

@Test func cpuPercentOfWholeMachine() {
    let result = rank(.cpu, sample(0, [process(1, "A")]), sample(1, [process(1, "A", cpu: 2_000_000_000)]))
    #expect(result?.apps.first?.value == 25)
    #expect(result?.apps.first?.unit == "%")
    #expect(result?.apps.first?.share == 0.25)
    #expect(result?.note == "占整台電腦的百分比")
}

@Test func reusedPidIsNotCompared() {
    let result = rank(.cpu, sample(0, [process(1, "A", start: 1)]),
                      sample(1, [process(1, "B", start: 2, cpu: 9_000_000_000)]))
    #expect(result?.apps == [])
}

@Test func decreasingCountersCountAsZero() {
    let cpu = rank(.cpu, sample(0, [process(1, "A", cpu: 500)]), sample(1, [process(1, "A", cpu: 100)]))
    #expect(cpu?.apps == [])
    let gpu = rank(.gpu, sample(0, gpu: [1: 500]), sample(1, gpu: [1: 100]))
    #expect(gpu?.apps == [])
}

@Test func diskSharesAndNotes() {
    let result = rank(.disk, sample(0, [process(1, "A"), process(2, "B")]),
                      sample(2, [process(1, "A", disk: 600), process(2, "B", disk: 200)], hidden: 3))
    #expect(result?.apps.map(\.value) == [300, 100])
    #expect(result?.apps.map(\.share) == [0.75, 0.25])
    #expect(result?.apps.first?.unit == "B/s")
    #expect(result?.note == "全機磁碟讀寫，不分磁碟區；3 個行程因權限無法讀取")
}

@Test func gpuUsesProcessNamesWhenKnown() {
    let result = rank(.gpu, sample(0, gpu: [1: 0, 9: 0]),
                      sample(1, [process(1, "A")], gpu: [1: 100_000_000, 9: 50_000_000]))
    #expect(result?.apps.map(\.name) == ["A", "PID 9"])
    #expect(result?.apps.map(\.value) == [10, 5])
}

@Test func networkMergesByAppAndFallsBackToSourceName() {
    func traffic(_ bytes: UInt64, _ other: UInt64) -> [Int32: RawTraffic] {
        [1: RawTraffic(name: "a-helper", bytes: bytes), 9: RawTraffic(name: "sysd", bytes: other)]
    }
    let result = rank(.network, sample(0, traffic: traffic(0, 0)),
                      sample(1, [process(1, "A")], traffic: traffic(300, 100)))
    #expect(result?.apps.map(\.name) == ["A", "sysd"])
    #expect(result?.apps.map(\.share) == [0.75, 0.25])
}

@Test func rateCategoriesNeedPreviousSample() {
    let current = sample(1, [process(1, "A", ram: 1)], gpu: [:], traffic: [:])
    for category in [TopCategory.cpu, .gpu, .disk, .network, .battery, .thermal] {
        #expect(rank(category, nil, current) == nil)
    }
    #expect(rank(.ram, nil, current) != nil)
    #expect(rank(.cpu, current, current) == nil) // 間隔為 0
}

@Test func missingSourceGivesNil() {
    #expect(rank(.network, sample(0, traffic: [:]), sample(1)) == nil)
    #expect(rank(.gpu, sample(0, gpu: [:]), sample(1)) == nil)
    #expect(rank(.ram, nil, sample(0, nil)) == nil)
}

@Test func estimateScore() {
    let result = rank(.battery, sample(0, [process(1, "A")]),
                      sample(1, [process(1, "A", cpu: 4_000_000_000, disk: 50_000_000)]))
    #expect(result?.isEstimate == true)
    #expect(result?.apps.first?.value == 50)
    #expect(result?.apps.first?.unit == "score")
    #expect(result?.apps.first?.share == 0.5)
    #expect(result?.note == "依 CPU 與磁碟活躍度推估")
    #expect(rank(.thermal, sample(0, [process(1, "A")]), sample(1, [process(1, "A")]))?.isEstimate == true)
}

@Test func parsesNettop() {
    let output = ",bytes_in,bytes_out,\napsd.413,10,5,\nbroken line\nx.y,1,2,\n"
    #expect(TopParsing.nettop(output) == [413: RawTraffic(name: "apsd", bytes: 15)])
    #expect(TopParsing.nettop("") == [:])
}

@Test func parsesAwkwardNames() {
    #expect(TopParsing.nettop("com.kaspersky.k.594,1,2,\n")
            == [594: RawTraffic(name: "com.kaspersky.k", bytes: 3)])
    #expect(TopParsing.nettop("a,b c.7,1,2,\n") == [7: RawTraffic(name: "a,b c", bytes: 3)])
}

@Test func parsesGPUCreator() {
    #expect(TopParsing.gpuCreator("pid 442, WindowServer") == 442)
    #expect(TopParsing.gpuCreator("x") == nil)
    #expect(TopParsing.gpuCreator("pid abc, x") == nil)
}

@Test func appIdentityUsesOutermostBundle() {
    let nested = TopParsing.appIdentity(
        path: "/Applications/A.app/Contents/Frameworks/B.app/Contents/MacOS/B", fallback: "B")
    #expect(nested == AppIdentity(key: "/Applications/A.app", name: "A"))
    #expect(TopParsing.appIdentity(path: "/usr/sbin/cfg", fallback: "cfg") == AppIdentity(key: "cfg", name: "cfg"))
    #expect(TopParsing.appIdentity(path: nil, fallback: "k") == AppIdentity(key: "k", name: "k"))
}

@Test func gpuUsesNamesOfUnreadableProcesses() {
    var current = sample(1, [], gpu: [442: 100_000_000])
    current.list?.hiddenApps = [442: AppIdentity(key: "WindowServer", name: "WindowServer")]
    let result = rank(.gpu, sample(0, gpu: [442: 0]), current)
    #expect(result?.apps.first?.name == "WindowServer")
}

// 三個同 APP 行程各讀寫 100 MB/s：磁碟部分合併後最多 20 分
@Test func estimateScoreCapsAfterMergingProcesses() {
    let before = sample(0, [process(1, "A"), process(2, "A"), process(3, "A")])
    let disk = sample(1, (1...3).map { process(Int32($0), "A", disk: 100_000_000) })
    #expect(rank(.battery, before, disk)?.apps.map(\.value) == [20])
    // CPU 滿載加磁碟全速也不超過 100 分；代表行程取單一分數最高者
    let busy = sample(1, [process(1, "A", cpu: 2_000_000_000, disk: 100_000_000),
                          process(2, "A", cpu: 6_000_000_000, disk: 100_000_000),
                          process(3, "A", disk: 100_000_000)])
    #expect(rank(.thermal, before, busy)?.apps
            == [TopApp(name: "A", pid: 2, value: 100, unit: "score", share: 1)])
}

// 沒有任何累計時間欄位代表硬體不提供，不得當成 0
@Test func gpuClientNanosIsNilWithoutTheCounter() {
    #expect(TopParsing.gpuClientNanos([]) == nil)
    #expect(TopParsing.gpuClientNanos([["API": "Metal"]]) == nil)
    #expect(TopParsing.gpuClientNanos([["accumulatedGPUTime": NSNumber(value: 0)]]) == 0)
    #expect(TopParsing.gpuClientNanos([["accumulatedGPUTime": NSNumber(value: 5)], ["API": "GL"],
                                       ["accumulatedGPUTime": NSNumber(value: 7)]]) == 12)
}
