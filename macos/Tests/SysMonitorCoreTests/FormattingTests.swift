import Testing
@testable import SysMonitorCore

@Test func formats() {
    #expect(Formatting.memory(17_179_869_184) == "16.0 GB")
    #expect(Formatting.storage(500_000_000_000) == "500.0 GB")
    #expect(Formatting.storage(2_000_000_000_000) == "2.00 TB")
    #expect(Formatting.speed(512) == "512 B/s")
    #expect(Formatting.speed(2048) == "2 KB/s")
    #expect(Formatting.speed(1_572_864) == "1.5 MB/s")
}

@Test func speedUnitBoundaries() {
    #expect(Formatting.speed(0) == "0 B/s")
    #expect(Formatting.speed(1023.9) == "1 KB/s")
    #expect(Formatting.speed(1_048_575) == "1.0 MB/s")
}

@Test func capacityUnitBoundaries() {
    #expect(Formatting.storage(999_990_000_000) == "1.00 TB")
}

@Test func smallVolumesUseMegabytes() {
    #expect(Formatting.storage(0) == "0 MB")
    #expect(Formatting.storage(10_000_000) == "10 MB")
    #expect(Formatting.storage(999_400_000) == "999 MB")
    #expect(Formatting.storage(999_600_000) == "1.0 GB")
    #expect(Formatting.memory(524_288_000) == "500 MB")
}
