#!/usr/bin/env bash
# 建置 Release 並封裝為免安裝的 macos/dist/SysMonitor.app。
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
APP_NAME="SysMonitor"
APP_BUNDLE="${SCRIPT_DIR}/dist/${APP_NAME}.app"
BUILD=(arch -arm64 swift build -c release --package-path "${SCRIPT_DIR}")

# PREBUILT_BIN 指定已建置的執行檔時只做封裝；否則以 swift build 建置。
# SWIFT_BUILD_FLAGS 供受限環境附加參數（例如 --disable-sandbox）。
BIN_PATH="${PREBUILT_BIN:-}"
if [[ -z "${BIN_PATH}" ]]; then
    "${BUILD[@]}" ${SWIFT_BUILD_FLAGS:-}
    BIN_PATH="$("${BUILD[@]}" ${SWIFT_BUILD_FLAGS:-} --show-bin-path)/${APP_NAME}"
fi
if [[ ! -f "${BIN_PATH}" || ! -x "${BIN_PATH}" ]]; then
    echo "錯誤：找不到執行檔 ${BIN_PATH}" >&2
    exit 1
fi

rm -rf "${APP_BUNDLE}"
mkdir -p "${APP_BUNDLE}/Contents/MacOS"
cp "${BIN_PATH}" "${APP_BUNDLE}/Contents/MacOS/${APP_NAME}"

cat > "${APP_BUNDLE}/Contents/Info.plist" <<'PLIST'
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
    <string>2.0.0</string>
    <key>CFBundleVersion</key>
    <string>1</string>
    <key>LSMinimumSystemVersion</key>
    <string>13.0</string>
    <key>LSUIElement</key>
    <true/>
    <key>NSHighResolutionCapable</key>
    <true/>
</dict>
</plist>
PLIST

codesign --force --sign - "${APP_BUNDLE}"
echo "封裝完成：${APP_BUNDLE}"
