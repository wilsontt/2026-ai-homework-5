import SwiftUI
import SysMonitorCore

/// 蓋在明細列表上的前 10 名清單。
struct TopAppsView: View {
    let category: TopCategory
    @ObservedObject var engine: TopAppsEngine

    var body: some View {
        VStack(spacing: 0) {
            header
            Divider()
            content
                .frame(maxWidth: .infinity, maxHeight: .infinity)
        }
    }

    private var header: some View {
        HStack(spacing: 8) {
            Button("‹ 返回") { engine.close() }
                .keyboardShortcut(.cancelAction)
            Text(TopAppsText.title(category))
                .font(.system(size: 13, weight: .semibold))
                .lineLimit(1)
            if category == .battery || category == .thermal {
                Text("推估")
                    .font(.system(size: 10, weight: .semibold))
                    .padding(.horizontal, 6)
                    .padding(.vertical, 2)
                    .background(Capsule().stroke(Color.orange))
                    .foregroundColor(.orange)
            }
            Spacer(minLength: 0)
        }
        .font(.system(size: 11))
        .padding(.horizontal, 12)
        .padding(.vertical, 8)
    }

    @ViewBuilder private var content: some View {
        if let result = engine.result {
            ScrollView {
                VStack(alignment: .leading, spacing: 8) {
                    if result.apps.isEmpty {
                        Text("目前沒有活動")
                            .foregroundColor(.secondary)
                    }
                    ForEach(Array(result.apps.enumerated()), id: \.offset) { index, app in
                        TopAppRow(rank: index + 1, app: app)
                    }
                    if let note = result.note {
                        Text(note)
                            .font(.system(size: 10))
                            .foregroundColor(.secondary)
                            .fixedSize(horizontal: false, vertical: true)
                    }
                }
                .frame(maxWidth: .infinity, alignment: .leading)
                .padding(12)
            }
        } else {
            Text(engine.failed ? DetailRows.unavailableText : "讀取中…")
                .foregroundColor(.secondary)
        }
    }
}

private struct TopAppRow: View {
    let rank: Int
    let app: TopApp

    var body: some View {
        VStack(spacing: 3) {
            HStack(spacing: 8) {
                Text("\(rank)")
                    .foregroundColor(.secondary)
                    .frame(width: 18, alignment: .trailing)
                Text(app.name)
                    .lineLimit(1)
                    .truncationMode(.middle)
                Spacer(minLength: 8)
                Text(TopAppsText.value(app.value, unit: app.unit))
                    .fontWeight(.semibold)
            }
            .font(.system(size: 12).monospacedDigit())
            GeometryReader { proxy in
                Capsule()
                    .fill(HourglassMeter.accentColor(for: app.share * 100))
                    .frame(width: max(2, proxy.size.width * CGFloat(min(1, max(0, app.share)))))
            }
            .frame(height: 3)
            .padding(.leading, 26)
            .accessibilityHidden(true)
        }
        .accessibilityElement(children: .combine)
    }
}
