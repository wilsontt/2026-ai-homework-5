@echo off
chcp 65001 >nul
setlocal
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0install.ps1" %*
if %ERRORLEVEL% NEQ 0 (
    echo.
    echo 安裝過程發生錯誤，請確認已安裝 .NET 8 SDK。
    pause
    exit /b %ERRORLEVEL%
)
endlocal
