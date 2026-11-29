import Foundation
import Testing
@testable import SysMonitorCore

@Test func gpuPicksBusiestAndClamps() {
    let info = Calculations.gpu([RawGPU(name: "A", utilization: 10), RawGPU(name: "B", utilization: 130)])
    #expect(info.name == "B")
    #expect(info.usagePercent == 100)
}

@Test func gpuWithoutReadingKeepsName() {
    for bad: Double? in [nil, .nan, -1] {
        let info = Calculations.gpu([RawGPU(name: "A", utilization: bad)])
        #expect(info.name == "A")
        #expect(info.usagePercent == nil)
    }
    #expect(Calculations.gpu([]) == .unavailable)
}

private func values(current: Int? = 83, max: Int? = 100, nominal: Int? = 8605, rawMax: Int? = 8361,
                    design: Int? = 8579, cycles: Int? = 60, external: Bool? = true,
                    charging: Bool? = false) -> BatteryValues {
    BatteryValues(currentCapacity: current, maxCapacity: max, nominalCapacity: nominal, rawMaxCapacity: rawMax,
                  designCapacity: design, cycleCount: cycles, externalConnected: external, isCharging: charging)
}

@Test func batteryValues() {
    let info = Calculations.battery(.present(values()), powerMode: "automatic")
    #expect(info.present == true)
    #expect(info.chargePercent == 83)
    #expect(info.healthPercent == 100) // 超過設計容量時上限 100
    #expect(info.cycleCount == 60)
    #expect(info.powerMode == "automatic")
    #expect(info.powerSource == "ac")
}

@Test func batteryHealthFallsBackToRawCapacity() {
    let info = Calculations.battery(.present(values(nominal: nil)), powerMode: nil)
    #expect(abs((info.healthPercent ?? -1) - 8361.0 / 8579.0 * 100) < 1e-9)
}

@Test func batteryInvalidNumbersAreNil() {
    let info = Calculations.battery(
        .present(values(current: -1, max: 0, nominal: 0, rawMax: nil, design: 0, cycles: -5, external: nil)),
        powerMode: nil)
    #expect(info.present == true)
    #expect(info.chargePercent == nil)
    #expect(info.healthPercent == nil)
    #expect(info.cycleCount == nil)
    #expect(info.powerSource == nil)
}

@Test func batteryPowerSources() {
    func source(_ external: Bool?, _ charging: Bool?) -> String? {
        Calculations.battery(.present(values(external: external, charging: charging)), powerMode: nil).powerSource
    }
    #expect(source(false, false) == "battery")
    #expect(source(true, true) == "acCharging")
    #expect(source(true, nil) == "ac")
}

@Test func missingBatteryDiffersFromUnreadable() {
    let absent = Calculations.battery(.absent, powerMode: "automatic")
    #expect(absent.present == false)
    #expect(absent.chargePercent == nil)
    #expect(Calculations.battery(nil, powerMode: "automatic") == .unavailable)
}

@Test func powerModeFromPMSet() {
    func mode(_ output: String?, low: Bool = false) -> String? {
        Calculations.powerMode(pmsetOutput: output, lowPowerEnabled: low)
    }
    #expect(mode("Currently in use:\n powermode            0\n womp 1\n") == "automatic")
    #expect(mode(" powermode 1") == "low")
    #expect(mode(" powermode 2") == "high")
    #expect(mode(" lowpowermode 0") == "automatic")
    #expect(mode(" lowpowermode 1") == "low")
    #expect(mode(" powermode 0", low: true) == "low")
    #expect(mode(" powermode 7") == nil)
    #expect(mode("SleepDisabled 0") == nil)
    #expect(mode(nil) == nil)
    #expect(mode(nil, low: true) == "low")
}

@Test func thermalAveragesValidSensorsByGroup() {
    let info = Calculations.thermal(RawThermal(
        temperatures: ["Tp01": 50, "Te05": 60, "Tp00": -4, "Tp02": 0, "Tp0m": 5.2, "Tpxx": .nan, "Tp99": 200,
                       "Tg04": 40, "Tg05": 44, "TH0x": 34, "TH1a": 0, "TaLP": 90],
        fanCount: 2, fanRPMs: [1357, 0]))
    #expect(info.cpuCelsius == 55)
    #expect(info.gpuCelsius == 42)
    #expect(info.diskCelsius == 34)
    #expect(info.hasFan == true)
    #expect(info.fans == [FanInfo(rpm: 1357), FanInfo(rpm: 0)])
}

@Test func fanlessAndUnreadableFans() {
    let fanless = Calculations.thermal(RawThermal(temperatures: [:], fanCount: 0, fanRPMs: []))
    #expect(fanless.hasFan == false)
    #expect(fanless.fans == [])
    #expect(fanless.cpuCelsius == nil)
    let broken = Calculations.thermal(RawThermal(temperatures: [:], fanCount: 2, fanRPMs: [.nan, -1]))
    #expect(broken.hasFan == true)
    #expect(broken.fans == nil)
    let unknown = Calculations.thermal(RawThermal(temperatures: [:], fanCount: nil, fanRPMs: []))
    #expect(unknown.hasFan == nil)
    #expect(unknown.fans == nil)
    #expect(Calculations.thermal(nil) == .unavailable)
}

@Test func smcValuesDecode() {
    #expect(SMCValue.decode(type: "flt ", bytes: [0, 0, 9, 66]) == 34.25)
    #expect(SMCValue.decode(type: "ui8 ", bytes: [2]) == 2)
    #expect(SMCValue.decode(type: "ui32", bytes: [0, 0, 13, 186]) == 3514)
    #expect(SMCValue.decode(type: "flt ", bytes: [0, 0]) == nil)
    #expect(SMCValue.decode(type: "ui8 ", bytes: []) == nil)
    #expect(SMCValue.decode(type: "ch8*", bytes: [1, 2, 3, 4]) == nil)
}

@Test func gpuKeepsCoreCount() {
    #expect(Calculations.gpu([RawGPU(name: "A", utilization: 1, coreCount: 40)]).coreCount == 40)
    #expect(Calculations.gpu([RawGPU(name: "A", utilization: 1, coreCount: 0)]).coreCount == nil)
}

// SMC 呼叫失敗而掃不到任何鍵時不可快取，下一輪要重試
@Test func smcKeyScanCachesOnlyTrustworthyResults() {
    func scan(_ names: [String?]) -> (keys: [String], cacheable: Bool) {
        SMCReader.scanTemperatureKeys(count: UInt32(names.count)) { names[Int($0)] }
    }
    #expect(scan(["Tp01", "FNum", "TH0a"]).keys == ["Tp01", "TH0a"])
    #expect(scan(["Tp01", nil]).cacheable)
    #expect(scan(["FNum"]).cacheable) // 確實沒有溫度鍵
    #expect(!scan([nil, nil]).cacheable)
    #expect(!scan(["FNum", nil]).cacheable)
}
