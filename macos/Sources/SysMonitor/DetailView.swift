import SwiftUI
import SysMonitorCore

struct DetailView: View {
    private static let rowHeight: CGFloat = 76
    private static let maxListHeight: CGFloat = 520

    @ObservedObject var engine: SamplingEngine
    let onCloseDetail: () -> Void
    let onQuitRequest: () -> Void

    var body: some View {
        VStack(spacing: 0) {
            Text("系統資源監控")
                .font(.system(size: 13, weight: .semibold))
                .padding(.vertical, 10)
            Divider()
            list
            Divider()
            footer
        }
        .frame(width: 360)
        .preferredColorScheme(.dark)
    }

    @ViewBuilder private var list: some View {
        if let snapshot = engine.detailSnapshot {
            let rows = DetailRows.build(from: snapshot)
            ScrollView {
                VStack(spacing: 0) {
                    ForEach(rows) { row in
                        MetricRowView(row: row).frame(height: Self.rowHeight)
                    }
                }
            }
            .frame(height: min(CGFloat(rows.count) * Self.rowHeight, Self.maxListHeight))
        } else {
            Text("讀取中…")
                .foregroundColor(.secondary)
                .frame(height: Self.rowHeight * 4)
        }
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

    var body: some View {
        HStack(spacing: 12) {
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
                }
            }
            Spacer(minLength: 4)
            Text(row.value)
                .font(.system(size: row.percent == nil ? 13 : 22, weight: .bold, design: .rounded).monospacedDigit())
                .foregroundColor(HourglassMeter.accentColor(for: row.percent))
                .lineLimit(1)
                .fixedSize()
        }
        .padding(.horizontal, 14)
    }
}
