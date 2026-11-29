import Foundation
import IOKit

/// 讀各行程累計 GPU 時間（IORegistry），不需管理員權限；主面板與排行共用。
enum DarwinGPUTimes {
    static func read() -> [GPUClientTime]? {
        var iterator: io_iterator_t = 0
        guard IOServiceGetMatchingServices(kIOMainPortDefault, IOServiceMatching("IOAccelerator"),
                                           &iterator) == KERN_SUCCESS else { return nil }
        defer { IOObjectRelease(iterator) }
        var result: [GPUClientTime] = []
        while case let accelerator = IOIteratorNext(iterator), accelerator != 0 {
            defer { IOObjectRelease(accelerator) }
            var children: io_iterator_t = 0
            guard IORegistryEntryGetChildIterator(accelerator, kIOServicePlane, &children) == KERN_SUCCESS
            else { continue }
            defer { IOObjectRelease(children) }
            // 每個使用 GPU 的行程在加速器下有一個或多個 user client
            while case let client = IOIteratorNext(children), client != 0 {
                defer { IOObjectRelease(client) }
                guard let creator = property(client, "IOUserClientCreator") as? String,
                      let pid = TopParsing.gpuCreator(creator),
                      let usage = property(client, "AppUsage") as? [[String: Any]],
                      let nanos = TopParsing.gpuClientNanos(usage) else { continue }
                var id: UInt64 = 0
                guard IORegistryEntryGetRegistryEntryID(client, &id) == KERN_SUCCESS else { continue }
                result.append(GPUClientTime(id: id, pid: pid, nanos: nanos))
            }
        }
        // 完全沒有任何用量欄位代表此硬體不提供
        return result.isEmpty ? nil : result
    }

    private static func property(_ entry: io_registry_entry_t, _ key: String) -> Any? {
        IORegistryEntryCreateCFProperty(entry, key as CFString, kCFAllocatorDefault, 0)?.takeRetainedValue()
    }
}
