import SwiftUI

struct DashboardView: View {
    @ObservedObject var monitor: SystemMonitorService
    @Binding var alwaysOnTop: Bool
    var onQuit: () -> Void

    private let backgroundColor = Color(red: 0.09, green: 0.09, blue: 0.10)
    private let cardColor = Color(red: 0.13, green: 0.13, blue: 0.15)
    private let cardBorder = Color.white.opacity(0.08)

    var body: some View {
        VStack(spacing: 12) {
            headerBar

            LazyVGrid(
                columns: [
                    GridItem(.flexible(), spacing: 12),
                    GridItem(.flexible(), spacing: 12)
                ],
                spacing: 12
            ) {
                MetricCardView(
                    title: "CPU",
                    subtitle: "\(monitor.snapshot.cpu.coreCount) Cores",
                    percentage: monitor.snapshot.cpu.usagePercent,
                    primaryValue: String(format: "%.0f", monitor.snapshot.cpu.usagePercent),
                    primaryUnit: "%",
                    detailLine1: String(format: "User %.1f%%", monitor.snapshot.cpu.userPercent),
                    detailLine2: String(format: "Sys %.1f%%", monitor.snapshot.cpu.systemPercent)
                )

                MetricCardView(
                    title: "RAM",
                    subtitle: "Memory",
                    percentage: monitor.snapshot.memory.usagePercent,
                    primaryValue: String(format: "%.0f", monitor.snapshot.memory.usagePercent),
                    primaryUnit: "%",
                    detailLine1: "Used \(ByteFormatting.gigabytes(monitor.snapshot.memory.usedBytes))",
                    detailLine2: "Total \(ByteFormatting.gigabytes(monitor.snapshot.memory.totalBytes))"
                )

                MetricCardView(
                    title: "HDD",
                    subtitle: "Disk (\(monitor.snapshot.disk.mountPath))",
                    percentage: monitor.snapshot.disk.usagePercent,
                    primaryValue: String(format: "%.0f", monitor.snapshot.disk.usagePercent),
                    primaryUnit: "%",
                    detailLine1: "Used \(ByteFormatting.gigabytes(monitor.snapshot.disk.usedBytes))",
                    detailLine2: "Free \(ByteFormatting.gigabytes(monitor.snapshot.disk.availableBytes))"
                )

                let netParts = ByteFormatting.speedValueAndUnit(monitor.snapshot.network.totalBytesPerSec)
                MetricCardView(
                    title: "NETWORK",
                    subtitle: "\(monitor.snapshot.network.interfaceName) · \(Int(monitor.networkScaleMbps))M",
                    percentage: monitor.snapshot.network.usagePercent,
                    primaryValue: netParts.0,
                    primaryUnit: netParts.1,
                    badgePercent: String(format: "%.0f%%", monitor.snapshot.network.usagePercent),
                    detailLine1: "↓ \(ByteFormatting.speed(monitor.snapshot.network.downloadBytesPerSec))",
                    detailLine2: "↑ \(ByteFormatting.speed(monitor.snapshot.network.uploadBytesPerSec))"
                )
            }

            footerBar
        }
        .padding(14)
        .background(backgroundColor)
        .preferredColorScheme(.dark)
    }

    private var headerBar: some View {
        HStack(spacing: 10) {
            HStack(spacing: 8) {
                HourglassMeterView(percentage: max(monitor.snapshot.cpu.usagePercent, monitor.snapshot.memory.usagePercent), width: 14, height: 18)
                VStack(alignment: .leading, spacing: 1) {
                    Text("系統資源監控")
                        .font(.system(size: 13, weight: .semibold))
                        .foregroundColor(.white)
                    Text("\(monitor.snapshot.hostname) · macOS")
                        .font(.system(size: 10))
                        .foregroundColor(.white.opacity(0.5))
                }
            }

            Spacer()

            Button {
                alwaysOnTop.toggle()
            } label: {
                HStack(spacing: 4) {
                    Image(systemName: alwaysOnTop ? "pin.fill" : "pin")
                        .font(.system(size: 10))
                    Text(alwaysOnTop ? "置頂中" : "置頂")
                        .font(.system(size: 10, weight: .medium))
                }
                .padding(.horizontal, 8)
                .padding(.vertical, 4)
                .background(alwaysOnTop ? Color.orange.opacity(0.22) : Color.white.opacity(0.08))
                .foregroundColor(alwaysOnTop ? Color.orange : Color.white.opacity(0.75))
                .clipShape(Capsule())
            }
            .buttonStyle(.plain)
            .help("切換視窗置頂")
        }
    }

    private var footerBar: some View {
        HStack(spacing: 10) {
            HStack(spacing: 6) {
                Text("更新頻率")
                    .font(.system(size: 10))
                    .foregroundColor(.white.opacity(0.5))
                Picker("", selection: $monitor.refreshInterval) {
                    Text("0.5s").tag(0.5)
                    Text("1s").tag(1.0)
                    Text("2s").tag(2.0)
                    Text("5s").tag(5.0)
                }
                .labelsHidden()
                .pickerStyle(.segmented)
                .frame(width: 148)
                .controlSize(.mini)
            }

            Spacer()

            HStack(spacing: 6) {
                Text("網路基準")
                    .font(.system(size: 10))
                    .foregroundColor(.white.opacity(0.5))
                Picker("", selection: $monitor.networkScaleMbps) {
                    Text("100M").tag(100.0)
                    Text("1G").tag(1000.0)
                }
                .labelsHidden()
                .pickerStyle(.segmented)
                .frame(width: 90)
                .controlSize(.mini)
            }

            Button("結束") {
                onQuit()
            }
            .font(.system(size: 10, weight: .medium))
            .buttonStyle(.plain)
            .padding(.horizontal, 8)
            .padding(.vertical, 4)
            .background(Color.white.opacity(0.07))
            .foregroundColor(.white.opacity(0.7))
            .clipShape(RoundedRectangle(cornerRadius: 5))
        }
        .padding(.top, 2)
    }
}

struct MetricCardView: View {
    let title: String
    let subtitle: String
    let percentage: Double
    let primaryValue: String
    let primaryUnit: String
    var badgePercent: String? = nil
    let detailLine1: String
    let detailLine2: String

    private let cardColor = Color(red: 0.13, green: 0.13, blue: 0.15)
    private let cardBorder = Color.white.opacity(0.08)

    var body: some View {
        HStack(spacing: 14) {
            // Left: Hourglass status meter matching 狀態用量圖.png
            HourglassMeterView(percentage: percentage, width: 48, height: 64)
                .padding(.vertical, 4)

            // Right: Numeric display next to the icon
            VStack(alignment: .leading, spacing: 4) {
                HStack(alignment: .firstTextBaseline, spacing: 6) {
                    Text(title)
                        .font(.system(size: 12, weight: .bold))
                        .foregroundColor(.white.opacity(0.9))
                    Text(subtitle)
                        .font(.system(size: 10))
                        .foregroundColor(.white.opacity(0.45))
                        .lineLimit(1)
                }

                HStack(alignment: .firstTextBaseline, spacing: 3) {
                    Text(primaryValue)
                        .font(.system(size: 28, weight: .bold, design: .rounded))
                        .monospacedDigit()
                        .foregroundColor(HourglassMeterView.accentColor(for: percentage))
                        .lineLimit(1)
                        .minimumScaleFactor(0.75)

                    Text(primaryUnit)
                        .font(.system(size: 13, weight: .semibold, design: .rounded))
                        .foregroundColor(.white.opacity(0.75))

                    if let badge = badgePercent {
                        Text(badge)
                            .font(.system(size: 10, weight: .semibold, design: .rounded))
                            .monospacedDigit()
                            .foregroundColor(.white.opacity(0.6))
                            .padding(.horizontal, 5)
                            .padding(.vertical, 2)
                            .background(Color.white.opacity(0.08))
                            .clipShape(Capsule())
                    }
                }

                VStack(alignment: .leading, spacing: 1) {
                    Text(detailLine1)
                        .font(.system(size: 10, design: .monospaced))
                        .foregroundColor(.white.opacity(0.65))
                        .lineLimit(1)
                    Text(detailLine2)
                        .font(.system(size: 10, design: .monospaced))
                        .foregroundColor(.white.opacity(0.5))
                        .lineLimit(1)
                }
            }
            Spacer(minLength: 0)
        }
        .padding(.horizontal, 14)
        .padding(.vertical, 12)
        .frame(maxWidth: .infinity, minHeight: 96, alignment: .leading)
        .background(cardColor)
        .overlay(
            RoundedRectangle(cornerRadius: 12)
                .stroke(cardBorder, lineWidth: 1)
        )
        .clipShape(RoundedRectangle(cornerRadius: 12))
    }
}
