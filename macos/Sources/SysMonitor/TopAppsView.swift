import SwiftUI
import SysMonitorCore

/// 蓋在明細列表上的前 10 名清單。
struct TopAppsView: View {
    let category: TopCategory
    @ObservedObject var engine: TopAppsEngine
    /// 主面板的最新樣本，用於清單上方的 CPU／GPU 區塊
    let snapshot: Snapshot?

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
                EstimateBadge()
            }
            Spacer(minLength: 0)
        }
        .font(.system(size: 11))
        .padding(.horizontal, 12)
        .padding(.vertical, 8)
    }

    /// 上方區塊不必等排行取樣完成，一起放在捲動區內。
    private var content: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 0) {
                summary
                ranking
                    .padding(.horizontal, 6) // 加上列內距後與標題對齊
                    .padding(.vertical, 8)
            }
            .frame(maxWidth: .infinity, alignment: .leading)
        }
    }

    @ViewBuilder private var summary: some View {
        if let snapshot {
            switch category {
            case .cpu where !snapshot.cpu.cores.isEmpty:
                CoreUsageView(groups: CoreGroups.build(snapshot.cpu.cores))
                Divider()
            case .gpu:
                VStack(alignment: .leading, spacing: 4) {
                    Text(TopAppsText.gpuSummary(snapshot.gpu))
                        .font(.system(size: 12, weight: .semibold).monospacedDigit())
                    Text(TopAppsText.gpuPerCoreNote)
                        .font(.system(size: 10))
                        .foregroundColor(.secondary)
                }
                .padding(.horizontal, 14)
                .padding(.vertical, 8)
                Divider()
            default:
                EmptyView()
            }
        }
    }

    @ViewBuilder private var ranking: some View {
        if let result = engine.result {
            VStack(alignment: .leading, spacing: 0) {
                if result.apps.isEmpty {
                    Text("目前沒有活動")
                        .foregroundColor(.secondary)
                }
                ForEach(Array(result.apps.enumerated()), id: \.offset) { index, app in
                    TopAppRow(rank: index + 1, app: app)
                        .padding(.horizontal, 6)
                        .padding(.vertical, 5)
                        // 隔列加底色，方便橫向對照名稱與數值
                        .background(RoundedRectangle(cornerRadius: 5)
                            .fill(Color.white.opacity(index.isMultiple(of: 2) ? 0 : 0.08)))
                }
                if let note = result.note {
                    Text(note)
                        .font(.system(size: 10))
                        .foregroundColor(.secondary)
                        .fixedSize(horizontal: false, vertical: true)
                        .padding(.horizontal, 6)
                        .padding(.top, 8)
                }
            }
            .frame(maxWidth: .infinity, alignment: .leading)
        } else {
            Text(engine.failed ? DetailRows.unavailableText : "讀取中…")
                .foregroundColor(.secondary)
                .frame(maxWidth: .infinity)
        }
    }
}

/// 「推估」標籤。
struct EstimateBadge: View {
    var body: some View {
        Text("推估")
            .font(.system(size: 10, weight: .semibold))
            .padding(.horizontal, 6)
            .padding(.vertical, 2)
            .background(Capsule().stroke(Color.orange))
            .foregroundColor(.orange)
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
