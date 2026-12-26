// swift-tools-version: 5.9
import PackageDescription

let package = Package(
    name: "MouseMoverMac",
    platforms: [
        .macOS(.v13),
    ],
    products: [
        .library(
            name: "MouseMoverMacCore",
            targets: ["MouseMoverMacCore"]
        ),
        .executable(
            name: "MouseMoverMac",
            targets: ["MouseMoverMac"]
        ),
    ],
    targets: [
        .target(
            name: "MouseMoverMacCore",
            dependencies: [],
            path: "Sources/MouseMoverMacCore"
        ),
        .executableTarget(
            name: "MouseMoverMac",
            dependencies: ["MouseMoverMacCore"],
            path: "Sources/MouseMoverMac"
        ),
        .testTarget(
            name: "MouseMoverMacCoreTests",
            dependencies: ["MouseMoverMacCore"],
            path: "Tests/MouseMoverMacCoreTests"
        ),
    ]
)
