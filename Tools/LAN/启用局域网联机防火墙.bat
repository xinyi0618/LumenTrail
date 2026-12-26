@echo off
chcp 65001 >nul
setlocal
set "GAMEEXE=%~dp0LumenTrail.exe"
set "RULENAME=LumenTrail LAN 47777"
set "RULENAMEUDP=LumenTrail LAN UDP 47778"

net session >nul 2>&1
if not "%errorlevel%"=="0" (
    echo 需要管理员权限来添加入站防火墙规则，正在请求 UAC 授权...
    powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -Verb RunAs -FilePath '%~f0'"
    exit /b
)

if not exist "%GAMEEXE%" (
    echo 未找到游戏程序：%GAMEEXE%
    echo 请把本脚本放在 LumenTrail.exe 同一文件夹内再运行。
    pause
    exit /b 1
)

netsh advfirewall firewall delete rule name="%RULENAME%" >nul 2>&1
netsh advfirewall firewall add rule name="%RULENAME%" dir=in action=allow program="%GAMEEXE%" enable=yes profile=any protocol=TCP localport=47777
if errorlevel 1 (
    echo.
    echo 添加防火墙规则失败。请确认点击了“是”，或右键本文件选择“以管理员身份运行”。
    pause
    exit /b 1
)
netsh advfirewall firewall delete rule name="%RULENAMEUDP%" >nul 2>&1
netsh advfirewall firewall add rule name="%RULENAMEUDP%" dir=in action=allow program="%GAMEEXE%" enable=yes profile=any protocol=UDP localport=47778
if errorlevel 1 (
    echo.
    echo 添加 UDP 47778 房间号发现规则失败。请右键本文件选择“以管理员身份运行”后重试。
    pause
    exit /b 1
)

echo.
echo 已为当前 LumenTrail.exe 放行 TCP 47777（房间连接）与 UDP 47778（4 位房间号发现）入站（专用/公用网络均生效）。
netsh advfirewall firewall show rule name="%RULENAME%"
echo.
echo 完成。现在同一局域网的队友只需输入房主屏幕上的 4 位房间号即可加入。
pause
