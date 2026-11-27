import CoreGraphics
import Foundation

public enum GridLayout {
    public static let columnWidth: Double = 300

    /// 依內容寬度決定欄數，至少 1 欄。
    public static func columnCount(width: Double) -> Int {
        guard width.isFinite, width >= columnWidth else { return 1 }
        return Int(width / columnWidth)
    }
}

public enum IconClickAction: Equatable {
    case show, close
}

/// 螢幕上的一個視窗；bounds 只需與其他項目使用同一座標系。
public struct ScreenWindow: Equatable {
    public let number: Int
    public let layer: Int
    public let bounds: CGRect
    public let alpha: Double

    public init(number: Int, layer: Int, bounds: CGRect, alpha: Double) {
        self.number = number
        self.layer = layer
        self.bounds = bounds
        self.alpha = alpha
    }
}

public enum DetailWindowPolicy {
    /// 看得完整的視窗，點圖示就關閉；被蓋住、最小化或未開啟則叫到最前面。
    /// 不看焦點：點選單列圖示時，系統不保證本程式仍是作用中程式。
    public static func iconClick(isVisible: Bool, isMiniaturized: Bool, isCovered: Bool) -> IconClickAction {
        isVisible && !isMiniaturized && !isCovered ? .close : .show
    }

    /// 同一層級是否有其他視窗壓在上面。畫面上找不到該視窗（例如在其他桌面）也算被蓋住。
    /// - Parameter frontToBack: 目前畫面上的視窗，最上層在前。
    public static func isCovered(windowNumber: Int, frontToBack: [ScreenWindow]) -> Bool {
        guard let index = frontToBack.firstIndex(where: { $0.number == windowNumber }) else { return true }
        let target = frontToBack[index]
        return frontToBack[..<index].contains { other in
            let overlap = other.bounds.intersection(target.bounds)
            return other.layer == target.layer && other.alpha > 0
                && !overlap.isNull && overlap.width >= 1 && overlap.height >= 1
        }
    }

    /// 被其他視窗蓋住仍算開著；關閉或最小化才降為只取圖示資料。
    public static func samplesFully(isVisible: Bool, isMiniaturized: Bool) -> Bool {
        isVisible && !isMiniaturized
    }
}

/// 視窗位置計算。座標採 AppKit 慣例（原點在左下）。
public enum WindowPlacement {
    private static let titleBarHeight: CGFloat = 28
    /// 標題列至少露出這麼多，使用者才拖得到
    private static let reachableSize = CGSize(width: 80, height: 14)

    /// 使用者縮放時的下限。
    public static func clampedSize(_ proposed: CGSize, minimum: CGSize) -> CGSize {
        CGSize(width: max(proposed.width, minimum.width), height: max(proposed.height, minimum.height))
    }

    /// 第一次開啟：置於選單列圖示（anchor）正下方，並留在螢幕內。
    public static func initialFrame(anchor: CGRect, size: CGSize, screen: CGRect) -> CGRect {
        let width = min(size.width, screen.width)
        let height = min(size.height, screen.height)
        let x = min(max(anchor.midX - width / 2, screen.minX), screen.maxX - width)
        let y = max(min(anchor.minY, screen.maxY) - height, screen.minY)
        return CGRect(x: x, y: y, width: width, height: height)
    }

    /// 修正儲存的位置：大小夾在最小值與螢幕之間；拖不到標題列時移到主螢幕中央。
    /// - Parameter screens: 各螢幕可見範圍，第一個是主螢幕。
    public static func restoredFrame(_ frame: CGRect, minimumSize: CGSize, screens: [CGRect]) -> CGRect {
        guard let main = screens.first else { return frame }
        let titleBar = CGRect(x: frame.minX, y: frame.maxY - titleBarHeight,
                              width: frame.width, height: titleBarHeight)
        let home = screens.first { screen in
            let visible = titleBar.intersection(screen)
            return !visible.isNull
                && visible.width >= reachableSize.width
                && visible.height >= reachableSize.height
        }
        let target = home ?? main
        let width = max(minimumSize.width, min(frame.width, target.width))
        let height = max(minimumSize.height, min(frame.height, target.height))
        guard home != nil else {
            return CGRect(x: main.midX - width / 2, y: main.midY - height / 2, width: width, height: height)
        }
        // 保持左上角不動
        return CGRect(x: frame.minX, y: frame.maxY - height, width: width, height: height)
    }
}
