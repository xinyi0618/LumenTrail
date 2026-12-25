@echo off
chcp 65001 >nul
cd /d "%~dp0"
title LumenTrailPayServer - 月相商城沙箱服务
LumenTrailPayServer.exe
echo.
echo 月相商城服务已停止。
pause
