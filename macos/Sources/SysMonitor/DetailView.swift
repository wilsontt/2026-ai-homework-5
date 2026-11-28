import SwiftUI
import SysMonitorCore

struct DetailView: View {
    private static let rowHeight: CGFloat = 76

    @ObservedObject var engine: SamplingEngine
    @ObservedObject var windowState: DetailWindowState
    @ObservedObject var topApps: TopAppsEngine
    let onCloseDetail: () -> Void
    let onQuitRequest: () -> Void

    var body: some View {
        VStack(spacing: 0) {
            header
            Divider()
            content
                .frame(maxWidth: .infinity, maxHeight: .infinity)
            Divider()
            footer
        }
        .frame(minWidth: 320, maxWidth: .infinity, minHeight: 360, maxHeight: .infinity)
        .preferredColorScheme(.dark)
    }

    private var header: some View {
        Text(TopAppsText.windowTitle(item: topApps.itemName))
            .font(.system(size: 13, weight: .semibold))
            .lineLimit(1)
            .truncationMode(.middle)
            .padding(.horizontal, 76) // 左右對稱留白，長名稱不蓋到置頂開關
            .frame(maxWidth: .infinity)
            .overlay(alignment: .trailing) {
                Toggle("置頂", isOn: $windowState.isPinned)
                    .toggleStyle(.switch)
                    .controlSize(.mini)
                    .font(.system(size: 11))
                    .padding(.trailing, 12)
            }
            .padding(.vertical, 10)
    }

    /// 點了某一列就以前 10 名清單蓋住列表。
    @ViewBuilder private var content: some View {
        if let category = topApps.category {
            TopAppsView(category: category, engine: topApps, snapshot: engine.detailSnapshot)
        } else {
            list
        }
    }

    @ViewBuilder private var list: some View {
        if let snapshot = engine.detailSnapshot {
            let rows = DetailRows.build(from: snapshot)
            GeometryReader { proxy in
                ScrollView {
                    LazyVGrid(columns: columns(width: proxy.size.width), spacing: 0) {
                        ForEach(rows) { row in
                            rowButton(row)
                        }
                    }
                }
            }
        } else {
            Text("讀取中…")
                .foregroundColor(.secondary)
        }
    }

    @ViewBuilder private func rowButton(_ row: DetailRow) -> some View {
        if let category = TopCategory(rowID: row.id) {
            Button {
                topApps.open(category, itemName: row.title)
            } label: {
                MetricRowView(row: row)
                    .frame(height: Self.rowHeight)
                    .contentShape(Rectangle())
            }
            .buttonStyle(.plain)
            .onHover { inside in
                if inside { NSCursor.pointingHand.set() } else { NSCursor.arrow.set() }
            }
            .accessibilityHint("顯示\(TopAppsText.title(category))")
        } else {
            MetricRowView(row: row).frame(height: Self.rowHeight)
        }
    }

    private func columns(width: CGFloat) -> [GridItem] {
        Array(repeating: GridItem(.flexible(), spacing: 0),
              count: GridLayout.columnCount(width: Double(width)))
    }

    private var footer: some View {
        VStack(spacing: 8) {
            Picker("更新頻率", selection: $engine.refreshInterval) {
                ForEach(SettingsStore.intervals, id: \.self) { value in
                    Text(value < 1 ? "0.5 秒" : "\(Int(value)) 秒").tag(value)
                }
            }
            .pickerStyle(.segmented)
            Picker("網路基準", selection: $engine.networkScaleMbps) {
                ForEach(SettingsStore.scales, id: \.self) { value in
                    Text(value >= 1000 ? "1 Gbps" : "\(Int(value)) Mbps").tag(value)
                }
            }
            .pickerStyle(.segmented)
            HStack {
                Button("關閉明細（留在選單列）", action: onCloseDetail)
                Spacer()
                Button("關閉常駐圖示／結束…", action: onQuitRequest)
            }
        }
        .font(.system(size: 11))
        .padding(12)
    }
}

private struct MetricRowView: View {
    let row: DetailRow

    /// 文字欄固定寬度：數字緊跟在後面並上下對齊，不隨欄寬被推到最右邊
    private static let textWidth: CGFloat = 116

    var body: some View {
        HStack(spacing: 10) {
            HourglassMeter(percent: row.percent)
            VStack(alignment: .leading, spacing: 2) {
                Text(row.title)
                    .font(.system(size: 12, weight: .semibold))
                    .lineLimit(1)
                    .truncationMode(.middle)
                ForEach(Array(row.details.enumerated()), id: \.offset) { _, detail in
                    Text(detail)
                        .font(.system(size: 10).monospacedDigit())
                        .foregroundColor(.secondary)
                        .lineLimit(1)
                        .minimumScaleFactor(0.8)
                }
            }
            .frame(width: Self.textWidth, alignment: .leading)
            VStack(alignment: .leading, spacing: 2) {
                Text(row.value)
                    .font(.system(size: row.percent == nil ? 13 : 22, weight: .bold, design: .rounded)
                        .monospacedDigit())
                    .foregroundColor(HourglassMeter.accentColor(for: row.percent))
                    .lineLimit(1)
                    .minimumScaleFactor(0.7)
                if row.isEstimate {
                    EstimateBadge()
                }
            }
            Spacer(minLength: 0)
        }
        .padding(.horizontal, 14)
    }
}
