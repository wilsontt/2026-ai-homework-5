import SwiftUI

/// Reproduces the 9-segment hourglass usage meter from 狀態用量圖.png.
/// Bottom bar (index 0) is green; top bar (index 8) is red; unlit bars are dark gray.
struct HourglassMeterView: View {
    let percentage: Double // 0...100
    var width: CGFloat = 46
    var height: CGFloat = 58

    // Relative widths from bottom (index 0) to top (index 8) forming a symmetric hourglass
    private static let widthRatios: [CGFloat] = [
        1.00, // 0: bottom (widest)
        0.67, // 1
        0.49, // 2
        0.34, // 3
        0.25, // 4: center waist (narrowest)
        0.34, // 5
        0.49, // 6
        0.67, // 7
        1.00  // 8: top (widest)
    ]

    // Gradient colors from bottom (green) to top (red), matching 狀態用量圖.png
    private static let barColors: [Color] = [
        Color(red: 0.09, green: 0.72, blue: 0.32), // 0: vibrant green
        Color(red: 0.31, green: 0.77, blue: 0.34), // 1: medium green
        Color(red: 0.58, green: 0.79, blue: 0.35), // 2: yellow-green
        Color(red: 0.79, green: 0.78, blue: 0.29), // 3: olive-yellow
        Color(red: 0.97, green: 0.73, blue: 0.23), // 4: amber-yellow
        Color(red: 0.96, green: 0.55, blue: 0.20), // 5: orange
        Color(red: 0.95, green: 0.42, blue: 0.20), // 6: red-orange
        Color(red: 0.93, green: 0.34, blue: 0.21), // 7: deep red-orange
        Color(red: 0.92, green: 0.27, blue: 0.22)  // 8: vivid red
    ]

    private static let inactiveColor = Color(red: 0.33, green: 0.33, blue: 0.33)

    private var litCount: Int {
        let clamped = min(100.0, max(0.0, percentage))
        if clamped < 0.5 { return 0 }
        return min(9, max(1, Int((clamped / 100.0 * 9.0).rounded())))
    }

    var body: some View {
        let activeBars = litCount
        let barHeight = max(2.2, height * 0.068)
        let spacing = (height - (barHeight * 9.0)) / 8.0

        VStack(spacing: max(1.5, spacing)) {
            ForEach((0..<9).reversed(), id: \.self) { index in
                let isLit = index < activeBars
                let color = isLit ? Self.barColors[index] : Self.inactiveColor
                Capsule(style: .continuous)
                    .fill(color)
                    .frame(width: width * Self.widthRatios[index], height: barHeight)
                    .shadow(color: isLit ? color.opacity(0.45) : .clear, radius: 2.5, x: 0, y: 0)
            }
        }
        .frame(width: width, height: height)
        .animation(.easeOut(duration: 0.22), value: activeBars)
    }

    static func accentColor(for percentage: Double) -> Color {
        let clamped = min(100.0, max(0.0, percentage))
        if clamped < 0.5 { return Color(white: 0.72) }
        let idx = min(8, max(0, Int((clamped / 100.0 * 9.0).rounded()) - 1))
        return barColors[idx]
    }
}
