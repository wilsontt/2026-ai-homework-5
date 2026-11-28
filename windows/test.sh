#!/usr/bin/env bash
# 執行 Windows 版單元測試（可在 macOS 上跑）；參數原樣傳給 dotnet test。
set -euo pipefail
SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
exec dotnet test "${SCRIPT_DIR}/SysMonitor.sln" "$@"
