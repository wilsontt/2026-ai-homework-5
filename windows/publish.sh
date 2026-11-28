#!/usr/bin/env bash
# 產出 Windows x64 自包含單一執行檔：windows/dist/SysMonitor.exe
set -euo pipefail
SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
OUT="${SCRIPT_DIR}/dist"
rm -rf "${OUT}"
dotnet publish "${SCRIPT_DIR}/SysMonitor/SysMonitor.csproj" -c Release -r win-x64 --self-contained \
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
    -p:EnableCompressionInSingleFile=true -p:DebugType=none -o "${OUT}"
echo "發佈完成：${OUT}/SysMonitor.exe"
