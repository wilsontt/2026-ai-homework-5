// swift-tools-version: 5.9
import PackageDescription

let package = Package(
    name: "SysMonitor",
    platforms: [
        .macOS(.v13)
    ],
    products: [
        .executable(name: "SysMonitor", targets: ["SysMonitor"])
    ],
    targets: [
        .executableTarget(
            name: "SysMonitor",
            path: "Sources/SysMonitor"
        )
    ]
)
