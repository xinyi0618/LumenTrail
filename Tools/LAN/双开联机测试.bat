@echo off
chcp 65001 >nul
setlocal
title LumenTrail - Dual Instance LAN Test
set "GAMEEXE=%~dp0LumenTrail.exe"

if not exist "%GAMEEXE%" (
    echo 未找到游戏程序: %GAMEEXE%
    echo 请把本脚本放在 LumenTrail.exe 同一文件夹后再运行.
    pause
    exit /b 1
)

rem Instance 1 is the host. Clear diagnostic switches so normal startup is used.
set "LT_TEST_CLIENT="
set "LT_LAN_PROBE="
set "LT_POLISH_SELFTEST="
set "LT_EXTERNAL_BROWSER_SELFTEST_URL="
echo 正在启动房主窗口...
start "" "%GAMEEXE%"
ping -n 3 127.0.0.1 >nul

rem Instance 2 is a loopback-only test client for the same PC.
set "LT_TEST_CLIENT=1"
echo 正在启动第二个窗口 - 本机测试客人...
start "" "%GAMEEXE%"

echo.
echo 已启动两个跃光小径窗口. 请按下面步骤测试:
echo   1. 第一个窗口进入 局域网联机 - 创建房间, 记下4位房间号.
echo   2. 第二个窗口进入 局域网联机 - 输入同一房间号 - 加入房间.
echo   3. 两边显示已进入房间后, 由第一个窗口(房主)点 开始双人游戏.
echo.
echo 这是同机双开自测, 不需要管理员权限, 也不会执行防火墙放行.
echo 真实的两台电脑联机, 请在每台电脑上分别以管理员运行 启用局域网联机防火墙.bat 一次.
echo.
pause