param(
    [switch]$NoLaunch,
    [switch]$DryRun,
    [string]$InstallDir = ""
)

$ErrorActionPreference = "Stop"
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path

function Get-DetectedOS {
    if ([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)) {
        return "windows"
    }
    elseif ([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::OSX)) {
        return "macos"
    }
    else {
        return "unsupported"
    }
}

$DetectedOS = Get-DetectedOS
Write-Host "============================================" -ForegroundColor Cyan
Write-Host "  系統資源監控小工具 (SysMonitor) 自動安裝程式" -ForegroundColor Cyan
Write-Host "============================================" -ForegroundColor Cyan
Write-Host "[偵測作業系統] 偵測結果：$DetectedOS ($([System.Runtime.InteropServices.RuntimeInformation]::OSDescription))"

if ($DryRun) {
    if ($DetectedOS -eq "windows") {
        Write-Host "[Dry-Run] 將使用 ASP.NET Core C# 編譯並安裝 Windows 11 版本。"
        exit 0
    }
    elseif ($DetectedOS -eq "macos") {
        Write-Host "[Dry-Run] 將切換至 macOS Swift 安裝流程 ($ScriptDir/install.sh)。"
        exit 0
    }
    else {
        Write-Error "不支援的作業系統：$DetectedOS（僅支援 macOS 與 Windows 11）。"
        exit 1
    }
}

if ($DetectedOS -eq "macos") {
    Write-Host "[macOS] 偵測到 macOS，切換至 Swift 安裝腳本..."
    $shArgs = @("$ScriptDir/install.sh")
    if ($NoLaunch) { $shArgs += "--no-launch" }
    if ($InstallDir) { $shArgs += "--install-dir=$InstallDir" }
    & bash @shArgs
    exit $LASTEXITCODE
}

if ($DetectedOS -ne "windows") {
    Write-Error "目前僅支援 macOS 與 Windows 11。"
    exit 1
}

# Windows 11 ASP.NET Core C# build & install
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Write-Error "找不到 .NET SDK。請先安裝 .NET 8 SDK：https://dotnet.microsoft.com/download/dotnet/8.0"
    exit 1
}

$TargetDir = if ($InstallDir) { $InstallDir } else { Join-Path $env:LOCALAPPDATA "SysMonitor" }
$ProjectPath = Join-Path $ScriptDir "windows\SysMonitor.Web\SysMonitor.Web.csproj"

Write-Host "[Windows 11] 使用 .NET C# 編譯並發佈 SysMonitor..." -ForegroundColor Yellow
New-Item -ItemType Directory -Force -Path $TargetDir | Out-Null
& dotnet publish $ProjectPath -c Release -o $TargetDir

if ($LASTEXITCODE -ne 0) {
    Write-Error "dotnet publish 失敗 (ExitCode=$LASTEXITCODE)"
    exit $LASTEXITCODE
}

# Create convenient launcher script
$LauncherCmd = Join-Path $TargetDir "Start-SysMonitor.cmd"
@"
@echo off
cd /d "%~dp0"
start "" /b "%~dp0SysMonitor.exe"
"@ | Set-Content -Path $LauncherCmd -Encoding ASCII

# Create Desktop shortcut for Windows 11
try {
    $DesktopDir = [Environment]::GetFolderPath("Desktop")
    $ShortcutPath = Join-Path $DesktopDir "SysMonitor.lnk"
    $WshShell = New-Object -ComObject WScript.Shell
    $Shortcut = $WshShell.CreateShortcut($ShortcutPath)
    $Shortcut.TargetPath = Join-Path $TargetDir "SysMonitor.exe"
    $Shortcut.WorkingDirectory = $TargetDir
    $Shortcut.Description = "系統資源監控小工具 (SysMonitor)"
    $Shortcut.Save()
    Write-Host "[Windows 11] 已建立桌面捷徑：$ShortcutPath" -ForegroundColor Green
}
catch {
    Write-Warning "無法建立桌面捷徑，但程式已安裝至 $TargetDir"
}

Write-Host ""
Write-Host "✅ Windows 11 安裝完成！" -ForegroundColor Green
Write-Host "   安裝目錄：$TargetDir"
Write-Host "   啟動方式：雙擊桌面 SysMonitor 捷徑，或執行 $TargetDir\SysMonitor.exe"

if (-not $NoLaunch) {
    Write-Host "   正在啟動 SysMonitor..."
    Start-Process -FilePath (Join-Path $TargetDir "SysMonitor.exe") -WorkingDirectory $TargetDir
}
