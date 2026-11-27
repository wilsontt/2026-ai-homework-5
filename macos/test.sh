#!/usr/bin/env bash
# 執行 macOS 單元測試；參數原樣傳給 swift test。
set -euo pipefail
SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
exec arch -arm64 swift test --package-path "${SCRIPT_DIR}" ${SWIFT_BUILD_FLAGS:-} "$@"
