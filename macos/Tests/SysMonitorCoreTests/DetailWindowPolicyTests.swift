import CoreGraphics
import Foundation
import Testing
@testable import SysMonitorCore

private let mainScreen = CGRect(x: 0, y: 0, width: 1440, height: 875)
private let minimum = CGSize(width: 320, height: 360)

@Test func columnCountFollowsWidth() {
    #expect(GridLayout.columnCount(width: 320) == 1)
    #expect(GridLayout.columnCount(width: 599) == 1)
    #expect(GridLayout.columnCount(width: 600) == 2)
    #expect(GridLayout.columnCount(width: 900) == 3)
    #expect(GridLayout.columnCount(width: 1500) == 5)
    for bad in [0, -10, Double.nan, Double.infinity] {
        #expect(GridLayout.columnCount(width: bad) == 1)
    }
}

@Test func iconClickClosesOnlyActiveWindow() {
    func click(_ visible: Bool, _ miniaturized: Bool, _ active: Bool) -> IconClickAction {
        DetailWindowPolicy.iconClick(isVisible: visible, isMiniaturized: miniaturized, isActive: active)
    }
    #expect(click(true, false, true) == .close)
    #expect(click(true, false, false) == .show)
    #expect(click(false, false, true) == .show)
    #expect(click(true, true, true) == .show)
}

@Test func fullSamplingNeedsOnScreenWindow() {
    #expect(DetailWindowPolicy.samplesFully(isVisible: true, isMiniaturized: false))
    #expect(!DetailWindowPolicy.samplesFully(isVisible: true, isMiniaturized: true))
    #expect(!DetailWindowPolicy.samplesFully(isVisible: false, isMiniaturized: false))
    #expect(!DetailWindowPolicy.samplesFully(isVisible: false, isMiniaturized: true))
}

@Test func initialFrameSitsUnderAnchor() {
    let frame = WindowPlacement.initialFrame(
        anchor: CGRect(x: 700, y: 875, width: 60, height: 24),
        size: CGSize(width: 360, height: 620), screen: mainScreen)
    #expect(frame == CGRect(x: 550, y: 255, width: 360, height: 620))
}

@Test func initialFrameStaysOnScreen() {
    let size = CGSize(width: 360, height: 620)
    let right = WindowPlacement.initialFrame(
        anchor: CGRect(x: 1420, y: 875, width: 60, height: 24), size: size, screen: mainScreen)
    #expect(right.maxX == 1440)
    let left = WindowPlacement.initialFrame(
        anchor: CGRect(x: -20, y: 875, width: 60, height: 24), size: size, screen: mainScreen)
    #expect(left.minX == 0)
    let short = WindowPlacement.initialFrame(
        anchor: CGRect(x: 700, y: 500, width: 60, height: 24), size: size,
        screen: CGRect(x: 0, y: 0, width: 1440, height: 500))
    #expect(short.height == 500)
    #expect(short.minY == 0)
}

@Test func reachableFrameIsKept() {
    let second = CGRect(x: 1440, y: 0, width: 1920, height: 1055)
    let frame = CGRect(x: 1600, y: 200, width: 900, height: 600)
    #expect(WindowPlacement.restoredFrame(frame, minimumSize: minimum, screens: [mainScreen, second]) == frame)
}

@Test func offScreenFrameMovesToMainScreen() {
    let moved = WindowPlacement.restoredFrame(
        CGRect(x: 3000, y: 100, width: 500, height: 600), minimumSize: minimum, screens: [mainScreen])
    #expect(moved == CGRect(x: 470, y: 137.5, width: 500, height: 600))
}

@Test func titleBarAboveScreenIsMoved() {
    let moved = WindowPlacement.restoredFrame(
        CGRect(x: 100, y: 600, width: 500, height: 600), minimumSize: minimum, screens: [mainScreen])
    #expect(mainScreen.contains(moved))
}

@Test func restoredSizeIsClamped() {
    let small = WindowPlacement.restoredFrame(
        CGRect(x: 100, y: 400, width: 100, height: 100), minimumSize: minimum, screens: [mainScreen])
    #expect(small.size == minimum)
    #expect(small.maxY == 500) // 保持左上角
    let large = WindowPlacement.restoredFrame(
        CGRect(x: 0, y: -2125, width: 3000, height: 3000), minimumSize: minimum, screens: [mainScreen])
    #expect(large.size == mainScreen.size)
}

@Test func noScreensKeepsFrame() {
    let frame = CGRect(x: 3000, y: 100, width: 100, height: 100)
    #expect(WindowPlacement.restoredFrame(frame, minimumSize: minimum, screens: []) == frame)
}

@Test func pinnedDefaultsOffAndPersists() {
    let name = "sysmonitor.test.\(UUID().uuidString)"
    let defaults = UserDefaults(suiteName: name)!
    defer { defaults.removePersistentDomain(forName: name) }
    let store = SettingsStore(defaults: defaults)
    #expect(!store.isPinned)
    defaults.set("yes", forKey: "detailWindowPinned")
    #expect(!store.isPinned)
    store.isPinned = true
    #expect(SettingsStore(defaults: defaults).isPinned)
}
