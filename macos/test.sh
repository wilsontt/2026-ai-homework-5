#!/usr/bin/env bash
# 執行 macOS 單元測試；參數原樣傳給 swift test。
set -euo pipefail
SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"

# 只裝 Command Line Tools（沒有 Xcode）時，SwiftPM 不會自動帶入 Swift Testing 的路徑：
#   -plugin-path：@Test / #expect 的 macro 實作
#   兩個 rpath：執行時載入 Testing.framework 與它相依的 lib_TestingInterop.dylib
TESTING_FLAGS=()
DEVELOPER_PATH="$(xcode-select -p)"
if [[ "${DEVELOPER_PATH}" == */CommandLineTools ]]; then
    TESTING_FLAGS=(
        -Xswiftc -plugin-path -Xswiftc "${DEVELOPER_PATH}/usr/lib/swift/host/plugins/testing"
        -Xlinker -rpath -Xlinker "${DEVELOPER_PATH}/Library/Developer/Frameworks"
        -Xlinker -rpath -Xlinker "${DEVELOPER_PATH}/Library/Developer/usr/lib"
    )
fi

# ${陣列[@]+...} 讓 macOS 內建的 bash 3.2 在空陣列時不觸發 set -u
exec arch -arm64 swift test --package-path "${SCRIPT_DIR}" \
    ${TESTING_FLAGS[@]+"${TESTING_FLAGS[@]}"} ${SWIFT_BUILD_FLAGS:-} "$@"
