// swift-tools-version: 5.9
import PackageDescription

let package = Package(
    name: "SysMonitor",
    platforms: [.macOS(.v13)],
    targets: [
        .target(name: "SysMonitorCore"),
        .executableTarget(name: "SysMonitor", dependencies: ["SysMonitorCore"]),
        .testTarget(name: "SysMonitorCoreTests", dependencies: ["SysMonitorCore"]),
    ]
)
