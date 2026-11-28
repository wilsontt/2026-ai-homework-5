import Darwin
import Foundation

/// 以 macOS 系統呼叫取得原始資料，不需管理員權限。
public struct DarwinMetricsSource: MetricsSource {
    /// mach_host_self() 每次呼叫都會增加 port 參照數，只取一次
    private let host = mach_host_self()
    /// 開啟失敗時為 nil，溫度與風扇顯示無法讀取
    let smc = SMCReader()

    public init() {}

    public func cpuTicks() -> [CPUTicks]? {
        var info: processor_info_array_t?
        var infoCount: mach_msg_type_number_t = 0
        var cpuCount: natural_t = 0
        guard host_processor_info(host, PROCESSOR_CPU_LOAD_INFO, &cpuCount, &info, &infoCount) == KERN_SUCCESS,
              let info else { return nil }
        defer {
            let size = vm_size_t(infoCount) * vm_size_t(MemoryLayout<integer_t>.stride)
            vm_deallocate(mach_task_self_, vm_address_t(bitPattern: info), size)
        }
        return (0..<Int(cpuCount)).map { core in
            let base = core * Int(CPU_STATE_MAX)
            func tick(_ state: Int32) -> UInt32 { UInt32(bitPattern: info[base + Int(state)]) }
            return CPUTicks(user: tick(CPU_STATE_USER), system: tick(CPU_STATE_SYSTEM),
                            idle: tick(CPU_STATE_IDLE), nice: tick(CPU_STATE_NICE))
        }
    }

    public func memoryPages() -> MemoryPages? {
        var stats = vm_statistics64()
        var count = mach_msg_type_number_t(MemoryLayout<vm_statistics64_data_t>.stride / MemoryLayout<integer_t>.stride)
        let result = withUnsafeMutablePointer(to: &stats) { pointer in
            pointer.withMemoryRebound(to: integer_t.self, capacity: Int(count)) {
                host_statistics64(host, HOST_VM_INFO64, $0, &count)
            }
        }
        var pageSize: vm_size_t = 0
        guard result == KERN_SUCCESS, host_page_size(host, &pageSize) == KERN_SUCCESS else { return nil }
        return MemoryPages(
            internalPages: UInt64(stats.internal_page_count),
            purgeable: UInt64(stats.purgeable_count),
            wired: UInt64(stats.wire_count),
            compressed: UInt64(stats.compressor_page_count),
            pageSize: UInt64(pageSize),
            totalBytes: ProcessInfo.processInfo.physicalMemory)
    }

    /// 以 NET_RT_IFLIST2 讀 64 位元計數器，只取啟用中的實體介面 en*。
    public func interfaceCounters() -> [InterfaceCounter]? {
        var mib: [Int32] = [CTL_NET, PF_ROUTE, 0, 0, NET_RT_IFLIST2, 0]
        var length = 0
        guard sysctl(&mib, u_int(mib.count), nil, &length, nil, 0) == 0, length > 0 else { return nil }
        // 兩次呼叫之間介面可能增加，多留一些空間
        length += length / 4
        var buffer = [UInt8](repeating: 0, count: length)
        guard sysctl(&mib, u_int(mib.count), &buffer, &length, nil, 0) == 0 else { return nil }

        return buffer.withUnsafeBytes { raw in
            var counters: [InterfaceCounter] = []
            var offset = 0
            while offset + MemoryLayout<if_msghdr>.size <= length {
                let header = raw.loadUnaligned(fromByteOffset: offset, as: if_msghdr.self)
                let size = Int(header.ifm_msglen)
                guard size > 0 else { break }
                defer { offset += size }
                guard Int32(header.ifm_type) == RTM_IFINFO2,
                      offset + MemoryLayout<if_msghdr2>.size <= length else { continue }
                let message = raw.loadUnaligned(fromByteOffset: offset, as: if_msghdr2.self)
                let required = IFF_UP | IFF_RUNNING
                var nameBuffer = [CChar](repeating: 0, count: Int(IF_NAMESIZE))
                guard message.ifm_flags & required == required,
                      if_indextoname(UInt32(message.ifm_index), &nameBuffer) != nil else { continue }
                let name = String(decoding: nameBuffer.prefix { $0 != 0 }.map { UInt8(bitPattern: $0) }, as: UTF8.self)
                guard name.hasPrefix("en") else { continue }
                counters.append(InterfaceCounter(name: name, received: message.ifm_data.ifi_ibytes,
                                                 sent: message.ifm_data.ifi_obytes))
            }
            return counters
        }
    }

    public func volumes() -> [RawVolume] {
        let keys: [URLResourceKey] = [
            .volumeNameKey, .volumeTotalCapacityKey,
            .volumeAvailableCapacityForImportantUsageKey, .volumeAvailableCapacityKey,
        ]
        let mounted = FileManager.default.mountedVolumeURLs(
            includingResourceValuesForKeys: nil, options: [.skipHiddenVolumes]) ?? []
        // 系統不給清單時（例如受限環境）至少回報根磁碟區
        let urls = mounted.isEmpty ? [URL(fileURLWithPath: "/")] : mounted
        return urls.compactMap { url in
            var url = url
            url.removeAllCachedResourceValues()
            // 先確認是否本機：無回應的網路磁碟查容量可能長時間卡住取樣
            guard (try? url.resourceValues(forKeys: [.volumeIsLocalKey]))?.volumeIsLocal == true,
                  // 讀取途中被退出的磁碟區直接略過
                  let values = try? url.resourceValues(forKeys: Set(keys)) else { return nil }
            return RawVolume(
                name: values.volumeName ?? url.lastPathComponent,
                mountPath: url.path,
                isLocal: true,
                totalBytes: values.volumeTotalCapacity.map(Int64.init),
                importantAvailableBytes: values.volumeAvailableCapacityForImportantUsage,
                basicAvailableBytes: values.volumeAvailableCapacity.map(Int64.init))
        }
    }
}
