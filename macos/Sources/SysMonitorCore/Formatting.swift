import Foundation

public enum Formatting {
    /// 記憶體：1024 進位（同「活動監視器」）。
    public static func memory(_ bytes: UInt64) -> String { capacity(bytes, base: 1024) }

    /// 磁碟：1000 進位（同 Finder）。
    public static func storage(_ bytes: UInt64) -> String { capacity(bytes, base: 1000) }

    public static func speed(_ bytesPerSec: Double) -> String {
        let value = max(0, bytesPerSec)
        // 以四捨五入後的結果決定單位，避免出現「1024 B/s」「1024 KB/s」
        if value.rounded() < 1024 { return String(format: "%.0f B/s", value) }
        if (value / 1024).rounded() < 1024 { return String(format: "%.0f KB/s", value / 1024) }
        return String(format: "%.1f MB/s", value / 1_048_576)
    }

    private static func capacity(_ bytes: UInt64, base: Double) -> String {
        let mega = Double(bytes) / (base * base)
        // 不足 1 GB 用 MB，避免小型磁碟區顯示 0.0 GB
        if mega.rounded() < base { return String(format: "%.0f MB", mega) }
        let giga = mega / base
        // 999.95 GB 以上四捨五入會變成 1000.0 GB，改用 TB
        if giga < 999.95 { return String(format: "%.1f GB", giga) }
        return String(format: "%.2f TB", giga / base)
    }
}
