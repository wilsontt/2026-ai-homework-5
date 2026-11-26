#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
NO_LAUNCH=0
DRY_RUN=0
INSTALL_DIR=""

for arg in "$@"; do
    case "$arg" in
        --no-launch) NO_LAUNCH=1 ;;
        --dry-run) DRY_RUN=1 ;;
        --system) INSTALL_DIR="/Applications" ;;
        --install-dir=*) INSTALL_DIR="${arg#*=}" ;;
        -h|--help)
            echo "用法: ./install.sh [--no-launch] [--dry-run] [--system] [--install-dir=PATH]"
            exit 0
            ;;
        *)
            echo "未知參數: $arg" >&2
            exit 1
            ;;
    esac
done

detect_os() {
    local uname_s
    uname_s="$(uname -s 2>/dev/null || echo unknown)"
    case "${uname_s}" in
        Darwin)
            echo "macos"
            ;;
        MINGW*|MSYS*|CYGWIN*)
            echo "windows"
            ;;
        Linux)
            if grep -qiE "microsoft|wsl" /proc/version 2>/dev/null; then
                echo "windows-wsl"
            else
                echo "linux"
            fi
            ;;
        *)
            echo "unknown"
            ;;
    esac
}

OS_TYPE="$(detect_os)"
echo "============================================"
echo "  系統資源監控小工具 (SysMonitor) 自動安裝程式"
echo "============================================"
echo "[偵測作業系統] 偵測結果：${OS_TYPE} ($(uname -s 2>/dev/null || echo unknown) / $(uname -m 2>/dev/null || echo unknown))"

if [[ "${DRY_RUN}" == "1" ]]; then
    case "${OS_TYPE}" in
        macos)
            echo "[Dry-Run] 將使用 Swift 編譯並安裝 macOS 版本：${SCRIPT_DIR}/macos/bundle.sh"
            ;;
        windows|windows-wsl)
            echo "[Dry-Run] 將使用 .NET C# 編譯並安裝 Windows 11 版本：${SCRIPT_DIR}/install.ps1"
            ;;
        *)
            echo "[Dry-Run] 不支援的作業系統：${OS_TYPE}（僅支援 macOS 與 Windows 11）" >&2
            exit 1
            ;;
    esac
    exit 0
fi

case "${OS_TYPE}" in
    macos)
        TARGET_DIR="${INSTALL_DIR:-${HOME}/Applications}"
        echo "[macOS] 開始建置 Swift 原生應用程式..."
        bash "${SCRIPT_DIR}/macos/bundle.sh" "${TARGET_DIR}"
        echo ""
        echo "✅ macOS 安裝完成！"
        echo "   應用程式位置：${TARGET_DIR}/SysMonitor.app"
        if [[ "${NO_LAUNCH}" == "0" ]]; then
            echo "   正在啟動 SysMonitor..."
            open "${TARGET_DIR}/SysMonitor.app" || true
        fi
        ;;
    windows|windows-wsl)
        echo "[Windows] 偵測到 Windows 環境，切換至 PowerShell / .NET C# 安裝流程..."
        PS_ARGS=(-ExecutionPolicy Bypass -File "${SCRIPT_DIR}/install.ps1")
        if [[ "${NO_LAUNCH}" == "1" ]]; then
            PS_ARGS+=(-NoLaunch)
        fi
        if command -v pwsh >/dev/null 2>&1; then
            pwsh "${PS_ARGS[@]}"
        elif command -v powershell.exe >/dev/null 2>&1; then
            powershell.exe "${PS_ARGS[@]}"
        else
            echo "錯誤：找不到 PowerShell，請在 Windows 11 上執行 install.bat 或 install.ps1。" >&2
            exit 1
        fi
        ;;
    *)
        echo "錯誤：目前僅支援 macOS 與 Windows 11（偵測到：${OS_TYPE}）。" >&2
        exit 1
        ;;
esac
