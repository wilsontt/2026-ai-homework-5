import SwiftUI
import SysMonitorCore

/// 各核心使用率環形圖，橫跨整個視窗寬度。
struct CoreUsageView: View {
    private static let diameter: CGFloat = 28
    private static let lineWidth: CGFloat = 4

    let groups: [CoreGroup]

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            Text("各核心")
                .font(.system(size: 12, weight: .semibold))
            ForEach(groups) { group in
                VStack(alignment: .leading, spacing: 4) {
                    HStack {
                        Text(group.title)
                        Spacer()
                        Text(CoreGroups.text(group.averagePercent))
                            .fontWeight(.semibold)
                    }
                    .font(.system(size: 10).monospacedDigit())
                    .foregroundColor(.secondary)
                    LazyVGrid(columns: [GridItem(.adaptive(minimum: Self.diameter, maximum: Self.diameter),
                                                 spacing: 8, alignment: .leading)],
                              alignment: .leading, spacing: 8) {
                        ForEach(group.cores) { core in
                            ring(core)
                        }
                    }
                }
            }
        }
        .padding(.horizontal, 14)
        .padding(.vertical, 6)
        .frame(maxWidth: .infinity, alignment: .leading)
    }

    private func ring(_ core: CoreGroup.Core) -> some View {
        let fraction = CGFloat(min(100, max(0, core.percent ?? 0)) / 100)
        let label = CoreGroups.label(number: core.number, percent: core.percent)
        return ZStack {
            Circle()
                .stroke(Color(nsColor: NSColor(hex: Hourglass.unlitColor)), lineWidth: Self.lineWidth)
            Circle()
                .trim(from: 0, to: fraction)
                .stroke(HourglassMeter.accentColor(for: core.percent), lineWidth: Self.lineWidth)
                .rotationEffect(.degrees(-90)) // 從正上方開始
        }
        .padding(Self.lineWidth / 2)
        .frame(width: Self.diameter, height: Self.diameter)
        .contentShape(Circle())
        .help(label)
        .accessibilityElement()
        .accessibilityLabel(label)
    }
}
