import Darwin
import Foundation
import IOKit

/// 以 libproc、IORegistry、nettop 取得各行程用量，不需管理員權限。
public struct DarwinProcessSource: ProcessSource {
    private static let nettopTimeout: DispatchTimeInterval = .seconds(5)
    /// PROC_PIDPATHINFO_MAXSIZE（巨集未匯入 Swift）
    private static let pathCapacity = 4 * Int(MAXPATHLEN)

    /// rusage 的 CPU 時間單位是 mach 時間，Apple 晶片上需換算成奈秒
    private let timebase: Double = {
        var info = mach_timebase_info_data_t()
        mach_timebase_info(&info)
        return info.denom == 0 ? 1 : Double(info.numer) / Double(info.denom)
    }()

    public init() {}

    public func processes() -> ProcessList? {
        let estimate = proc_listallpids(nil, 0)
        guard estimate > 0 else { return nil }
        // 兩次呼叫之間行程可能增加，多留一些空間
        var pids = [pid_t](repeating: 0, count: Int(estimate) + 64)
        let count = proc_listallpids(&pids, Int32(pids.count * MemoryLayout<pid_t>.stride))
        guard count > 0 else { return nil }

        var processes: [RawProcess] = []
        var hidden = 0
        var hiddenApps: [Int32: AppIdentity] = [:]
        for pid in pids.prefix(Int(count)) where pid > 0 {
            var usage = rusage_info_v4()
            let status = withUnsafeMutablePointer(to: &usage) { pointer in
                pointer.withMemoryRebound(to: rusage_info_t?.self, capacity: 1) {
                    proc_pid_rusage(pid, RUSAGE_INFO_V4, $0)
                }
            }
            guard status == 0 else {
                if errno == EPERM { // 其他原因多半是行程剛結束
                    hidden += 1
                    hiddenApps[pid] = identity(pid)
                }
                continue
            }
            processes.append(RawProcess(
                pid: pid,
                startTime: usage.ri_proc_start_abstime,
                app: identity(pid),
                cpuNanos: UInt64(Double(usage.ri_user_time &+ usage.ri_system_time) * timebase),
                footprintBytes: usage.ri_phys_footprint,
                diskBytes: usage.ri_diskio_bytesread &+ usage.ri_diskio_byteswritten))
        }
        return ProcessList(processes: processes, hiddenCount: hidden, hiddenApps: hiddenApps)
    }

    public func gpuTimes() -> [GPUClientTime]? {
        DarwinGPUTimes.read()
    }

    public func networkTraffic() -> [Int32: RawTraffic]? {
        let traffic = nettop(Self.trafficArguments).map(TopParsing.nettop)
        return traffic?.isEmpty == false ? traffic : nil
    }

    /// 各連線的累計接收位元組，供下載推估用。
    public func networkFlows() -> [String: UInt64]? {
        let flows = nettop(Self.flowArguments).map(TopParsing.nettopFlows)
        return flows?.isEmpty == false ? flows : nil
    }

    static let trafficArguments = ["-P", "-J", "bytes_in,bytes_out"]
    static let flowArguments = ["-J", "interface,bytes_in,bytes_out"]

    /// 只計 Wi-Fi 與有線介面，排除本機迴路；`-n` 停用位址轉名稱，避免發出 DNS 查詢。
    static func nettopArguments(_ extra: [String]) -> [String] {
        ["-n", "-x", "-L", "1", "-t", "wifi", "-t", "wired"] + extra
    }

    private func nettop(_ extra: [String]) -> String? {
        let process = Process()
        process.executableURL = URL(fileURLWithPath: "/usr/bin/nettop")
        process.arguments = Self.nettopArguments(extra)
        let pipe = Pipe()
        process.standardOutput = pipe
        process.standardError = FileHandle.nullDevice
        guard (try? process.run()) != nil else { return nil }
        // 逾時就結束子行程，讀取端會跟著收到檔尾
        let timeout = DispatchWorkItem { process.terminate() }
        DispatchQueue.global().asyncAfter(deadline: .now() + Self.nettopTimeout, execute: timeout)
        // 先讀完再等結束，避免輸出塞滿管線
        let data = try? pipe.fileHandleForReading.readToEnd()
        process.waitUntilExit()
        timeout.cancel()
        guard process.terminationReason == .exit, process.terminationStatus == 0, let data else { return nil }
        return String(decoding: data, as: UTF8.self)
    }

    private func identity(_ pid: pid_t) -> AppIdentity {
        var buffer = [CChar](repeating: 0, count: Self.pathCapacity)
        let path = proc_pidpath(pid, &buffer, UInt32(buffer.count)) > 0 ? Self.text(buffer) : nil
        var name = [CChar](repeating: 0, count: 256)
        let fallback = proc_name(pid, &name, UInt32(name.count)) > 0 ? Self.text(name)
            : Self.kernelName(pid) ?? "PID \(pid)"
        return TopParsing.appIdentity(path: path, fallback: fallback)
    }

    /// libproc 查不到名稱的系統行程（如 WindowServer）改問核心行程表。
    private static func kernelName(_ pid: pid_t) -> String? {
        var mib: [Int32] = [CTL_KERN, KERN_PROC, KERN_PROC_PID, pid]
        var info = kinfo_proc()
        var size = MemoryLayout<kinfo_proc>.stride
        guard sysctl(&mib, u_int(mib.count), &info, &size, nil, 0) == 0, size > 0 else { return nil }
        let name = withUnsafeBytes(of: info.kp_proc.p_comm) { bytes in
            String(decoding: bytes.prefix { $0 != 0 }, as: UTF8.self)
        }
        return name.isEmpty ? nil : name
    }

    private static func text(_ buffer: [CChar]) -> String {
        String(decoding: buffer.prefix { $0 != 0 }.map { UInt8(bitPattern: $0) }, as: UTF8.self)
    }
}
