/// 9 階沙漏色條規則（規格 5.1）。索引 0 為最下階。
public enum Hourglass {
    public static let segmentCount = 9
    public static let widthRatios: [Double] = [1.00, 0.67, 0.49, 0.34, 0.25, 0.34, 0.49, 0.67, 1.00]
    /// 0xRRGGBB
    public static let litColors: [UInt32] = [
        0x18B852, 0x4EC457, 0x92C95A, 0xC9C84A, 0xF7B93A, 0xF58B33, 0xF26D32, 0xEE5B35, 0xEB4D3D,
    ]
    public static let unlitColor: UInt32 = 0x535353

    /// 點亮階數；讀不到或非有限值回傳 0。
    public static func litCount(_ percent: Double?) -> Int {
        guard let percent, percent.isFinite else { return 0 }
        let clamped = min(100, max(0, percent))
        guard clamped >= 0.5 else { return 0 }
        let level = Int((clamped / 100 * Double(segmentCount)).rounded())
        return min(segmentCount, max(1, level))
    }

    /// 數值文字取色用的階層索引；0% 仍用最低階顏色，nil 代表讀不到。
    public static func accentIndex(_ percent: Double?) -> Int? {
        guard let percent, percent.isFinite else { return nil }
        return max(0, litCount(percent) - 1)
    }
}
