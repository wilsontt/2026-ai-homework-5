import AppKit
import SwiftUI
import SysMonitorCore

extension NSColor {
    /// 0xRRGGBB
    convenience init(hex: UInt32) {
        self.init(srgbRed: CGFloat((hex >> 16) & 0xFF) / 255,
                  green: CGFloat((hex >> 8) & 0xFF) / 255,
                  blue: CGFloat(hex & 0xFF) / 255, alpha: 1)
    }
}

/// 9 階沙漏色條；明細視窗與選單列圖示共用同一套繪製參數。
struct HourglassMeter: View {
    let percent: Double?
    var width: CGFloat = 40
    var height: CGFloat = 54

    var body: some View {
        let lit = Hourglass.litCount(percent)
        let barHeight = max(2.2, height * 0.068)
        let spacing = (height - barHeight * CGFloat(Hourglass.segmentCount)) / CGFloat(Hourglass.segmentCount - 1)
        VStack(spacing: spacing) {
            ForEach((0..<Hourglass.segmentCount).reversed(), id: \.self) { index in
                Capsule()
                    .fill(Color(nsColor: Self.color(index: index, lit: lit)))
                    .frame(width: width * Hourglass.widthRatios[index], height: barHeight)
            }
        }
        .frame(width: width, height: height)
        .accessibilityElement()
        .accessibilityLabel(percent.map { "使用量 \(Int($0.rounded()))%" } ?? "無法讀取")
    }

    static func accentColor(for percent: Double?) -> Color {
        guard let index = Hourglass.accentIndex(percent) else { return .secondary }
        return Color(nsColor: NSColor(hex: Hourglass.litColors[index]))
    }

    static func statusImage(percent: Double?) -> NSImage {
        let lit = Hourglass.litCount(percent)
        let image = NSImage(size: NSSize(width: 14, height: 17), flipped: false) { rect in
            let barHeight: CGFloat = 1.3
            let spacing = (rect.height - 1 - barHeight * 9) / 8
            for index in 0..<Hourglass.segmentCount {
                let barWidth = rect.width * Hourglass.widthRatios[index]
                let bar = NSRect(x: (rect.width - barWidth) / 2,
                                 y: 0.5 + CGFloat(index) * (barHeight + spacing),
                                 width: barWidth, height: barHeight)
                color(index: index, lit: lit).setFill()
                NSBezierPath(roundedRect: bar, xRadius: barHeight / 2, yRadius: barHeight / 2).fill()
            }
            return true
        }
        image.isTemplate = false
        return image
    }

    private static func color(index: Int, lit: Int) -> NSColor {
        NSColor(hex: index < lit ? Hourglass.litColors[index] : Hourglass.unlitColor)
    }
}
