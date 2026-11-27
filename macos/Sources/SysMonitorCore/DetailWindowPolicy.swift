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

public enum DetailWindowPolicy {
    /// 只有正在使用中的視窗，點圖示才關閉；其他情況一律叫到最前面。
    public static func iconClick(isVisible: Bool, isMiniaturized: Bool, isActive: Bool) -> IconClickAction {
        isVisible && !isMiniaturized && isActive ? .close : .show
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
