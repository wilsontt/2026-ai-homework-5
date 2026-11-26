#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
APP_NAME="SysMonitor"
DIST_DIR="${SCRIPT_DIR}/dist"
APP_BUNDLE="${DIST_DIR}/${APP_NAME}.app"
INSTALL_TARGET="${1:-}"

# Handle Rosetta shell on Apple Silicon gracefully
SWIFTC_CMD=(swiftc)
SDK_CMD=(xcrun --show-sdk-path)
if [[ "$(uname -m)" == "x86_64" ]] && [[ "$(sysctl -n sysctl.proc_translated 2>/dev/null || echo 0)" == "1" ]]; then
    SWIFTC_CMD=(arch -arm64 swiftc)
    SDK_CMD=(arch -arm64 xcrun --show-sdk-path)
fi

SDK_PATH="$("${SDK_CMD[@]}")"
BUILD_DIR="${SCRIPT_DIR}/.build-release"
MOD_CACHE="/tmp/sysmonitor-swift-module-cache"
mkdir -p "${BUILD_DIR}" "${MOD_CACHE}"
BIN_PATH="${BUILD_DIR}/${APP_NAME}"

echo "[macOS] 使用 Swift 編譯 ${APP_NAME} (Release)..."
"${SWIFTC_CMD[@]}" \
    -O \
    -parse-as-library \
    -sdk "${SDK_PATH}" \
    -module-cache-path "${MOD_CACHE}" \
    -framework AppKit \
    -framework SwiftUI \
    -framework Combine \
    "${SCRIPT_DIR}/Sources/SysMonitor/"*.swift \
    -o "${BIN_PATH}"

if [[ ! -f "${BIN_PATH}" ]]; then
    echo "錯誤：找不到編譯後的執行檔 ${BIN_PATH}" >&2
    exit 1
fi

echo "[macOS] 封裝應用程式套件 ${APP_BUNDLE}..."
rm -rf "${APP_BUNDLE}"
mkdir -p "${APP_BUNDLE}/Contents/MacOS" "${APP_BUNDLE}/Contents/Resources"

cp "${BIN_PATH}" "${APP_BUNDLE}/Contents/MacOS/${APP_NAME}"
chmod +x "${APP_BUNDLE}/Contents/MacOS/${APP_NAME}"

cat > "${APP_BUNDLE}/Contents/Info.plist" << 'EOF'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleDevelopmentRegion</key>
    <string>zh_TW</string>
    <key>CFBundleExecutable</key>
    <string>SysMonitor</string>
    <key>CFBundleIdentifier</key>
    <string>com.local.sysmonitor</string>
    <key>CFBundleInfoDictionaryVersion</key>
    <string>6.0</string>
    <key>CFBundleName</key>
    <string>SysMonitor</string>
    <key>CFBundleDisplayName</key>
    <string>系統資源監控</string>
    <key>CFBundlePackageType</key>
    <string>APPL</string>
    <key>CFBundleShortVersionString</key>
    <string>1.0.0</string>
    <key>CFBundleVersion</key>
    <string>1</string>
    <key>LSMinimumSystemVersion</key>
    <string>13.0</string>
    <key>NSHighResolutionCapable</key>
    <true/>
</dict>
</plist>
EOF

echo "[macOS] 封裝完成：${APP_BUNDLE}"

if [[ -n "${INSTALL_TARGET}" ]]; then
    mkdir -p "${INSTALL_TARGET}"
    rm -rf "${INSTALL_TARGET}/${APP_NAME}.app"
    cp -R "${APP_BUNDLE}" "${INSTALL_TARGET}/${APP_NAME}.app"
    echo "[macOS] 已安裝至：${INSTALL_TARGET}/${APP_NAME}.app"
fi
